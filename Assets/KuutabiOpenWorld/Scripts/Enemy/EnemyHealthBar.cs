using UnityEngine;

namespace KuutabiOpenWorld.Enemy
{
    /// <summary>
    /// 敵の頭上HPバー（背景＋前景の2枚クアッド、カメラ向き）。
    /// ダメージを受けてから死亡まで表示し、満タン時は隠す。
    /// </summary>
    public class EnemyHealthBar : MonoBehaviour
    {
        private Transform _barRoot;
        private Transform _foreground;
        private float _heightOffset;
        private float _widthScale = 1f;
        private bool _visible;

        /// <summary>heightOffset: 頭上の高さ、widthScale: 体の大きさに応じた拡大率。</summary>
        public void Init(float heightOffset, float widthScale = 1f)
        {
            _heightOffset = heightOffset;
            _widthScale = Mathf.Max(1f, widthScale);

            var rootGo = new GameObject("[Kuutabi] EnemyHealthBar");
            rootGo.transform.SetParent(transform, false);
            rootGo.transform.localPosition = new Vector3(0f, _heightOffset, 0f);
            _barRoot = rootGo.transform;

            float width = KuutabiConfig.EnemyHealthBarWidth * _widthScale;
            float height = KuutabiConfig.EnemyHealthBarHeight * Mathf.Sqrt(_widthScale);

            var background = BuildQuad("Background", new Color(0.08f, 0.08f, 0.10f, 0.75f));
            background.transform.SetParent(_barRoot, false);
            background.transform.localScale = new Vector3(width, height, 1f);

            var foreground = BuildQuad("Foreground", new Color(0.92f, 0.30f, 0.32f, 0.95f));
            foreground.transform.SetParent(_barRoot, false);
            // 前景は背景より少しカメラ側へ出す
            foreground.transform.localPosition = new Vector3(0f, 0f, 0.01f);
            foreground.transform.localScale = new Vector3(width, height * 0.72f, 1f);
            _foreground = foreground.transform;

            SetVisible(false);
        }

        private static GameObject BuildQuad(string name, Color color)
        {
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = name;
            Object.Destroy(quad.GetComponent<Collider>());
            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            var mat = new Material(shader);
            mat.color = color;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Surface"))
            {
                // URP Unlit を半透明にする
                mat.SetFloat("_Surface", 1f);
                mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                mat.SetInt("_ZWrite", 0);
                mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            }
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f); // 両面描画
            quad.GetComponent<MeshRenderer>().sharedMaterial = mat;
            quad.GetComponent<MeshRenderer>().shadowCastingMode =
                UnityEngine.Rendering.ShadowCastingMode.Off;
            quad.GetComponent<MeshRenderer>().receiveShadows = false;
            return quad;
        }

        /// <summary>HP割合（0..1）と表示可否を反映する。</summary>
        public void SetHealth(float ratio, bool show)
        {
            ratio = Mathf.Clamp01(ratio);
            float width = KuutabiConfig.EnemyHealthBarWidth * _widthScale;
            float height = KuutabiConfig.EnemyHealthBarHeight * Mathf.Sqrt(_widthScale);
            if (_foreground != null)
            {
                // 左端を固定して右へ縮むようにする
                _foreground.localScale = new Vector3(
                    Mathf.Max(0.001f, width * ratio), height * 0.72f, 1f);
                _foreground.localPosition = new Vector3(
                    -width * (1f - ratio) * 0.5f, 0f, 0.01f);
            }
            SetVisible(show && ratio > 0f);
        }

        public void SetVisible(bool visible)
        {
            _visible = visible;
            if (_barRoot != null) _barRoot.gameObject.SetActive(visible);
        }

        private void LateUpdate()
        {
            if (!_visible || _barRoot == null) return;
            var camera = Camera.main;
            if (camera == null) return;
            // クアッドの正面（+Z）をカメラへ向ける
            Vector3 toCamera = camera.transform.position - _barRoot.position;
            if (toCamera.sqrMagnitude < 0.0001f) return;
            _barRoot.rotation = Quaternion.LookRotation(toCamera.normalized, Vector3.up);
        }
    }
}
