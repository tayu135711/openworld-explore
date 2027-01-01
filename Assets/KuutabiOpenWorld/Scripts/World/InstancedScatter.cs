using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace KuutabiOpenWorld.World
{
    /// <summary>
    /// 木・岩・草などをGPUインスタンシングで描く。GameObjectを大量に置かないための部品。
    /// 軽量化: インスタンスを空間チャンク（WorldTuning.ScatterChunkSize）に分け、
    /// カメラ距離でチャンクごと描画を間引く。影は近距離チャンクのみ。
    /// 可視判定は数フレームに1回、距離の二乗比較で行い、毎フレームの確保はしない。
    /// 樹冠などの揺れは、見えているチャンクの行列だけを小さくずらして表現する。
    /// </summary>
    public class InstancedScatter : MonoBehaviour
    {
        private class Batch
        {
            public Mesh Mesh;
            public Material Material;
            public Matrix4x4[] Matrices;
            public Matrix4x4[] BaseMatrices; // 揺れる場合のみ保持
            public bool CastShadow;
            public Vector3 Center;
            public float Radius;
            public float DrawDistance;
            public float ShadowDistance;
            public float SwayAmplitude;
            public Mesh FarMesh;      // 遠景LOD用（nullなら常時Mesh）
            public float LodDistance;
            public bool Visible = true;
            public bool ShadowVisible = true;
            public bool UseFarMesh;
            public bool SwayVisible = true;
        }

        private readonly List<Batch> _batches = new List<Batch>();
        private Camera _camera;
        private int _frame;

        /// <summary>
        /// バッチを追加する。drawDistance / shadowDistance はチャンク中心までの距離(m)。
        /// swayAmplitude が正なら、行列の位置を時間で小さくずらして揺らす。
        /// </summary>
        public void AddBatch(
            Mesh mesh, Material material, List<Matrix4x4> matrices, bool castShadow,
            float drawDistance = 240f, float shadowDistance = 60f, float swayAmplitude = 0f,
            float chunkSize = 0f, Mesh farMesh = null, float lodDistance = 0f)
        {
            if (mesh == null || material == null || matrices == null || matrices.Count == 0) return;
            // インスタンス全体が島に広がるため、Unity側のカリングで消えないよう境界を大きく取る
            // （実際の間引きはチャンク単位でこちらが行う）
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 600f);
            if (farMesh != null) farMesh.bounds = mesh.bounds;

            // 空間チャンクへ振り分ける（キー: セル座標を1つのlongへ）
            // 描画距離の長い種類は大きなチャンクで描画回数を減らす
            float cell = Mathf.Max(chunkSize > 0f ? chunkSize : WorldTuning.ScatterChunkSize, 4f);
            var chunks = new Dictionary<long, List<Matrix4x4>>();
            foreach (var matrix in matrices)
            {
                var pos = matrix.GetPosition();
                long key = ChunkKey(
                    Mathf.FloorToInt(pos.x / cell), Mathf.FloorToInt(pos.z / cell));
                if (!chunks.TryGetValue(key, out var list))
                {
                    list = new List<Matrix4x4>();
                    chunks[key] = list;
                }
                list.Add(matrix);
            }

            foreach (var chunk in chunks.Values)
            {
                // チャンクの中心と半径（カリング判定用）
                var center = Vector3.zero;
                foreach (var matrix in chunk) center += matrix.GetPosition();
                center /= chunk.Count;
                float radius = 0f;
                foreach (var matrix in chunk)
                {
                    float d = Vector3.Distance(center, matrix.GetPosition());
                    if (d > radius) radius = d;
                }
                radius += 6f; // メッシュ自体の大きさの余裕

                // DrawMeshInstanced の上限ごとにあらかじめ分けておく
                for (int start = 0; start < chunk.Count; start += 1023)
                {
                    int count = Mathf.Min(1023, chunk.Count - start);
                    var slice = new Matrix4x4[count];
                    chunk.CopyTo(start, slice, 0, count);
                    _batches.Add(new Batch
                    {
                        Mesh = mesh,
                        Material = material,
                        Matrices = slice,
                        BaseMatrices = swayAmplitude > 0f ? (Matrix4x4[])slice.Clone() : null,
                        CastShadow = castShadow,
                        Center = center,
                        Radius = radius,
                        DrawDistance = drawDistance,
                        ShadowDistance = shadowDistance,
                        SwayAmplitude = swayAmplitude,
                        FarMesh = farMesh,
                        LodDistance = lodDistance,
                    });
                }
            }
        }

        private static long ChunkKey(int ix, int iz)
        {
            return ((long)(ix + 512) << 32) | (uint)(iz + 512);
        }

        private void Update()
        {
            _frame++;
            // 可視判定は10フレームに1回。カメラが無ければ全部描く（生成直後の保険）。
            if (_frame % 10 == 1)
            {
                if (_camera == null) _camera = Camera.main;
                if (_camera != null) UpdateVisibility(_camera.transform.position);
            }

            float time = Time.time;
            for (int i = 0; i < _batches.Count; i++)
            {
                var batch = _batches[i];
                if (!batch.Visible) continue;
                // 揺れは近距離のみ・2フレームに1回へ間引く（CPU負荷対策）
                if (batch.SwayAmplitude > 0f && batch.SwayVisible && ((_frame + i) & 1) == 0)
                {
                    ApplySway(batch, time);
                }
                var shadowMode = batch.CastShadow && batch.ShadowVisible
                    ? ShadowCastingMode.On
                    : ShadowCastingMode.Off;
                var mesh = batch.UseFarMesh && batch.FarMesh != null ? batch.FarMesh : batch.Mesh;
                Graphics.DrawMeshInstanced(
                    mesh, 0, batch.Material, batch.Matrices, batch.Matrices.Length, null,
                    shadowMode, true, 0, null, LightProbeUsage.Off);
            }
        }

        private void UpdateVisibility(Vector3 cameraPos)
        {
            foreach (var batch in _batches)
            {
                float dx = batch.Center.x - cameraPos.x;
                float dz = batch.Center.z - cameraPos.z;
                float distSq = dx * dx + dz * dz;
                float drawLimit = batch.DrawDistance + batch.Radius;
                batch.Visible = distSq <= drawLimit * drawLimit;
                float shadowLimit = batch.ShadowDistance + batch.Radius;
                batch.ShadowVisible = distSq <= shadowLimit * shadowLimit;
                float swayLimit = WorldTuning.SwayDistance + batch.Radius;
                batch.SwayVisible = distSq <= swayLimit * swayLimit;
                batch.UseFarMesh = batch.FarMesh != null && batch.LodDistance > 0f
                                   && distSq > batch.LodDistance * batch.LodDistance;
            }
        }

        // 樹冠の揺れ: 基準行列から位置だけを小さくずらす（確保なし）。
        // 位相は位置から決めるので、隣同士が同じ動きにならない。
        private static void ApplySway(Batch batch, float time)
        {
            var baseMatrices = batch.BaseMatrices;
            var matrices = batch.Matrices;
            float amp = batch.SwayAmplitude;
            for (int i = 0; i < matrices.Length; i++)
            {
                var m = baseMatrices[i];
                float phase = m.m03 * 0.31f + m.m23 * 0.27f;
                float gust = 0.65f + 0.35f * Mathf.Sin(time * 0.45f + m.m03 * 0.03f + m.m23 * 0.021f);
                float sway = (Mathf.Sin(time * 1.35f + phase)
                              + Mathf.Sin(time * 2.6f + phase * 1.7f) * 0.35f) * amp * gust;
                m.m03 += sway;
                m.m23 += sway * 0.55f;
                m.m13 += Mathf.Sin(time * 1.1f + phase) * amp * 0.25f;
                matrices[i] = m;
            }
        }
    }
}
