using UnityEngine;

namespace KuutabiOpenWorld.World
{
    /// <summary>世界生成の結果。統合側（主人公の配置・境界判定）が使う情報。</summary>
    public class WorldBuildResult
    {
        /// <summary>生成した世界のルート。</summary>
        public GameObject Root;

        /// <summary>開始地点（南の浜）。yは地形の高さ。</summary>
        public Vector3 SpawnPosition;

        /// <summary>開始時の向き（度）。北の目印を向く。</summary>
        public float SpawnYawDegrees;

        /// <summary>北の高台の目印（輪状遺跡の中心）。yは地形の高さ。</summary>
        public Vector3 LandmarkPosition;

        /// <summary>東の池の中心と水面の高さ。池の底は地形関数が正。</summary>
        public Vector3 PondCenter;
        public float PondWaterY;

        /// <summary>島の境界半径の目安。実際の深水判定は KuutabiConfig.DeepWaterHeight。</summary>
        public float BoundaryRadius;

        public float SeaLevel;
    }
}
