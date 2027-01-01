using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace KuutabiOpenWorld.World
{
    /// <summary>
    /// 木・岩・草をGPUインスタンシングで描く。GameObjectを大量に置かないための部品。
    /// </summary>
    public class InstancedScatter : MonoBehaviour
    {
        private class Batch
        {
            public Mesh Mesh;
            public Material Material;
            public Matrix4x4[] Matrices;
            public bool CastShadow;
        }

        private readonly List<Batch> _batches = new List<Batch>();

        public void AddBatch(Mesh mesh, Material material, List<Matrix4x4> matrices, bool castShadow)
        {
            if (mesh == null || material == null || matrices == null || matrices.Count == 0) return;
            // インスタンス全体が島に広がるため、カリングで消えないよう境界を大きく取る
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 600f);
            // DrawMeshInstanced の上限ごとにあらかじめ分けておく（毎フレームの確保を避ける）
            for (int start = 0; start < matrices.Count; start += 1023)
            {
                int count = Mathf.Min(1023, matrices.Count - start);
                var slice = new Matrix4x4[count];
                matrices.CopyTo(start, slice, 0, count);
                _batches.Add(new Batch
                {
                    Mesh = mesh,
                    Material = material,
                    Matrices = slice,
                    CastShadow = castShadow,
                });
            }
        }

        private void Update()
        {
            foreach (var batch in _batches)
            {
                Graphics.DrawMeshInstanced(
                    batch.Mesh, 0, batch.Material, batch.Matrices, batch.Matrices.Length, null,
                    batch.CastShadow ? ShadowCastingMode.On : ShadowCastingMode.Off,
                    true, 0, null, LightProbeUsage.Off);
            }
        }
    }
}
