using System.Collections.Generic;
using UnityEngine;

namespace KuutabiOpenWorld.World
{
    /// <summary>手続き生成メッシュの部品集。外部素材は使わない。面ごとに法線が立つローポリ形状。</summary>
    public static class ProceduralMesh
    {
        private class Builder
        {
            public readonly List<Vector3> Vertices = new List<Vector3>();
            public readonly List<Vector2> Uvs = new List<Vector2>();
            public readonly List<Color> Colors = new List<Color>();
            public readonly List<int> Triangles = new List<int>();

            public void Tri(Vector3 a, Vector3 b, Vector3 c)
            {
                Tri(a, b, c, Vector2.zero, Vector2.zero, Vector2.zero,
                    Color.white, Color.white, Color.white);
            }

            public void Tri(Vector3 a, Vector3 b, Vector3 c,
                            Vector2 uvA, Vector2 uvB, Vector2 uvC,
                            Color colA, Color colB, Color colC)
            {
                int i = Vertices.Count;
                Vertices.Add(a);
                Vertices.Add(b);
                Vertices.Add(c);
                Uvs.Add(uvA);
                Uvs.Add(uvB);
                Uvs.Add(uvC);
                Colors.Add(colA);
                Colors.Add(colB);
                Colors.Add(colC);
                Triangles.Add(i);
                Triangles.Add(i + 1);
                Triangles.Add(i + 2);
            }

            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                Tri(a, b, c);
                Tri(a, c, d);
            }

            public Mesh ToMesh(string name)
            {
                var mesh = new Mesh { name = name };
                mesh.SetVertices(Vertices);
                mesh.SetUVs(0, Uvs);
                mesh.SetColors(Colors);
                mesh.SetTriangles(Triangles, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                return mesh;
            }
        }

        /// <summary>円柱（幹・柱用）。底面中心が原点。</summary>
        public static Mesh Cylinder(float radiusBottom, float radiusTop, float height, int segments)
        {
            var b = new Builder();
            for (int i = 0; i < segments; i++)
            {
                float a0 = i / (float)segments * Mathf.PI * 2f;
                float a1 = (i + 1) / (float)segments * Mathf.PI * 2f;
                var p00 = new Vector3(Mathf.Cos(a0) * radiusBottom, 0f, Mathf.Sin(a0) * radiusBottom);
                var p01 = new Vector3(Mathf.Cos(a1) * radiusBottom, 0f, Mathf.Sin(a1) * radiusBottom);
                var p10 = new Vector3(Mathf.Cos(a0) * radiusTop, height, Mathf.Sin(a0) * radiusTop);
                var p11 = new Vector3(Mathf.Cos(a1) * radiusTop, height, Mathf.Sin(a1) * radiusTop);
                b.Quad(p00, p01, p11, p10);
                b.Tri(new Vector3(0f, height, 0f), p10, p11);
            }
            return b.ToMesh("KuutabiCylinder");
        }

        /// <summary>低ポリ球（樹冠・雲用）。中心が原点。lon/latを下げると遠景LOD用になる。</summary>
        public static Mesh Blob(float radius, float flattenY, int seed, int lon = 8, int lat = 5)
        {
            var b = new Builder();
            var rng = new System.Random(seed);
            var points = new Vector3[lat + 1, lon];
            for (int j = 0; j <= lat; j++)
            {
                float phi = j / (float)lat * Mathf.PI;
                for (int i = 0; i < lon; i++)
                {
                    float theta = i / (float)lon * Mathf.PI * 2f;
                    float jitter = 0.88f + (float)rng.NextDouble() * 0.24f;
                    float r = radius * jitter;
                    points[j, i] = new Vector3(
                        Mathf.Sin(phi) * Mathf.Cos(theta) * r,
                        Mathf.Cos(phi) * r * flattenY,
                        Mathf.Sin(phi) * Mathf.Sin(theta) * r);
                }
            }
            // 頂点色で上下の明暗を持たせる（上面は明るく、下面は暗く）。
            // Litマテリアルでも色が乗る環境では樹冠の立体感になり、
            // 乗らない環境でも害はない。
            for (int j = 0; j < lat; j++)
            {
                for (int i = 0; i < lon; i++)
                {
                    int next = (i + 1) % lon;
                    float topShade = 1.12f - j / (float)lat * 0.42f;
                    float bottomShade = 1.12f - (j + 1) / (float)lat * 0.42f;
                    var topCol = new Color(topShade, topShade, topShade);
                    var bottomCol = new Color(bottomShade, bottomShade, bottomShade);
                    b.Tri(points[j, i], points[j, next], points[j + 1, next],
                        Vector2.zero, Vector2.zero, Vector2.zero, topCol, topCol, bottomCol);
                    b.Tri(points[j, i], points[j + 1, next], points[j + 1, i],
                        Vector2.zero, Vector2.zero, Vector2.zero, topCol, bottomCol, bottomCol);
                }
            }
            return b.ToMesh("KuutabiBlob");
        }

