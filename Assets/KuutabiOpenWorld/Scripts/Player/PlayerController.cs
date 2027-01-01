using System.Collections.Generic;
using UnityEngine;
using KuutabiOpenWorld.World;

namespace KuutabiOpenWorld.Player
{
    /// <summary>
    /// 主人公の移動・ジャンプ・変身（自由切替）・攻撃/技/エモート再生。
    /// フロント担当の所有範囲。数値は KuutabiConfig、クリップ対応は ClipMap を読む。
    /// 敵システム第一弾（ENEMY-DESIGN.md）では IDamageable を実装し、
    /// 攻撃の当たり判定もここから前方範囲の IDamageable へ届ける。
    /// </summary>
    public class PlayerController : MonoBehaviour, IDamageable
    {
        // コンボの段（既存42クリップ活用）。左クリック/J連打で順につながる。
        // 連続攻撃4段（最終段はheavy_slamのfinisherで重くする）
        private static readonly HeroState[] ComboStates =
        {
            HeroState.Attack,
            HeroState.ClawSwipe,
            HeroState.Kick,
            HeroState.HeavySlam,
        };

        // スキル番号: 0=Eブレス / 1=Qベノムノヴァ / 2=K技
        private const int SkillBreath = 0;
        private const int SkillVenomNova = 1;
        private const int SkillNormal = 2;
        // 当たり判定で相手の体の半径として足す目安(m)。
        // 数値の正はKuutabiConfigのため、Core移行依頼中（報告参照）。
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
        private bool _jumping; // ジャンプで跳んでいる間だけ緩急の重力調整を効かせる
        private bool _wasGrounded = true;
        private float _fallSpeed;
        private bool _queuedTransform;
        private ParticleSystem _dust;
        private float _leanPitch;
        private float _leanRoll;
        private float _squash = 1f;
        private float _previousYaw;
        private float _distanceSinceFootstep;
        private int _comboStep = -1;
        private bool _comboQueued;
        // 判定は振り下ろし頂点（ComboHitProgress）で発生させるための予約。
        // 向きは押した時点のカメラ方向で固定する（QA修正の維持）。
        private int _pendingComboStep = -1;
        private float _pendingComboDamage;
        private float _pendingComboRange;
        private float _pendingComboHalfAngle;
        private bool _pendingComboFinisher;
        private Vector3 _pendingComboFacing = Vector3.forward;
        private float _squashVelocity;
        private float _turnVelocity;
        private float _facingYaw;
        private int _queuedSkill = -1;
        private readonly float[] _skillCooldowns = new float[3];
        private float _dashTimer;
        private float _dashCooldownTimer;
        private bool _dashQueued;
        private Vector3 _dashDirection = Vector3.forward;
        private float _ghostTimer;
        // ベノムノヴァの進行（0=なし、1=溜め、2=ビーム発射後）
        private int _novaPhase;
        private float _novaTimer;
        private Vector3 _novaForward = Vector3.forward;
        private float _attackFacingTimer;
        private float _hp = KuutabiConfig.PlayerMaxHp;
        private float _invincibleTimer;
        private float _deathTimer;
        private Vector3 _knockbackVelocity;
        private readonly Collider[] _attackHits = new Collider[32];
        private readonly HashSet<IDamageable> _attackTargets = new HashSet<IDamageable>();
        private readonly List<IDamageable> _damageableCache = new List<IDamageable>();
        private float _damageableCacheAt = -10f;
        // エフェクト生成物（上限を持ち、使い終わったら消す）
        private ParticleSystem _hitParticlesPurple;
        private ParticleSystem _hitParticlesSpore;
        private GameObject _beamCore;
        private GameObject _beamGlow;
        private GameObject _beamOuter;
        private Material _beamCoreMaterial;
        private Material _beamGlowMaterial;
        private Material _beamOuterMaterial;
        private float _beamTimer;
        private Vector3 _beamOrigin;
        private Vector3 _beamForward = Vector3.forward;
        private float _beamLength;
        private GameObject _chargeOrb;
        private Material _chargeOrbMaterial;
        private float _chargeParticleAccumulator;
        private int _chargeParticlesEmitted;
        private GameObject _impactFlash;
        private Material _impactFlashMaterial;
        private float _impactTimer;
        private readonly GameObject[] _beamGroundGlows = new GameObject[3];
        private Material _beamGroundMaterial;
        private readonly GameObject[] _novaRings = new GameObject[2];
        private readonly Material[] _novaRingMaterials = new Material[2];
        private float _novaRingTimer;
        private Light _novaLight;
        private readonly List<SporeBomb> _bombs = new List<SporeBomb>();
        private readonly HashSet<IDamageable> _novaBombHitTargets = new HashSet<IDamageable>();
        private readonly List<GhostImage> _ghosts = new List<GhostImage>();

        private class SporeBomb
        {
            public GameObject Body;
            public TrailRenderer Trail;
            public Vector3 Velocity;
            public bool Active;
        }

        private class GhostImage
        {
            public GameObject Body;
            public Material Material;
            public float Timer;
        }

        public bool IsTransforming { get { return _transformTimer > 0f; } }
        public bool IsGrounded { get; private set; }
        public float HorizontalSpeed { get { return _horizontalVelocity.magnitude; } }

        // ---- IDamageable（敵攻撃の受け口） ----
        public bool IsAlive { get { return _hp > 0f; } }
        public float Hp { get { return _hp; } }
        public float MaxHp { get { return KuutabiConfig.PlayerMaxHp; } }

        public int Form { get { return _form; } }
        public bool IsDashing { get { return _dashTimer > 0f; } }

        /// <summary>スキル残り時間の表示文（Hudの目印近くに小さく出す）。</summary>
        public string SkillCooldownLabel
        {
            get
            {
                return "Eブレス " + CooldownText(_skillCooldowns[SkillBreath])
                    + " / Qベノムノヴァ " + CooldownText(_skillCooldowns[SkillVenomNova])
                    + " / K技 " + CooldownText(_skillCooldowns[SkillNormal]);
            }
        }

        private static string CooldownText(float seconds)
        {
            return seconds <= 0f ? "OK" : Mathf.CeilToInt(seconds) + "秒";
        }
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
            BuildEffects();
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
            bool justLockedCursor = HandleCursorLock();
            if (_invincibleTimer > 0f) _invincibleTimer -= dt;
            if (_attackFacingTimer > 0f) _attackFacingTimer -= dt;
            if (_dashCooldownTimer > 0f) _dashCooldownTimer -= dt;
            for (int i = 0; i < _skillCooldowns.Length; i++)
                if (_skillCooldowns[i] > 0f) _skillCooldowns[i] -= dt;
            UpdateEffects(dt);
            if (_deathTimer > 0f)
            {
                // death再生中は操作を受け付けず、終わったら浜辺へ復帰する
                _deathTimer -= dt;
                _horizontalVelocity = Vector3.zero;
                _hero.SetLocomotion(0f, dt);
                if (_deathTimer <= 0f) RespawnAtBeach();
                return;
            }
            HandleTransformKey();
            UpdateTransformEffect(dt);
            HandleActionKeys(justLockedCursor);

            // ---- 移動入力（カメラ基準） ----
            var input = Vector2.zero;
            if (InputReader.Held(HeroKey.Forward)) input.y += 1f;
            if (InputReader.Held(HeroKey.Back)) input.y -= 1f;
            if (InputReader.Held(HeroKey.Right)) input.x += 1f;
            if (InputReader.Held(HeroKey.Left)) input.x -= 1f;
            if (input.sqrMagnitude > 1f) input.Normalize();

            bool running = InputReader.Held(HeroKey.Run);
            float speed = running ? KuutabiConfig.RunSpeed[_form] : KuutabiConfig.WalkSpeed[_form];
            // 攻撃・技の最中は移動を少し重くする（動きの重み付け）
            if (IsActionPlaying) speed *= KuutabiConfig.AttackMoveScale;

            var forward = CameraForward();
            var right = new Vector3(forward.z, 0f, -forward.x);
            var moveDir = (forward * input.y + right * input.x);
            if (moveDir.sqrMagnitude > 0.0001f) moveDir.Normalize();

