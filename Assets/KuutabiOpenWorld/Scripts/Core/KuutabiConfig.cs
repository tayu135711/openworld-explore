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
        // 第一形態は足滑り対策の中間案(kani承認、2027-01-01)で3.4/6.8から引き下げ。
        // 第二形態は歩行同期が完全一致するため現行速度のまま。
        public static readonly float[] WalkSpeed = { 3.0f, 4.6f };
        public static readonly float[] RunSpeed = { 6.0f, 9.0f };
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
        // 形態別ジャンプ初速(m/s)。kani「ジャンプも低いな」で引き上げ（2027-01-01）。
        // jumpクリップのhipsは基準から最大+0.55m上がる（沈み込み-0.15mからの上昇幅は
        // 0.70m。両形態共通の絶対値、実測）。物理到達高度にこの分が上乗せされるため、
        // 見た目の跳躍高さの目安は物理分+0.55m:
        //   第一形態 物理約0.82m+0.55=約1.38m（全高1.74mの約0.79倍、滞空約0.61秒）
        //   第二形態 物理約2.05m+0.55=約2.61m（全高4.13mの約0.63倍、滞空約0.90秒）
        public static readonly float[] JumpVelocity = { 6.0f, 9.5f };
        // ジャンプの緩急: 頂点付近（上下速度がこの値未満）は重力を弱めて短い間を作り、
        // 落下は重力を強めて速く落とす。滞空が長くて鈍く感じないための調整で、
        // ジャンプで跳んだときだけ効く（崖からの落下は従来の重力のまま）。
        public const float JumpApexSpeedThreshold = 1.2f;   // 頂点の間に入る上下速度(m/s)
        public const float JumpApexGravityScale = 0.55f;    // 頂点付近の重力倍率
        public const float JumpFallGravityScale = 1.35f;    // 落下時の重力倍率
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

        // ---- 敵（ENEMY-DESIGN.md。大型化・種類追加 2027-01-01） ----
        // 種類の並び: 0=近接 1=大型 2=突進 3=遠距離 4=飛行（EnemyKindと同順）
        public const int EnemyCount = 12;                   // 配置数
        public static readonly float[] EnemyKindMaxHealth = { 90f, 180f, 80f, 70f, 70f };
        public static readonly float[] EnemyKindAttackPower = { 10f, 16f, 12f, 9f, 11f };
        public static readonly float[] EnemyKindSenseRange = { 14f, 16f, 18f, 20f, 16f };
        public static readonly float[] EnemyKindLoseRange = { 22f, 26f, 28f, 30f, 26f };
        public static readonly float[] EnemyKindAttackRange = { 2.4f, 3.4f, 2.2f, 16f, 9f };
        public static readonly float[] EnemyKindAttackCooldown = { 1.6f, 2.2f, 2.5f, 2.8f, 2.2f };
        public static readonly float[] EnemyKindWalkSpeed = { 1.3f, 0.9f, 1.5f, 1.4f, 2.0f };
        public static readonly float[] EnemyKindRunSpeed = { 3.8f, 2.8f, 4.2f, 3.6f, 5.0f };
        // 種類ごとの目標全高(m)。モデルごとに基準サイズが違っても、
        // 目標全高へスケール補正してそろえる（くうたびキャラ差し替え前提）。
        public static readonly float[] EnemyKindTargetHeight = { 2.8f, 4.5f, 2.5f, 2.6f, 2.3f };
        // 個体差の倍率（目標全高にかける）。近接は2.5〜3.2m、大型は4.5〜5.0mになる
        public static readonly float[] EnemyKindScaleMin = { 0.9f, 1.0f, 0.9f, 0.9f, 0.9f };
        public static readonly float[] EnemyKindScaleMax = { 1.15f, 1.1f, 1.1f, 1.1f, 1.1f };
        // 大型のみ第二形態モデル流用（基準全高4.13m）。他は第一形態（基準全高1.74m）
        public static readonly int[] EnemyKindFormIndex = { 0, 1, 0, 0, 0 };
        public const float EnemyAttackHitDelay = 0.45f;     // 近接・大型の攻撃開始から当たり判定まで(秒)
        public const float EnemyTurnSpeed = 6f;             // 向きの追従の速さ
        public const float EnemyWanderRadius = 10f;         // 徘徊範囲の半径(m)
        public const float EnemyRespawnSeconds = 15f;       // 死亡から復活までの秒数
        public const float EnemyKnockbackSpeed = 2.5f;      // 被弾時のノックバック初速(m/s)
        public const float EnemyMinGroundHeight = 0.2f;     // これより低い地面（海・浅瀬）へは入らない

        // 突進型
        public const float EnemyChargeTelegraphSeconds = 0.7f; // 予備動作（stomp）の時間(秒)
        public const float EnemyChargeSpeed = 11f;             // 突進速度(m/s)
        public const float EnemyChargeMaxDistance = 14f;       // 突進の最大距離(m)
        public const float EnemyChargeMinTriggerRange = 6f;    // 突進を始める最小距離(m)
        public const float EnemyChargeMaxTriggerRange = 16f;   // 突進を始める最大距離(m)
        public const float EnemyChargeContactMargin = 0.5f;    // 接触判定の余裕(m)

        // 遠距離型
        public const float EnemyRangedKeepMinDistance = 10f;   // 保ちたい距離の下限(m)
        public const float EnemyRangedKeepMaxDistance = 14f;   // 保ちたい距離の上限(m)
        public const float EnemyProjectileSpeed = 14f;         // 弾の速度(m/s)
        public const float EnemyProjectileLifeSeconds = 3f;    // 弾の寿命(秒)
        public const float EnemyProjectileHitRadius = 1.0f;    // 弾が当たる距離(m)
        public const float EnemyProjectileRadius = 0.28f;      // 弾の見た目の半径(m)
        public const int EnemyProjectileMaxPerEnemy = 3;       // 敵1体あたりの弾の同時存在上限
        public const float EnemyProjectileFireDelay = 0.5f;    // breath開始から発射まで(秒)

        // 飛行型
        public const float EnemyFlyingHoverHeight = 3f;        // 浮遊高度（地面から、m）
        public const float EnemyFlyingDiveSpeed = 13f;         // 急降下の速度(m/s)
        public const float EnemyFlyingContactMargin = 0.6f;    // 急降下の接触判定の余裕(m)

        // 軽量化: 遠距離の敵はAI・アニメ更新を間引く（実機FPS188で重い感想への対応）
        public const float EnemyFarUpdateDistance = 60f;       // これより遠い敵は間引く(m)
        public const float EnemyFarUpdateInterval = 0.25f;     // 60m超の更新間隔(秒)
        public const float EnemyVeryFarUpdateDistance = 100f;  // さらに遠い敵は強く間引く(m)
        public const float EnemyVeryFarUpdateInterval = 0.5f;  // 100m超の更新間隔(秒)
        public const float EnemyHealthBarWidth = 1.1f;         // HPバーの幅の基準(m)。体の大きさで拡大
        public const float EnemyHealthBarHeight = 0.14f;       // HPバーの高さの基準(m)
        public const float EnemyHealthBarShowDistance = 45f;   // HPバーを表示する距離(m)

        // 種類ごとの色（主人公モデル流用時の色寄せ先。近接は既存2色を交互に使う）
        public static readonly Color EnemyTintA = new Color(0.85f, 0.30f, 0.45f); // 近接・赤紫系
        public static readonly Color EnemyTintB = new Color(0.20f, 0.70f, 0.62f); // 近接・青緑系
        public static readonly Color[] EnemyKindTints =
        {
            new Color(0.85f, 0.30f, 0.45f), // 近接（実際はA/B交互）
            new Color(0.45f, 0.20f, 0.75f), // 大型・濃紫
            new Color(0.95f, 0.55f, 0.15f), // 突進・橙
            new Color(0.35f, 0.85f, 0.30f), // 遠距離・緑
            new Color(0.30f, 0.55f, 0.95f), // 飛行・青
        };
        public static readonly Color EnemyProjectileColor = new Color(0.55f, 1f, 0.35f); // 弾の発光色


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
        public const int HitParticleCount = 12;            // ヒット粒子の数（1体あたり、軽量化で14→12）
        public const int HitParticleMaxParticles = 160;   // ヒット粒子プールの上限（各色、軽量化で260→160）

        // ---- コンボの緩急と腕の振り（kani: 大きく・緩急・曲線軌道） ----
        // 区切りはクリップ再生位置(0〜1)。判定は ComboHitProgress の瞬間に発生し、
        // 補助回転の振り下ろし頂点と一致させる（従来は押した瞬間に判定していた）。
        public static readonly float[] ComboWindupEnd = { 0.24f, 0.22f, 0.26f, 0.30f };   // 溜め終わり
        public static readonly float[] ComboHitProgress = { 0.36f, 0.34f, 0.38f, 0.48f }; // 振り下ろし頂点＝判定
        public static readonly float[] ComboHoldEnd = { 0.48f, 0.46f, 0.52f, 0.62f };     // 命中点の間終わり
        // 区間ごとの再生速度倍率（溜めはゆっくり、振り下ろしは速く、間は遅く、戻りはゆっくり）。
        // 総時間は従来比 約0.96〜1.07倍に収め、つなぎ(再生位置60%)の感触を大きく変えない。
        public static readonly float[] ComboWindupSpeed = { 0.85f, 0.85f, 0.80f, 0.80f };
        public static readonly float[] ComboStrikeSpeed = { 2.40f, 2.40f, 2.20f, 2.20f };
        public static readonly float[] ComboHoldSpeed = { 0.55f, 0.55f, 0.60f, 0.50f };
        public static readonly float[] ComboRecoverySpeed = { 1.25f, 1.25f, 1.20f, 1.15f };
        public const float ComboAnticipationRatio = 0.07f;  // 振り上げ前の小さな逆引き区間(再生位置)
        public const float ComboAnticipationScale = 0.16f;  // 逆引きの大きさ(振り幅に対する割合)
        public const float ComboOvershootScale = 1.12f;     // 振り切った直後の余韻(振り幅に対する割合)
        // 補助回転の振り幅(度)。正=振り上げ側(後ろ)、負=振り下ろし側(前)への上乗せ。
        // 肩→上腕→前腕→手の順に遅延させ、手先が弧を描く(曲線軌道)。
        public static readonly float[] ComboShoulderSwing = { 34f, 30f, 24f, 40f };   // 主腕の肩(前後)
        public static readonly float[] ComboUpperArmSwing = { 40f, 36f, 28f, 48f };   // 主腕の上腕(前後)
        public static readonly float[] ComboForearmSwing = { 26f, 30f, 20f, 34f };    // 主腕の前腕(しなり)
        public static readonly float[] ComboHandSwing = { 20f, 24f, 16f, 28f };       // 主腕の手(振り切り)
        public static readonly float[] ComboArmOpenSwing = { 18f, 30f, 26f, 22f };    // 腕の開き(外→内へ巻き込む)
        public static readonly float[] ComboTorsoTwist = { 15f, 17f, 11f, 8f };       // 体の捻り(度)
        public static readonly float[] ComboTorsoPitch = { 13f, 11f, 12f, 19f };      // 体の前後倒れ(度)
        public static readonly float[] ComboHipSink = { 0.035f, 0.030f, 0.045f, 0.070f }; // 沈み込み(m、第一形態基準)
        public static readonly float[] ComboSwingFormScale = { 1.0f, 0.85f };         // 形態別振り幅倍率(巨体は控えめ)
        // ノードごとの遅延(再生位置の割合)。肩が先に振り上げ、手は遅れてついてくる。
        // ただし振り下ろし区間は遅延分だけ圧縮し、全ノードが判定(ComboHitProgress)の
        // 瞬間に振り切り位置へそろう(QA指摘: 遅延0.09では手が判定の約0.15秒後に
        // 振り切れ、判定瞬間はまだ振り上げ側に残っていた)。遅延の総量も0.09→0.06へ縮めた。
        public const float ComboDelayShoulder = 0.00f;
        public const float ComboDelayUpperArm = 0.02f;
        public const float ComboDelayForearm = 0.04f;
        public const float ComboDelayHand = 0.06f;
        public const float ComboDelayTorso = 0.015f;
        public const float ComboDelayHips = 0.00f;
        // 1段目attackの主腕が右腕かどうか(形態別)。実測: 第一形態のattackは右腕主
        // (upperArmR最大93度)、第二形態のattackは左腕主(upperArmL最大139度)で、
        // 補助回転の主腕を形態ごとにクリップへ合わせる(QA指摘の食い違い修正)。
        // 他の段(claw_swipe=左、kick/heavy_slam=両腕)は両形態とも同じ。
        public static readonly bool[] ComboAttackMainArmIsRight = { true, false };
        public const float AttackFacingLockSeconds = 0.35f; // 攻撃・スキル開始時の向き固定時間(秒)
        // コンボは判定が発生するまで向き固定を続け、判定後この時間だけ余分に保つ
        // (最終段は判定まで約0.70秒あり、固定0.35秒では判定前に切れていた。QA指摘)。
        public const float ComboFacingHoldAfterHitSeconds = 0.15f;

        // ---- 骨格相当の滑らか化（kani: かくかくする動きへの対応） ----
        // クリップ評価後の各パーツ回転へ指数平滑を掛け、疎なキーの速度の角を丸める。
        // 振り下ろし中は平滑を弱めて鈍らせない。数値が大きいほど追従が速い。
        public const float JointSmoothRate = 16f;           // 通常時(待機・歩行・溜め・戻り)
        public const float JointSmoothRateStrike = 34f;     // 振り下ろし中
        public const float SecondarySpringStiffness = 90f;  // 二次動作(頭・顎・core)のばね強さ
        public const float SecondarySpringDamping = 11f;    // 二次動作の減衰(大きいほど早く収まる)
        public const float SecondaryHeadScale = 0.45f;      // 体の捻り・倒れに対する頭の遅れ量
        public const float SecondaryJawScale = 0.30f;       // 顎の遅れ量
        public const float SecondaryCoreScale = 0.35f;      // coreの遅れ量
        public const float BreathingPitchDegrees = 0.9f;    // 待機時の微細な呼吸(度)
        public const float BreathingRate = 1.35f;           // 呼吸の速さ(rad/秒)
        public static readonly float[] WalkSwayAmplitude = { 0.016f, 0.036f }; // 歩行の左右重心移動(m、形態別)
        public static readonly float[] WalkBobExtraAmplitude = { 0.010f, 0.018f }; // 上下動の追加分(m。クリップ分と二重にしない控えめ値)
        // 歩行同期(足滑り解消、案A第1段階)。素材実測: 脚長は股関節から足裏まで、
        // walk/runの脚振りは両形態とも同じ角度・同じ周期。歩幅=4*脚長*sin(振り角)。
        // 第一形態の自然速度はwalk約1.15m/s・run約2.83m/sで移動速度(3.0/6.0、中間案)の約0.4倍、
        // 第二形態はwalk約2.72m/s・run約6.70m/sで移動速度(4.6/9.0)の約0.6〜0.74倍。
        public static readonly float[] GaitLegLength = { 0.66f, 1.56f }; // 脚長(m、形態別・実測)
        public const float GaitWalkClipSeconds = 1.20f;      // walkクリップ1周期(秒)
        public const float GaitRunClipSeconds = 0.70f;       // runクリップ1周期(秒)
        public const float GaitWalkClipSwingDegrees = 31.51f; // walkの脚振り(±度、実測)
        public const float GaitRunClipSwingDegrees = 48.70f;  // runの脚振り(±度、実測)
        public const float GaitWalkExtraSwingDegrees = 16f;   // 補助で足す脚振り(walk、合計約47.5度)
        public const float GaitRunExtraSwingDegrees = 10f;    // 補助で足す脚振り(run、合計約58.7度)
        public const float GaitMaxPlaybackScale = 1.60f;      // 歩行再生速度の上限倍率(脚が回転して見えない範囲)
        public const float GaitWalkArmExtraDegrees = 6f;      // 歩行時の腕振り補助(walk、上腕)
        public const float GaitRunArmExtraDegrees = 5f;       // 歩行時の腕振り補助(run、上腕)
        public const float GaitForearmExtraDegrees = 4f;      // 前腕の遅れ振り補助(度)
        public const float LandingSquashMin = 0.78f;        // 着地潰れの下限(落下速度で決まる)
        public const float LandingSquashPerSpeed = 0.016f;  // 落下速度1m/sあたりの潰れ量
        public const float SquashSpringStiffness = 120f;    // 潰れ・伸びの跳ね返りばね
        public const float SquashSpringDamping = 10f;       // 同・減衰
        public const float JumpStretchScale = 1.09f;        // ジャンプ開始時の伸び
        public const float TurnSmoothTime = 0.14f;          // 方向転換の向き追従の滑らかさ(秒)
        public const float AttackFacingSmoothTime = 0.07f;  // 攻撃時にカメラ方向へ向く滑らかさ(秒。判定はカメラ方向で固定)
        public const float OneShotCrossFadeSeconds = 0.12f; // 一回再生同士(コンボ段間等)の重ね合わせ時間(秒)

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
        public const float VenomNovaBeamSeconds = 0.46f;   // ビーム表示時間(秒)。重々しさのため0.38→0.46(判定は発射瞬間のまま)
        public const float VenomNovaBombDamage = 12f;      // 爆発のダメージ（1体につき1回まで）
        public static readonly int[] VenomNovaBombCount = { 5, 8 }; // 胞子爆弾の数（形態別）
        public const float VenomNovaBombRadius = 2.3f;     // 爆発半径(m、第一形態基準)
        public const float VenomNovaBombSpread = 5.5f;     // 爆弾の散らばり半径(m、第一形態基準)
        public const float VenomNovaBombFlightSeconds = 0.75f; // 爆弾の飛行時間の目安(秒)
        public const float VenomNovaCooldownSeconds = 14f; // 再使用待ち(秒、目玉らしく長め)
        public const float VenomNovaChargePlaybackSpeed = 1.70f; // beam_charge再生速度
        public const float VenomNovaThrowPlaybackSpeed = 1.60f;  // throw再生速度
        public const float VenomNovaEffectSeconds = 0.65f; // リング演出の時間(秒)
        public const int VenomNovaParticleCount = 64;      // 胞子粒子の数（爆発1回あたり、軽量化で90→64。粒を大きくして見た目維持）
        // ビーム粒子は総数を増やさず配分を見直す(閃光24→16、着弾32→24、螺旋36を新設)。
        // 溜めの集光粒子も毎フレーム2個から総数18個へ抑え、発射まわり合計は従来以下にする。
        public const int VenomNovaBeamParticleCount = 16;  // ビーム発射口の閃光粒子
        public const int VenomNovaImpactParticleCount = 24; // ビーム着弾の火花粒子
        public const int VenomNovaSpiralParticleCount = 36; // ビーム周囲を螺旋に巻く粒子
        public const int VenomNovaChargeParticleCount = 18; // 溜め中に発射口へ集まる粒子(総数)
        // ビームの層構造(半径m、形態別)。芯は白熱、内側は濃紫で旧グロー半径とほぼ同等、
        // 外側は薄い紫のハロー。判定の回廊半幅は従来どおり
        // VenomNovaBeamRadius×VenomNovaBeamCorridorScale+TargetBodyRadius で変えない
        // (濃く見える内側までが当たり幅の目安、ハローは薄くしてずれを抑える)。
        public static readonly float[] VenomNovaBeamCoreRadius = { 0.30f, 0.55f };   // 芯(旧0.22/0.42から太く)
        public static readonly float[] VenomNovaBeamInnerRadius = { 0.60f, 1.02f };  // 内側(旧グロー0.53/1.01相当)
        public static readonly float[] VenomNovaBeamOuterRadius = { 0.95f, 1.50f };  // 外側ハロー(薄い)
        public const float VenomNovaBeamBurstScale = 1.35f;  // 発射直後の膨らみ倍率
        public const float VenomNovaBeamConvergeScale = 0.82f; // 収束後の太さ倍率
        public const float VenomNovaChargeLightIntensity = 55f;  // 溜め中の集光ライト強度(上限)
        public const float VenomNovaBeamLightIntensity = 140f;   // 発射時の点光源強度(旧90)
        public const float VenomNovaBeamLightRange = 22f;        // 同・届く距離(m、旧16)
        public const float VenomNovaLightDecayPerSecond = 260f;  // 点光源の減衰/秒(旧320、余韻を長く)
        public const float VenomNovaFireShake = 0.09f;       // 発射時のカメラ揺れ(旧0.05)
        public const float VenomNovaExplosionShake = 0.045f; // 胞子爆発のカメラ揺れ(旧0.035)
        public const float VenomNovaRecoilPitchDegrees = 10f; // 発射反動の体のけぞり(度)
        public const float VenomNovaRecoilArmDegrees = 24f;   // 発射反動の腕の跳ね上がり(度)
        public const float VenomNovaRecoilSeconds = 0.45f;    // 反動の収まる時間(秒)
        public const float VenomNovaChargeArmDegrees = 26f;   // 溜め中の腕の引き上げ(度)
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
        // jumpクリップ(0.90秒)の再生速度。滞空時間（第一形態約0.61秒/第二形態約0.90秒）と
        // hips頂点（クリップ0.5秒地点）が物理の頂点に重なるよう形態別に合わせる。
        public static readonly float[] JumpPlaybackSpeed = { 1.55f, 1.05f };
        public const float RoarPlaybackSpeed = 1.35f;       // 変身roarの再生速度（演出0.9秒に寄せる）

        // ---- 主人公マテリアルの濃さ（色が薄く見える対策） ----
        public const float HeroSaturationScale = 1.18f;     // 彩度の倍率
        public const float HeroValueScale = 0.92f;          // 明度の倍率

        // ---- 描画の上限（実機FPS188で重いとの感想を受け軽量化。見た目維持が前提） ----
        public const float CameraFarClip = 700f;            // カメラの描画距離上限(m)。外海900m四方は水平線として残る
        public const float ShadowDistanceCap = 120f;        // 影距離の上限(m)。軽量化で180→120（島の見渡しでは遠景の影が薄れる程度）
        public const int ShadowCascadeCap = 2;              // 影カスケード数の上限（URPアセット側へ適用）
        public const int MainLightShadowResolutionCap = 2048; // 主光源の影解像度上限
        public const int AdditionalLightShadowResolutionCap = 1024; // 追加光源の影解像度上限
        public const int MsaaCap = 2;                       // MSAAの上限倍率。軽量化で4→2（輪郭のギザギザは実機確認）
        public const int DustMaxParticles = 96;             // 足元土煙のパーティクル上限。軽量化で160→96
        // ポストプロセス等の自動段階落とし（FPSが落ちたときだけ。188fpsの通常時は発動しない）
        public const float AutoQualityDropFps = 50f;        // これ未満が続いたら1段階落とす
        public const float AutoQualityRecoverFps = 90f;     // これ超が続いたら1段階戻す（ヒステリシス）
        public const float AutoQualityDropSeconds = 3f;     // 落とすまでの持続時間(秒)
        public const float AutoQualityRecoverSeconds = 10f; // 戻すまでの持続時間(秒)
        public const float ReducedRenderScale = 0.85f;      // 最終段階での描画解像度倍率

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
