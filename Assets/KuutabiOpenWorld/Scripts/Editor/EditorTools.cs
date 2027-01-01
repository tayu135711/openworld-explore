using UnityEditor;
using UnityEngine;

namespace KuutabiOpenWorld.Editor
{
    /// <summary>Editor用の最小補助。再生成の確認と素材の有無確認に使う。</summary>
    public static class EditorTools
    {
        [MenuItem("Kuutabi/生成物を消す")]
        private static void ClearGenerated()
        {
            var roots = Object.FindObjectsByType<Transform>(FindObjectsSortMode.None);
            int removed = 0;
            foreach (var t in roots)
            {
                if (t == null) continue;
                if (t.parent == null && t.name.StartsWith("[Kuutabi]"))
                {
                    Object.DestroyImmediate(t.gameObject);
                    removed++;
                }
            }
            Debug.Log("[Kuutabi] 生成物を " + removed + " 件消しました。再度再生すると生成し直します。");
        }

        [MenuItem("Kuutabi/主人公素材の確認")]
        private static void CheckHeroAssets()
        {
            string[] paths =
            {
                "Assets/KuutabiOpenWorld/Resources/Models/final-boss-form1.gltf",
                "Assets/KuutabiOpenWorld/Resources/Models/final-boss-form2.gltf",
            };
            foreach (var path in paths)
            {
                var asset = AssetDatabase.LoadAssetAtPath<Object>(path);
                if (asset == null)
                {
                    Debug.LogWarning("[Kuutabi] 素材が見つからないか、取り込めていません: " + path +
                                     "（glTFastが入っているか確認してください）");
                }
                else
                {
                    var subAssets = AssetDatabase.LoadAllAssetsAtPath(path);
                    int clips = 0;
                    foreach (var sub in subAssets)
                    {
                        if (sub is AnimationClip) clips++;
                    }
                    Debug.Log("[Kuutabi] 素材OK: " + path + "（クリップ " + clips + " 件）");
                }
            }
        }
    }
}
