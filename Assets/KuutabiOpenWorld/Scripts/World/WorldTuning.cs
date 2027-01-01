using UnityEngine;

namespace KuutabiOpenWorld.World
{
    /// <summary>
    /// 世界まわりの調整数値。共通数値は KuutabiConfig（Core）が正で、
    /// ここには世界側だけの定数をまとめる。テックリードが KuutabiConfig へ移しやすいよう1ファイルに集約する。
    /// 地形の形を決める定数は IslandTerrain と tools/world_preview.py で共有する。
    /// </summary>
    public static class WorldTuning
    {
        // 島の境界（中心からの半径）。深水判定は KuutabiConfig.DeepWaterHeight が正で、
        // こちらは配置と報告のための目安。
        public const float BoundaryRadius = 150f;

        // 東の池と滝
        public static readonly Vector2 PondCenter = new Vector2(56f, 8f);
        public const float PondWaterY = 5.0f;
        public const float PondRadius = 14f;
        public static readonly Vector2 WaterfallTop = new Vector2(70f, 28f);
        public static readonly Vector2 WaterfallBase = new Vector2(61f, 13f);

        // 任意の発見場所（必須箇所ではない）
        public static readonly Vector2 OffshoreRock = new Vector2(26f, -124f); // 浅い砂州の先
        public static readonly Vector2 LowArch = new Vector2(-44f, -52f);     // 這って入れる低いアーチ
        public static readonly Vector2 WestSteps = new Vector2(-80f, 42f);    // 小さな岩段の眺望

        // 配置の追加数（木・岩・草・雲の総数は KuutabiConfig が正）
        public const int FlowerPatchCount = 30;
        public const int FlowersPerPatch = 26;
        public const int MushroomCount = 110;
        public const int CrystalClusterCount = 7;

        // 光と霧（午後の斜めの太陽）
        public const float SunPitchDegrees = 42f;
        public const float SunYawDegrees = -35f;
        public const float SunIntensity = 1.35f;
        public const float FogStartDistance = 110f;
        public const float FogEndDistance = 480f;
        public const float ShadowDistance = 180f;

        // 世界側の色（共通色は KuutabiConfig が正）
        public static readonly Color PathColor = new Color(0.85f, 0.72f, 0.50f);
        public static readonly Color StoneColor = new Color(0.62f, 0.63f, 0.66f);
        public static readonly Color PineColor = new Color(0.16f, 0.46f, 0.30f);
        public static readonly Color MushroomCapColor = new Color(0.55f, 0.30f, 0.85f);
        public static readonly Color CrystalColor = new Color(0.72f, 0.45f, 1.00f);
        public static readonly Color SporeColor = new Color(0.82f, 0.62f, 1.00f, 0.75f);
        public static readonly Color DistantIslandColor = new Color(0.42f, 0.62f, 0.62f);
        public static readonly Color[] FlowerColors =
        {
            new Color(1.00f, 0.55f, 0.70f),
            new Color(1.00f, 0.85f, 0.35f),
            new Color(0.98f, 0.98f, 0.95f),
            new Color(0.70f, 0.50f, 1.00f),
        };
    }
}
