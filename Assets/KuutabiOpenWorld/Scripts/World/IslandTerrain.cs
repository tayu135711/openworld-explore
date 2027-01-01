using System.Collections.Generic;
using UnityEngine;

namespace KuutabiOpenWorld.World
{
    /// <summary>
    /// 島の高さ関数とTerrain生成。配置・開始地点・カメラ・海の判定はすべて HeightAt を正とする。
    /// ゾーン構成: 南の浜（開始地点）／中央の草原／西の森／東の崖と滝・池／北の高台と目印。
    /// 周回する小道と中央を横切る枝道があり、両形態で歩いて通れる勾配に平坦化してある。
    /// 定数と式は tools/world_preview.py と共有する。変えたら両方を合わせること。
    /// </summary>
    public static class IslandTerrain
    {
        private const float IslandBaseRadius = 112f;

        // 小道の制御点（周回路は閉じ、枝道は開く）
        private static readonly Vector2[] PathLoop =
        {
            new Vector2(0f, -96f), new Vector2(22f, -74f), new Vector2(44f, -50f),
            new Vector2(54f, -22f), new Vector2(48f, 6f), new Vector2(50f, 36f),
            new Vector2(34f, 60f), new Vector2(12f, 74f), new Vector2(-14f, 72f),
            new Vector2(-40f, 54f), new Vector2(-62f, 30f), new Vector2(-70f, 0f),
            new Vector2(-54f, -38f), new Vector2(-28f, -68f),
        };
        private static readonly Vector2[] PathChord =
        {
            new Vector2(54f, -22f), new Vector2(28f, -24f), new Vector2(2f, -14f),
            new Vector2(-26f, 2f), new Vector2(-50f, 18f), new Vector2(-62f, 30f),
        };

        // 小道サンプル点・高さ・セグメントの空間グリッド（初回アクセス時に構築）
        private static Vector2[] _pathPoints;
        private static float[] _pathHeights;
        private static int[] _segA;
        private static int[] _segB;
        private static Dictionary<long, List<int>> _segGrid;
        private const float GridCell = 16f;
        private const float PathInfluence = 12f; // これより遠い小道は地形に影響しない

        /// <summary>ワールド座標(x,z)での地面の高さ(m)。海面は0。</summary>
        public static float HeightAt(float x, float z)
        {
            float h = BaseHeight(x, z);
            float d = PathDistanceAt(x, z, out float pathHeight);
            float w = SmoothStep(10f, 4f, d) * 0.88f;
            return h * (1f - w) + pathHeight * w;
        }

        /// <summary>HeightAt の別名（接地・配置用）。</summary>
        public static float Sample(float x, float z)
        {
            return HeightAt(x, z);
        }

        /// <summary>小道までの距離(m)。影響範囲の外では PathInfluence より大きい値を返す。</summary>
        public static float PathDistanceAt(float x, float z)
        {
            return PathDistanceAt(x, z, out _);
        }

        public static float PathDistanceAt(float x, float z, out float pathHeight)
        {
            EnsurePath();
            pathHeight = 0f;
            long key = GridKey(Mathf.FloorToInt(x / GridCell), Mathf.FloorToInt(z / GridCell));
            if (!_segGrid.TryGetValue(key, out var segs))
            {
                return PathInfluence + 1f;
            }
            float bestD2 = float.MaxValue;
            var p = new Vector2(x, z);
            foreach (int s in segs)
            {
                var a = _pathPoints[_segA[s]];
                var b = _pathPoints[_segB[s]];
                var ab = b - a;
                float denom = Mathf.Max(Vector2.Dot(ab, ab), 0.000001f);
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / denom);
                var closest = a + ab * t;
                float d2 = (p - closest).sqrMagnitude;
                if (d2 < bestD2)
                {
                    bestD2 = d2;
                    pathHeight = Mathf.Lerp(_pathHeights[_segA[s]], _pathHeights[_segB[s]], t);
                }
            }
            return Mathf.Sqrt(bestD2);
        }

