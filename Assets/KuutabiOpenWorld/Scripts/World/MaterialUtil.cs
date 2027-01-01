using UnityEngine;

namespace KuutabiOpenWorld.World
{
    /// <summary>URP Litマテリアルの生成補助。シェーダーが見つからなければ標準へ落とす。</summary>
    public static class MaterialUtil
    {
        public static Material Lit(Color color, float smoothness = 0.08f, bool doubleSide = false)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var mat = new Material(shader);
            mat.color = color;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0f);
            if (doubleSide && mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f);
            mat.enableInstancing = true;
            return mat;
        }

        /// <summary>手続きテクスチャ付きLit（幹の縦縞など）。色はテクスチャへ乗る。</summary>
        public static Material TexturedLit(Color color, Texture2D texture, Vector2 tiling)
        {
            var mat = Lit(color);
            if (texture != null)
            {
                if (mat.HasProperty("_BaseMap"))
                {
                    mat.SetTexture("_BaseMap", texture);
                    mat.SetTextureScale("_BaseMap", tiling);
                }
                if (mat.HasProperty("_MainTex"))
                {
                    mat.SetTexture("_MainTex", texture);
                    mat.SetTextureScale("_MainTex", tiling);
                }
            }
            return mat;
        }

        /// <summary>発光マテリアル（結晶・キノコの傘用）。</summary>
        public static Material Emissive(Color color, float intensity)
        {
            var mat = Lit(color, 0.25f);
            if (mat.HasProperty("_EmissionColor"))
            {
                mat.SetColor("_EmissionColor", color * intensity);
                mat.EnableKeyword("_EMISSION");
            }
            return mat;
        }

        /// <summary>自作シェーダーのマテリアル。見つからなければ null（呼び出し側で代替を用意する）。</summary>
        public static Material Custom(string shaderName)
        {
            var shader = Shader.Find(shaderName);
            if (shader == null) return null;
            var mat = new Material(shader);
            mat.enableInstancing = true;
            return mat;
        }

        public static Material Unlit(Color color, bool transparent = false)
        {
            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            var mat = new Material(shader);
            mat.color = color;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (transparent)
            {
                mat.SetFloat("_Surface", 1f);
                mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                mat.SetInt("_ZWrite", 0);
                mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            }
            mat.enableInstancing = true;
            return mat;
        }
    }
}
