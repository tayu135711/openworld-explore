using UnityEngine;

namespace KuutabiOpenWorld.World
{
    /// <summary>
    /// 世界まわりの調整数値。共通数値は KuutabiConfig（Core）が正で、
    /// ここには世界側だけの定数をまとめる。テックリードが KuutabiConfig へ移しやすいよう1ファイルに集約する。
    /// 地形の形を決める定数は IslandTerrain と tools/world_preview.py で共有する。
    /// 質上げで増やした密度・描画距離もここに置く。実機FPSを見て戻す場合はこのファイルだけ調整する。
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

        // 配置の追加数（木・岩・草・雲の総数は KuutabiConfig が正。
        // 質上げ分の追加散布はここで調整し、重ければここを下げて戻す）
        public const int FlowerPatchCount = 42;
        public const int FlowersPerPatch = 30;
        public const int MushroomCount = 110;
        public const int CrystalClusterCount = 7;
        public const int ExtraGrassTuftCount = 6000; // KuutabiConfig.GrassTuftCount への追加分
        public const int BushCount = 340;
        public const int PebbleCount = 650;

        // 軽量化: 空間チャンクと距離カリング（InstancedScatter が使う）
        public const float ScatterChunkSize = 32f;
        public const float GrassDrawDistance = 58f;
        public const float FlowerDrawDistance = 72f;
        public const float BushDrawDistance = 95f;
        public const float MushroomDrawDistance = 85f;
        public const float PebbleDrawDistance = 60f;
        public const float GroundShadowDrawDistance = 78f;
        public const float RockDrawDistance = 190f;
        public const float TreeDrawDistance = 280f;
        public const float TreeShadowDistance = 92f;   // 木の影は近距離のみ
        public const float RockShadowDistance = 80f;
        public const float CanopySwayAmplitude = 0.10f;
        public const float BushSwayAmplitude = 0.045f;

        // 光と霧（午後の斜めの太陽。空気感のため霧は少し手前から、影は柔らかめに）
        public const float SunPitchDegrees = 42f;
        public const float SunYawDegrees = -35f;
        public const float SunIntensity = 1.28f;
        public const float SunShadowStrength = 0.78f;
        public const float FogStartDistance = 68f;
        public const float FogEndDistance = 430f;
        public const float ShadowDistance = 150f;

        // 世界側の色（共通色は KuutabiConfig が正。
        // 緑の彩度を落とし、黄緑〜深緑〜青緑の幅で平たさを消す方向）
        public static readonly Color PathColor = new Color(0.80f, 0.68f, 0.48f);
        public static readonly Color StoneColor = new Color(0.58f, 0.59f, 0.62f);
        public static readonly Color PineColor = new Color(0.20f, 0.42f, 0.31f);
        public static readonly Color PineDarkColor = new Color(0.15f, 0.34f, 0.29f);
        public static readonly Color MushroomCapColor = new Color(0.55f, 0.30f, 0.85f);
        public static readonly Color CrystalColor = new Color(0.72f, 0.45f, 1.00f);
        public static readonly Color SporeColor = new Color(0.82f, 0.62f, 1.00f, 0.75f);
        public static readonly Color DistantIslandColor = new Color(0.45f, 0.62f, 0.63f);
        public static readonly Color CloudShadowColor = new Color(0.72f, 0.80f, 0.92f, 0.72f);

        // 樹冠パレット（ゾーン別に選び分ける。0草原 1森 2北 3東 4南 の傾向に合わせて並べる）
        public static readonly Color[] CanopyPalette =
        {
            new Color(0.38f, 0.62f, 0.30f), // 草原: 黄緑
            new Color(0.46f, 0.66f, 0.30f), // 草原: 明るい黄緑
            new Color(0.24f, 0.50f, 0.31f), // 森: 深緑
            new Color(0.30f, 0.54f, 0.36f), // 森・北: 青緑
            new Color(0.42f, 0.60f, 0.34f), // 東: オリーブ寄り
            new Color(0.50f, 0.68f, 0.36f), // 南: 明るい緑
        };
        public static readonly Color[] BushPalette =
        {
            new Color(0.32f, 0.56f, 0.30f),
            new Color(0.42f, 0.62f, 0.32f),
            new Color(0.26f, 0.48f, 0.34f),
        };
        public static readonly Color[] GrassPalette =
        {
            new Color(0.40f, 0.64f, 0.30f),
            new Color(0.50f, 0.68f, 0.32f),
            new Color(0.32f, 0.58f, 0.34f),
            new Color(0.58f, 0.66f, 0.36f), // 乾いた黄緑
        };
        public static readonly Color[] RockPalette =
        {
            new Color(0.54f, 0.54f, 0.57f),
            new Color(0.60f, 0.57f, 0.52f), // 温かい灰
            new Color(0.47f, 0.50f, 0.55f), // 青灰
        };
        public static readonly Color[] FlowerColors =
        {
            new Color(1.00f, 0.55f, 0.70f),
            new Color(1.00f, 0.85f, 0.35f),
            new Color(0.98f, 0.98f, 0.95f),
            new Color(0.70f, 0.50f, 1.00f),
        };
    }
}
