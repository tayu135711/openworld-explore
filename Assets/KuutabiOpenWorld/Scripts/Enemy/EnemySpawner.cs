using System.Collections.Generic;
using UnityEngine;
using KuutabiOpenWorld.World;

namespace KuutabiOpenWorld.Enemy
{
    /// <summary>
    /// 敵の配置と、地形制約の判定（ENEMY-DESIGN.md 第一弾）。
    /// 配置は手置き座標リストを正とし、実行時にも条件を検証する。
    /// 地形が変わって条件を満たさなくなった場合は、近傍で条件を満たす場所を探す。
    /// </summary>
    public static class EnemySpawner
    {
        // 配置地点（x,z）。コンテンツ担当の地形制約を満たすことを
        // tools/world_preview.py の地形計算で静的に確認済み:
        //   (-30,-40) 高さ8.43 傾斜5.9度 小道距離17.9
        //   ( 30,-46) 高さ6.83 傾斜5.1度 小道距離13.8
        //   (-56,  4) 高さ8.65 傾斜1.3度 小道距離14.2
        //   ( 20, 14) 高さ8.72 傾斜7.2度 小道距離28.2
        //   (-26, 44) 高さ12.38 傾斜3.7度 小道距離16.7
        //   ( 34, 54) 高さ9.97 傾斜1.2度 小道距離4.2
        private static readonly Vector2[] HomePositions =
        {
            new Vector2(-30f, -40f),
            new Vector2(30f, -46f),
            new Vector2(-56f, 4f),
            new Vector2(20f, 14f),
            new Vector2(-26f, 44f),
            new Vector2(34f, 54f),
        };

        private static readonly List<EnemyController> Enemies = new List<EnemyController>();

        /// <summary>
        /// 配置済みの敵一覧。主人公の攻撃当たり判定（フロント担当）が
        /// 前方範囲の敵を探すときに使う。
        /// </summary>
        public static IReadOnlyList<EnemyController> All
        {
            get { return Enemies; }
        }

        /// <summary>敵を配置する。Bootstrap から一度だけ呼ぶ。</summary>
        public static void SpawnAll(Transform parent, Transform player)
        {
            Enemies.Clear();
            int count = Mathf.Min(KuutabiConfig.EnemyCount, HomePositions.Length);
            var random = new System.Random(KuutabiConfig.WorldSeed + 777);

            for (int i = 0; i < count; i++)
            {
                Vector2 home = ResolveHomePosition(HomePositions[i]);
                float scale = Mathf.Lerp(
                    KuutabiConfig.EnemyScaleMin,
                    KuutabiConfig.EnemyScaleMax,
                    (float)random.NextDouble());
                Color tint = i % 2 == 0
                    ? KuutabiConfig.EnemyTintA
                    : KuutabiConfig.EnemyTintB;

                var go = new GameObject("[Kuutabi] Enemy" + (i + 1));
                go.transform.SetParent(parent, false);
                var enemy = go.AddComponent<EnemyController>();
                enemy.Init(
                    new Vector3(home.x, 0f, home.y),
                    tint,
                    scale,
                    player,
                    KuutabiConfig.WorldSeed + i * 101);
                Enemies.Add(enemy);
            }

            Debug.Log("[Kuutabi] 敵を" + Enemies.Count + "体配置しました。");
        }

        /// <summary>
        /// 配置・徘徊目標として使える場所か（コンテンツ担当の地形制約）。
        /// 安全地帯・池と滝・アーチ入口・遺跡内部・小道の真上・急傾斜・深水を避ける。
        /// </summary>
        public static bool IsPlacementValid(float x, float z)
        {
            float height = IslandTerrain.HeightAt(x, z);
            if (height < 1.0f) return false; // 海・浅瀬・砂浜の低い所
            if (height < KuutabiConfig.DeepWaterHeight) return false;
            // SlopeAt は勾配（tan）なので 35度 ≒ 0.70
            if (IslandTerrain.SlopeAt(x, z) > 0.65f) return false;
            if (IslandTerrain.PathDistanceAt(x, z) < 3.5f) return false; // 小道の真上
            if (Distance(x, z, 0f, -96f) < 30f) return false;   // 開始地点の安全地帯
            if (Distance(x, z, 56f, 8f) < 18f) return false;    // 池（半径14＋余白）
            if (Distance(x, z, 70f, 28f) < 10f) return false;   // 滝の上
            if (Distance(x, z, 61f, 13f) < 10f) return false;   // 滝の下
            if (Distance(x, z, -44f, -52f) < 10f) return false; // 低いアーチの入口
            if (Distance(x, z, 0f, 84f) < 18f) return false;    // 遺跡内部・巨木の根元
            if (Distance(x, z, 26f, -124f) < 12f) return false; // 沖の小岩
            if (Mathf.Sqrt(x * x + z * z) > 95f) return false;  // 島の内陸に限る
            return true;
        }

        /// <summary>
        /// 敵が移動で入ってよい場所か（追跡・ノックバック用）。
        /// 配置より緩いが、深水・池・安全地帯・遺跡内部などへは入らない。
        /// 進入可否の正は DeepWaterHeight（-1.4）。
        /// </summary>
        public static bool IsMovementValid(float x, float z)
        {
            float height = IslandTerrain.HeightAt(x, z);
            if (height < KuutabiConfig.DeepWaterHeight) return false;
            if (height < KuutabiConfig.EnemyMinGroundHeight) return false; // 海・浅瀬へ入らない
            if (IslandTerrain.SlopeAt(x, z) > 1.0f) return false; // 45度超の崖
            if (Distance(x, z, 0f, -96f) < 30f) return false;   // 開始地点の安全地帯
            if (Distance(x, z, 56f, 8f) < 15f) return false;    // 池
            if (Distance(x, z, 70f, 28f) < 7f) return false;    // 滝の上
            if (Distance(x, z, 61f, 13f) < 7f) return false;    // 滝の下
            if (Distance(x, z, -44f, -52f) < 6f) return false;  // アーチ入口
            if (Distance(x, z, 0f, 84f) < 12f) return false;    // 遺跡内部
            return true;
        }

        /// <summary>
        /// 手置き座標が条件を満たせばそのまま使い、満たさなければ
        /// 決定的に近傍を探索して条件を満たす場所へ寄せる。
        /// </summary>
        private static Vector2 ResolveHomePosition(Vector2 desired)
        {
            if (IsPlacementValid(desired.x, desired.y)) return desired;

            for (int ring = 1; ring <= 8; ring++)
            {
                float radius = ring * 3f;
                for (int step = 0; step < 16; step++)
                {
                    float angle = step / 16f * Mathf.PI * 2f;
                    float x = desired.x + Mathf.Cos(angle) * radius;
                    float z = desired.y + Mathf.Sin(angle) * radius;
                    if (IsPlacementValid(x, z)) return new Vector2(x, z);
                }
            }

            Debug.LogWarning("[Kuutabi] 敵の配置条件を満たす場所が近傍に無いため、手置き座標を使います: " + desired);
            return desired;
        }

        private static float Distance(float x, float z, float otherX, float otherZ)
        {
            float dx = x - otherX;
            float dz = z - otherZ;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }
    }
}