        /// <summary>岩（ゆがんだ多面体）。中心が原点、底は少し埋まる想定。</summary>
        public static Mesh Rock(float radius, int seed, int lon = 8, int lat = 5)
        {
            return Blob(radius, 0.72f, seed, lon, lat);
        }

        /// <summary>草の束（細い三角形を数枚）。底面中心が原点。</summary>
        public static Mesh GrassTuft(float height, int seed, int blades = 5)
        {
            var b = new Builder();
            var rng = new System.Random(seed);
            for (int i = 0; i < blades; i++)
            {
                float angle = i / (float)blades * Mathf.PI * 2f + (float)rng.NextDouble() * 0.6f;
                var dir = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                var side = new Vector3(-dir.z, 0f, dir.x) * 0.075f;
                float lean = 0.12f + (float)rng.NextDouble() * 0.16f;
                float h = height * (0.8f + (float)rng.NextDouble() * 0.45f);
                var baseCenter = dir * 0.05f;
                var tip = baseCenter + dir * lean + Vector3.up * h;
                var rootCol = new Color(0.42f, 0.52f, 0.42f);
                var tipCol = new Color(1.22f, 1.28f, 0.98f);
                b.Tri(baseCenter - side, baseCenter + side, tip,
                    new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 1f),
                    rootCol, rootCol, tipCol);
                b.Tri(baseCenter + side, baseCenter - side, tip,
                    new Vector2(1f, 0f), new Vector2(0f, 0f), new Vector2(0.5f, 1f),
                    rootCol, rootCol, tipCol); // 裏面
            }
            return b.ToMesh("KuutabiGrassTuft");
        }

        /// <summary>四角柱（立石用）。底面中心が原点、上へ細くなる。</summary>
        public static Mesh StandingStone(float width, float depth, float height, float taper)
        {
            var b = new Builder();
            float w = width * 0.5f;
            float d = depth * 0.5f;
            float wt = w * taper;
            float dt = d * taper;
            var b0 = new Vector3(-w, 0f, -d);
            var b1 = new Vector3(w, 0f, -d);
            var b2 = new Vector3(w, 0f, d);
            var b3 = new Vector3(-w, 0f, d);
            var t0 = new Vector3(-wt, height, -dt);
            var t1 = new Vector3(wt, height, -dt);
            var t2 = new Vector3(wt, height, dt);
            var t3 = new Vector3(-wt, height, dt);
            b.Quad(b0, b1, t1, t0);
            b.Quad(b1, b2, t2, t1);
            b.Quad(b2, b3, t3, t2);
            b.Quad(b3, b0, t0, t3);
            b.Quad(t0, t1, t2, t3);
            return b.ToMesh("KuutabiStandingStone");
        }

