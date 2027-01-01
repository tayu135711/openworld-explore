using UnityEngine;
using KuutabiOpenWorld.World;

namespace KuutabiOpenWorld.Player
{
    /// <summary>自作の三人称カメラ。マウス（または矢印キー）で回転し、形態で距離が変わる。</summary>
    public class CameraRig : MonoBehaviour
    {
        private Camera _camera;
        private Transform _target;
        private int _form;
        private float _yaw;
        private float _pitch = 16f;
        private float _distance;
        private float _zoomScale = 1f;
        private Vector3 _smoothedTarget;
        private bool _hasSmoothedTarget;
        private float _shakeAmount;
        private readonly RaycastHit[] _hits = new RaycastHit[16];

        public float Yaw { get { return _yaw; } }

        /// <summary>
        /// カメラの実際の向き（水平面へ投影）。攻撃・ビーム・移動の方向は
        /// 内部のヨー値ではなく、画面に見えているカメラの向きを正とする。
        /// 取得元をここ一箇所にそろえ、見た目と判定のずれを防ぐ。
        /// </summary>
        public Vector3 Forward
        {
            get
            {
                Vector3 forward;
                if (_camera != null)
                {
                    forward = _camera.transform.forward;
                }
                else
                {
                    float yawRad = _yaw * Mathf.Deg2Rad;
                    forward = new Vector3(Mathf.Sin(yawRad), 0f, Mathf.Cos(yawRad));
                }
                forward.y = 0f;
                if (forward.sqrMagnitude < 0.0001f) return Vector3.forward;
                return forward.normalized;
            }
        }

        public void Init(Transform target, int form)
        {
            _target = target;
            _form = form;
            _distance = KuutabiConfig.CameraDistance[form];

            // 既存シーンのカメラと二重にならないよう消す
            foreach (var cam in Camera.allCameras)
            {
                cam.enabled = false;
            }

            var go = new GameObject("[Kuutabi] Camera");
            go.tag = "MainCamera";
            go.transform.SetParent(transform, false);
            _camera = go.AddComponent<Camera>();
            _camera.fieldOfView = 55f;
            _camera.nearClipPlane = 0.15f;
            _camera.farClipPlane = KuutabiConfig.CameraFarClip;
            _camera.clearFlags = CameraClearFlags.Skybox;
            go.AddComponent<AudioListener>();
            SnapToTarget();
        }

        public void SetForm(int form)
        {
            _form = form;
        }

        /// <summary>第二形態の足音や着地などの小さな揺れ。演出用の非決定的な乱数を使う。</summary>
        public void AddShake(float amount)
        {
            _shakeAmount = Mathf.Max(_shakeAmount, amount);
        }

        private Vector3 TargetPoint()
        {
            return _target.position + Vector3.up * KuutabiConfig.CameraTargetHeight[_form];
        }

        private void SnapToTarget()
        {
            if (_target == null || _camera == null) return;
            var rotation = Quaternion.Euler(_pitch, _yaw, 0f);
            _camera.transform.position = TargetPoint() - rotation * Vector3.forward * _distance;
            _camera.transform.rotation = rotation;
        }

        private void LateUpdate()
        {
            if (_target == null || _camera == null) return;

            var mouse = InputReader.MouseDelta();
            if (Cursor.lockState == CursorLockMode.Locked)
            {
                _yaw += mouse.x * KuutabiConfig.CameraMouseSensitivity;
                _pitch -= mouse.y * KuutabiConfig.CameraMouseSensitivity;
            }
            float arrow = KuutabiConfig.CameraArrowSensitivity * Time.deltaTime;
            if (InputReader.Held(HeroKey.CameraLeft)) _yaw -= arrow;
            if (InputReader.Held(HeroKey.CameraRight)) _yaw += arrow;
            if (InputReader.Held(HeroKey.CameraUp)) _pitch -= arrow;
            if (InputReader.Held(HeroKey.CameraDown)) _pitch += arrow;
            _pitch = Mathf.Clamp(_pitch, KuutabiConfig.CameraPitchMin, KuutabiConfig.CameraPitchMax);

            float scroll = InputReader.MouseScroll();
            if (Mathf.Abs(scroll) > 0.001f)
            {
                float directionSign = scroll > 0f ? -1f : 1f;
                _zoomScale = Mathf.Clamp(
                    _zoomScale + directionSign * KuutabiConfig.CameraZoomStep,
                    KuutabiConfig.CameraZoomMinScale,
                    KuutabiConfig.CameraZoomMaxScale);
            }

            float desiredDistance = KuutabiConfig.CameraDistance[_form] * _zoomScale;
            _distance = Mathf.Lerp(_distance, desiredDistance, Time.deltaTime * 4f);

            var rotation = Quaternion.Euler(_pitch, _yaw, 0f);
            Vector3 rawTarget = TargetPoint();
            if (!_hasSmoothedTarget)
            {
                _smoothedTarget = rawTarget;
                _hasSmoothedTarget = true;
            }
            else
            {
                float targetBlend = 1f - Mathf.Exp(-18f * Time.deltaTime);
                _smoothedTarget = Vector3.Lerp(_smoothedTarget, rawTarget, targetBlend);
            }
            var targetPoint = _smoothedTarget;
            var desiredPos = targetPoint - rotation * Vector3.forward * _distance;

            // 地形・立石などへのめり込み回避（球で判定し、主人公自身は除く）
            var direction = desiredPos - targetPoint;
            float length = direction.magnitude;
            if (length > 0.01f)
            {
                int hitCount = Physics.SphereCastNonAlloc(
                    targetPoint,
                    KuutabiConfig.CameraCollisionRadius,
                    direction / length,
                    _hits,
                    length,
                    Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore);
                float allowed = length;
                for (int i = 0; i < hitCount; i++)
                {
                    var hit = _hits[i];
                    if (hit.collider == null) continue;
                    if (_target != null && hit.collider.transform.IsChildOf(_target)) continue;
                    float candidate = Mathf.Max(
                        0.3f, hit.distance - KuutabiConfig.CameraCollisionPadding);
                    if (candidate < allowed) allowed = candidate;
                }
                desiredPos = targetPoint + direction / length * allowed;
            }

            if (_shakeAmount > 0.0005f)
            {
                desiredPos += Random.insideUnitSphere * _shakeAmount;
                _shakeAmount = Mathf.Max(0f, _shakeAmount - Time.deltaTime * 0.25f);
            }
            float groundY = IslandTerrain.HeightAt(desiredPos.x, desiredPos.z) + 0.45f;
            if (desiredPos.y < groundY) desiredPos.y = groundY;

            _camera.transform.position = Vector3.Lerp(
                _camera.transform.position, desiredPos, Time.deltaTime * 14f);
            _camera.transform.rotation = rotation;
        }
    }
}
