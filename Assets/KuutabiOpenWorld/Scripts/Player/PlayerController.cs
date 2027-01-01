using UnityEngine;
using KuutabiOpenWorld.World;

namespace KuutabiOpenWorld.Player
{
    /// <summary>
    /// 主人公の移動・ジャンプ・変身（自由切替）・攻撃/技/エモート再生。
    /// フロント担当の所有範囲。数値は KuutabiConfig、クリップ対応は ClipMap を読む。
    /// </summary>
    public class PlayerController : MonoBehaviour
    {
        private CharacterController _controller;
        private HeroModel _hero;
        private CameraRig _cameraRig;
        private Transform _visualRoot;
        private int _form;
        private float _verticalVelocity;
        private float _transformTimer;
        private GameObject _effect;
        private Material _effectMaterial;
        private Light _effectLight;
        private float _seaHintCooldown;
        private float _deepWaterTimer;
        private Vector3 _horizontalVelocity;
        private float _coyoteTimer;
        private float _jumpBufferTimer;
        private bool _wasGrounded = true;
        private float _fallSpeed;
        private bool _queuedTransform;
        private ParticleSystem _dust;
        private float _leanPitch;
        private float _leanRoll;
        private float _squash = 1f;
        private float _previousYaw;
        private float _distanceSinceFootstep;

        public bool IsTransforming { get { return _transformTimer > 0f; } }
        public bool IsGrounded { get; private set; }
        public float HorizontalSpeed { get { return _horizontalVelocity.magnitude; } }

        public int Form { get { return _form; } }
        public HeroModel Hero { get { return _hero; } }

