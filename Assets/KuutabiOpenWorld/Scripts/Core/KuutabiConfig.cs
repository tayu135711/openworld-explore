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

        // ---- 敵（第一弾、ENEMY-DESIGN.md） ----
        public const int EnemyCount = 6;                    // 配置数
        public const float EnemyMaxHealth = 60f;            // 最大HP
        public const float EnemyAttackPower = 8f;           // 攻撃力
        public const float EnemySenseRange = 14f;           // 主人公に気付く距離(m)
        public const float EnemyLoseRange = 22f;            // 追跡をやめる距離(m)
        public const float EnemyAttackRange = 2.2f;         // 攻撃が届く距離(m)
        public const float EnemyAttackCooldown = 1.6f;      // 攻撃間隔(秒)
        public const float EnemyAttackHitDelay = 0.45f;     // 攻撃開始から当たり判定までの秒数
        public const float EnemyWalkSpeed = 1.2f;           // 徘徊速度(m/s)
        public const float EnemyRunSpeed = 3.8f;            // 追跡速度(m/s)
        public const float EnemyTurnSpeed = 6f;             // 向きの追従の速さ
        public const float EnemyWanderRadius = 10f;         // 徘徊範囲の半径(m)
        public const float EnemyRespawnSeconds = 15f;       // 死亡から復活までの秒数
        public const float EnemyKnockbackSpeed = 2.5f;      // 被弾時のノックバック初速(m/s)
        public const float EnemyMinGroundHeight = 0.2f;     // これより低い地面（海・浅瀬）へは入らない
        public const float EnemyScaleMin = 0.8f;            // 大きさ違いの下限（第一形態比）
        public const float EnemyScaleMax = 1.3f;            // 大きさ違いの上限（第一形態比）
        public const float EnemyFarUpdateDistance = 80f;    // これより遠い敵は更新を間引く(m)
        public const float EnemyFarUpdateInterval = 0.25f;  // 遠距離の敵の更新間隔(秒)
        public const float EnemyHealthBarWidth = 1.1f;      // HPバーの幅(m)
        public const float EnemyHealthBarHeight = 0.14f;    // HPバーの高さ(m)
        public const float EnemyHealthBarShowDistance = 45f; // HPバーを表示する距離(m)

        // 敵の色違い2種（主人公モデル流用時の色寄せ先）
        public static readonly Color EnemyTintA = new Color(0.85f, 0.30f, 0.45f); // 赤紫系
        public static readonly Color EnemyTintB = new Color(0.20f, 0.70f, 0.62f); // 青緑系


        // ---- 主人公アクション（フロント担当から移行、2027-01-01） ----
        // ---- 主人公の戦闘（敵システム第一弾、ENEMY-DESIGN.md） ----
        public const float PlayerMaxHp = 100f;              // 主人公の最大HP
        public const float PlayerAttackDamage = 12f;        // コンボ1段目のダメージ
        public const float PlayerComboDamageScale = 1.25f;  // コンボ段ごとのダメージ倍率の伸び
        public const float PlayerSkillDamage = 26f;         // 技（K）のダメージ
        public const float PlayerAttackRange = 2.6f;        // 攻撃が届く前方距離(m、第一形態基準)
        public const float PlayerSkillRange = 3.6f;         // 技が届く前方距離(m、第一形態基準)
        public const float PlayerAttackHalfAngle = 55f;     // 攻撃の扇形の半角(度)
        public const float PlayerSkillHalfAngle = 75f;      // 技の扇形の半角(度)
        public const float PlayerForm2RangeScale = 1.9f;    // 第二形態の攻撃範囲倍率
        public const float PlayerInvincibleSeconds = 0.8f;  // 被弾後の無敵時間(秒)
        public const float PlayerKnockbackSpeed = 5.5f;     // 被弾時のノックバック初速(m/s)
        public const float PlayerDeathRespawnSeconds = 1.6f;// death再生から浜辺復帰まで(秒)

        // ---- ダッシュ（右クリック、回避/疾走。kani選択） ----
        public static readonly float[] DashSpeed = { 12.5f, 14.0f };     // ダッシュ速度(m/s、形態別)
        public static readonly float[] DashSeconds = { 0.34f, 0.40f };  // ダッシュ時間(秒、形態別)
        public const float DashCooldownSeconds = 0.55f;  // ダッシュ終了後の再使用待ち(秒)
        public const float DashEndSpeedScale = 0.55f;    // ダッシュ終わりの速度倍率（減速の形）
        public static readonly float[] DashPlaybackSpeed = { 1.9f, 1.7f }; // dodge/roll再生速度(形態別)

        // ---- 連続攻撃の強化（4段目finisher）とヒット感 ----
        public const float ComboFinisherDamageScale = 1.30f; // 最終段の追加ダメージ倍率
        public static readonly float[] ComboRangeScale = { 1.0f, 1.0f, 1.05f, 1.35f }; // 段ごとの範囲倍率
        public static readonly float[] ComboHalfAngle = { 55f, 60f, 55f, 80f };          // 段ごとの扇形半角(度)
        public static readonly float[] ComboPlaybackSpeed = { 1.30f, 1.35f, 1.30f, 1.05f }; // 段ごとの再生速度
        public const float HitShakeAmount = 0.025f;        // 通常ヒット時のカメラ揺れ
        public const float FinisherShakeAmount = 0.06f;    // 最終段・スキルヒット時のカメラ揺れ
        public const float HitStopSeconds = 0.05f;         // ヒットストップ時間(秒)
        public const float FinisherHitStopSeconds = 0.09f; // 最終段・スキルのヒットストップ時間(秒)
        public const float HitStopSpeedScale = 0.15f;      // ヒットストップ中の主人公再生速度倍率
        public const int HitParticleCount = 14;            // ヒット粒子の数（1体あたり）

        // ---- スキル複数化（E=ブレス、Q=ベノムノヴァ、K=技） ----
        public const float BreathDamage = 22f;             // Eブレスのダメージ
        public const float BreathRange = 4.4f;             // Eブレスの前方距離(m、第一形態基準)
        public const float BreathHalfAngle = 42f;          // Eブレスの扇形半角(度)
        public const float BreathCooldownSeconds = 6f;     // Eブレスの再使用待ち(秒)
        public const float BreathPlaybackSpeed = 1.25f;    // breath再生速度
        // Qベノムノヴァ（目玉スキル。紫ビーム＋胞子爆弾＋衝撃波リング）
        public const float VenomNovaBeamDamage = 18f;      // ビームのダメージ
        public const float VenomNovaBeamLength = 9.0f;     // ビームの長さ(m、第一形態基準)
        public const float TargetBodyRadius = 0.6f;         // 攻撃判定で相手の体の半径として足す余裕(m)
        public const float VenomNovaBeamCorridorScale = 2.4f; // ビーム回廊判定の半幅倍率（芯半径×この値＋相手半径）
        public static readonly float[] VenomNovaBeamRadius = { 0.22f, 0.42f }; // ビームの太さ(m、形態別)
        public const float VenomNovaChargeSeconds = 0.38f; // 発動からビーム発射まで(秒)
        public const float VenomNovaBeamSeconds = 0.38f;   // ビーム表示時間(秒)
        public const float VenomNovaBombDamage = 12f;      // 爆発のダメージ（1体につき1回まで）
        public static readonly int[] VenomNovaBombCount = { 5, 8 }; // 胞子爆弾の数（形態別）
        public const float VenomNovaBombRadius = 2.3f;     // 爆発半径(m、第一形態基準)
        public const float VenomNovaBombSpread = 5.5f;     // 爆弾の散らばり半径(m、第一形態基準)
        public const float VenomNovaBombFlightSeconds = 0.75f; // 爆弾の飛行時間の目安(秒)
        public const float VenomNovaCooldownSeconds = 14f; // 再使用待ち(秒、目玉らしく長め)
        public const float VenomNovaChargePlaybackSpeed = 1.70f; // beam_charge再生速度
        public const float VenomNovaThrowPlaybackSpeed = 1.60f;  // throw再生速度
        public const float VenomNovaEffectSeconds = 0.65f; // リング演出の時間(秒)
        public const int VenomNovaParticleCount = 90;      // 胞子粒子の数（爆発1回あたり上限）
        public const float SkillCooldownSeconds = 5f;      // K技の再使用待ち(秒)

        // ---- アニメーションのつながり ----
        public const float OneShotFadeInSeconds = 0.10f;    // 一回再生の入りフェード(秒)
        public const float OneShotFadeOutSeconds = 0.16f;   // 一回再生の戻りフェード(秒)
        public const float LocomotionSmoothUp = 9f;         // 開始時のspeedRatio平滑化の速さ
        public const float LocomotionSmoothDown = 6.5f;     // 停止時のspeedRatio平滑化の速さ
        public const float ComboChainRatio = 0.60f;         // コンボ次段へつなぐ再生位置(割合)
        public const float AttackMoveScale = 0.45f;         // 攻撃・技中の移動速度倍率
        public const float AttackPlaybackSpeed = 1.30f;     // コンボクリップの再生速度
        public const float SkillPlaybackSpeed = 1.15f;      // 技クリップの再生速度
        public const float JumpPlaybackSpeed = 1.55f;       // jumpクリップの再生速度（滞空時間に合わせる）
        public const float RoarPlaybackSpeed = 1.35f;       // 変身roarの再生速度（演出0.9秒に寄せる）

        // ---- 主人公マテリアルの濃さ（色が薄く見える対策） ----
        public const float HeroSaturationScale = 1.18f;     // 彩度の倍率
        public const float HeroValueScale = 0.92f;          // 明度の倍率

        // ---- 描画の上限（実機FPS279の余裕を質へ回しつつ上限を明示） ----
        public const float CameraFarClip = 700f;            // カメラの描画距離上限(m)。外海900m四方は水平線として残る
        public const float ShadowDistanceCap = 180f;        // 影距離の上限(m)。World側設定と同値で上書きしない
        public const int MsaaCap = 4;                       // MSAAの上限倍率
        public const int DustMaxParticles = 160;            // 足元土煙のパーティクル上限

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
