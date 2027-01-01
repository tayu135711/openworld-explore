using UnityEngine;

namespace KuutabiOpenWorld
{
    /// <summary>
    /// 調整数値の集約場所（CONVENTIONS.md）。
    /// 速度・大きさ・色・密度などの数値は各担当ファイルへ散らさず、ここへ置く。
    /// </summary>
    public static class KuutabiConfig
    {
        public const string VersionLabel = "KuutabiOpenWorld v0.1";

        // 生成シード。同じシードでは誰の環境でも同じ島になる。
        public const int WorldSeed = 20270101;

        // ---- 島 ----
        public const float TerrainSize = 512f;        // Terrainの一辺(m)
        public const float TerrainMinHeight = -8f;    // 海底の高さ(m)
        public const float TerrainMaxHeight = 32f;    // 高さ関数の上限(m)
        public const float IslandRadius = 128f;       // 島のおよその半径(m)
        public const float SeaLevel = 0f;
        public const float DeepWaterHeight = -1.4f;   // これより深い所へは進めない
        public static readonly Vector3 SpawnPosition = new Vector3(0f, 0f, -96f); // 南の浜（yは地形から決める）
        public static readonly Vector3 LandmarkPosition = new Vector3(0f, 0f, 84f); // 北の高台の目印

        // ---- 主人公（形態別） ----
        // 第一形態: 全高約1.74m / 第二形態: 全高約4.13m（素材実測）
        public static readonly float[] FormHeight = { 1.74f, 4.13f };
        public static readonly float[] FormRadius = { 0.42f, 1.05f };
        public static readonly float[] WalkSpeed = { 3.4f, 4.6f };
        public static readonly float[] RunSpeed = { 6.8f, 9.0f };
        public static readonly float[] CameraDistance = { 6.5f, 13f };
        public static readonly float[] CameraTargetHeight = { 1.25f, 3.0f };
        public const float TurnSpeed = 10f;           // 向きの追従の速さ
        public const float Gravity = -22f;
        public const float TransformEffectSeconds = 0.9f;

        // ---- カメラ ----
        public const float CameraPitchMin = -12f;
        public const float CameraPitchMax = 55f;
        public const float CameraMouseSensitivity = 0.16f;
        public const float CameraArrowSensitivity = 90f; // 度/秒


        // ---- 移動の細部（フロント担当から移行、2027-01-01） ----
        // 形態別ジャンプ初速(m/s)。jumpクリップ自体にhips上昇0.70mがあるため、
        // 物理側はその分を差し引いて低めに設定している（上下二重の防止、QA指摘）。
        // 見た目の跳躍高さの目安: 第一形態 約1.18m / 第二形態 約1.69m。
        public static readonly float[] JumpVelocity = { 4.6f, 6.6f };
        public static readonly float[] StepOffset = { 0.35f, 0.80f };   // 形態別段差許容(m)
        public const float Acceleration = 20f;                          // 加速(m/s^2)
        public const float Deceleration = 26f;                          // 減速(m/s^2)
        public const float CoyoteTime = 0.12f;                          // 崖際ジャンプ猶予(秒)
        public const float JumpBufferTime = 0.12f;                      // ジャンプ先行入力猶予(秒)
        public const float AirControlScale = 0.55f;                     // 空中での加速倍率

        // ---- カメラの細部 ----
        public const float CameraZoomMinScale = 0.55f;                  // ホイール距離倍率の下限
        public const float CameraZoomMaxScale = 1.50f;                  // ホイール距離倍率の上限
        public const float CameraZoomStep = 0.08f;                      // ホイール1段の倍率変化
        public const float CameraCollisionRadius = 0.25f;               // めり込み回避の球半径(m)
        public const float CameraCollisionPadding = 0.15f;              // 壁から離す余白(m)

        // ---- 補助演出（クリップに重ねる味付けのみ） ----
        public const float MaxForwardLeanDegrees = 7f;
        public const float MaxTurnLeanDegrees = 9f;
        public const float LeanSmooth = 8f;
        public const float LandingSquashScale = 0.86f;
        public const float SquashRecoverSpeed = 10f;
        public static readonly float[] DustRatePerSpeed = { 2.0f, 4.0f };
        public const float Form2FootstepShake = 0.035f;
        public const float Form2StrideLength = 3.2f;

        // ---- 描画の土台（URP Volume） ----
        public const float BloomThreshold = 0.85f;
        public const float BloomIntensity = 0.55f;
        public const float ColorSaturation = 12f;
        public const float ColorContrast = 4f;
        public const float PostExposure = 0.05f;
        public const float VignetteIntensity = 0.18f;
        public const float VignetteSmoothness = 0.45f;

        // ---- 配置の密度 ----
        public const int TreeCount = 420;
        public const int RockCount = 260;
        public const int GrassTuftCount = 7000;
        public const int CloudCount = 26;
        public const float VegetationDrawDistance = 300f;

        // ---- 色（原神寄りの明るいスタイライズド方向） ----
        public static readonly Color SkyTop = new Color(0.20f, 0.48f, 0.92f);
        public static readonly Color SkyHorizon = new Color(0.78f, 0.90f, 0.98f);
        public static readonly Color FogColor = new Color(0.74f, 0.87f, 0.96f);
        public static readonly Color SunColor = new Color(1f, 0.94f, 0.82f);
        public static readonly Color SeaShallow = new Color(0.25f, 0.75f, 0.82f, 0.82f);
        public static readonly Color SeaDeep = new Color(0.05f, 0.38f, 0.72f, 0.92f);
        public static readonly Color SandColor = new Color(0.94f, 0.85f, 0.62f);
        public static readonly Color GrassColor = new Color(0.38f, 0.72f, 0.34f);
        public static readonly Color RockColor = new Color(0.55f, 0.55f, 0.58f);
        public static readonly Color TrunkColor = new Color(0.45f, 0.32f, 0.22f);
        public static readonly Color TransformFlash = new Color(0.72f, 0.45f, 1f, 0.55f);

        // 樹冠の色違い（濃紫の主人公が立つよう、環境は明るい緑〜黄緑）
        public static readonly Color[] CanopyColors =
        {
            new Color(0.30f, 0.66f, 0.32f),
            new Color(0.42f, 0.74f, 0.30f),
            new Color(0.24f, 0.58f, 0.36f),
            new Color(0.55f, 0.78f, 0.34f),
        };
    }
}