        public void Init(CameraRig cameraRig)
        {
            _cameraRig = cameraRig;
            _form = 0;

            var spawn = KuutabiConfig.SpawnPosition;
            transform.position = new Vector3(
                spawn.x, IslandTerrain.HeightAt(spawn.x, spawn.z) + 0.15f, spawn.z);
            transform.rotation = Quaternion.Euler(0f, 0f, 0f); // 北（島の中心・目印）向き

            _controller = gameObject.AddComponent<CharacterController>();
            ApplyFormSize();

            var visualGo = new GameObject("[Kuutabi] HeroVisual");
            visualGo.transform.SetParent(transform, false);
            _visualRoot = visualGo.transform;

            _hero = gameObject.AddComponent<HeroModel>();
            _hero.Init(_visualRoot);
            _hero.SetForm(_form);

            BuildTransformEffect();
            BuildDust();
            _previousYaw = transform.eulerAngles.y;

            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        private void ApplyFormSize()
        {
            _controller.height = KuutabiConfig.FormHeight[_form];
            _controller.radius = KuutabiConfig.FormRadius[_form];
            _controller.center = new Vector3(0f, KuutabiConfig.FormHeight[_form] * 0.5f, 0f);
            _controller.slopeLimit = 50f;
            _controller.stepOffset = KuutabiConfig.StepOffset[_form];
            _controller.skinWidth = 0.05f;
        }

        private void BuildTransformEffect()
        {
            _effect = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            _effect.name = "[Kuutabi] TransformEffect";
            _effect.transform.SetParent(transform, false);
            Object.Destroy(_effect.GetComponent<Collider>());
            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            _effectMaterial = new Material(shader);
            _effectMaterial.color = KuutabiConfig.TransformFlash;
            if (_effectMaterial.HasProperty("_BaseColor"))
                _effectMaterial.SetColor("_BaseColor", KuutabiConfig.TransformFlash);
            _effectMaterial.SetFloat("_Surface", 1f);
            _effectMaterial.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            _effectMaterial.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
            _effectMaterial.SetInt("_ZWrite", 0);
            _effectMaterial.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            _effectMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            var renderer = _effect.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = _effectMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _effect.SetActive(false);

            var lightGo = new GameObject("[Kuutabi] TransformLight");
            lightGo.transform.SetParent(transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 2f, 0f);
            _effectLight = lightGo.AddComponent<Light>();
            _effectLight.type = LightType.Point;
            _effectLight.color = new Color(0.72f, 0.5f, 1f);
            _effectLight.range = 14f;
            _effectLight.intensity = 0f;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            HandleCursorLock();
            HandleTransformKey();
            UpdateTransformEffect(dt);
            HandleActionKeys();

            // ---- 移動入力（カメラ基準） ----
            var input = Vector2.zero;
            if (InputReader.Held(HeroKey.Forward)) input.y += 1f;
            if (InputReader.Held(HeroKey.Back)) input.y -= 1f;
            if (InputReader.Held(HeroKey.Right)) input.x += 1f;
            if (InputReader.Held(HeroKey.Left)) input.x -= 1f;
            if (input.sqrMagnitude > 1f) input.Normalize();

            bool running = InputReader.Held(HeroKey.Run);
            float speed = running ? KuutabiConfig.RunSpeed[_form] : KuutabiConfig.WalkSpeed[_form];

            float yawRad = _cameraRig.Yaw * Mathf.Deg2Rad;
            var forward = new Vector3(Mathf.Sin(yawRad), 0f, Mathf.Cos(yawRad));
            var right = new Vector3(forward.z, 0f, -forward.x);
            var moveDir = (forward * input.y + right * input.x);
            if (moveDir.sqrMagnitude > 0.0001f) moveDir.Normalize();

            // 加減速をなめらかにする（空中は効きを弱める）
            var desiredVelocity = moveDir * (speed * input.magnitude);
            float accelRate = desiredVelocity.sqrMagnitude > _horizontalVelocity.sqrMagnitude
                ? KuutabiConfig.Acceleration
                : KuutabiConfig.Deceleration;
            if (!_controller.isGrounded) accelRate *= KuutabiConfig.AirControlScale;
            _horizontalVelocity = Vector3.MoveTowards(
                _horizontalVelocity, desiredVelocity, accelRate * dt);

            // 深い海へは進めない（浅瀬までは歩ける）。
            // ただし「深くなる向き」だけ止める。すでに深い所にいる場合に
            // 浅い向きの移動まで止めると岸へ戻れなくなるため。
            var horizontal = _horizontalVelocity;
            if (horizontal.sqrMagnitude > 0.0001f)
            {
                var next = transform.position + horizontal * dt;
                float currentHeight = IslandTerrain.HeightAt(transform.position.x, transform.position.z);
                float nextHeight = IslandTerrain.HeightAt(next.x, next.z);
                if (nextHeight < KuutabiConfig.DeepWaterHeight && nextHeight < currentHeight - 0.01f)
                {
                    horizontal = Vector3.zero;
                    _horizontalVelocity = Vector3.zero;
                    if (Time.time > _seaHintCooldown)
                    {
                        _seaHintCooldown = Time.time + 4f;
                        Hud.ShowMessage("これ以上深い海へは進めません。");
                    }
                }
            }

            // 向き
            if (moveDir.sqrMagnitude > 0.0001f)
            {
                var targetRotation = Quaternion.LookRotation(moveDir, Vector3.up);
                transform.rotation = Quaternion.Slerp(
                    transform.rotation, targetRotation, dt * KuutabiConfig.TurnSpeed);
            }

            // ---- 上下（重力とジャンプ） ----
            bool grounded = _controller.isGrounded;
            IsGrounded = grounded;
            if (grounded)
            {
                _coyoteTimer = KuutabiConfig.CoyoteTime;
                if (!_wasGrounded && _fallSpeed < -4f)
                {
                    _squash = KuutabiConfig.LandingSquashScale;
                    if (_form == 1 && _cameraRig != null)
                        _cameraRig.AddShake(KuutabiConfig.Form2FootstepShake * 1.6f);
                }
                if (_queuedTransform)
                {
                    _queuedTransform = false;
                    TryTransform();
                }
            }
            else
            {
                _coyoteTimer -= dt;
            }
            _wasGrounded = grounded;

            if (InputReader.Pressed(HeroKey.Jump))
                _jumpBufferTimer = KuutabiConfig.JumpBufferTime;
            else
                _jumpBufferTimer -= dt;

            if (grounded && _verticalVelocity < 0f) _verticalVelocity = -2f;
            if (_coyoteTimer > 0f && _jumpBufferTimer > 0f)
            {
                _verticalVelocity = KuutabiConfig.JumpVelocity[_form];
                _jumpBufferTimer = 0f;
                _coyoteTimer = 0f;
                IsGrounded = false;
                _hero.PlayOneShot(HeroState.Jump);
            }
            _verticalVelocity += KuutabiConfig.Gravity * dt;
            _fallSpeed = _verticalVelocity;

            var velocity = horizontal + Vector3.up * _verticalVelocity;
            _controller.Move(velocity * dt);

            // 深い海の底に着地してしまった場合の保険（岸へ戻れなくなる詰み防止）。
            // 深水域で接地したまま一定時間たったら浜辺へ戻す。
            if (_controller.isGrounded &&
                IslandTerrain.HeightAt(transform.position.x, transform.position.z) < KuutabiConfig.DeepWaterHeight)
            {
                _deepWaterTimer += dt;
                if (_deepWaterTimer > 2f)
                {
                    _deepWaterTimer = 0f;
                    var spawnPos = KuutabiConfig.SpawnPosition;
                    _controller.enabled = false;
                    transform.position = new Vector3(
                        spawnPos.x, IslandTerrain.HeightAt(spawnPos.x, spawnPos.z) + 0.5f, spawnPos.z);
                    _controller.enabled = true;
                    _verticalVelocity = 0f;
                    _horizontalVelocity = Vector3.zero;
                    Hud.ShowMessage("深い海から浜辺へ戻りました。");
                }
            }
            else
            {
                _deepWaterTimer = 0f;
            }

            // 島の外へ落ちた場合の保険
            if (transform.position.y < -6f)
            {
                var spawn = KuutabiConfig.SpawnPosition;
                _controller.enabled = false;
                transform.position = new Vector3(
                    spawn.x, IslandTerrain.HeightAt(spawn.x, spawn.z) + 0.5f, spawn.z);
                _controller.enabled = true;
                _verticalVelocity = 0f;
                Hud.ShowMessage("浜辺へ戻りました。");
            }

            // 実速度から決める（加減速中もクリップと合う。0.5=歩行速度、1=走行速度）
            float actualSpeed = HorizontalSpeed;
            float speedRatio = actualSpeed <= KuutabiConfig.WalkSpeed[_form]
                ? 0.5f * Mathf.Clamp01(actualSpeed / KuutabiConfig.WalkSpeed[_form])
                : 0.5f + 0.5f * Mathf.Clamp01(
                    (actualSpeed - KuutabiConfig.WalkSpeed[_form])
                    / Mathf.Max(0.1f, KuutabiConfig.RunSpeed[_form] - KuutabiConfig.WalkSpeed[_form]));
            _hero.SetLocomotion(speedRatio, dt);
            UpdateAuxiliaryMotion(dt);
        }

        private void HandleCursorLock()
        {
            // 旧Inputが無効なプロジェクトでは例外になるため、失敗しても止めない。
            // その場合マウス視点は効かないが、矢印キーでカメラを回せる。
            if (InputReader.MouseClicked() && Cursor.lockState != CursorLockMode.Locked)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
            try
            {
                if (Input.GetKeyDown(KeyCode.Escape))
                {
                    Cursor.lockState = CursorLockMode.None;
                    Cursor.visible = true;
                }
            }
            catch (System.Exception)
            {
                // 旧Input無効時はUnity側のEsc解除に任せる
            }
        }

        private void HandleTransformKey()
        {
            if (_transformTimer > 0f) return; // 演出中は再切替を受け付けない
            if (!InputReader.Pressed(HeroKey.Transform)) return;
            if (!_controller.isGrounded)
            {
                // 空中では着地後に反映する
                _queuedTransform = true;
                Hud.ShowMessage("着地したら変身します。");
                return;
            }
            TryTransform();
        }

        private void TryTransform()
        {
            if (_transformTimer > 0f) return;

            int nextForm = _form == 0 ? 1 : 0;
            if (nextForm == 1 && !HasRoomForForm2())
            {
                Hud.ShowMessage("狭くて第二形態になれません。開けた場所で試してください。");
                return;
            }

            _form = nextForm;
            ApplyFormSize();
            _hero.SetForm(_form);
            _cameraRig.SetForm(_form);
            _transformTimer = KuutabiConfig.TransformEffectSeconds;
            _effect.SetActive(true);
            _hero.PlayOneShot(HeroState.Roar);
            Hud.ShowMessage(_form == 0 ? "第一形態になりました。" : "第二形態になりました。");
        }

        private bool HasRoomForForm2()
        {
            float radius = KuutabiConfig.FormRadius[1];
            float height = KuutabiConfig.FormHeight[1];
            var bottom = transform.position + Vector3.up * (radius + 0.15f);
            var top = transform.position + Vector3.up * (height - radius);
            var hits = Physics.OverlapCapsule(bottom, top, radius,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            foreach (var hit in hits)
            {
                if (hit.transform.IsChildOf(transform)) continue;
                if (hit is TerrainCollider) continue; // 地面は数えない
                return false;
            }
            return true;
        }

        private void UpdateTransformEffect(float dt)
        {
            if (_transformTimer <= 0f)
            {
                if (_effect.activeSelf) _effect.SetActive(false);
                _effectLight.intensity = 0f;
                return;
            }
            _transformTimer -= dt;
            float t = 1f - Mathf.Clamp01(_transformTimer / KuutabiConfig.TransformEffectSeconds);
            float height = KuutabiConfig.FormHeight[_form] * 1.5f;
            float radius = KuutabiConfig.FormRadius[_form] * (1.6f + t * 1.4f);
            _effect.transform.localPosition = new Vector3(0f, height * 0.5f, 0f);
            _effect.transform.localScale = new Vector3(radius * 2f, height * 0.5f, radius * 2f);
            var color = KuutabiConfig.TransformFlash;
            color.a *= 1f - t;
            _effectMaterial.color = color;
            if (_effectMaterial.HasProperty("_BaseColor"))
                _effectMaterial.SetColor("_BaseColor", color);
            _effectLight.intensity = (1f - t) * 60f;
        }

        private void BuildDust()
        {
            var dustGo = new GameObject("[Kuutabi] FootDust");
            dustGo.transform.SetParent(transform, false);
            dustGo.transform.localPosition = new Vector3(0f, 0.08f, 0f);
            _dust = dustGo.AddComponent<ParticleSystem>();
            var main = _dust.main;
            main.loop = true;
            main.playOnAwake = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.7f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 1.1f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.30f);
            var dustColor = KuutabiConfig.SandColor;
            dustColor.a = 0.35f;
            main.startColor = dustColor;
            main.maxParticles = 160;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = _dust.emission;
            emission.rateOverTime = 0f;
            var shape = _dust.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.35f;
            var renderer = _dust.GetComponent<ParticleSystemRenderer>();
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                ?? Shader.Find("Sprites/Default");
            if (shader != null)
            {
                var material = new Material(shader);
                material.color = dustColor;
                renderer.material = material;
            }
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            _dust.Play();
        }

        /// <summary>クリップに重ねる補助演出のみ（前傾・旋回時の傾き・着地の潰れ・土煙・足音揺れ）。</summary>
        private void UpdateAuxiliaryMotion(float dt)
        {
            float speed = HorizontalSpeed;
            float speedRatio = Mathf.Clamp01(speed / Mathf.Max(0.1f, KuutabiConfig.RunSpeed[_form]));

            float targetPitch = speedRatio * KuutabiConfig.MaxForwardLeanDegrees;
            float yaw = transform.eulerAngles.y;
            float yawDelta = Mathf.DeltaAngle(_previousYaw, yaw);
            _previousYaw = yaw;
            float turnRate = dt > 0f ? yawDelta / dt : 0f;
            float targetRoll = Mathf.Clamp(
                -turnRate * 0.04f,
                -KuutabiConfig.MaxTurnLeanDegrees,
                KuutabiConfig.MaxTurnLeanDegrees) * speedRatio;

            float blend = 1f - Mathf.Exp(-KuutabiConfig.LeanSmooth * dt);
            _leanPitch = Mathf.Lerp(_leanPitch, targetPitch, blend);
            _leanRoll = Mathf.Lerp(_leanRoll, targetRoll, blend);
            _squash = Mathf.Lerp(_squash, 1f,
                1f - Mathf.Exp(-KuutabiConfig.SquashRecoverSpeed * dt));

            if (_visualRoot != null)
            {
                // HeroModel側の補助上下動と競合しないよう、回転と潰れだけを重ねる
                _visualRoot.localRotation = Quaternion.Euler(_leanPitch, 0f, _leanRoll);
                _visualRoot.localScale = new Vector3(1f, _squash, 1f);
            }

            if (_dust != null)
            {
                var emission = _dust.emission;
                emission.rateOverTime = IsGrounded && speed > 0.6f
                    ? speed * KuutabiConfig.DustRatePerSpeed[_form]
                    : 0f;
                var shape = _dust.shape;
                shape.radius = KuutabiConfig.FormRadius[_form] * 0.85f;
            }

            if (_form == 1 && IsGrounded && speed > 0.6f)
            {
                _distanceSinceFootstep += speed * dt;
                if (_distanceSinceFootstep >= KuutabiConfig.Form2StrideLength)
                {
                    _distanceSinceFootstep = 0f;
                    if (_cameraRig != null)
                        _cameraRig.AddShake(KuutabiConfig.Form2FootstepShake);
                }
            }
            else
            {
                _distanceSinceFootstep = 0f;
            }
        }

        private void HandleActionKeys()
        {
            if (InputReader.Pressed(HeroKey.Attack)) _hero.PlayOneShot(HeroState.Attack);
            if (InputReader.Pressed(HeroKey.Skill)) _hero.PlayOneShot(HeroState.Skill);
            // エモート確認用（数字キー）
            if (InputReader.Pressed(HeroKey.Emote1)) _hero.PlayOneShot(HeroState.Dance);
            if (InputReader.Pressed(HeroKey.Emote2)) _hero.PlayOneShot(HeroState.Bow);
            if (InputReader.Pressed(HeroKey.Emote3)) _hero.PlayOneShot(HeroState.Victory);
            if (InputReader.Pressed(HeroKey.Emote4)) _hero.PlayOneShot(HeroState.Sleep);
        }
    }
}