        /// <summary>円錐（針葉樹の樹冠・キノコの傘用）。底面中心が原点。</summary>
        public static Mesh Cone(float radius, float height, int segments, int seed)
        {
            var b = new Builder();
            var rng = new System.Random(seed);
            var apex = new Vector3(0f, height, 0f);
            for (int i = 0; i < segments; i++)
            {
                float a0 = i / (float)segments * Mathf.PI * 2f;
                float a1 = (i + 1) / (float)segments * Mathf.PI * 2f;
                float j0 = 0.9f + (float)rng.NextDouble() * 0.2f;
                float j1 = 0.9f + (float)rng.NextDouble() * 0.2f;
                var p0 = new Vector3(Mathf.Cos(a0) * radius * j0, 0f, Mathf.Sin(a0) * radius * j0);
                var p1 = new Vector3(Mathf.Cos(a1) * radius * j1, 0f, Mathf.Sin(a1) * radius * j1);
                b.Tri(p0, p1, apex);
                b.Tri(p1, p0, Vector3.zero);
            }
            return b.ToMesh("KuutabiCone");
        }

        /// <summary>水平な円盤（池・泡・台座用）。中心が原点、UVは円形に張る。</summary>
        public static Mesh Disc(float radius, int segments)
        {
            var b = new Builder();
            for (int i = 0; i < segments; i++)
            {
                float a0 = i / (float)segments * Mathf.PI * 2f;
                float a1 = (i + 1) / (float)segments * Mathf.PI * 2f;
                var p0 = new Vector3(Mathf.Cos(a0) * radius, 0f, Mathf.Sin(a0) * radius);
                var p1 = new Vector3(Mathf.Cos(a1) * radius, 0f, Mathf.Sin(a1) * radius);
                b.Tri(Vector3.zero, p1, p0,
                    new Vector2(0.5f, 0.5f),
                    new Vector2(0.5f + Mathf.Cos(a1) * 0.5f, 0.5f + Mathf.Sin(a1) * 0.5f),
                    new Vector2(0.5f + Mathf.Cos(a0) * 0.5f, 0.5f + Mathf.Sin(a0) * 0.5f),
                    Color.white, Color.white, Color.white);
            }
            return b.ToMesh("KuutabiDisc");
        }

        /// <summary>結晶（細長い八面体）。底が原点。</summary>
        public static Mesh Crystal(float radius, float height)
        {
            var b = new Builder();
            var top = new Vector3(0f, height, 0f);
            var mid = new Vector3(0f, height * 0.32f, 0f);
            const int sides = 6;
            for (int i = 0; i < sides; i++)
            {
                float a0 = i / (float)sides * Mathf.PI * 2f;
                float a1 = (i + 1) / (float)sides * Mathf.PI * 2f;
                var p0 = mid + new Vector3(Mathf.Cos(a0) * radius, 0f, Mathf.Sin(a0) * radius);
                var p1 = mid + new Vector3(Mathf.Cos(a1) * radius, 0f, Mathf.Sin(a1) * radius);
                b.Tri(p0, p1, top);
                b.Tri(p1, p0, Vector3.zero);
            }
            return b.ToMesh("KuutabiCrystal");
        }

        /// <summary>花の束（茎の三角形＋先端の小さな菱形）。底面中心が原点。</summary>
        public static Mesh FlowerTuft(float height, int seed)
        {
            var b = new Builder();
            var rng = new System.Random(seed);
            const int stems = 4;
            for (int i = 0; i < stems; i++)
            {
                float angle = i / (float)stems * Mathf.PI * 2f + (float)rng.NextDouble() * 0.8f;
                var dir = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                var side = new Vector3(-dir.z, 0f, dir.x);
                float h = height * (0.8f + (float)rng.NextDouble() * 0.4f);
                var baseCenter = dir * 0.04f;
                var head = baseCenter + dir * 0.08f + Vector3.up * h;
                var stemCol = new Color(0.45f, 0.62f, 0.45f);
                b.Tri(baseCenter - side * 0.02f, baseCenter + side * 0.02f, head,
                    new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 1f),
                    stemCol, stemCol, Color.white);
                float r = 0.13f;
                b.Tri(head - side * r, head + side * r, head + Vector3.up * r,
                    Vector2.zero, Vector2.zero, Vector2.zero,
                    Color.white, Color.white, Color.white);
                b.Tri(head + side * r, head - side * r, head + Vector3.up * r,
                    Vector2.zero, Vector2.zero, Vector2.zero,
                    Color.white, Color.white, Color.white);
            }
            return b.ToMesh("KuutabiFlowerTuft");
        }
    }
}