        /// <summary>傾斜の強さ（0=平ら）。配置判定に使う。</summary>
        public static float SlopeAt(float x, float z)
        {
            const float e = 1.5f;
            float dx = HeightAt(x + e, z) - HeightAt(x - e, z);
            float dz = HeightAt(x, z + e) - HeightAt(x, z - e);
            return Mathf.Sqrt(dx * dx + dz * dz) / (2f * e);
        }

        /// <summary>小道の平坦化を除いた地形高さ。</summary>
        private static float BaseHeight(float x, float z)
        {
            float r = Mathf.Sqrt(x * x + z * z);
            float theta = Mathf.Atan2(z, x);
            float shoreR = IslandBaseRadius
                           + 13f * Mathf.Sin(3f * theta + 1.3f)
                           + 7f * Mathf.Sin(5f * theta - 0.7f)
                           + 4f * Mathf.Sin(8f * theta + 2.0f);
            float t = Mathf.Min(r / shoreR, 1.4f);
            float h = 7.5f * (1f - Mathf.Pow(t, 3f)) - 4.5f * Mathf.Pow(t, 6f);
            float land = SmoothStep(1.05f, 0.75f, t);

            // ゾーンの丘
            h += land * (11f * Gauss(x, z, 0f, 84f, 30f)      // 北の高台（目印）
                         + 7f * Gauss(x, z, 66f, 30f, 26f)    // 東の崖台地
                         + 2.5f * Gauss(x, z, -58f, 16f, 36f) // 西の森の丘
                         + 2f * Gauss(x, z, -4f, -6f, 44f));  // 中央の緩い丘

            // 東の崖の段差（西から登れて東は急に落ちる）
            float cliff = 1f / (1f + Mathf.Exp(-(x - 54f) / 3.5f));
            h += land * 3f * cliff * Gauss(x, z, 66f, 30f, 34f);

            // 池の窪み（滝の落ち口）
            h -= 10f * Gauss(x, z, WorldTuning.PondCenter.x, WorldTuning.PondCenter.y, 16f);

            // 中央草原と南の浜は緩やかに均す
            float meadowW = 0.45f * Gauss(x, z, 0f, -18f, 34f);
            h = h * (1f - meadowW) + 5.2f * meadowW;
            float beachW = 0.7f * Gauss(x, z, 0f, -96f, 26f);
            h = h * (1f - beachW) + 0.9f * beachW;

            // 沖の小岩へ続く浅い砂州（任意の発見場所。深水判定より浅く保つ）
            float barD = DistanceToSegment(x, z, 12f, -106f, 26f, -124f);
            float barW = SmoothStep(9f, 3f, barD) * 0.97f;
            h = h * (1f - barW) + (-0.7f) * barW;

            // 起伏ノイズ（陸だけ、海底は弱く）
            float noise = 1.5f * ValueNoise(x, z, 46f)
                          + 0.7f * ValueNoise(x + 131f, z - 57f, 19f)
                          + 0.3f * ValueNoise(x - 71f, z + 93f, 8f);
            h += noise * (0.25f + 0.75f * land) * SmoothStep(0.2f, 2.5f, h);

            // 海底が際限なく沈まないよう柔らかく止める
            if (h < -7.5f) h = Mathf.Max(-7.5f + (h + 7.5f) * 0.12f, -7.9f);
            return h;
        }

        private static float Gauss(float x, float z, float cx, float cz, float sigma)
        {
            float dx = x - cx;
            float dz = z - cz;
            return Mathf.Exp(-(dx * dx + dz * dz) / (2f * sigma * sigma));
        }

