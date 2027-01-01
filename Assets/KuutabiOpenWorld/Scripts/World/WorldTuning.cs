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
        // 軽量化第二弾（実機FPS188を受けて削減。戻す場合はここだけ上げる）
        // 開放化（森を薄くして見通しの良い草原へ寄せる）もここで調整する。
        // Core の TreeCount / GrassTuftCount / CloudCount は変えず、
        // World 側の密度係数・追加分・上限だけで結果を決める（二重削減を避ける）。
        public const int FlowerPatchCount = 32;
        public const int FlowersPerPatch = 24;
        public const int MushroomCount = 80;
        public const int CrystalClusterCount = 7;
        public const int ExtraGrassTuftCount = 1500; // 合計8500束（Core7000＋追加1500）
        public const int GrassBladesPerTuft = 5;
        public const int BushCount = 190;

        // 開放化: 木は Core の TreeCount に対する密度係数で間引く。
        // 420本 × 0.55 = 231本。戻す場合はこの係数だけ上げる（Coreは触らない）。
        public const float TreeDensityScale = 0.55f;
        // 木立のまとまり（Perlinノイズのしきい値。ゾーン種別 0草原 1森 2北 3東 4南）。
        // 高いほど木立に寄って開けた場所が増える。一様に減らさずメリハリを付けるため。
        public static readonly float[] TreeGroveThresholdByKind =
            { 0.42f, 0.36f, 0.34f, 0.32f, 0.38f };
        // 森の中の草・低木の間引き率（配置候補をこの割合で落とす）
        public const float ForestGrassRejectRate = 0.55f;
        public const float ForestBushRejectRate = 0.55f;

        /// <summary>戦闘しやすい開けた場所。中心と半径の中には木・岩・低木を置かない。</summary>
        public struct CombatClearing
        {
            public Vector2 Center;
            public float Radius;
            public string Zone;
        }

        // 大型敵（全高3.5〜4.5m）と第二形態（約4.13m）が動き回れる広さ。
        // 中心は安全地帯・池・遺跡内部・低いアーチ・小道の真上を避けてある。
        public static readonly CombatClearing[] CombatClearings =
        {
            new CombatClearing { Center = new Vector2(18f, -34f), Radius = 12f, Zone = "中央の草原・東" },
            new CombatClearing { Center = new Vector2(-18f, -34f), Radius = 13f, Zone = "中央の草原・西" },
            new CombatClearing { Center = new Vector2(-46f, -6f), Radius = 13f, Zone = "西の森・南の空き地" },
            new CombatClearing { Center = new Vector2(-40f, 28f), Radius = 12f, Zone = "西の森・北の空き地" },
            new CombatClearing { Center = new Vector2(14f, 38f), Radius = 12f, Zone = "中央北・高台への途中" },
            new CombatClearing { Center = new Vector2(0f, 56f), Radius = 13f, Zone = "北の高台の手前" },
            new CombatClearing { Center = new Vector2(34f, -8f), Radius = 12f, Zone = "東・池への途中" },
            new CombatClearing { Center = new Vector2(66f, 44f), Radius = 11f, Zone = "東の崖上" },
            new CombatClearing { Center = new Vector2(-26f, -44f), Radius = 11f, Zone = "南西・小道の脇" },
        };

        /// <summary>見通しの通り道。線分の近くには木を置かない（低木・草は可）。</summary>
        public struct SightlineCorridor
        {
            public Vector2 From;
            public Vector2 To;
            public float HalfWidth;
        }

        public static readonly SightlineCorridor[] SightlineCorridors =
        {
            // 草原↔森、草原↔池、草原↔高台、森の南北
            new SightlineCorridor { From = new Vector2(-6f, -16f), To = new Vector2(-46f, -6f), HalfWidth = 5f },
            new SightlineCorridor { From = new Vector2(-6f, -16f), To = new Vector2(34f, -8f), HalfWidth = 5f },
            new SightlineCorridor { From = new Vector2(-6f, -16f), To = new Vector2(0f, 56f), HalfWidth = 5.5f },
            new SightlineCorridor { From = new Vector2(-46f, -6f), To = new Vector2(-40f, 28f), HalfWidth = 4.5f },
        };
        public const int PebbleCount = 400;
        public const int CloudMaxCount = 16; // KuutabiConfig.CloudCount への上限

        // 軽量化: 空間チャンクと距離カリング（InstancedScatter が使う）
        // 描画距離の長い木・岩はチャンクを大きくして描画回数を減らし、
        // 近距離だけの草は細かいチャンクで無駄なインスタンスを削る。
        public const float ScatterChunkSize = 32f;
        public const float TreeChunkSize = 128f;
        public const float RockChunkSize = 128f;
        public const float BushChunkSize = 96f;
        public const float GrassChunkSize = 48f;
        public const float FlowerChunkSize = 64f;
        public const float MushroomChunkSize = 64f;
        public const float PebbleChunkSize = 48f;
        public const float GroundShadowChunkSize = 64f;
        public const float GrassDrawDistance = 42f;
        public const float FlowerDrawDistance = 55f;
        public const float BushDrawDistance = 70f;
        public const float MushroomDrawDistance = 65f;
        public const float PebbleDrawDistance = 45f;
        public const float GroundShadowDrawDistance = 55f;
        public const float RockDrawDistance = 160f;
        public const float TreeDrawDistance = 240f;
        public const float TreeShadowDistance = 60f;   // 木の影は近距離のみ
        public const float RockShadowDistance = 50f;
        // 遠景LOD: この距離より遠いチャンクは簡略メッシュで描く
        public const float TreeLodDistance = 90f;
        public const float RockLodDistance = 80f;
        public const float BushLodDistance = 55f;
        public const float SwayDistance = 70f; // 揺れ行列を更新するのはこの距離まで
        public const float CanopySwayAmplitude = 0.10f;
        public const float BushSwayAmplitude = 0.045f;

        // 粒子・海・地形の軽量化
        public const int ParticleMaxCount = 220;
        public const float ParticleRateScale = 0.6f;
        public const int SeaSegments = 128;
        public const float TerrainPixelError = 3.5f;
        public const float TerrainBasemapDistance = 160f;

        // 光と霧（午後の斜めの太陽。空気感のため霧は少し手前から、影は柔らかめに）
        public const float SunPitchDegrees = 42f;
        public const float SunYawDegrees = -35f;
        public const float SunIntensity = 1.28f;
        public const float SunShadowStrength = 0.78f;
        public const float FogStartDistance = 68f;
        public const float FogEndDistance = 430f;
        public const float ShadowDistance = 110f; // 上限として使う（フロント側の上限と競合しない）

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