            // 右クリックダッシュ（入力方向、無ければカメラ正面へ踏み込む）
            if (_dashQueued)
            {
                _dashQueued = false;
                TryStartDash(moveDir, forward);
            }
            if (_dashTimer > 0f)
            {
                _dashTimer -= dt;
                float dashTotal = KuutabiConfig.DashSeconds[_form];
                float dashT = 1f - Mathf.Clamp01(_dashTimer / dashTotal);
                float dashScale = Mathf.Lerp(1f, KuutabiConfig.DashEndSpeedScale, dashT);
                // 開始直後の速度の跳ねを抑える（短い立ち上がり）
                float dashRamp = Mathf.Clamp01(dashT / 0.18f);
                dashScale *= 0.55f + 0.45f * dashRamp * dashRamp * (3f - 2f * dashRamp);
                _horizontalVelocity = _dashDirection
                    * (KuutabiConfig.DashSpeed[_form] * dashScale);
                // 残像を短い間隔で残す（上限付きプール）
                _ghostTimer -= dt;
                if (_ghostTimer <= 0f)
                {
                    _ghostTimer = 0.045f;
                    SpawnGhost();
                }
                if (_dashTimer <= 0f)
                    _dashCooldownTimer = KuutabiConfig.DashCooldownSeconds;
            }

            // 加減速をなめらかにする（空中は効きを弱める。ダッシュ中は上書きしない）
            var desiredVelocity = moveDir * (speed * input.magnitude);
            float accelRate = desiredVelocity.sqrMagnitude > _horizontalVelocity.sqrMagnitude
                ? KuutabiConfig.Acceleration
                : KuutabiConfig.Deceleration;
            if (!_controller.isGrounded) accelRate *= KuutabiConfig.AirControlScale;
            if (_dashTimer <= 0f)
                _horizontalVelocity = Vector3.MoveTowards(
                    _horizontalVelocity, desiredVelocity, accelRate * dt);

            // 被弾ノックバック（短く減衰する）
            var horizontal = _horizontalVelocity + _knockbackVelocity;
            _knockbackVelocity = Vector3.MoveTowards(
                _knockbackVelocity, Vector3.zero, 30f * dt);

            // 深い海へは進めない（浅瀬までは歩ける）。
            // ただし「深くなる向き」だけ止める。すでに深い所にいる場合に
            // 浅い向きの移動まで止めると岸へ戻れなくなるため。
            // ノックバックで深い所へ押し込まれた場合も、浅い向きの移動は許可され戻れる。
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

            // 向き（ダッシュ中はダッシュ方向、攻撃開始直後はカメラの向きへ寄せる）
            // 向きは角速度つきで滑らかに追従する（急に回りすぎず、遅れすぎない）。
            // 攻撃の判定向きは押した時点のカメラ方向で固定済みのため、
            // 体の向きを滑らかにしても判定は遅れない。
            if (_dashTimer > 0f)
            {
                float targetYaw = Mathf.Atan2(_dashDirection.x, _dashDirection.z)
                    * Mathf.Rad2Deg;
                SmoothTurnTo(targetYaw, KuutabiConfig.AttackFacingSmoothTime, dt);
            }
            else if (_attackFacingTimer > 0f || _pendingComboStep >= 0)
            {
                // コンボは判定が発生するまで向き固定を続ける（最終段は判定まで
                // 約0.70秒あり、固定時間だけでは判定前に切れていた。QA指摘）。
                // 判定後は ComboFacingHoldAfterHitSeconds だけ余分に保つ。
                SmoothTurnTo(_facingYaw, KuutabiConfig.AttackFacingSmoothTime, dt);
            }
            else if (moveDir.sqrMagnitude > 0.0001f)
            {
                float targetYaw = Mathf.Atan2(moveDir.x, moveDir.z) * Mathf.Rad2Deg;
                SmoothTurnTo(targetYaw, KuutabiConfig.TurnSmoothTime, dt);
            }