        private static float SmoothStep(float edge0, float edge1, float v)
        {
            float t = Mathf.Clamp01((v - edge0) / (edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        private static float DistanceToSegment(float x, float z, float ax, float az, float bx, float bz)
        {
            float abx = bx - ax;
            float abz = bz - az;
            float t = Mathf.Clamp01(((x - ax) * abx + (z - az) * abz) / (abx * abx + abz * abz));
            float dx = x - (ax + abx * t);
            float dz = z - (az + abz * t);
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        // 決定的な値ノイズ（整数ハッシュ。world_preview.py と同一）
        private static float Hash2(int ix, int iz)
        {
            unchecked
            {
                uint h = (uint)ix * 374761393u + (uint)iz * 668265263u;
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFu) / 65535f;
            }
        }

        private static float ValueNoise(float x, float z, float cell)
        {
            float gx = x / cell;
            float gz = z / cell;
            int ix = Mathf.FloorToInt(gx);
            int iz = Mathf.FloorToInt(gz);
            float fx = gx - ix;
            float fz = gz - iz;
            float ux = fx * fx * fx * (fx * (fx * 6f - 15f) + 10f);
            float uz = fz * fz * fz * (fz * (fz * 6f - 15f) + 10f);
            float a = Hash2(ix, iz);
            float b = Hash2(ix + 1, iz);
            float c = Hash2(ix, iz + 1);
            float d = Hash2(ix + 1, iz + 1);
            return (a + (b - a) * ux + (c - a) * uz + (a - b - c + d) * ux * uz) * 2f - 1f;
        }

        // ---- 小道の構築 ----

        private static void EnsurePath()
        {
            if (_pathPoints != null) return;
            var loop = CatmullRom(PathLoop, true);
            var chord = CatmullRom(PathChord, false);
            var loopH = SmoothedPathHeights(loop, true);
            var chordH = SmoothedPathHeights(chord, false);

            _pathPoints = new Vector2[loop.Count + chord.Count];
            _pathHeights = new float[_pathPoints.Length];
            loop.CopyTo(_pathPoints, 0);
            chord.CopyTo(_pathPoints, loop.Count);
            loopH.CopyTo(_pathHeights, 0);
            chordH.CopyTo(_pathHeights, loop.Count);

            var segA = new List<int>();
            var segB = new List<int>();
            for (int i = 0; i < loop.Count; i++)
            {
                segA.Add(i);
                segB.Add((i + 1) % loop.Count);
            }
            for (int i = 0; i < chord.Count - 1; i++)
            {
                segA.Add(loop.Count + i);
                segB.Add(loop.Count + i + 1);
            }
            _segA = segA.ToArray();
            _segB = segB.ToArray();

            _segGrid = new Dictionary<long, List<int>>();
            for (int s = 0; s < _segA.Length; s++)
            {
                var a = _pathPoints[_segA[s]];
                var b = _pathPoints[_segB[s]];
                int minIx = Mathf.FloorToInt((Mathf.Min(a.x, b.x) - PathInfluence) / GridCell);
                int maxIx = Mathf.FloorToInt((Mathf.Max(a.x, b.x) + PathInfluence) / GridCell);
                int minIz = Mathf.FloorToInt((Mathf.Min(a.y, b.y) - PathInfluence) / GridCell);
                int maxIz = Mathf.FloorToInt((Mathf.Max(a.y, b.y) + PathInfluence) / GridCell);
                for (int ix = minIx; ix <= maxIx; ix++)
                {
                    for (int iz = minIz; iz <= maxIz; iz++)
                    {
                        long key = GridKey(ix, iz);
                        if (!_segGrid.TryGetValue(key, out var list))
                        {
                            list = new List<int>();
                            _segGrid[key] = list;
                        }
                        list.Add(s);
                    }
                }
            }
        }

        private static long GridKey(int ix, int iz)
        {
            return ((long)(ix + 512) << 32) | (uint)(iz + 512);
        }

        private static List<Vector2> CatmullRom(Vector2[] points, bool closed)
        {
            var samples = new List<Vector2>();
            int n = points.Length;
            int segCount = closed ? n : n - 1;
            for (int i = 0; i < segCount; i++)
            {
                var p0 = closed ? points[(i - 1 + n) % n] : points[Mathf.Max(i - 1, 0)];
                var p1 = points[i % n];
                var p2 = closed ? points[(i + 1) % n] : points[Mathf.Min(i + 1, n - 1)];
                var p3 = closed ? points[(i + 2) % n] : points[Mathf.Min(i + 2, n - 1)];
                int div = Mathf.Max(2, (int)(Vector2.Distance(p1, p2) / 3f));
                for (int j = 0; j < div; j++)
                {
                    float u = j / (float)div;
                    float u2 = u * u;
                    float u3 = u2 * u;
                    samples.Add(0.5f * (2f * p1
                                        + (-p0 + p2) * u
                                        + (2f * p0 - 5f * p1 + 4f * p2 - p3) * u2
                                        + (-p0 + 3f * p1 - 3f * p2 + p3) * u3));
                }
            }
            if (!closed) samples.Add(points[n - 1]);
            return samples;
        }

        private static float[] SmoothedPathHeights(List<Vector2> samples, bool closed)
        {
            int n = samples.Count;
            var hs = new float[n];
            for (int i = 0; i < n; i++) hs[i] = BaseHeight(samples[i].x, samples[i].y);
            float weightSum = 1f;
            for (int k = 1; k <= 6; k++) weightSum += 2f * (1f - k / 7f);
            for (int pass = 0; pass < 3; pass++)
            {
                var acc = (float[])hs.Clone();
                for (int k = 1; k <= 6; k++)
                {
                    float w = 1f - k / 7f;
                    for (int i = 0; i < n; i++)
                    {
                        int prev = closed ? (i - k + n * 2) % n : Mathf.Max(i - k, 0);
                        int next = closed ? (i + k) % n : Mathf.Min(i + k, n - 1);
                        acc[i] += w * (hs[prev] + hs[next]);
                    }
                }
                for (int i = 0; i < n; i++) hs[i] = acc[i] / weightSum;
            }
            return hs;
        }

        // ---- Terrain生成 ----

        public static GameObject BuildTerrain(Transform parent)
        {
            float size = KuutabiConfig.TerrainSize;
            float heightRange = KuutabiConfig.TerrainMaxHeight - KuutabiConfig.TerrainMinHeight;

            var data = new TerrainData();
            data.heightmapResolution = 513;
            data.alphamapResolution = 512;
            data.size = new Vector3(size, heightRange, size);

            int res = data.heightmapResolution;
            var heights = new float[res, res];
            for (int iz = 0; iz < res; iz++)
            {
                for (int ix = 0; ix < res; ix++)
                {
                    float x = (ix / (float)(res - 1) - 0.5f) * size;
                    float z = (iz / (float)(res - 1) - 0.5f) * size;
                    float h = HeightAt(x, z);
                    heights[iz, ix] = Mathf.Clamp01((h - KuutabiConfig.TerrainMinHeight) / heightRange);
                }
            }
            data.SetHeights(0, 0, heights);

            // 層: 0砂 1草 2岩 3小道 4乾いた草地 5森の地面
            // 共通色（KuutabiConfig）を土台に、彩度を落とした世界側の色で上書きする
            data.terrainLayers = new[]
            {
                MakeLayer(new Color(0.92f, 0.83f, 0.62f), 18f, 0),
                MakeLayer(new Color(0.42f, 0.66f, 0.33f), 13f, 1),
                MakeLayer(new Color(0.55f, 0.54f, 0.55f), 12f, 2),
                MakeLayer(WorldTuning.PathColor, 9f, 3),
                MakeLayer(new Color(0.62f, 0.66f, 0.38f), 15f, 4),
                // 開放化: 森を薄くした分、森の地面が広く見えるため明るくする
                MakeLayer(new Color(0.41f, 0.56f, 0.34f), 12f, 5),
            };

            int alphaRes = data.alphamapResolution;
            var splat = new float[alphaRes, alphaRes, 6];
            for (int iz = 0; iz < alphaRes; iz++)
            {
                for (int ix = 0; ix < alphaRes; ix++)
                {
                    float x = (ix / (float)(alphaRes - 1) - 0.5f) * size;
                    float z = (iz / (float)(alphaRes - 1) - 0.5f) * size;
                    // 高さと傾斜は計算済みの高さグリッドから取る（生成時間の短縮）
                    float h = heights[iz, ix] * heightRange + KuutabiConfig.TerrainMinHeight;
                    float cell = size / (res - 1);
                    float dhx = (heights[iz, Mathf.Min(ix + 1, res - 1)]
                                 - heights[iz, Mathf.Max(ix - 1, 0)]) * heightRange;
                    float dhz = (heights[Mathf.Min(iz + 1, res - 1), ix]
                                 - heights[Mathf.Max(iz - 1, 0), ix]) * heightRange;
                    float slope = Mathf.Sqrt(dhx * dhx + dhz * dhz) / (2f * cell);
                    float pathD = PathDistanceAt(x, z);

                    // 砂浜。波打ち際（hが0付近）は濡れた砂として岩層の暗い色を薄く混ぜる
                    float sand = 1f - SmoothStep(1.5f, 3.2f, h);
                    float wet = (1f - SmoothStep(0.25f, 1.1f, h)) * SmoothStep(-1.6f, -0.2f, h);
                    float rock = SmoothStep(0.45f, 0.85f, slope);
                    // 小道は縁を広くぼかす
                    float path = (1f - SmoothStep(1.5f, 3.6f, pathD)) * SmoothStep(0.4f, 1.2f, h);
                    float grass = Mathf.Clamp01(1f - sand - rock - path);
                    // ゾーン色: 中央・南の乾いた草地パッチ、西の森の暗い地面、北の青緑
                    float dryPatch = Mathf.Clamp01(ValueNoise(x + 300f, z - 200f, 52f) * 0.5f + 0.5f);
                    float dryZone = Gauss(x, z, 0f, -30f, 62f);
                    float dry = grass * Mathf.Clamp01((dryPatch - 0.42f) * 1.6f) * (0.25f + 0.55f * dryZone);
                    // 開放化: 森の地面の塗り分けを狭く薄くし、草原の色へ寄せる
                    float forest = grass * Gauss(x, z, -58f, 16f, 34f) * 0.48f;
                    float north = grass * Gauss(x, z, 0f, 72f, 42f) * 0.35f;
                    forest = Mathf.Clamp01(forest + north);
                    grass = Mathf.Clamp01(grass - dry - forest);
                    rock += wet * 0.38f;
                    sand *= 1f - wet * 0.38f;
                    float sum = sand + grass + rock + path + dry + forest;
                    if (sum <= 0.0001f) { grass = 1f; sum = 1f; }
                    splat[iz, ix, 0] = sand / sum;
                    splat[iz, ix, 1] = grass / sum;
                    splat[iz, ix, 2] = rock / sum;
                    splat[iz, ix, 3] = path / sum;
                    splat[iz, ix, 4] = dry / sum;
                    splat[iz, ix, 5] = forest / sum;
                }
            }
            data.SetAlphamaps(0, 0, splat);

            var go = Terrain.CreateTerrainGameObject(data);
            go.name = "[Kuutabi] Island";
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(-size * 0.5f, KuutabiConfig.TerrainMinHeight, -size * 0.5f);

            var terrain = go.GetComponent<Terrain>();
            terrain.drawInstanced = true;
            terrain.drawTreesAndFoliage = false; // 植生はInstancedScatter側で描く
            // 軽量化第二弾: 近景の形は保ちつつ遠方の分割と塗り分けを粗くする
            terrain.heightmapPixelError = WorldTuning.TerrainPixelError;
            terrain.basemapDistance = WorldTuning.TerrainBasemapDistance;
            terrain.castShadows = false; // 地形自体の影描画を止める（崖の自己影は落ち影等で補う）
            var terrainShader = Shader.Find("Universal Render Pipeline/Terrain/Lit");
            if (terrainShader != null)
            {
                terrain.materialTemplate = new Material(terrainShader);
            }
            return go;
        }

        private static TerrainLayer MakeLayer(Color baseColor, float tileSize, int pattern)
        {
            var layer = new TerrainLayer();
            layer.diffuseTexture = MakeNoiseTexture(baseColor, pattern);
            layer.tileSize = new Vector2(tileSize, tileSize);
            layer.smoothness = 0.05f;
            return layer;
        }

        // 手続きテクスチャ（外部素材なし）。
        // pattern: 0砂 1草 2岩 3小道 4乾いた草地 5森の地面
        // 多重スケールのノイズ＋斑点＋色相の揺れで単色の平たさを消す。
        private static Texture2D MakeNoiseTexture(Color baseColor, int pattern)
        {
            const int size = 256;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            var pixels = new Color[size * size];
            // 色相の揺れ先（層ごとに少し違う色へ寄せる）
            Color tint;
            switch (pattern)
            {
                case 1: tint = new Color(0.55f, 0.72f, 0.30f); break;  // 草→黄緑
                case 4: tint = new Color(0.78f, 0.72f, 0.42f); break;  // 乾いた草→麦色
                case 5: tint = new Color(0.36f, 0.50f, 0.30f); break;  // 森→明るい緑（開放化）
                case 2: tint = new Color(0.62f, 0.58f, 0.52f); break;  // 岩→温かい灰
                case 3: tint = new Color(0.88f, 0.76f, 0.55f); break;  // 小道→明るい土
                default: tint = new Color(0.97f, 0.90f, 0.72f); break; // 砂→白寄り
            }
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float large = ValueNoise(x * 0.55f + pattern * 131f, y * 0.55f, 34f) * 0.5f + 0.5f;
                    float mid = ValueNoise(x * 1.7f, y * 1.7f + pattern * 57f, 13f) * 0.5f + 0.5f;
                    float fine = Hash2(x + pattern * 977, y - pattern * 613);
                    float shade;
                    float tintMix;
                    switch (pattern)
                    {
                        case 1: // 草: 葉の斑点と土の露出
                            shade = 0.76f + large * 0.30f + mid * 0.16f
                                    + (fine > 0.88f ? 0.18f : fine < 0.06f ? -0.16f : 0f);
                            tintMix = large * 0.55f;
                            break;
                        case 4: // 乾いた草地: 麦色のパッチ
                            shade = 0.80f + large * 0.26f + mid * 0.14f
                                    + (fine > 0.90f ? 0.14f : 0f);
                            tintMix = 0.25f + large * 0.55f;
                            break;
                        case 5: // 森の地面: 落ち葉の斑点
                            shade = 0.72f + large * 0.28f + mid * 0.16f
                                    + (fine > 0.93f ? 0.22f : fine < 0.08f ? -0.14f : 0f);
                            tintMix = mid * 0.5f;
                            break;
                        case 2: // 岩: 横の層と亀裂
                            shade = 0.74f + large * 0.24f + mid * 0.14f
                                    + Mathf.Sin(y * 0.42f + large * 5f) * 0.09f
                                    + (fine < 0.05f ? -0.20f : 0f);
                            tintMix = large * 0.45f;
                            break;
                        case 3: // 小道: 小石と踏み跡
                            shade = 0.82f + large * 0.20f + mid * 0.14f
                                    + (fine > 0.90f ? 0.24f : fine < 0.07f ? -0.18f : 0f);
                            tintMix = mid * 0.4f;
                            break;
                        default: // 砂: 風紋
                            shade = 0.90f + large * 0.14f
                                    + Mathf.Sin(x * 0.30f + y * 0.12f + large * 3f) * 0.035f;
                            tintMix = large * 0.35f;
                            break;
                    }
                    var col = Color.Lerp(baseColor, tint, Mathf.Clamp01(tintMix));
                    pixels[y * size + x] = new Color(
                        Mathf.Clamp01(col.r * shade),
                        Mathf.Clamp01(col.g * shade),
                        Mathf.Clamp01(col.b * shade),
                        1f);
                }
            }
            tex.SetPixels(pixels);
            tex.Apply();
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.filterMode = FilterMode.Bilinear;
            tex.anisoLevel = 4;
            return tex;
        }
    }
}