            // ---- 上下（重力とジャンプ） ----
            bool grounded = _controller.isGrounded;
            IsGrounded = grounded;
            if (grounded)
            {
                _coyoteTimer = KuutabiConfig.CoyoteTime;
                if (!_wasGrounded && _fallSpeed < -4f)
                {
                    // 落下速度に応じた潰れ（跳ね返りはばねで戻す）
                    _squash = Mathf.Clamp(
                        1f - Mathf.Abs(_fallSpeed) * KuutabiConfig.LandingSquashPerSpeed,
                        KuutabiConfig.LandingSquashMin, 1f);
                    _squashVelocity = 0f;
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
            if (grounded) _jumping = false;
            if (_coyoteTimer > 0f && _jumpBufferTimer > 0f)
            {
                _verticalVelocity = KuutabiConfig.JumpVelocity[_form];
                _jumping = true;
                _squash = KuutabiConfig.JumpStretchScale; // 踏み切りの伸び
                _squashVelocity = 0f;
                _jumpBufferTimer = 0f;
                _coyoteTimer = 0f;
                IsGrounded = false;
                if (!IsActionPlaying)
                    _hero.PlayOneShot(HeroState.Jump,
                        KuutabiConfig.JumpPlaybackSpeed[_form]);
            }
            // ジャンプの緩急: 頂点付近は重力を弱めて短い間、落下は強めて速く。
            // 崖からの落下（_jumpingでない）には効かせない。
            float gravityScale = 1f;
            if (_jumping && !grounded)
            {
                if (Mathf.Abs(_verticalVelocity)
                    < KuutabiConfig.JumpApexSpeedThreshold)
                    gravityScale = KuutabiConfig.JumpApexGravityScale;
                else if (_verticalVelocity < 0f)
                    gravityScale = KuutabiConfig.JumpFallGravityScale;
            }
            _verticalVelocity += KuutabiConfig.Gravity * gravityScale * dt;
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
            _hero.SetLocomotion(speedRatio, dt, actualSpeed);
            UpdateAuxiliaryMotion(dt);
        }

        /// <summary>
        /// カーソル固定の競合解消。解除状態での左クリックは固定のみに使い、
        /// 攻撃にはしない（trueを返す）。固定中の左クリックは攻撃になる。
        /// Escで解除（Unity標準の解除も併用）。
        /// </summary>
        private bool HandleCursorLock()
        {
            bool justLocked = false;
            if (InputReader.MouseClicked() && Cursor.lockState != CursorLockMode.Locked)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
                justLocked = true;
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
            return justLocked;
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
            _dashTimer = 0f;
            _novaPhase = 0;
            ResetCombo();
            _hero.PlayOneShot(HeroState.Roar, KuutabiConfig.RoarPlaybackSpeed);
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
            main.maxParticles = KuutabiConfig.DustMaxParticles;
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
            // 空中姿勢: 上昇中はわずかに反り、落下中は前へ倒れる
            if (!IsGrounded)
                targetPitch += Mathf.Clamp(-_verticalVelocity * 0.55f, -6f, 10f);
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
            // 潰れ・伸びはばねで戻し、跳ね返りの余韻を作る
            float squashAcceleration = (1f - _squash)
                * KuutabiConfig.SquashSpringStiffness
                - _squashVelocity * KuutabiConfig.SquashSpringDamping;
            _squashVelocity += squashAcceleration * dt;
            _squash = Mathf.Clamp(_squash + _squashVelocity * dt, 0.7f, 1.18f);

            if (_visualRoot != null)
            {
                // HeroModel側の補助上下動と競合しないよう、回転と潰れだけを重ねる
                _visualRoot.localRotation = Quaternion.Euler(_leanPitch, 0f, _leanRoll);
                float squashSide = 1f + (1f - _squash) * 0.35f;
                _visualRoot.localScale = new Vector3(squashSide, _squash, squashSide);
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

        /// <summary>攻撃・技の最中か（移動の重み付け・ジャンプ再生の判定用）。</summary>
        private bool IsActionPlaying
        {
            get
            {
                if (!_hero.IsOneShotPlaying) return false;
                var state = _hero.OneShotState;
                return state == HeroState.Skill
                    || state == HeroState.Breath
                    || state == HeroState.BeamCharge
                    || state == HeroState.Throw
                    || state == HeroState.Dodge
                    || state == HeroState.Roll
                    || state == ComboStates[0]
                    || state == ComboStates[1]
                    || state == ComboStates[2]
                    || state == ComboStates[3];
            }
        }

        private void ResetCombo()
        {
            _comboStep = -1;
            _comboQueued = false;
            _queuedSkill = -1;
            _pendingComboStep = -1; // 中断時は未発生の判定も取り消す
        }

        private void SmoothTurnTo(float targetYaw, float smoothTime, float dt)
        {
            float yaw = Mathf.SmoothDampAngle(
                transform.eulerAngles.y, targetYaw, ref _turnVelocity,
                Mathf.Max(0.01f, smoothTime), 720f, dt);
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        }

        /// <summary>
        /// 予約したコンボ判定を、振り下ろし頂点（ComboHitProgress）で発生させる。
        /// ヒットストップとカメラ揺れもこの瞬間にそろえる。
        /// </summary>
        private void UpdatePendingComboHit()
        {
            if (_pendingComboStep < 0) return;
            bool reached = !_hero.IsOneShotPlaying
                || _hero.OneShotProgress
                    >= KuutabiConfig.ComboHitProgress[_pendingComboStep];
            if (!reached) return;
            int hits = ApplyAttackHit(_pendingComboDamage, _pendingComboRange,
                _pendingComboHalfAngle, transform.position,
                _pendingComboFacing, null);
            bool finisher = _pendingComboFinisher;
            _pendingComboStep = -1;
            // 判定の瞬間まで保った向き固定を、判定後も少しだけ残してから解く
            _attackFacingTimer = Mathf.Max(_attackFacingTimer,
                KuutabiConfig.ComboFacingHoldAfterHitSeconds);
            if (hits > 0) OnHitFeedback(finisher);
        }

        /// <summary>
        /// 確定割り当て（kani選択）: 左クリック攻撃（連続攻撃）、右クリックダッシュ、
        /// Eブレス、Qベノムノヴァ、K技、J攻撃。Shift走行・R変身・H説明切替は別経路。
        /// 解除状態のクリックは固定のみで、攻撃もダッシュもしない。
        /// </summary>
        private void HandleActionKeys(bool justLockedCursor)
        {
            UpdatePendingComboHit();
            bool cursorLocked = Cursor.lockState == CursorLockMode.Locked;
            bool attackPressed = InputReader.Pressed(HeroKey.Attack)
                || (cursorLocked && !justLockedCursor && InputReader.MouseClicked());
            bool dashPressed = cursorLocked && !justLockedCursor
                && InputReader.MouseRightClicked();
            bool breathPressed = InputReader.Pressed(HeroKey.SkillAlt);
            bool novaPressed = InputReader.Pressed(HeroKey.SkillNova);
            bool skillPressed = InputReader.Pressed(HeroKey.Skill);

            // 入力優先順位（QA指摘: 同フレームの二重発生とCD消失の防止）。
            // 1フレームで成立する主要アクションは1つだけにする。
            // 優先順位は ダッシュ（回避）> スキル（Qベノムノヴァ > Eブレス > K技）> 攻撃。
            // 同フレームで負けた入力は破棄し、クールダウンも消費しない
            // （同時押しは誤操作が多く、次フレームへ回すとダッシュ直後に
            // 攻撃が暴発して気持ち悪いため。押し直せば通常どおり出る）。
            // ダッシュが出せない状態（空中・再使用待ち・変身演出中）では
            // ダッシュ入力で他を握り潰さず、攻撃・スキルを通常どおり処理する。
            if (dashPressed && CanStartDash())
            {
                _dashQueued = true;
            }
            else if (novaPressed || breathPressed || skillPressed)
            {
                if (novaPressed) QueueSkill(SkillVenomNova);
                else if (breathPressed) QueueSkill(SkillBreath);
                else QueueSkill(SkillNormal);
            }
            else if (attackPressed)
            {
                QueueAttack();
            }
            UpdateComboChain();

            // エモート確認用（数字キー）。攻撃中は割り込ませない。
            if (!IsActionPlaying)
            {
                if (InputReader.Pressed(HeroKey.Emote1)) _hero.PlayOneShot(HeroState.Dance);
                if (InputReader.Pressed(HeroKey.Emote2)) _hero.PlayOneShot(HeroState.Bow);
                if (InputReader.Pressed(HeroKey.Emote3)) _hero.PlayOneShot(HeroState.Victory);
                if (InputReader.Pressed(HeroKey.Emote4)) _hero.PlayOneShot(HeroState.Sleep);
            }
        }

        /// <summary>
        /// ダッシュ開始。地上のみ（空中ダッシュなし）。攻撃・技はキャンセルできる。
        /// 変身演出中と再使用待ち中は出ない。ダッシュ中は短い無敵。
        /// </summary>
        /// <summary>今このフレームにダッシュを開始できるか（入力優先順位の判定用）。</summary>
        private bool CanStartDash()
        {
            return _transformTimer <= 0f && _dashTimer <= 0f
                && _dashCooldownTimer <= 0f && _controller.isGrounded;
        }

        private void TryStartDash(Vector3 moveDir, Vector3 cameraForward)
        {
            if (!CanStartDash()) return;

            _dashDirection = moveDir.sqrMagnitude > 0.0001f ? moveDir : cameraForward;
            _dashDirection.y = 0f;
            _dashDirection.Normalize();
            _dashTimer = KuutabiConfig.DashSeconds[_form];
            _ghostTimer = 0f;
            if (_novaPhase == 1)
            {
                // ベノムノヴァの溜めをダッシュでキャンセルした場合、
                // ビーム未発射のためクールダウンは全額戻す（損した感じを残さない）。
                // 発射後（爆弾飛行中）は消費済みのままにする。
                _skillCooldowns[SkillVenomNova] = 0f;
            }
            _novaPhase = 0; // ダッシュでベノムノヴァの溜めをキャンセルできる
            ResetCombo();
            // 第一形態はdodge、巨体の第二形態はrollで重みを出す
            _hero.PlayOneShot(
                _form == 0 ? HeroState.Dodge : HeroState.Roll,
                KuutabiConfig.DashPlaybackSpeed[_form]);
            _invincibleTimer = Mathf.Max(_invincibleTimer, _dashTimer + 0.05f);
            EmitSporeBurst(transform.position + Vector3.up * 0.3f, 18, 0.7f);
        }

        private void QueueAttack()
        {
            if (_transformTimer > 0f) return;
            if (_dashTimer > 0f)
            {
                // ダッシュから攻撃へつなげる（気持ちよさ優先でキャンセル可）
                _dashTimer = 0f;
                _dashCooldownTimer = KuutabiConfig.DashCooldownSeconds;
                StartComboStep(0);
                return;
            }
            if (_comboStep < 0 && !IsActionPlaying)
            {
                StartComboStep(0);
            }
            else if (_comboStep >= 0)
            {
                // 先行入力を受け付け、再生の後半で次段へつなぐ
                _comboQueued = true;
            }
        }

        private void QueueSkill(int skill)
        {
            if (_transformTimer > 0f) return;
            if (_skillCooldowns[skill] > 0f)
            {
                Hud.ShowMessage(SkillName(skill) + "はあと"
                    + Mathf.CeilToInt(_skillCooldowns[skill]) + "秒で使えます。");
                return;
            }
            if (_dashTimer > 0f)
            {
                _dashTimer = 0f;
                _dashCooldownTimer = KuutabiConfig.DashCooldownSeconds;
                StartSkill(skill);
            }
            else if (!IsActionPlaying)
            {
                StartSkill(skill);
            }
            else
            {
                _queuedSkill = skill;
            }
        }

        private static string SkillName(int skill)
        {
            if (skill == SkillBreath) return "ブレス";
            if (skill == SkillVenomNova) return "ベノムノヴァ";
            return "技";
        }

        private void UpdateComboChain()
        {
            if (_comboStep < 0 && _queuedSkill < 0) return;

            bool actionPlaying = IsActionPlaying;
            bool chainPoint = !actionPlaying
                || _hero.OneShotProgress >= KuutabiConfig.ComboChainRatio;
            if (!chainPoint) return;

            if (_queuedSkill >= 0)
            {
                int skill = _queuedSkill;
                _queuedSkill = -1;
                _comboQueued = false;
                if (_skillCooldowns[skill] <= 0f) StartSkill(skill);
                return;
            }
            if (_comboQueued && _comboStep >= 0)
            {
                _comboQueued = false;
                int nextStep = _comboStep + 1;
                if (nextStep >= ComboStates.Length) nextStep = 0; // 最終段の後は1段目へ戻る
                StartComboStep(nextStep);
                return;
            }
            if (!actionPlaying)
            {
                ResetCombo();
            }
        }

        /// <summary>
        /// カメラの向き（水平面へ投影）。攻撃・スキルの判定向きの基準。
        /// 押した時点の体の向きで判定すると、カメラを振り向いた直後に
        /// 見た目・意図とずれるため（QA指摘）、判定はカメラ方向に合わせる。
        /// 移動入力があっても攻撃・スキルはカメラ方向を優先する
        /// （移動自体はカメラ基準のまま。体も開始時にカメラ方向へ向ける）。
        /// </summary>
        private Vector3 CameraForward()
        {
            // 画面に見えているカメラの実際の向きを正とする（CameraRig.Forward）。
            // 移動・攻撃・スキル・ビーム・爆弾・ダッシュの取得元をここに統一する。
            if (_cameraRig == null) return transform.forward;
            return _cameraRig.Forward;
        }

        /// <summary>
        /// 体の向きをカメラ方向へ滑らかに合わせる。判定向きはカメラ方向で固定済みのため、
        /// 体の追従を滑らかにしても判定と意図はずれない（姿勢の跳ね防止）。
        /// </summary>
        private void FaceCameraDirection()
        {
            var forward = CameraForward();
            if (forward.sqrMagnitude < 0.0001f) return;
            _facingYaw = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
            _attackFacingTimer = KuutabiConfig.AttackFacingLockSeconds;
        }

        private void StartComboStep(int step)
        {
            _comboStep = step;
            FaceCameraDirection();
            bool finisher = step == ComboStates.Length - 1;
            bool played = _hero.PlayOneShot(
                ComboStates[step], KuutabiConfig.ComboPlaybackSpeed[step]);
            float damage = KuutabiConfig.PlayerAttackDamage
                * Mathf.Pow(KuutabiConfig.PlayerComboDamageScale, step);
            if (finisher) damage *= KuutabiConfig.ComboFinisherDamageScale;
            float range = KuutabiConfig.PlayerAttackRange
                * KuutabiConfig.ComboRangeScale[step];
            float halfAngle = KuutabiConfig.ComboHalfAngle[step];
            if (!played)
            {
                // クリップが無い場合は従来どおり即時判定（止めない）
                int hits = ApplyAttackHit(damage, range, halfAngle);
                if (hits > 0) OnHitFeedback(finisher);
                return;
            }
            // 判定は振り下ろし頂点まで予約する（従来は押した瞬間に発生していた）。
            // ダメージ・範囲・半角は不変。ダッシュ等のキャンセル時は未発生のまま消える。
            _pendingComboStep = step;
            _pendingComboDamage = damage;
            _pendingComboRange = range;
            _pendingComboHalfAngle = halfAngle;
            _pendingComboFinisher = finisher;
            _pendingComboFacing = CameraForward();
        }

        private void StartSkill(int skill)
        {
            ResetCombo();
            FaceCameraDirection();
            if (skill == SkillBreath)
            {
                _skillCooldowns[skill] = KuutabiConfig.BreathCooldownSeconds;
                _hero.PlayOneShot(HeroState.Breath, KuutabiConfig.BreathPlaybackSpeed);
                int hits = ApplyAttackHit(KuutabiConfig.BreathDamage,
                    KuutabiConfig.BreathRange,
                    KuutabiConfig.BreathHalfAngle);
                EmitSporeBurst(transform.position + transform.forward * 1.6f
                    + Vector3.up * (KuutabiConfig.FormHeight[_form] * 0.6f), 36, 1.1f);
                if (hits > 0) OnHitFeedback(false);
            }
            else if (skill == SkillVenomNova)
            {
                StartVenomNova();
            }
            else
            {
                _skillCooldowns[skill] = KuutabiConfig.SkillCooldownSeconds;
                _hero.PlayOneShot(HeroState.Skill, KuutabiConfig.SkillPlaybackSpeed);
                int hits = ApplyAttackHit(KuutabiConfig.PlayerSkillDamage,
                    KuutabiConfig.PlayerSkillRange,
                    KuutabiConfig.PlayerSkillHalfAngle);
                if (hits > 0) OnHitFeedback(true);
            }
        }

        /// <summary>ヒット感: 小さなカメラ揺れ＋主人公側だけの短いヒットストップ。</summary>
        private void OnHitFeedback(bool heavy)
        {
            if (_cameraRig != null)
                _cameraRig.AddShake(heavy
                    ? KuutabiConfig.FinisherShakeAmount
                    : KuutabiConfig.HitShakeAmount);
            _hero.ApplyHitStop(
                heavy ? KuutabiConfig.FinisherHitStopSeconds
                      : KuutabiConfig.HitStopSeconds,
                KuutabiConfig.HitStopSpeedScale);
        }

        /// <summary>
        /// ベノムノヴァ開始（目玉スキル）。流れ: beam_chargeで溜める→
        /// 紫ビーム発射＋throwで胞子爆弾を放出→着弾で爆発。衝撃波リングも重ねる。
        /// </summary>
        private void StartVenomNova()
        {
            _skillCooldowns[SkillVenomNova] = KuutabiConfig.VenomNovaCooldownSeconds;
            // ビーム方向と爆弾放出方向は、押した時点のカメラ方向で固定する
            _novaForward = CameraForward();
            _novaForward.y = 0f;
            if (_novaForward.sqrMagnitude < 0.0001f) _novaForward = Vector3.forward;
            _novaForward.Normalize();
            _novaPhase = 1;
            _novaTimer = KuutabiConfig.VenomNovaChargeSeconds;
            _novaBombHitTargets.Clear();
            _chargeParticlesEmitted = 0;
            _chargeParticleAccumulator = 0f;
            _hero.PlayOneShot(HeroState.BeamCharge,
                KuutabiConfig.VenomNovaChargePlaybackSpeed);
            StartNovaRings();
            Hud.ShowMessage("ベノムノヴァ！");
        }

        /// <summary>
        /// 攻撃の当たり判定（ENEMY-DESIGN.mdの約束）。
        /// 攻撃開始時に前方扇形範囲の IDamageable へ TakeDamage を呼ぶ。
        /// 呼び出し箇所はここ一箇所にまとめる。主人公自身と IsAlive=false は除外。
        /// </summary>
        private int ApplyAttackHit(float damage, float range, float halfAngleDegrees)
        {
            return ApplyAttackHit(damage, range, halfAngleDegrees,
                transform.position, CameraForward(), null);
        }

        /// <summary>
        /// 当たり判定の集約形。中心と向きを指定でき、爆発は半角180度で円形に当てる。
        /// sharedHitSetを渡すと、複数の爆発で同じ敵へ二重に当てない。
        /// corridorHalfWidthが0以上なら扇形ではなく、向きの軸からの横距離で当てる
        /// 回廊判定になる（ベノムノヴァのビーム用。扇形半角12度では長さ9mで
        /// 横幅約±1.9mとなり見た目より広すぎるため、QA指摘で変更）。
        /// 戻り値は当たった相手の数（ヒット感の判定用）。
        /// </summary>
        private int ApplyAttackHit(float damage, float range, float halfAngleDegrees,
            Vector3 center, Vector3 facing, HashSet<IDamageable> sharedHitSet,
            float corridorHalfWidth = -1f)
        {
            if (_form == 1) range *= KuutabiConfig.PlayerForm2RangeScale;
            var origin = center + Vector3.up * (KuutabiConfig.FormHeight[_form] * 0.5f);
            var forward = facing;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.0001f) forward = Vector3.forward;
            forward.Normalize();

            int hitCount = Physics.OverlapSphereNonAlloc(
                origin, range, _attackHits,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
            _attackTargets.Clear();
            for (int i = 0; i < hitCount; i++)
            {
                var collider = _attackHits[i];
                if (collider == null) continue;
                if (collider.transform.IsChildOf(transform)) continue;

                var toTarget = collider.transform.position - center;
                toTarget.y = 0f;
                if (!IsInHitArea(toTarget, forward, range, halfAngleDegrees,
                        corridorHalfWidth))
                    continue;

                var target = collider.GetComponentInParent<IDamageable>();
                if (target == null || target == (IDamageable)this || !target.IsAlive)
                    continue;
                if (!_attackTargets.Add(target)) continue; // 同じ相手へ二重に当てない
                if (sharedHitSet != null && !sharedHitSet.Add(target)) continue;
                target.TakeDamage(damage, center);
                EmitHitBurst(collider.transform.position
                    + Vector3.up * (KuutabiConfig.FormHeight[_form] * 0.4f));
            }

            // コライダを持たない相手（敵モデル等）にも届くよう、登録済みの
            // IDamageable を距離と扇形で直接調べる。一覧は数秒ごとに更新する。
            RefreshDamageableCache();
            foreach (var target in _damageableCache)
            {
                if (target == null || target == (IDamageable)this || !target.IsAlive)
                    continue;
                if (_attackTargets.Contains(target)) continue;
                var behaviour = target as MonoBehaviour;
                if (behaviour == null) continue;
                var toTarget = behaviour.transform.position - center;
                toTarget.y = 0f;
                // 相手の体の半径ぶんを届く距離に足す
                if (toTarget.magnitude > range + KuutabiConfig.TargetBodyRadius) continue;
                if (!IsInHitArea(toTarget, forward, range, halfAngleDegrees,
                        corridorHalfWidth))
                    continue;
                _attackTargets.Add(target);
                if (sharedHitSet != null && !sharedHitSet.Add(target)) continue;
                target.TakeDamage(damage, center);
                EmitHitBurst(behaviour.transform.position
                    + Vector3.up * (KuutabiConfig.FormHeight[_form] * 0.4f));
            }
            return _attackTargets.Count;
        }

        /// <summary>
        /// 相手が判定範囲内か。corridorHalfWidthが0以上なら回廊判定
        /// （軸方向の距離が0〜range、軸からの横距離が半幅以内。
        /// 前後とも相手の体の半径ぶんだけ余裕を持つ）。
        /// それ以外は従来の扇形判定。
        /// </summary>
        private static bool IsInHitArea(Vector3 toTarget, Vector3 forward,
            float range, float halfAngleDegrees, float corridorHalfWidth)
        {
            if (corridorHalfWidth >= 0f)
            {
                float along = Vector3.Dot(toTarget, forward);
                if (along < -KuutabiConfig.TargetBodyRadius || along > range + KuutabiConfig.TargetBodyRadius)
                    return false;
                var lateral = toTarget - forward * along;
                return lateral.magnitude <= corridorHalfWidth;
            }
            return toTarget.sqrMagnitude <= 0.0001f
                || Vector3.Angle(forward, toTarget) <= halfAngleDegrees;
        }

        private void RefreshDamageableCache()
        {
            if (Time.time - _damageableCacheAt < 5f && _damageableCache.Count > 0) return;
            _damageableCacheAt = Time.time;
            _damageableCache.Clear();
            foreach (var behaviour in FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
            {
                var damageable = behaviour as IDamageable;
                if (damageable != null && damageable != (IDamageable)this)
                    _damageableCache.Add(damageable);
            }
        }


        // ================= エフェクト（層の重なりで質を出す） =================

        private static Material MakeAdditiveMaterial(Color color)
        {
            var shader = Shader.Find("Universal Render Pipeline/Unlit")
                ?? Shader.Find("Unlit/Color");
            var material = new Material(shader);
            material.color = color;
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            material.SetFloat("_Surface", 1f);
            material.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            material.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
            material.SetInt("_ZWrite", 0);
            material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            return material;
        }

        private static void SetMaterialColor(Material material, Color color)
        {
            material.color = color;
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
        }

        private ParticleSystem BuildBurstParticles(string name, Color color, int maxParticles)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var particles = go.AddComponent<ParticleSystem>();
            var main = particles.main;
            main.loop = false;
            main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.85f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 4.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.22f);
            main.startColor = color;
            main.maxParticles = maxParticles;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = -0.25f; // 胞子らしくふわっと漂う
            var emission = particles.emission;
            emission.rateOverTime = 0f;
            var shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.25f;
            var renderer = particles.GetComponent<ParticleSystemRenderer>();
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                ?? Shader.Find("Sprites/Default");
            if (shader != null) renderer.material = MakeAdditiveMaterial(color);
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return particles;
        }

        // ビーム各層の色。芯は1を超える明るさでブルームに乗せ、白飛びしすぎない範囲に留める。
        private static Color BeamCoreColor(float alphaScale)
        {
            return new Color(2.1f, 1.85f, 2.6f, 0.95f * alphaScale);
        }

        private static Color BeamInnerColor(float alphaScale)
        {
            return new Color(0.52f, 0.16f, 1.05f, 0.42f * alphaScale);
        }

        private static Color BeamOuterColor(float alphaScale)
        {
            return new Color(0.62f, 0.34f, 1f, 0.13f * alphaScale);
        }

        /// <summary>速度つき粒子1個（螺旋・集光用）。プール再利用で割り当てを増やさない。</summary>
        private static void EmitParticleAt(ParticleSystem particles, Vector3 position,
            Vector3 velocity, float size, float lifetime)
        {
            if (particles == null) return;
            var emitParams = new ParticleSystem.EmitParams();
            emitParams.position = position;
            emitParams.velocity = velocity;
            emitParams.startSize = size;
            emitParams.startLifetime = lifetime;
            particles.Emit(emitParams, 1);
        }

        private void BuildEffects()
        {
            // ヒット粒子は紫と黄緑の混色を別々に重ねる（単色で薄くしない）
            _hitParticlesPurple = BuildBurstParticles(
                "[Kuutabi] HitParticlesPurple", new Color(0.72f, 0.35f, 1f, 0.95f), KuutabiConfig.HitParticleMaxParticles);
            _hitParticlesSpore = BuildBurstParticles(
                "[Kuutabi] HitParticlesSpore", new Color(0.62f, 1f, 0.35f, 0.9f), KuutabiConfig.HitParticleMaxParticles);

            // ビームは3層構造: 芯（白熱・ブルームに乗る明るさ）＋内側（濃紫）＋
            // 外側ハロー（薄い紫）。単色の筒に見えないよう明るさと濃さを分ける。
            _beamCoreMaterial = MakeAdditiveMaterial(BeamCoreColor(1f));
            _beamGlowMaterial = MakeAdditiveMaterial(BeamInnerColor(1f));
            _beamOuterMaterial = MakeAdditiveMaterial(BeamOuterColor(1f));
            _beamCore = BuildBeamCylinder("[Kuutabi] VenomBeamCore", _beamCoreMaterial);
            _beamGlow = BuildBeamCylinder("[Kuutabi] VenomBeamInner", _beamGlowMaterial);
            _beamOuter = BuildBeamCylinder("[Kuutabi] VenomBeamOuter", _beamOuterMaterial);

            // 溜めの集光球と着弾閃光（各1個を使い回す）
            _chargeOrbMaterial = MakeAdditiveMaterial(new Color(1.6f, 1.1f, 2.4f, 0.85f));
            _chargeOrb = BuildBeamCylinder("[Kuutabi] VenomChargeOrb", _chargeOrbMaterial);
            _impactFlashMaterial = MakeAdditiveMaterial(new Color(1.8f, 1.3f, 2.6f, 0.9f));
            _impactFlash = BuildBeamCylinder("[Kuutabi] VenomImpactFlash", _impactFlashMaterial);

            // 地面の照り返し帯（ビーム下を3分割で地形に沿わせる）
            _beamGroundMaterial = MakeAdditiveMaterial(new Color(0.55f, 0.25f, 1f, 0.30f));
            for (int i = 0; i < _beamGroundGlows.Length; i++)
            {
                var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                quad.name = "[Kuutabi] VenomBeamGroundGlow" + i;
                Object.Destroy(quad.GetComponent<Collider>());
                var quadRenderer = quad.GetComponent<MeshRenderer>();
                quadRenderer.sharedMaterial = _beamGroundMaterial;
                quadRenderer.shadowCastingMode =
                    UnityEngine.Rendering.ShadowCastingMode.Off;
                quadRenderer.receiveShadows = false;
                quad.SetActive(false);
                _beamGroundGlows[i] = quad;
            }

            // 衝撃波リングは2枚を時間差で広げる
            for (int i = 0; i < _novaRings.Length; i++)
            {
                _novaRingMaterials[i] = MakeAdditiveMaterial(
                    i == 0 ? new Color(0.66f, 0.30f, 1f, 0.55f)
                           : new Color(0.62f, 1f, 0.35f, 0.40f));
                var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                ring.name = "[Kuutabi] VenomNovaRing" + i;
                Object.Destroy(ring.GetComponent<Collider>());
                var ringRenderer = ring.GetComponent<MeshRenderer>();
                ringRenderer.sharedMaterial = _novaRingMaterials[i];
                ringRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                ringRenderer.receiveShadows = false;
                ring.SetActive(false);
                _novaRings[i] = ring;
            }

            var lightGo = new GameObject("[Kuutabi] VenomNovaLight");
            _novaLight = lightGo.AddComponent<Light>();
            _novaLight.type = LightType.Point;
            _novaLight.color = new Color(0.70f, 0.40f, 1f);
            _novaLight.range = KuutabiConfig.VenomNovaBeamLightRange;
            _novaLight.intensity = 0f;

        }

        private GameObject BuildBeamCylinder(string name, Material material)
        {
            var beam = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            beam.name = name;
            Object.Destroy(beam.GetComponent<Collider>());
            var renderer = beam.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            beam.SetActive(false);
            return beam;
        }

        private void EmitBurst(ParticleSystem particles, Vector3 position, int count, float sizeScale)
        {
            if (particles == null || count <= 0) return;
            var emitParams = new ParticleSystem.EmitParams();
            emitParams.position = position;
            emitParams.startSize = 0.14f * sizeScale;
            particles.Emit(emitParams, count);
        }

        private void EmitHitBurst(Vector3 position)
        {
            int count = KuutabiConfig.HitParticleCount;
            EmitBurst(_hitParticlesPurple, position, count, 1f);
            EmitBurst(_hitParticlesSpore, position, count * 2 / 3, 1.25f);
        }

        private void EmitSporeBurst(Vector3 position, int count, float sizeScale)
        {
            EmitBurst(_hitParticlesPurple, position, count / 2, sizeScale);
            EmitBurst(_hitParticlesSpore, position, count - count / 2, sizeScale * 1.2f);
        }

        private void SpawnGhost()
        {
            // 残像プール（上限6）。カプセル形の半透明像を置いて薄く消す。
            GhostImage ghost = null;
            foreach (var candidate in _ghosts)
                if (candidate.Timer <= 0f) { ghost = candidate; break; }
            if (ghost == null)
            {
                if (_ghosts.Count >= 6) return;
                var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                body.name = "[Kuutabi] DashGhost";
                Object.Destroy(body.GetComponent<Collider>());
                var material = MakeAdditiveMaterial(new Color(0.62f, 0.35f, 1f, 0.35f));
                var renderer = body.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                ghost = new GhostImage { Body = body, Material = material };
                _ghosts.Add(ghost);
            }
            float height = KuutabiConfig.FormHeight[_form];
            ghost.Body.transform.position = transform.position + Vector3.up * (height * 0.5f);
            ghost.Body.transform.rotation = transform.rotation;
            ghost.Body.transform.localScale = new Vector3(
                KuutabiConfig.FormRadius[_form] * 2f, height * 0.5f,
                KuutabiConfig.FormRadius[_form] * 2f);
            ghost.Timer = 0.28f;
            ghost.Body.SetActive(true);
        }

        private void StartNovaRings()
        {
            _novaRingTimer = KuutabiConfig.VenomNovaEffectSeconds;
            foreach (var ring in _novaRings) ring.SetActive(true);
        }

        private void FireVenomBeam()
        {
            float rangeScale = _form == 1 ? KuutabiConfig.PlayerForm2RangeScale : 1f;
            float length = KuutabiConfig.VenomNovaBeamLength * rangeScale;
            var origin = transform.position
                + Vector3.up * (KuutabiConfig.FormHeight[_form] * 0.62f)
                + _novaForward * 0.6f;
            _beamOrigin = origin;
            _beamForward = _novaForward;
            _beamLength = length;
            _beamTimer = KuutabiConfig.VenomNovaBeamSeconds;
            UpdateBeamVisual(0f);
            if (_chargeOrb != null) _chargeOrb.SetActive(false);

            // 発射口の閃光、周囲を螺旋に巻く粒子、着弾点の火花と閃光。
            // 粒子総数は配分見直しで従来以下（閃光16＋螺旋36＋着弾24）。
            EmitSporeBurst(origin, KuutabiConfig.VenomNovaBeamParticleCount, 1.35f);
            EmitBeamSpiral(origin, _novaForward, length);
            var impactPoint = origin + _novaForward * length;
            EmitSporeBurst(impactPoint,
                KuutabiConfig.VenomNovaImpactParticleCount, 1.9f);
            PlaceImpactFlash(impactPoint);
            PlaceBeamGroundGlow(origin, _novaForward, length);

            // 点光源は1個を使い回し、ビーム中ほどから地面と周囲を照らす
            _novaLight.transform.position = origin + _novaForward * (length * 0.35f)
                + Vector3.up * 0.4f;
            _novaLight.range = KuutabiConfig.VenomNovaBeamLightRange;
            _novaLight.intensity = KuutabiConfig.VenomNovaBeamLightIntensity;
            if (_cameraRig != null)
                _cameraRig.AddShake(KuutabiConfig.VenomNovaFireShake);
            _hero.PlayRecoil(1f); // 体の反動（補助回転の仕組みを流用）

            // 判定は回廊判定のまま変えない（QA修正の維持）。
            // 半幅 = 従来のグロー半径（芯半径×2.4）+ 相手の体の半径。
            // 見た目で濃く太い内側層はこの幅とほぼ一致し、外側ハローは薄くして
            // 当たり幅とのずれを抑える。ダメージ18・爆発と合わせて最大30も不変。
            float radius = KuutabiConfig.VenomNovaBeamRadius[_form];
            float corridorHalfWidth = radius * KuutabiConfig.VenomNovaBeamCorridorScale + KuutabiConfig.TargetBodyRadius;
            int hits = ApplyAttackHit(KuutabiConfig.VenomNovaBeamDamage,
                KuutabiConfig.VenomNovaBeamLength,
                180f,
                transform.position, _novaForward, null, corridorHalfWidth);
            if (hits > 0) OnHitFeedback(true);
        }

        /// <summary>
        /// ビームの見た目の時間変化。発射直後に一気に膨らみ、細く収束しながら消える。
        /// elapsedRatio: 0=発射直後、1=終了。
        /// </summary>
        private void UpdateBeamVisual(float elapsedRatio)
        {
            float t = Mathf.Clamp01(elapsedRatio);
            float burst = Mathf.Clamp01(t / 0.16f);
            float radiusScale = Mathf.Lerp(
                KuutabiConfig.VenomNovaBeamBurstScale,
                KuutabiConfig.VenomNovaBeamConvergeScale,
                burst * burst * (3f - 2f * burst));
            float fade = 1f - t;
            var center = _beamOrigin + _beamForward * (_beamLength * 0.5f);
            var rotation = Quaternion.FromToRotation(Vector3.up, _beamForward);
            PlaceBeam(_beamOuter, center, rotation,
                KuutabiConfig.VenomNovaBeamOuterRadius[_form] * radiusScale, _beamLength);
            PlaceBeam(_beamGlow, center, rotation,
                KuutabiConfig.VenomNovaBeamInnerRadius[_form] * radiusScale, _beamLength);
            PlaceBeam(_beamCore, center, rotation,
                KuutabiConfig.VenomNovaBeamCoreRadius[_form] * radiusScale, _beamLength);
            SetMaterialColor(_beamCoreMaterial, BeamCoreColor(Mathf.Pow(fade, 0.7f)));
            SetMaterialColor(_beamGlowMaterial, BeamInnerColor(Mathf.Sqrt(fade)));
            SetMaterialColor(_beamOuterMaterial, BeamOuterColor(fade));
            SetMaterialColor(_beamGroundMaterial,
                new Color(0.55f, 0.25f, 1f, 0.30f * fade));
        }

        /// <summary>ビーム周囲を螺旋に巻きながら吸い込まれる粒子（流れの表現）。</summary>
        private void EmitBeamSpiral(Vector3 origin, Vector3 forward, float length)
        {
            int count = KuutabiConfig.VenomNovaSpiralParticleCount;
            var side = Vector3.Cross(Vector3.up, forward);
            if (side.sqrMagnitude < 0.0001f) side = Vector3.right;
            side.Normalize();
            var up = Vector3.Cross(forward, side).normalized;
            float innerRadius = KuutabiConfig.VenomNovaBeamInnerRadius[_form];
            for (int i = 0; i < count; i++)
            {
                float t = (i + 0.5f) / count;
                float angle = t * Mathf.PI * 7f + i * 0.7f;
                var radial = side * Mathf.Cos(angle) + up * Mathf.Sin(angle);
                var tangent = -side * Mathf.Sin(angle) + up * Mathf.Cos(angle);
                var position = origin + forward * (length * t)
                    + radial * (innerRadius * 1.25f);
                // 接線方向へ巻きつつ、軸へ吸い込まれ、前方へ流れる
                var velocity = tangent * 2.6f - radial * 1.5f + forward * 2.0f;
                var particles = i % 3 == 0 ? _hitParticlesSpore : _hitParticlesPurple;
                EmitParticleAt(particles, position, velocity,
                    0.16f * (1f + _form * 0.5f), 0.42f);
            }
        }

        private void PlaceImpactFlash(Vector3 point)
        {
            if (_impactFlash == null) return;
            _impactFlash.transform.position = point;
            float size = KuutabiConfig.VenomNovaBeamInnerRadius[_form] * 2.6f;
            _impactFlash.transform.localScale = new Vector3(size, size, size);
            SetMaterialColor(_impactFlashMaterial, new Color(1.8f, 1.3f, 2.6f, 0.9f));
            _impactFlash.SetActive(true);
            _impactTimer = 0.30f;
        }

        /// <summary>ビーム下の地面照り返し帯を地形に沿って3分割で置く。</summary>
        private void PlaceBeamGroundGlow(Vector3 origin, Vector3 forward, float length)
        {
            float yaw = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
            var rotation = Quaternion.Euler(0f, yaw, 0f)
                * Quaternion.Euler(90f, 0f, 0f);
            float width = KuutabiConfig.VenomNovaBeamInnerRadius[_form] * 3.2f;
            int segments = _beamGroundGlows.Length;
            for (int i = 0; i < segments; i++)
            {
                var quad = _beamGroundGlows[i];
                if (quad == null) continue;
                float centerDistance = length * (i + 0.5f) / segments;
                var center = origin + forward * centerDistance;
                center.y = IslandTerrain.HeightAt(center.x, center.z) + 0.07f;
                quad.transform.position = center;
                quad.transform.rotation = rotation;
                quad.transform.localScale = new Vector3(
                    width, length / segments * 1.05f, 1f);
                quad.SetActive(true);
            }
        }

        private static void PlaceBeam(GameObject beam, Vector3 center,
            Quaternion rotation, float radius, float length)
        {
            beam.transform.position = center;
            beam.transform.rotation = rotation;
            beam.transform.localScale = new Vector3(radius * 2f, length * 0.5f, radius * 2f);
            beam.SetActive(true);
        }

        private void ReleaseSporeBombs()
        {
            int count = KuutabiConfig.VenomNovaBombCount[_form];
            float spread = KuutabiConfig.VenomNovaBombSpread
                * (_form == 1 ? KuutabiConfig.PlayerForm2RangeScale : 1f);
            var origin = transform.position
                + Vector3.up * (KuutabiConfig.FormHeight[_form] * 0.8f);
            for (int i = 0; i < count; i++)
            {
                // 前方を中心に扇状へ散らす（決定的な角度＋距離のばらつき）
                float angle = (i - (count - 1) * 0.5f) * 26f;
                var dir = Quaternion.Euler(0f, angle, 0f) * _novaForward;
                float distance = spread * (0.55f + 0.45f * ((i * 37 % 10) / 9f));
                var target = transform.position + dir * distance;
                target.y = IslandTerrain.HeightAt(target.x, target.z);
                SpawnBomb(origin, target);
            }
        }

        private void SpawnBomb(Vector3 origin, Vector3 target)
        {
            SporeBomb bomb = null;
            foreach (var candidate in _bombs)
                if (!candidate.Active) { bomb = candidate; break; }
            if (bomb == null)
            {
                if (_bombs.Count >= 10) return; // 生成物の上限
                var body = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                body.name = "[Kuutabi] SporeBomb";
                Object.Destroy(body.GetComponent<Collider>());
                var renderer = body.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = MakeAdditiveMaterial(new Color(0.62f, 0.95f, 0.35f, 0.95f));
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                // 軌跡（残像の粒子列代わりのトレイル）
                var trail = body.AddComponent<TrailRenderer>();
                trail.time = 0.38f;
                trail.startWidth = 0.30f;
                trail.endWidth = 0.02f;
                trail.material = MakeAdditiveMaterial(new Color(0.66f, 0.35f, 1f, 0.55f));
                trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                bomb = new SporeBomb { Body = body, Trail = trail };
                _bombs.Add(bomb);
            }
            float flight = KuutabiConfig.VenomNovaBombFlightSeconds;
            var delta = target - origin;
            // 放物線: 水平は等速、上下は重力と釣り合う初速
            bomb.Velocity = new Vector3(
                delta.x / flight,
                delta.y / flight - KuutabiConfig.Gravity * flight * 0.5f,
                delta.z / flight);
            bomb.Body.transform.position = origin;
            float size = _form == 1 ? 0.55f : 0.38f;
            bomb.Body.transform.localScale = new Vector3(size, size, size);
            bomb.Active = true;
            bomb.Body.SetActive(true);
            if (bomb.Trail != null) bomb.Trail.Clear(); // 生成時に保持し、再利用時のGetComponentを避ける
        }

        private void ExplodeBomb(SporeBomb bomb)
        {
            bomb.Active = false;
            var center = bomb.Body.transform.position;
            bomb.Body.SetActive(false);
            // 爆発: 混色粒子＋衝撃波リング＋点光源の閃光を重ねる
            EmitSporeBurst(center + Vector3.up * 0.3f,
                KuutabiConfig.VenomNovaParticleCount, 2.0f); // 数は上限のまま粒を大きくして体積感を保つ
            _novaLight.transform.position = center + Vector3.up * 0.6f;
            _novaLight.intensity = Mathf.Max(_novaLight.intensity, 70f);
            if (_cameraRig != null)
                _cameraRig.AddShake(KuutabiConfig.VenomNovaExplosionShake);
            // 円形範囲。同じ敵への爆発ダメージは1回まで（ビームとは重なってよい）
            int hits = ApplyAttackHit(KuutabiConfig.VenomNovaBombDamage,
                KuutabiConfig.VenomNovaBombRadius,
                180f, center, Vector3.forward, _novaBombHitTargets);
            if (hits > 0) OnHitFeedback(true);
        }

        private void UpdateEffects(float dt)
        {
            // ベノムノヴァの進行: 溜め→ビーム発射＋爆弾放出
            if (_novaPhase == 1)
            {
                _novaTimer -= dt;
                // 溜め中はカメラの向きへ照準を追従させる。
                // 押した瞬間の方向で固定すると、溜め中にカメラを回しても
                // ビームが古い方向（まっすぐ）へ出てしまうため。
                _novaForward = CameraForward();
                FaceCameraDirection();
                float chargeT = 1f - Mathf.Clamp01(
                    _novaTimer / KuutabiConfig.VenomNovaChargeSeconds);
                var muzzle = transform.position
                    + Vector3.up * (KuutabiConfig.FormHeight[_form] * 0.62f)
                    + _novaForward * 0.6f;
                // 発射口へ光が集まる: 集光球が育ち、点光源が強くなる
                if (_chargeOrb != null)
                {
                    float orbSize = Mathf.Lerp(0.18f,
                        KuutabiConfig.VenomNovaBeamInnerRadius[_form] * 1.7f,
                        chargeT * chargeT);
                    _chargeOrb.transform.position = muzzle;
                    _chargeOrb.transform.localScale =
                        new Vector3(orbSize, orbSize, orbSize);
                    SetMaterialColor(_chargeOrbMaterial,
                        new Color(1.6f, 1.1f, 2.4f, 0.35f + 0.55f * chargeT));
                    _chargeOrb.SetActive(true);
                }
                _novaLight.transform.position = muzzle;
                _novaLight.range = KuutabiConfig.VenomNovaBeamLightRange * 0.7f;
                _novaLight.intensity = KuutabiConfig.VenomNovaChargeLightIntensity
                    * chargeT * chargeT;
                // 周囲の粒子が発射口へ吸い込まれる（総数は上限内で配分）
                _chargeParticleAccumulator += dt
                    * KuutabiConfig.VenomNovaChargeParticleCount
                    / Mathf.Max(0.01f, KuutabiConfig.VenomNovaChargeSeconds);
                while (_chargeParticleAccumulator >= 1f
                    && _chargeParticlesEmitted
                        < KuutabiConfig.VenomNovaChargeParticleCount)
                {
                    _chargeParticleAccumulator -= 1f;
                    int i = _chargeParticlesEmitted++;
                    float angle = i * 2.39996f; // 黄金角で均一に散らす
                    float ringRadius = (1.1f - 0.5f * chargeT)
                        * (1f + _form * 0.6f);
                    var offset = new Vector3(
                        Mathf.Cos(angle) * ringRadius,
                        Mathf.Sin(angle * 1.7f) * ringRadius * 0.6f,
                        Mathf.Sin(angle) * ringRadius);
                    var particles = i % 3 == 0
                        ? _hitParticlesSpore : _hitParticlesPurple;
                    EmitParticleAt(particles, muzzle + offset,
                        -offset.normalized * 3.2f, 0.15f, 0.34f);
                }
                if (_novaTimer <= 0f)
                {
                    _novaPhase = 0;
                    FireVenomBeam();
                    _hero.PlayOneShot(HeroState.Throw,
                        KuutabiConfig.VenomNovaThrowPlaybackSpeed);
                    ReleaseSporeBombs();
                }
            }
            else if (_chargeOrb != null && _chargeOrb.activeSelf)
            {
                // ダッシュキャンセル等で溜めが終わったら集光球も消す
                _chargeOrb.SetActive(false);
            }

            // ビームの時間変化: 膨らんでから収束し、層ごとに薄くなって消える
            if (_beamTimer > 0f)
            {
                _beamTimer -= dt;
                float elapsed = 1f - Mathf.Clamp01(
                    _beamTimer / KuutabiConfig.VenomNovaBeamSeconds);
                UpdateBeamVisual(elapsed);
                if (_beamTimer <= 0f)
                {
                    _beamCore.SetActive(false);
                    _beamGlow.SetActive(false);
                    if (_beamOuter != null) _beamOuter.SetActive(false);
                    foreach (var quad in _beamGroundGlows)
                        if (quad != null) quad.SetActive(false);
                }
            }

            // 着弾閃光の減衰（膨らみながら薄くなる）
            if (_impactTimer > 0f && _impactFlash != null)
            {
                _impactTimer -= dt;
                float t = Mathf.Clamp01(_impactTimer / 0.30f);
                float size = KuutabiConfig.VenomNovaBeamInnerRadius[_form]
                    * Mathf.Lerp(4.2f, 2.6f, t);
                _impactFlash.transform.localScale = new Vector3(size, size, size);
                SetMaterialColor(_impactFlashMaterial,
                    new Color(1.8f, 1.3f, 2.6f, 0.9f * t));
                if (_impactTimer <= 0f) _impactFlash.SetActive(false);
            }

            // 衝撃波リング2枚を時間差で拡大し、薄く消す
            if (_novaRingTimer > 0f)
            {
                _novaRingTimer -= dt;
                float total = KuutabiConfig.VenomNovaEffectSeconds;
                for (int i = 0; i < _novaRings.Length; i++)
                {
                    float delay = i * 0.14f;
                    float elapsed = total - _novaRingTimer - delay;
                    float t = Mathf.Clamp01(elapsed / (total - delay));
                    float radius = Mathf.Lerp(0.6f,
                        KuutabiConfig.VenomNovaBombSpread * 1.15f, t);
                    var ring = _novaRings[i];
                    ring.transform.position = transform.position + Vector3.up * 0.18f;
                    ring.transform.localScale = new Vector3(radius * 2f, 0.10f, radius * 2f);
                    var color = i == 0
                        ? new Color(0.66f, 0.30f, 1f, 0.55f * (1f - t))
                        : new Color(0.62f, 1f, 0.35f, 0.40f * (1f - t));
                    SetMaterialColor(_novaRingMaterials[i], color);
                }
                if (_novaRingTimer <= 0f)
                    foreach (var ring in _novaRings) ring.SetActive(false);
            }

            // 胞子爆弾の飛行と着弾
            foreach (var bomb in _bombs)
            {
                if (!bomb.Active) continue;
                bomb.Velocity += Vector3.up * (KuutabiConfig.Gravity * dt);
                bomb.Body.transform.position += bomb.Velocity * dt;
                var pos = bomb.Body.transform.position;
                if (pos.y <= IslandTerrain.HeightAt(pos.x, pos.z) + 0.2f)
                    ExplodeBomb(bomb);
            }

            // 残像の減衰
            foreach (var ghost in _ghosts)
            {
                if (ghost.Timer <= 0f) continue;
                ghost.Timer -= dt;
                float alpha = 0.35f * Mathf.Clamp01(ghost.Timer / 0.28f);
                SetMaterialColor(ghost.Material, new Color(0.62f, 0.35f, 1f, alpha));
                if (ghost.Timer <= 0f) ghost.Body.SetActive(false);
            }

            // 溜め中は集光の強さを維持し、それ以外は余韻を残して減衰させる
            if (_novaLight != null && _novaPhase != 1 && _novaLight.intensity > 0f)
                _novaLight.intensity = Mathf.Max(0f, _novaLight.intensity
                    - KuutabiConfig.VenomNovaLightDecayPerSecond * dt);
        }

        /// <summary>
        /// 被弾の受け口（IDamageable）。敵攻撃の当たりタイミングで呼ばれる。
        /// hitクリップ＋小さなノックバック＋短い無敵時間。HP0でdeath→浜辺復帰。
        /// </summary>
        public void TakeDamage(float amount, Vector3 fromPosition)
        {
            if (!IsAlive || _deathTimer > 0f || _invincibleTimer > 0f) return;
            if (amount <= 0f) return;

            _hp = Mathf.Max(0f, _hp - amount);
            _invincibleTimer = KuutabiConfig.PlayerInvincibleSeconds;

            var away = transform.position - fromPosition;
            away.y = 0f;
            if (away.sqrMagnitude < 0.0001f) away = -transform.forward;
            _knockbackVelocity = away.normalized * KuutabiConfig.PlayerKnockbackSpeed;

            if (_hp <= 0f)
            {
                _dashTimer = 0f;
                _novaPhase = 0;
                ResetCombo();
                _hero.PlayOneShot(HeroState.Death);
                _deathTimer = KuutabiConfig.PlayerDeathRespawnSeconds;
                Hud.ShowMessage("やられてしまいました。浜辺へ戻ります。");
                return;
            }

            if (!IsActionPlaying)
                _hero.PlayOneShot(HeroState.Hit, 1.4f);
            Hud.ShowMessage("ダメージを受けた（HP " + Mathf.CeilToInt(_hp)
                + " / " + Mathf.CeilToInt(MaxHp) + "）");
        }

        private void RespawnAtBeach()
        {
            var spawn = KuutabiConfig.SpawnPosition;
            _controller.enabled = false;
            transform.position = new Vector3(
                spawn.x, IslandTerrain.HeightAt(spawn.x, spawn.z) + 0.5f, spawn.z);
            _controller.enabled = true;
            _verticalVelocity = 0f;
            _horizontalVelocity = Vector3.zero;
            _knockbackVelocity = Vector3.zero;
            _hp = MaxHp;
            _invincibleTimer = KuutabiConfig.PlayerInvincibleSeconds;
            ResetCombo();
            Hud.ShowMessage("浜辺へ戻りました。");
        }
    }
}
