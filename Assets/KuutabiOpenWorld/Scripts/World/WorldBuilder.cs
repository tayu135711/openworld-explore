using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace KuutabiOpenWorld.World
{
    /// <summary>
    /// 島・海・空・光・植生・目印を決定的（固定シード）に生成する。コンテンツ担当の所有範囲。
    /// 共通数値は KuutabiConfig、世界側の定数は WorldTuning、地形の形は IslandTerrain が正。
    /// 同じ親へ再実行しても二重生成しない（既存の生成物を消して作り直す）。
    /// </summary>
    public static class WorldBuilder
    {
        public static void Build(Transform parent)
        {
            BuildWithResult(parent, KuutabiConfig.WorldSeed);
        }

        public static WorldBuildResult BuildWithResult(Transform parent, int seed)
        {
            ClearChildren(parent);
            var root = new GameObject("[Kuutabi] IslandWorld");
            root.transform.SetParent(parent, false);
            var rng = new System.Random(seed);

            BuildSkyAndLight(root.transform);
            IslandTerrain.BuildTerrain(root.transform);
            BuildSea(root.transform);
            BuildPondAndWaterfall(root.transform);
            BuildVegetation(root.transform, rng);
            BuildLandmark(root.transform);
            BuildDiscoveries(root.transform, rng);
            BuildDistantIslands(root.transform);
            BuildClouds(root.transform, rng);
            BuildParticles(root.transform);

            var spawn = KuutabiConfig.SpawnPosition;
            var landmark = KuutabiConfig.LandmarkPosition;
            return new WorldBuildResult
            {
                Root = root,
                SpawnPosition = new Vector3(spawn.x, IslandTerrain.HeightAt(spawn.x, spawn.z), spawn.z),
                SpawnYawDegrees = 0f, // 北（+Z）の目印を向く
                LandmarkPosition = new Vector3(
                    landmark.x, IslandTerrain.HeightAt(landmark.x, landmark.z), landmark.z),
                PondCenter = new Vector3(
                    WorldTuning.PondCenter.x, WorldTuning.PondWaterY, WorldTuning.PondCenter.y),
                PondWaterY = WorldTuning.PondWaterY,
                BoundaryRadius = WorldTuning.BoundaryRadius,
                SeaLevel = KuutabiConfig.SeaLevel,
            };
        }

        private static void ClearChildren(Transform parent)
        {
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                var child = parent.GetChild(i).gameObject;
                if (Application.isPlaying) Object.Destroy(child);
                else Object.DestroyImmediate(child);
            }
        }

        // ---- 空と光 ----

        private static void BuildSkyAndLight(Transform parent)
        {
            var skyMat = MaterialUtil.Custom("Kuutabi/SkyGradient");
            if (skyMat != null)
            {
                skyMat.SetColor("_TopColor", KuutabiConfig.SkyTop);
                skyMat.SetColor("_HorizonColor", KuutabiConfig.SkyHorizon);
                skyMat.SetColor("_BottomColor", KuutabiConfig.SeaDeep);
                var sunDir = Quaternion.Euler(
                    WorldTuning.SunPitchDegrees, WorldTuning.SunYawDegrees, 0f) * Vector3.forward;
                skyMat.SetVector("_SunDirection", new Vector4(-sunDir.x, -sunDir.y, -sunDir.z, 0f));
                skyMat.SetColor("_SunColor", KuutabiConfig.SunColor);
                skyMat.SetColor("_CloudShadowColor", WorldTuning.CloudShadowColor);
                skyMat.SetColor("_HazeColor",
                    Color.Lerp(KuutabiConfig.SkyHorizon, KuutabiConfig.FogColor, 0.55f));
                RenderSettings.skybox = skyMat;
            }

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = KuutabiConfig.FogColor;
            RenderSettings.fogStartDistance = WorldTuning.FogStartDistance;
            RenderSettings.fogEndDistance = WorldTuning.FogEndDistance;

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.58f, 0.72f, 0.92f);
            RenderSettings.ambientEquatorColor = new Color(0.70f, 0.80f, 0.68f);
            RenderSettings.ambientGroundColor = new Color(0.46f, 0.48f, 0.36f);
            RenderSettings.ambientIntensity = 1f;

            // 既存シーンの太陽と二重にならないよう、既存の平行光源は消す
            foreach (var light in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (light.type == LightType.Directional) light.enabled = false;
            }

            var sunGo = new GameObject("[Kuutabi] Sun");
            sunGo.transform.SetParent(parent, false);
            sunGo.transform.rotation = Quaternion.Euler(
                WorldTuning.SunPitchDegrees, WorldTuning.SunYawDegrees, 0f);
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = KuutabiConfig.SunColor;
            sun.intensity = WorldTuning.SunIntensity;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = WorldTuning.SunShadowStrength;
            sun.shadowBias = 0.05f;
            sun.shadowNormalBias = 0.6f;
            // 影距離は上限としてだけ効かせる（フロント側の上限調整と競合しない。
            // カスケード等の描画設定はフロント側が持つためここでは上書きしない）
            float currentShadow = QualitySettings.shadowDistance;
            QualitySettings.shadowDistance = currentShadow > 0f
                ? Mathf.Min(currentShadow, WorldTuning.ShadowDistance)
                : WorldTuning.ShadowDistance;
        }

        // ---- 海・池・滝 ----

        private static Material WaterMaterial()
        {
            var mat = MaterialUtil.Custom("Kuutabi/Water");
            if (mat == null)
            {
                return MaterialUtil.Unlit(KuutabiConfig.SeaDeep, transparent: true);
            }
            mat.SetColor("_ShallowColor", KuutabiConfig.SeaShallow);
            mat.SetColor("_DeepColor", KuutabiConfig.SeaDeep);
            mat.SetColor("_SkyColor",
                Color.Lerp(KuutabiConfig.SkyHorizon, KuutabiConfig.SkyTop, 0.35f));
            var sunDir = Quaternion.Euler(
                WorldTuning.SunPitchDegrees, WorldTuning.SunYawDegrees, 0f) * Vector3.forward;
            mat.SetVector("_SunDirection", new Vector4(-sunDir.x, -sunDir.y, -sunDir.z, 0f));
            return mat;
        }

        private static void BuildSea(Transform parent)
        {
            var waterMat = WaterMaterial();

            // 内側の海: 頂点色に浅さ(r)と泡(g)を焼き込む。深度テクスチャに依存しない。
            const float innerSize = 360f;
            int seg = WorldTuning.SeaSegments; // 軽量化: 泡の解像度を保ちつつ頂点を減らす
            var vertices = new List<Vector3>();
            var colors = new List<Color>();
            var triangles = new List<int>();
            for (int iz = 0; iz <= seg; iz++)
            {
                for (int ix = 0; ix <= seg; ix++)
                {
                    float x = (ix / (float)seg - 0.5f) * innerSize;
                    float z = (iz / (float)seg - 0.5f) * innerSize;
                    vertices.Add(new Vector3(x, KuutabiConfig.SeaLevel, z));
                    float depth = KuutabiConfig.SeaLevel - IslandTerrain.HeightAt(x, z);
                    float shallow = Mathf.Clamp01(1f - depth / 5f);
                    float foam = Mathf.Clamp01(1f - Mathf.Abs(depth - 0.15f) / 0.55f);
                    colors.Add(new Color(shallow, foam, 0f, 1f));
                }
            }
            for (int iz = 0; iz < seg; iz++)
            {
                for (int ix = 0; ix < seg; ix++)
                {
                    int a = iz * (seg + 1) + ix;
                    int b = a + 1;
                    int c = a + seg + 1;
                    int d = c + 1;
                    triangles.Add(a); triangles.Add(c); triangles.Add(b);
                    triangles.Add(b); triangles.Add(c); triangles.Add(d);
                }
            }
            var seaMesh = new Mesh { name = "KuutabiSeaInner" };
            seaMesh.indexFormat = IndexFormat.UInt32;
            seaMesh.SetVertices(vertices);
            seaMesh.SetColors(colors);
            seaMesh.SetTriangles(triangles, 0);
            seaMesh.RecalculateNormals();
            seaMesh.RecalculateBounds();
            AddMesh(parent, "[Kuutabi] Sea", seaMesh, waterMat,
                Vector3.zero, Quaternion.identity, Vector3.one, castShadow: false);

            // 外側の海: 深い色の大きな板で地平線までつなぐ
            var outerMesh = new Mesh { name = "KuutabiSeaOuter" };
            const float outer = 900f;
            outerMesh.SetVertices(new[]
            {
                new Vector3(-outer, -0.05f, -outer), new Vector3(outer, -0.05f, -outer),
                new Vector3(-outer, -0.05f, outer), new Vector3(outer, -0.05f, outer),
            });
            outerMesh.SetColors(new[]
            {
                new Color(0f, 0f, 0f), new Color(0f, 0f, 0f),
                new Color(0f, 0f, 0f), new Color(0f, 0f, 0f),
            });
            outerMesh.SetTriangles(new[] { 0, 2, 1, 1, 2, 3 }, 0);
            outerMesh.RecalculateNormals();
            outerMesh.RecalculateBounds();
            AddMesh(parent, "[Kuutabi] SeaOuter", outerMesh, waterMat,
                Vector3.zero, Quaternion.identity, Vector3.one, castShadow: false);
        }

        private static void BuildPondAndWaterfall(Transform parent)
        {
            var waterMat = WaterMaterial();
            var center = WorldTuning.PondCenter;

            // 池の水面（同心円リング。縁で泡が立つよう頂点色を付ける）
            var pondMesh = BuildRingDisc(WorldTuning.PondRadius, 48);
            AddMesh(parent, "[Kuutabi] Pond", pondMesh, waterMat,
                new Vector3(center.x, WorldTuning.PondWaterY, center.y),
                Quaternion.identity, Vector3.one, castShadow: false);

            // 滝: 崖の上から池の縁へ落ちる帯
            var top = WorldTuning.WaterfallTop;
            var basePoint = WorldTuning.WaterfallBase;
            float topY = IslandTerrain.HeightAt(top.x, top.y) + 0.2f;
            var fallMesh = BuildWaterfallRibbon(
                new Vector3(top.x, topY, top.y),
                new Vector3(basePoint.x, WorldTuning.PondWaterY, basePoint.y),
                width: 5f, segments: 24);
            var fallMat = MaterialUtil.Custom("Kuutabi/Waterfall")
                          ?? MaterialUtil.Unlit(new Color(0.75f, 0.92f, 1f, 0.55f), transparent: true);
            AddMesh(parent, "[Kuutabi] Waterfall", fallMesh, fallMat,
                Vector3.zero, Quaternion.identity, Vector3.one, castShadow: false);

            // 落ち口の泡
            var foamMat = MaterialUtil.Unlit(new Color(1f, 1f, 1f, 0.5f), transparent: true);
            AddMesh(parent, "[Kuutabi] WaterfallFoam", ProceduralMesh.Disc(4.5f, 32), foamMat,
                new Vector3(basePoint.x, WorldTuning.PondWaterY + 0.06f, basePoint.y),
                Quaternion.identity, Vector3.one, castShadow: false);

            // 池の飛び石（任意。跳んで渡れる発見場所）
            var rockMesh = ProceduralMesh.Rock(1f, KuutabiConfig.WorldSeed + 41);
            var rockMat = MaterialUtil.Lit(KuutabiConfig.RockColor);
            var stoneFrom = new Vector2(46f, 3f);
            var stoneTo = new Vector2(66f, 13f);
            for (int i = 0; i < 5; i++)
            {
                float t = i / 4f;
                var p = Vector2.Lerp(stoneFrom, stoneTo, t);
                var pos = new Vector3(p.x, WorldTuning.PondWaterY + 0.05f, p.y);
                var stone = AddMesh(parent, "[Kuutabi] SteppingStone", rockMesh, rockMat,
                    pos, Quaternion.Euler(0f, i * 47f, 0f),
                    new Vector3(1.25f, 0.55f, 1.25f), castShadow: true);
                var collider = stone.AddComponent<BoxCollider>();
                collider.size = new Vector3(1.9f, 0.5f, 1.9f);
                collider.center = new Vector3(0f, 0.15f, 0f);
            }
        }

        private static Mesh BuildRingDisc(float radius, int segments)
        {
            var vertices = new List<Vector3> { Vector3.zero };
            var colors = new List<Color> { new Color(0.55f, 0f, 0f, 1f) };
            var triangles = new List<int>();
            float[] ringRadius = { 0.45f, 0.78f, 1f };
            float[] ringShallow = { 0.55f, 0.8f, 1f };
            float[] ringFoam = { 0f, 0.15f, 0.9f };
            foreach (float rr in ringRadius)
            {
                for (int i = 0; i < segments; i++)
                {
                    float a = i / (float)segments * Mathf.PI * 2f;
                    vertices.Add(new Vector3(Mathf.Cos(a) * radius * rr, 0f, Mathf.Sin(a) * radius * rr));
                }
            }
            for (int ring = 0; ring < ringRadius.Length; ring++)
            {
                for (int i = 0; i < segments; i++)
                {
                    colors.Add(new Color(ringShallow[ring], ringFoam[ring], 0f, 1f));
                }
            }
            for (int i = 0; i < segments; i++)
            {
                int next = (i + 1) % segments;
                triangles.Add(0);
                triangles.Add(1 + next);
                triangles.Add(1 + i);
            }
            for (int ring = 0; ring < ringRadius.Length - 1; ring++)
            {
                int inner = 1 + ring * segments;
                int outer = inner + segments;
                for (int i = 0; i < segments; i++)
                {
                    int next = (i + 1) % segments;
                    triangles.Add(inner + i);
                    triangles.Add(outer + next);
                    triangles.Add(outer + i);
                    triangles.Add(inner + i);
                    triangles.Add(inner + next);
                    triangles.Add(outer + next);
                }
            }
            var mesh = new Mesh { name = "KuutabiPond" };
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildWaterfallRibbon(Vector3 top, Vector3 bottom, float width, int segments)
        {
            var vertices = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();
            var dir = (bottom - top);
            dir.y = 0f;
            var side = Vector3.Cross(Vector3.up, dir.normalized).normalized * (width * 0.5f);
            for (int i = 0; i <= segments; i++)
            {
                float t = i / (float)segments;
                // 上は崖に沿って緩く、下は放物線で池へ落ちる
                var pos = Vector3.Lerp(top, bottom, t);
                pos.y = Mathf.Lerp(top.y, bottom.y, t * t * 0.65f + t * 0.35f);
                float w = 1f - t * 0.25f;
                vertices.Add(pos - side * w);
                vertices.Add(pos + side * w);
                uvs.Add(new Vector2(0f, t));
                uvs.Add(new Vector2(1f, t));
                if (i < segments)
                {
                    int a = i * 2;
                    triangles.Add(a); triangles.Add(a + 2); triangles.Add(a + 1);
                    triangles.Add(a + 1); triangles.Add(a + 2); triangles.Add(a + 3);
                }
            }
            var mesh = new Mesh { name = "KuutabiWaterfall" };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        // ---- 植生と配置 ----

        private struct Zone
        {
            public Vector2 Center;
            public float Radius;
            public float Weight;
            public int Kind; // 0草原 1森 2北 3東 4南
        }

        // 開放化: 森（Kind=1）の配分を 0.34→0.19 へ落とし、草原・北・東・南へ寄せた。
        // 総数は WorldTuning.TreeDensityScale で間引く（Core の TreeCount は変えない）。
        private static readonly Zone[] TreeZones =
        {
            new Zone { Center = new Vector2(-58f, 16f), Radius = 42f, Weight = 0.19f, Kind = 1 },
            new Zone { Center = new Vector2(-6f, -16f), Radius = 52f, Weight = 0.29f, Kind = 0 },
            new Zone { Center = new Vector2(0f, 66f), Radius = 40f, Weight = 0.20f, Kind = 2 },
            new Zone { Center = new Vector2(64f, 26f), Radius = 36f, Weight = 0.17f, Kind = 3 },
            new Zone { Center = new Vector2(6f, -72f), Radius = 36f, Weight = 0.15f, Kind = 4 },
        };

        private static void BuildVegetation(Transform parent, System.Random rng)
        {
            var scatterGo = new GameObject("[Kuutabi] Vegetation");
            scatterGo.transform.SetParent(parent, false);
            var scatter = scatterGo.AddComponent<InstancedScatter>();
            var collidersGo = new GameObject("[Kuutabi] VegetationColliders");
            collidersGo.transform.SetParent(parent, false);

            var groundShadows = new List<Matrix4x4>();
            BuildTrees(scatter, collidersGo.transform, rng, groundShadows);
            BuildRocks(scatter, collidersGo.transform, rng, groundShadows);
            BuildBushes(scatter, rng, groundShadows);
            BuildGrassAndFlowers(scatter, rng);
            BuildMushrooms(scatter, rng);
            BuildGroundShadows(scatter, groundShadows);
        }

        private static void BuildTrees(InstancedScatter scatter, Transform colliders, System.Random rng,
            List<Matrix4x4> groundShadows)
        {
            var trunkMesh = ProceduralMesh.Cylinder(0.24f, 0.13f, 2.8f, 7);
            var tallTrunkMesh = ProceduralMesh.Cylinder(0.18f, 0.10f, 4.6f, 7);
            var canopyMesh = ProceduralMesh.Blob(1.9f, 0.82f, KuutabiConfig.WorldSeed + 11);
            var canopyFarMesh = ProceduralMesh.Blob(
                1.9f, 0.82f, KuutabiConfig.WorldSeed + 11, lon: 6, lat: 3); // 遠景LOD
            var pineMesh = ProceduralMesh.Cone(1.7f, 3.2f, 8, KuutabiConfig.WorldSeed + 13);
            var pineFarMesh = ProceduralMesh.Cone(1.7f, 3.2f, 6, KuutabiConfig.WorldSeed + 13);

            var trunkMatrices = new List<Matrix4x4>();
            var tallTrunkMatrices = new List<Matrix4x4>();
            var canopyMatrices = new List<Matrix4x4>[WorldTuning.CanopyPalette.Length];
            for (int i = 0; i < canopyMatrices.Length; i++) canopyMatrices[i] = new List<Matrix4x4>();
            var canopyShadeMatrices = new List<Matrix4x4>(); // 樹冠下面の暗い層
            var canopyLightMatrices = new List<Matrix4x4>(); // 樹冠上面の明るい層
            var pineMatrices = new List<Matrix4x4>();
            var pineDarkMatrices = new List<Matrix4x4>();

            // 開放化: Core の TreeCount は変えず、密度係数で総数を間引く。
            // ゾーンごとの本数を割り当てて、森が確実に薄くなるようにする。
            int treeTarget = Mathf.RoundToInt(
                KuutabiConfig.TreeCount * WorldTuning.TreeDensityScale);
            int placed = 0;
            for (int zoneIndex = 0; zoneIndex < TreeZones.Length; zoneIndex++)
            {
                var zone = TreeZones[zoneIndex];
                int quota = zoneIndex == TreeZones.Length - 1
                    ? treeTarget - placed
                    : Mathf.RoundToInt(treeTarget * zone.Weight);
                int placedInZone = 0;
                int guard = 0;
                while (placedInZone < quota && guard++ < quota * 80 + 200)
                {
                if (!TryPickInZone(rng, zone, 2.0f, 14.5f, 0.62f, 8.0f, true,
                        clearingMargin: 2.5f, keepSightlines: true, out var pos)) continue;
                // 木立に寄せて開けた場所とのメリハリを付ける（一様な間引きにしない）
                if (rng.NextDouble() > GroveAcceptance(pos, zone.Kind)) continue;
                float scale = 0.85f + (float)rng.NextDouble() * 0.85f;
                var rot = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
                double roll = rng.NextDouble();
                int type; // 0丸い樹冠 1針葉樹 2細長い木
                switch (zone.Kind)
                {
                    case 1: type = roll < 0.55 ? 1 : 0; break;
                    case 2: type = roll < 0.70 ? 1 : 0; break;
                    case 3: type = roll < 0.50 ? 2 : 1; break;
                    case 4: type = roll < 0.70 ? 0 : 2; break;
                    default: type = roll < 0.85 ? 0 : 2; break;
                }

                if (type == 1)
                {
                    tallTrunkMatrices.Add(Matrix4x4.TRS(
                        pos + Vector3.down * 0.15f, rot, Vector3.one * scale));
                    var list = rng.NextDouble() < 0.6 ? pineMatrices : pineDarkMatrices;
                    for (int layer = 0; layer < 3; layer++)
                    {
                        float layerScale = scale * (1.15f - layer * 0.28f);
                        list.Add(Matrix4x4.TRS(
                            pos + Vector3.up * (2.6f + layer * 1.7f) * scale,
                            rot, new Vector3(layerScale, scale, layerScale)));
                    }
                }
                else if (type == 2)
                {
                    tallTrunkMatrices.Add(Matrix4x4.TRS(
                        pos + Vector3.down * 0.15f, rot, Vector3.one * scale));
                    int colorIndex = PickCanopyColor(rng, zone.Kind);
                    canopyMatrices[colorIndex].Add(Matrix4x4.TRS(
                        pos + Vector3.up * 5.2f * scale, rot,
                        new Vector3(scale * 0.72f, scale * 1.25f, scale * 0.72f)));
                    canopyMatrices[colorIndex].Add(Matrix4x4.TRS(
                        pos + Vector3.up * 6.6f * scale, rot,
                        new Vector3(scale * 0.5f, scale * 0.9f, scale * 0.5f)));
                }
                else
                {
                    trunkMatrices.Add(Matrix4x4.TRS(
                        pos + Vector3.down * 0.15f, rot, Vector3.one * scale));
                    int colorIndex = PickCanopyColor(rng, zone.Kind);
                    // 下面の暗い層と上面の明るい層で立体感を出す
                    canopyShadeMatrices.Add(Matrix4x4.TRS(
                        pos + Vector3.up * 3.05f * scale, rot,
                        new Vector3(scale * 0.92f, scale * 0.62f, scale * 0.92f)));
                    canopyMatrices[colorIndex].Add(Matrix4x4.TRS(
                        pos + Vector3.up * 3.6f * scale, rot,
                        new Vector3(scale, scale * 0.95f, scale)));
                    for (int blob = 0; blob < 2; blob++)
                    {
                        float angle = (float)rng.NextDouble() * Mathf.PI * 2f;
                        var offset = new Vector3(
                            Mathf.Cos(angle) * 1.15f * scale,
                            (3.0f + (float)rng.NextDouble() * 0.9f) * scale,
                            Mathf.Sin(angle) * 1.15f * scale);
                        float blobScale = scale * (0.55f + (float)rng.NextDouble() * 0.25f);
                        canopyMatrices[colorIndex].Add(Matrix4x4.TRS(
                            pos + offset, rot, Vector3.one * blobScale));
                    }
                    canopyLightMatrices.Add(Matrix4x4.TRS(
                        pos + Vector3.up * 4.45f * scale, rot,
                        new Vector3(scale * 0.62f, scale * 0.45f, scale * 0.62f)));
                }

                AddCapsuleCollider(colliders, pos, 0.42f * scale, 3.2f * scale);
                groundShadows.Add(Matrix4x4.TRS(
                    pos + Vector3.up * 0.05f, Quaternion.identity,
                    Vector3.one * (2.6f * scale)));
                placed++;
                placedInZone++;
                }
            }

            var trunkMat = MaterialUtil.TexturedLit(
                KuutabiConfig.TrunkColor, MakeBarkTexture(), new Vector2(2f, 3f));
            scatter.AddBatch(trunkMesh, trunkMat, trunkMatrices, castShadow: true,
                WorldTuning.TreeDrawDistance, WorldTuning.TreeShadowDistance,
                chunkSize: WorldTuning.TreeChunkSize);
            scatter.AddBatch(tallTrunkMesh, trunkMat, tallTrunkMatrices, castShadow: true,
                WorldTuning.TreeDrawDistance, WorldTuning.TreeShadowDistance,
                chunkSize: WorldTuning.TreeChunkSize);
            for (int i = 0; i < canopyMatrices.Length; i++)
            {
                scatter.AddBatch(canopyMesh, MaterialUtil.Lit(WorldTuning.CanopyPalette[i]),
                    canopyMatrices[i], castShadow: true,
                    WorldTuning.TreeDrawDistance, WorldTuning.TreeShadowDistance,
                    WorldTuning.CanopySwayAmplitude,
                    chunkSize: WorldTuning.TreeChunkSize,
                    farMesh: canopyFarMesh, lodDistance: WorldTuning.TreeLodDistance);
            }
            scatter.AddBatch(canopyMesh,
                MaterialUtil.Lit(new Color(0.20f, 0.40f, 0.27f)),
                canopyShadeMatrices, castShadow: false,
                WorldTuning.TreeDrawDistance, WorldTuning.TreeShadowDistance,
                WorldTuning.CanopySwayAmplitude,
                chunkSize: WorldTuning.TreeChunkSize,
                farMesh: canopyFarMesh, lodDistance: WorldTuning.TreeLodDistance);
            scatter.AddBatch(canopyMesh,
                MaterialUtil.Lit(new Color(0.58f, 0.74f, 0.38f)),
                canopyLightMatrices, castShadow: false,
                WorldTuning.TreeDrawDistance, WorldTuning.TreeShadowDistance,
                WorldTuning.CanopySwayAmplitude,
                chunkSize: WorldTuning.TreeChunkSize,
                farMesh: canopyFarMesh, lodDistance: WorldTuning.TreeLodDistance);
            scatter.AddBatch(pineMesh, MaterialUtil.Lit(WorldTuning.PineColor),
                pineMatrices, castShadow: true,
                WorldTuning.TreeDrawDistance, WorldTuning.TreeShadowDistance,
                WorldTuning.CanopySwayAmplitude * 0.6f,
                chunkSize: WorldTuning.TreeChunkSize,
                farMesh: pineFarMesh, lodDistance: WorldTuning.TreeLodDistance);
            scatter.AddBatch(pineMesh, MaterialUtil.Lit(WorldTuning.PineDarkColor),
                pineDarkMatrices, castShadow: true,
                WorldTuning.TreeDrawDistance, WorldTuning.TreeShadowDistance,
                WorldTuning.CanopySwayAmplitude * 0.6f,
                chunkSize: WorldTuning.TreeChunkSize,
                farMesh: pineFarMesh, lodDistance: WorldTuning.TreeLodDistance);
            Debug.Log($"[Kuutabi] 木を {placed} 本配置しました（目標 {treeTarget} 本）。");
        }

        // ゾーンの傾向に合わせた樹冠色（個体差も混ぜる）
        private static int PickCanopyColor(System.Random rng, int zoneKind)
        {
            double roll = rng.NextDouble();
            switch (zoneKind)
            {
                case 1: return roll < 0.55 ? 2 : 3;       // 森: 深緑・青緑
                case 2: return roll < 0.5 ? 3 : 2;        // 北: 青緑・深緑
                case 3: return roll < 0.6 ? 4 : 0;        // 東: オリーブ
                case 4: return roll < 0.6 ? 5 : 1;        // 南: 明るい緑
                default: return roll < 0.5 ? 0 : 1;       // 草原: 黄緑
            }
        }

        // 幹の縦縞テクスチャ（手続き生成）
        private static Texture2D MakeBarkTexture()
        {
            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            var pixels = new Color[size * size];
            var rng = new System.Random(KuutabiConfig.WorldSeed + 97);
            var columnShade = new float[size];
            for (int x = 0; x < size; x++)
            {
                columnShade[x] = 0.72f + (float)rng.NextDouble() * 0.4f;
            }
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float stripe = columnShade[x]
                                   * (0.92f + 0.08f * Mathf.Sin(y * 0.35f + x * 1.7f));
                    float crack = (x % 17 == 0) ? 0.62f : 1f;
                    float shade = stripe * crack;
                    pixels[y * size + x] = new Color(shade, shade * 0.96f, shade * 0.92f, 1f);
                }
            }
            tex.SetPixels(pixels);
            tex.Apply();
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.filterMode = FilterMode.Bilinear;
            return tex;
        }

        private static void BuildRocks(InstancedScatter scatter, Transform colliders, System.Random rng,
            List<Matrix4x4> groundShadows)
        {
            var rockMesh = ProceduralMesh.Rock(1f, KuutabiConfig.WorldSeed + 23);
            var rockFarMesh = ProceduralMesh.Rock(
                1f, KuutabiConfig.WorldSeed + 23, lon: 6, lat: 3); // 遠景LOD
            var rockMatrices = new List<Matrix4x4>[WorldTuning.RockPalette.Length];
            for (int i = 0; i < rockMatrices.Length; i++) rockMatrices[i] = new List<Matrix4x4>();
            int placed = 0;
            int guard = 0;
            while (placed < KuutabiConfig.RockCount && guard++ < KuutabiConfig.RockCount * 40)
            {
                // 崖・海岸・北・森に寄せる
                double roll = rng.NextDouble();
                Vector2 center;
                float radius;
                if (roll < 0.35f) { center = new Vector2(66f, 26f); radius = 38f; }
                else if (roll < 0.6f) { center = new Vector2(0f, 70f); radius = 44f; }
                else if (roll < 0.85f) { center = new Vector2(-58f, 16f); radius = 44f; }
                else { center = Vector2.zero; radius = 108f; }
                var zone = new Zone { Center = center, Radius = radius, Weight = 1f, Kind = 0 };
                if (!TryPickInZone(rng, zone, 0.3f, 16f, 1.5f, 4.5f, false,
                        clearingMargin: 1.5f, keepSightlines: false, out var pos)) continue;
                float scale = 0.4f + (float)Mathf.Pow((float)rng.NextDouble(), 1.6f) * 2.6f;
                var rot = Quaternion.Euler(
                    (float)rng.NextDouble() * 24f - 12f,
                    (float)rng.NextDouble() * 360f,
                    (float)rng.NextDouble() * 24f - 12f);
                rockMatrices[rng.Next(rockMatrices.Length)].Add(Matrix4x4.TRS(
                    pos + Vector3.down * scale * 0.32f, rot,
                    new Vector3(scale, scale * 0.8f, scale)));
                if (scale > 0.8f)
                {
                    groundShadows.Add(Matrix4x4.TRS(
                        pos + Vector3.up * 0.04f, Quaternion.identity,
                        Vector3.one * (scale * 1.7f)));
                }
                if (scale > 1.1f)
                {
                    AddSphereCollider(colliders, pos + Vector3.up * scale * 0.25f, scale * 0.85f);
                }
                placed++;
            }
            for (int i = 0; i < rockMatrices.Length; i++)
            {
                scatter.AddBatch(rockMesh, MaterialUtil.Lit(WorldTuning.RockPalette[i]),
                    rockMatrices[i], castShadow: true,
                    WorldTuning.RockDrawDistance, WorldTuning.RockShadowDistance,
                    chunkSize: WorldTuning.RockChunkSize,
                    farMesh: rockFarMesh, lodDistance: WorldTuning.RockLodDistance);
            }

            // 小石（地面の細部。近距離のみ描く）
            var pebbleMesh = ProceduralMesh.Cone(0.32f, 0.22f, 6, KuutabiConfig.WorldSeed + 29);
            var pebbleMatrices = new List<Matrix4x4>();
            int pebbles = 0;
            int pebbleGuard = 0;
            while (pebbles < WorldTuning.PebbleCount
                   && pebbleGuard++ < WorldTuning.PebbleCount * 20)
            {
                float angle = (float)rng.NextDouble() * Mathf.PI * 2f;
                float radius = Mathf.Sqrt((float)rng.NextDouble()) * 112f;
                float x = Mathf.Cos(angle) * radius;
                float z = Mathf.Sin(angle) * radius;
                float h = IslandTerrain.HeightAt(x, z);
                if (h < 0.9f || h > 15f) continue;
                if (IslandTerrain.PathDistanceAt(x, z) < 1.8f) continue;
                float scale = 0.6f + (float)rng.NextDouble() * 1.5f;
                pebbleMatrices.Add(Matrix4x4.TRS(
                    new Vector3(x, h - 0.04f, z),
                    Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f),
                    new Vector3(scale, scale, scale)));
                pebbles++;
            }
            scatter.AddBatch(pebbleMesh, MaterialUtil.Lit(WorldTuning.RockPalette[1]),
                pebbleMatrices, castShadow: false,
                WorldTuning.PebbleDrawDistance, 0f,
                chunkSize: WorldTuning.PebbleChunkSize);
        }

        // 低木・茂み（地面と木の間を埋める。中距離まで描く）
        private static void BuildBushes(
            InstancedScatter scatter, System.Random rng, List<Matrix4x4> groundShadows)
        {
            var bushMesh = ProceduralMesh.Blob(1f, 0.62f, KuutabiConfig.WorldSeed + 31);
            var bushFarMesh = ProceduralMesh.Blob(
                1f, 0.62f, KuutabiConfig.WorldSeed + 31, lon: 6, lat: 3); // 遠景LOD
            var bushMatrices = new List<Matrix4x4>[WorldTuning.BushPalette.Length];
            for (int i = 0; i < bushMatrices.Length; i++) bushMatrices[i] = new List<Matrix4x4>();
            int placed = 0;
            int guard = 0;
            while (placed < WorldTuning.BushCount && guard++ < WorldTuning.BushCount * 30)
            {
                var zone = PickZone(rng);
                // 開放化: 森の中の低木は間引いて見通しと軽さを優先する
                if (zone.Kind == 1 && rng.NextDouble() < WorldTuning.ForestBushRejectRate) continue;
                if (!TryPickInZone(rng, zone, 1.7f, 14f, 0.6f, 4.5f, false,
                        clearingMargin: 1.0f, keepSightlines: false, out var pos)) continue;
                float scale = 0.55f + (float)rng.NextDouble() * 0.95f;
                var rot = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
                bushMatrices[rng.Next(bushMatrices.Length)].Add(Matrix4x4.TRS(
                    pos + Vector3.up * 0.42f * scale, rot,
                    new Vector3(scale, scale * 0.8f, scale)));
                if (rng.NextDouble() < 0.5)
                {
                    bushMatrices[rng.Next(bushMatrices.Length)].Add(Matrix4x4.TRS(
                        pos + new Vector3(0.7f * scale, 0.3f * scale, 0.3f * scale), rot,
                        Vector3.one * scale * 0.62f));
                }
                groundShadows.Add(Matrix4x4.TRS(
                    pos + Vector3.up * 0.04f, Quaternion.identity,
                    Vector3.one * (1.7f * scale)));
                placed++;
            }
            for (int i = 0; i < bushMatrices.Length; i++)
            {
                scatter.AddBatch(bushMesh, MaterialUtil.Lit(WorldTuning.BushPalette[i]),
                    bushMatrices[i], castShadow: false,
                    WorldTuning.BushDrawDistance, 0f, WorldTuning.BushSwayAmplitude,
                    chunkSize: WorldTuning.BushChunkSize,
                    farMesh: bushFarMesh, lodDistance: WorldTuning.BushLodDistance);
            }
        }

        // 木・岩・低木の根元の落ち影（疑似AO。接地感を出す）
        private static void BuildGroundShadows(
            InstancedScatter scatter, List<Matrix4x4> groundShadows)
        {
            var discMesh = ProceduralMesh.Disc(1f, 14);
            var mat = MaterialUtil.Unlit(new Color(0.10f, 0.16f, 0.10f, 0.34f), transparent: true);
            scatter.AddBatch(discMesh, mat, groundShadows, castShadow: false,
                WorldTuning.GroundShadowDrawDistance, 0f,
                chunkSize: WorldTuning.GroundShadowChunkSize);
        }

        private static void BuildGrassAndFlowers(InstancedScatter scatter, System.Random rng)
        {
            var grassMesh = ProceduralMesh.GrassTuft(
                0.6f, KuutabiConfig.WorldSeed + 37, WorldTuning.GrassBladesPerTuft);
            var grassLists = new List<Matrix4x4>[WorldTuning.GrassPalette.Length];
            for (int i = 0; i < grassLists.Length; i++) grassLists[i] = new List<Matrix4x4>();
            int placed = 0;
            int guard = 0;
            int grassTarget = KuutabiConfig.GrassTuftCount + WorldTuning.ExtraGrassTuftCount;
            while (placed < grassTarget && guard++ < grassTarget * 24)
            {
                float angle = (float)rng.NextDouble() * Mathf.PI * 2f;
                float radius = Mathf.Sqrt((float)rng.NextDouble()) * 108f;
                float x = Mathf.Cos(angle) * radius;
                float z = Mathf.Sin(angle) * radius;
                float h = IslandTerrain.HeightAt(x, z);
                if (h < 1.7f || h > 13.5f) continue;
                if (IslandTerrain.SlopeAt(x, z) > 0.55f) continue;
                float pathD = IslandTerrain.PathDistanceAt(x, z);
                if (pathD < 2.4f) continue;
                if (Vector2.Distance(new Vector2(x, z), WorldTuning.PondCenter) < 15f) continue;
                // 開放化: 森の中の草は間引く（草原の開放感と密度は保つ）
                float forestDx = x + 58f;
                float forestDz = z - 16f;
                float forestFactor = Mathf.Exp(
                    -(forestDx * forestDx + forestDz * forestDz) / (2f * 36f * 36f));
                if (rng.NextDouble() < WorldTuning.ForestGrassRejectRate * forestFactor) continue;
                // 群れ状に生やす（小道の縁は密度を上げる）
                float patch = Mathf.PerlinNoise(x * 0.03f + 40f, z * 0.03f + 9f);
                if (patch < 0.36f && pathD > 7f) continue;
                float scale = 0.85f + (float)rng.NextDouble() * 1.0f;
                var rot = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
                grassLists[rng.Next(grassLists.Length)].Add(Matrix4x4.TRS(
                    new Vector3(x, h - 0.03f, z), rot, Vector3.one * scale));
                placed++;
            }
            for (int i = 0; i < grassLists.Length; i++)
            {
                var mat = MaterialUtil.Custom("Kuutabi/WindGrass");
                if (mat != null) mat.SetColor("_BaseColor", WorldTuning.GrassPalette[i]);
                else mat = MaterialUtil.Lit(WorldTuning.GrassPalette[i], doubleSide: true);
                scatter.AddBatch(grassMesh, mat, grassLists[i], castShadow: false,
                    WorldTuning.GrassDrawDistance, 0f,
                    chunkSize: WorldTuning.GrassChunkSize);
            }

            // 花のパッチ（草原・南・森の縁）
            var flowerMesh = ProceduralMesh.FlowerTuft(0.42f, KuutabiConfig.WorldSeed + 43);
            var flowerLists = new List<Matrix4x4>[WorldTuning.FlowerColors.Length];
            for (int i = 0; i < flowerLists.Length; i++) flowerLists[i] = new List<Matrix4x4>();
            var patchCenters = new[]
            {
                new Vector2(-6f, -16f), new Vector2(16f, -40f), new Vector2(-30f, -44f),
                new Vector2(30f, 18f), new Vector2(-44f, 34f), new Vector2(8f, -66f),
            };
            for (int patch = 0; patch < WorldTuning.FlowerPatchCount; patch++)
            {
                var center = patchCenters[rng.Next(patchCenters.Length)];
                float cx = center.x + ((float)rng.NextDouble() * 2f - 1f) * 22f;
                float cz = center.y + ((float)rng.NextDouble() * 2f - 1f) * 22f;
                int colorIndex = rng.Next(flowerLists.Length);
                for (int i = 0; i < WorldTuning.FlowersPerPatch; i++)
                {
                    float x = cx + ((float)rng.NextDouble() * 2f - 1f) * 4.5f;
                    float z = cz + ((float)rng.NextDouble() * 2f - 1f) * 4.5f;
                    float h = IslandTerrain.HeightAt(x, z);
                    if (h < 1.8f || IslandTerrain.SlopeAt(x, z) > 0.5f) continue;
                    if (IslandTerrain.PathDistanceAt(x, z) < 2.2f) continue;
                    float scale = 0.8f + (float)rng.NextDouble() * 0.7f;
                    var rot = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
                    flowerLists[colorIndex].Add(Matrix4x4.TRS(
                        new Vector3(x, h - 0.02f, z), rot, Vector3.one * scale));
                }
            }
            for (int i = 0; i < flowerLists.Length; i++)
            {
                var mat = MaterialUtil.Custom("Kuutabi/WindGrass");
                if (mat != null) mat.SetColor("_BaseColor", WorldTuning.FlowerColors[i]);
                else mat = MaterialUtil.Lit(WorldTuning.FlowerColors[i], doubleSide: true);
                scatter.AddBatch(flowerMesh, mat, flowerLists[i], castShadow: false,
                    WorldTuning.FlowerDrawDistance, 0f,
                    chunkSize: WorldTuning.FlowerChunkSize);
            }
        }

        private static void BuildMushrooms(InstancedScatter scatter, System.Random rng)
        {
            var stemMesh = ProceduralMesh.Cylinder(0.09f, 0.07f, 0.42f, 6);
            var capMesh = ProceduralMesh.Cone(0.34f, 0.3f, 8, KuutabiConfig.WorldSeed + 47);
            var stemMatrices = new List<Matrix4x4>();
            var capMatrices = new List<Matrix4x4>();
            var clusters = new[]
            {
                new Vector2(-58f, 16f), new Vector2(-70f, 2f), new Vector2(48f, 20f),
                new Vector2(-8f, 72f), new Vector2(-44f, -52f),
            };
            int placed = 0;
            int guard = 0;
            while (placed < WorldTuning.MushroomCount && guard++ < WorldTuning.MushroomCount * 30)
            {
                var center = clusters[rng.Next(clusters.Length)];
                float x = center.x + ((float)rng.NextDouble() * 2f - 1f) * 14f;
                float z = center.y + ((float)rng.NextDouble() * 2f - 1f) * 14f;
                float h = IslandTerrain.HeightAt(x, z);
                if (h < 1.8f || IslandTerrain.SlopeAt(x, z) > 0.6f) continue;
                if (IslandTerrain.PathDistanceAt(x, z) < 2.6f) continue;
                float scale = 0.8f + (float)rng.NextDouble() * 1.6f;
                var rot = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
                var pos = new Vector3(x, h - 0.02f, z);
                stemMatrices.Add(Matrix4x4.TRS(pos, rot, Vector3.one * scale));
                capMatrices.Add(Matrix4x4.TRS(
                    pos + Vector3.up * 0.4f * scale, rot, Vector3.one * scale));
                placed++;
            }
            scatter.AddBatch(stemMesh, MaterialUtil.Lit(new Color(0.92f, 0.88f, 0.80f)),
                stemMatrices, castShadow: false, WorldTuning.MushroomDrawDistance, 0f,
                chunkSize: WorldTuning.MushroomChunkSize);
            scatter.AddBatch(capMesh, MaterialUtil.Emissive(WorldTuning.MushroomCapColor, 0.55f),
                capMatrices, castShadow: false, WorldTuning.MushroomDrawDistance, 0f,
                chunkSize: WorldTuning.MushroomChunkSize);
        }

        private static Zone PickZone(System.Random rng)
        {
            double roll = rng.NextDouble();
            float acc = 0f;
            foreach (var zone in TreeZones)
            {
                acc += zone.Weight;
                if (roll <= acc) return zone;
            }
            return TreeZones[0];
        }

        /// <summary>
        /// ゾーン内から配置点を選ぶ。開始地点・目印・池・小道・見通しを塞がない。
        /// clearingMargin が 0 以上なら、開けた場所の半径＋その余白の中には置かない。
        /// </summary>
        private static bool TryPickInZone(
            System.Random rng, Zone zone, float minHeight, float maxHeight,
            float maxSlope, float minPathDistance, bool keepSightline,
            float clearingMargin, bool keepSightlines, out Vector3 pos)
        {
            float angle = (float)rng.NextDouble() * Mathf.PI * 2f;
            float radius = Mathf.Sqrt((float)rng.NextDouble()) * zone.Radius;
            float x = zone.Center.x + Mathf.Cos(angle) * radius;
            float z = zone.Center.y + Mathf.Sin(angle) * radius;
            float h = IslandTerrain.HeightAt(x, z);
            pos = new Vector3(x, h, z);
            if (h < minHeight || h > maxHeight) return false;
            if (IslandTerrain.SlopeAt(x, z) > maxSlope) return false;
            if (IslandTerrain.PathDistanceAt(x, z) < minPathDistance) return false;

            var flat = new Vector2(x, z);
            if (Vector2.Distance(flat, new Vector2(
                    KuutabiConfig.SpawnPosition.x, KuutabiConfig.SpawnPosition.z)) < 10f) return false;
            if (Vector2.Distance(flat, new Vector2(
                    KuutabiConfig.LandmarkPosition.x, KuutabiConfig.LandmarkPosition.z)) < 14f) return false;
            if (Vector2.Distance(flat, WorldTuning.PondCenter) < 18f) return false;
            // 開始地点から目印への見通し回廊には高いものを置かない
            if (keepSightline && Mathf.Abs(x) < 6.5f && z > -96f && z < 84f) return false;
            // 戦闘しやすい開けた場所には木・岩・低木を置かない
            if (clearingMargin >= 0f && IsInCombatClearing(flat, clearingMargin)) return false;
            // ゾーン間の見通しの通り道には木を置かない
            if (keepSightlines && IsInSightlineCorridor(flat)) return false;
            return true;
        }

        private static bool IsInCombatClearing(Vector2 flat, float margin)
        {
            foreach (var clearing in WorldTuning.CombatClearings)
            {
                if (Vector2.Distance(flat, clearing.Center) < clearing.Radius + margin)
                {
                    return true;
                }
            }
            return false;
        }

        private static bool IsInSightlineCorridor(Vector2 flat)
        {
            foreach (var corridor in WorldTuning.SightlineCorridors)
            {
                if (DistanceToSegment(flat, corridor.From, corridor.To) < corridor.HalfWidth)
                {
                    return true;
                }
            }
            return false;
        }

        private static float DistanceToSegment(Vector2 point, Vector2 a, Vector2 b)
        {
            var ab = b - a;
            float denom = Mathf.Max(Vector2.Dot(ab, ab), 0.000001f);
            float t = Mathf.Clamp01(Vector2.Dot(point - a, ab) / denom);
            return Vector2.Distance(point, a + ab * t);
        }

        /// <summary>
        /// 木立のまとまりによる配置の受け入れ率（0〜1）。
        /// ノイズの高い場所に木を寄せ、低い場所を開けたままにする。
        /// </summary>
        private static float GroveAcceptance(Vector3 pos, int zoneKind)
        {
            float noise = Mathf.PerlinNoise(pos.x * 0.02f + 13.7f, pos.z * 0.02f + 7.3f);
            float threshold = WorldTuning.TreeGroveThresholdByKind[
                Mathf.Clamp(zoneKind, 0, WorldTuning.TreeGroveThresholdByKind.Length - 1)];
            return Mathf.Clamp01((noise - threshold) * 2.2f + 0.15f);
        }

        // ---- 目印と発見場所 ----

        private static void BuildLandmark(Transform parent)
        {
            var root = new GameObject("[Kuutabi] Landmark");
            root.transform.SetParent(parent, false);
            float cx = KuutabiConfig.LandmarkPosition.x;
            float cz = KuutabiConfig.LandmarkPosition.z;
            float cy = IslandTerrain.HeightAt(cx, cz);
            root.transform.position = new Vector3(cx, cy, cz);

            var stoneMesh = ProceduralMesh.StandingStone(1.4f, 0.8f, 5.2f, 0.72f);
            var stoneMat = MaterialUtil.Lit(WorldTuning.StoneColor);
            var rng = new System.Random(KuutabiConfig.WorldSeed + 53);
            const int stoneCount = 9;
            for (int i = 0; i < stoneCount; i++)
            {
                if (i == 4) continue; // 南側に入口の隙間を作る
                float angle = i / (float)stoneCount * Mathf.PI * 2f;
                var local = new Vector3(Mathf.Sin(angle) * 8.5f, 0f, Mathf.Cos(angle) * 8.5f);
                float groundY = IslandTerrain.HeightAt(cx + local.x, cz + local.z) - cy;
                float heightScale = i == 1 || i == 7 ? 0.45f : 0.85f + (float)rng.NextDouble() * 0.3f;
                var stone = AddMesh(root.transform, "[Kuutabi] StandingStone", stoneMesh, stoneMat,
                    new Vector3(local.x, groundY - 0.3f, local.z),
                    Quaternion.Euler((float)rng.NextDouble() * 6f - 3f, angle * Mathf.Rad2Deg, 0f),
                    new Vector3(1f, heightScale, 1f), castShadow: true);
                var collider = stone.AddComponent<BoxCollider>();
                collider.size = new Vector3(1.4f, 5.2f, 0.8f);
                collider.center = new Vector3(0f, 2.6f, 0f);
            }

            // 中央の台座
            AddMesh(root.transform, "[Kuutabi] LandmarkBase",
                ProceduralMesh.Disc(4.2f, 36), stoneMat,
                new Vector3(0f, 0.08f, 0f), Quaternion.identity, Vector3.one, castShadow: false);

            // 巨木
            var trunk = AddMesh(root.transform, "[Kuutabi] GiantTreeTrunk",
                ProceduralMesh.Cylinder(1.15f, 0.65f, 9.5f, 9),
                MaterialUtil.Lit(KuutabiConfig.TrunkColor),
                new Vector3(0f, 0f, 3.5f), Quaternion.identity, Vector3.one, castShadow: true);
            var trunkCollider = trunk.AddComponent<CapsuleCollider>();
            trunkCollider.radius = 1.15f;
            trunkCollider.height = 9.5f;
            trunkCollider.center = new Vector3(0f, 4.75f, 0f);

            var canopyMesh = ProceduralMesh.Blob(1.9f, 0.82f, KuutabiConfig.WorldSeed + 51);
            var canopyMat = MaterialUtil.Lit(KuutabiConfig.CanopyColors[1]);
            AddMesh(root.transform, "[Kuutabi] GiantTreeCanopy", canopyMesh, canopyMat,
                new Vector3(0f, 12.2f, 3.5f), Quaternion.identity,
                new Vector3(3.4f, 2.7f, 3.4f), castShadow: true);
            AddMesh(root.transform, "[Kuutabi] GiantTreeCanopySide", canopyMesh, canopyMat,
                new Vector3(-3.6f, 10.2f, 2.2f), Quaternion.Euler(0f, 40f, 0f),
                new Vector3(2.1f, 1.7f, 2.1f), castShadow: true);
            AddMesh(root.transform, "[Kuutabi] GiantTreeCanopySide", canopyMesh, canopyMat,
                new Vector3(3.8f, 10.6f, 4.6f), Quaternion.Euler(0f, 110f, 0f),
                new Vector3(2.3f, 1.8f, 2.3f), castShadow: true);
        }

        private static void BuildDiscoveries(Transform parent, System.Random rng)
        {
            var stoneMat = MaterialUtil.Lit(WorldTuning.StoneColor);
            var rockMesh = ProceduralMesh.Rock(1f, KuutabiConfig.WorldSeed + 59);
            var rockMat = MaterialUtil.Lit(KuutabiConfig.RockColor);

            // 開始地点の石アーチ（最初の画面で島と目印を額縁に入れる。両形態で通れる幅と高さ）
            float archZ = -88f;
            foreach (float sideX in new[] { -7f, 7f })
            {
                float gy = IslandTerrain.HeightAt(sideX, archZ);
                var pillar = AddMesh(parent, "[Kuutabi] SpawnArchPillar",
                    ProceduralMesh.StandingStone(1.6f, 1.1f, 7.6f, 0.85f), stoneMat,
                    new Vector3(sideX, gy - 0.3f, archZ), Quaternion.identity,
                    Vector3.one, castShadow: true);
                var collider = pillar.AddComponent<BoxCollider>();
                collider.size = new Vector3(1.6f, 7.6f, 1.1f);
                collider.center = new Vector3(0f, 3.8f, 0f);
            }
            float lintelY = IslandTerrain.HeightAt(0f, archZ) + 7.4f;
            var lintel = AddMesh(parent, "[Kuutabi] SpawnArchLintel",
                ProceduralMesh.StandingStone(1.3f, 1.0f, 16.5f, 1f), stoneMat,
                new Vector3(-8.25f, lintelY, archZ), Quaternion.Euler(0f, 0f, -90f),
                Vector3.one, castShadow: true);
            var lintelCollider = lintel.AddComponent<BoxCollider>();
            lintelCollider.size = new Vector3(1.3f, 16.5f, 1.0f);
            lintelCollider.center = new Vector3(0f, 8.25f, 0f);

            // 低いアーチ（任意。crawlで入れる花と結晶の場所。必須箇所ではない）
            var low = WorldTuning.LowArch;
            float lowY = IslandTerrain.HeightAt(low.x, low.y);
            foreach (float offset in new[] { -1.5f, 1.5f })
            {
                var pillar = AddMesh(parent, "[Kuutabi] LowArchPillar", rockMesh, rockMat,
                    new Vector3(low.x + offset, lowY + 0.35f, low.y),
                    Quaternion.Euler(0f, offset * 30f, 0f),
                    new Vector3(0.85f, 1.05f, 0.85f), castShadow: true);
                var collider = pillar.AddComponent<SphereCollider>();
                collider.radius = 0.8f;
            }
            var lowLintel = AddMesh(parent, "[Kuutabi] LowArchLintel", rockMesh, rockMat,
                new Vector3(low.x, lowY + 1.75f, low.y), Quaternion.Euler(0f, 15f, 0f),
                new Vector3(2.3f, 0.62f, 1.1f), castShadow: true);
            var lowCollider = lowLintel.AddComponent<BoxCollider>();
            lowCollider.size = new Vector3(3.6f, 0.8f, 1.6f);

            // 西の岩段（任意。小さな眺望）
            var steps = WorldTuning.WestSteps;
            for (int i = 0; i < 4; i++)
            {
                float x = steps.x - i * 2.6f;
                float z = steps.y + i * 1.8f;
                float gy = IslandTerrain.HeightAt(x, z);
                var step = AddMesh(parent, "[Kuutabi] WestStep", rockMesh, rockMat,
                    new Vector3(x, gy + 0.25f + i * 0.55f, z),
                    Quaternion.Euler(0f, i * 35f, 0f),
                    new Vector3(1.7f, 0.6f, 1.7f), castShadow: true);
                var collider = step.AddComponent<BoxCollider>();
                collider.size = new Vector3(2.6f, 0.7f, 2.6f);
            }

            // 沖の小岩（任意。浅い砂州の先）
            var offshore = WorldTuning.OffshoreRock;
            var offshoreRock = AddMesh(parent, "[Kuutabi] OffshoreRock", rockMesh, rockMat,
                new Vector3(offshore.x, -0.6f, offshore.y),
                Quaternion.Euler(0f, 25f, 0f),
                new Vector3(4.2f, 3.1f, 4.2f), castShadow: true);
            var offshoreCollider = offshoreRock.AddComponent<SphereCollider>();
            offshoreCollider.radius = 3.4f;
            offshoreCollider.center = new Vector3(0f, 0.4f, 0f);

            // 結晶の群れ（差し色の発見場所）
            var crystalMesh = ProceduralMesh.Crystal(0.32f, 1.5f);
            var crystalMat = MaterialUtil.Emissive(WorldTuning.CrystalColor, 0.9f);
            var crystalSpots = new[]
            {
                new Vector2(47f, 16f), new Vector2(66f, -4f), new Vector2(-5f, 76f),
                WorldTuning.LowArch, WorldTuning.OffshoreRock,
                new Vector2(-66f, 8f), new Vector2(-84f, 48f),
            };
            foreach (var spot in crystalSpots)
            {
                float baseY = spot == WorldTuning.OffshoreRock
                    ? 1.55f
                    : IslandTerrain.HeightAt(spot.x, spot.y);
                int count = 3 + rng.Next(3);
                for (int i = 0; i < count; i++)
                {
                    float x = spot.x + ((float)rng.NextDouble() * 2f - 1f) * 1.6f;
                    float z = spot.y + ((float)rng.NextDouble() * 2f - 1f) * 1.6f;
                    float y = spot == WorldTuning.OffshoreRock
                        ? baseY
                        : IslandTerrain.HeightAt(x, z);
                    float scale = 0.6f + (float)rng.NextDouble() * 1.1f;
                    AddMesh(parent, "[Kuutabi] Crystal", crystalMesh, crystalMat,
                        new Vector3(x, y - 0.05f, z),
                        Quaternion.Euler(
                            (float)rng.NextDouble() * 24f - 12f,
                            (float)rng.NextDouble() * 360f,
                            (float)rng.NextDouble() * 24f - 12f),
                        Vector3.one * scale, castShadow: false);
                }
            }
        }

        private static void BuildDistantIslands(Transform parent)
        {
            var mesh = ProceduralMesh.Blob(1f, 0.30f, KuutabiConfig.WorldSeed + 61);
            var mat = MaterialUtil.Lit(WorldTuning.DistantIslandColor);
            var spots = new[]
            {
                new Vector3(-270f, -2f, -190f),
                new Vector3(310f, -2f, 130f),
                new Vector3(-190f, -2f, 310f),
                new Vector3(240f, -2f, -300f),
            };
            var scales = new[]
            {
                new Vector3(85f, 26f, 55f),
                new Vector3(105f, 32f, 65f),
                new Vector3(75f, 22f, 50f),
                new Vector3(65f, 18f, 45f),
            };
            for (int i = 0; i < spots.Length; i++)
            {
                AddMesh(parent, "[Kuutabi] DistantIsland", mesh, mat,
                    spots[i], Quaternion.Euler(0f, i * 57f, 0f), scales[i], castShadow: false);
            }
        }

        private static void BuildClouds(Transform parent, System.Random rng)
        {
            var cloudMesh = ProceduralMesh.Blob(1f, 0.42f, KuutabiConfig.WorldSeed + 73);
            var cloudMat = MaterialUtil.Unlit(new Color(1f, 1f, 1f, 0.82f), transparent: true);
            var cloudShadeMat = MaterialUtil.Unlit(WorldTuning.CloudShadowColor, transparent: true);
            var root = new GameObject("[Kuutabi] Clouds");
            root.transform.SetParent(parent, false);

            int cloudCount = Mathf.Min(KuutabiConfig.CloudCount, WorldTuning.CloudMaxCount);
            for (int i = 0; i < cloudCount; i++)
            {
                var cloud = new GameObject("[Kuutabi] Cloud");
                cloud.transform.SetParent(root.transform, false);
                cloud.transform.position = new Vector3(
                    ((float)rng.NextDouble() * 2f - 1f) * 340f,
                    78f + (float)rng.NextDouble() * 36f,
                    ((float)rng.NextDouble() * 2f - 1f) * 340f);
                float s = 11f + (float)rng.NextDouble() * 17f;
                cloud.transform.localScale = new Vector3(s, s * 0.42f, s * 0.68f);
                cloud.AddComponent<MeshFilter>().sharedMesh = cloudMesh;
                var renderer = cloud.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = cloudMat;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                // 下面の陰（青灰色の層。透明描画を減らすため半分だけ付ける）
                if (i % 2 != 0)
                {
                    cloud.AddComponent<CloudDrifter>().Init(
                        0.7f + (float)rng.NextDouble() * 0.8f);
                    continue;
                }
                var shade = new GameObject("[Kuutabi] CloudShade");
                shade.transform.SetParent(cloud.transform, false);
                shade.transform.localPosition = new Vector3(0.06f, -0.16f, 0.03f);
                shade.transform.localScale = new Vector3(0.92f, 0.55f, 0.92f);
                shade.AddComponent<MeshFilter>().sharedMesh = cloudMesh;
                var shadeRenderer = shade.AddComponent<MeshRenderer>();
                shadeRenderer.sharedMaterial = cloudShadeMat;
                shadeRenderer.shadowCastingMode = ShadowCastingMode.Off;
                shadeRenderer.receiveShadows = false;
                cloud.AddComponent<CloudDrifter>().Init(0.7f + (float)rng.NextDouble() * 0.8f);
            }
        }

        // ---- 粒子（胞子・滝の霧） ----

        private static Texture2D _particleTexture;

        private static void BuildParticles(Transform parent)
        {
            // 森と目印の胞子（主人公の菌の意匠に合わせた紫の差し色）
            MakeParticles(parent, "[Kuutabi] ForestSpores",
                new Vector3(-58f, IslandTerrain.HeightAt(-58f, 16f) + 2.5f, 16f),
                new Vector3(46f, 7f, 46f), rate: 14f, WorldTuning.SporeColor,
                size: 0.16f, riseSpeed: 0.25f, lifetime: 7f);
            MakeParticles(parent, "[Kuutabi] LandmarkSpores",
                new Vector3(0f, IslandTerrain.HeightAt(0f, 84f) + 4f, 84f),
                new Vector3(22f, 9f, 22f), rate: 10f, WorldTuning.SporeColor,
                size: 0.18f, riseSpeed: 0.3f, lifetime: 8f);
            // 滝の霧
            MakeParticles(parent, "[Kuutabi] WaterfallMist",
                new Vector3(WorldTuning.WaterfallBase.x, WorldTuning.PondWaterY + 1.2f,
                    WorldTuning.WaterfallBase.y),
                new Vector3(8f, 3.5f, 8f), rate: 30f, new Color(1f, 1f, 1f, 0.32f),
                size: 1.7f, riseSpeed: 0.8f, lifetime: 2.8f);
            // 草原の花粉（日差しの中で漂う）
            MakeParticles(parent, "[Kuutabi] MeadowPollen",
                new Vector3(0f, IslandTerrain.HeightAt(0f, -24f) + 1.6f, -24f),
                new Vector3(70f, 4f, 70f), rate: 16f, new Color(1f, 0.94f, 0.70f, 0.55f),
                size: 0.10f, riseSpeed: 0.12f, lifetime: 9f);
            // 森の落ち葉（ゆっくり舞い落ちる）
            MakeParticles(parent, "[Kuutabi] ForestLeaves",
                new Vector3(-58f, IslandTerrain.HeightAt(-58f, 16f) + 6f, 16f),
                new Vector3(44f, 5f, 44f), rate: 9f, new Color(0.72f, 0.78f, 0.38f, 0.8f),
                size: 0.22f, riseSpeed: -0.55f, lifetime: 8f);
        }

        private static void MakeParticles(
            Transform parent, string name, Vector3 position, Vector3 boxSize,
            float rate, Color color, float size, float riseSpeed, float lifetime)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            var particles = go.AddComponent<ParticleSystem>();

            var main = particles.main;
            main.loop = true;
            main.startLifetime = lifetime;
            main.startSpeed = 0.15f;
            main.startSize = size;
            main.startColor = color;
            main.maxParticles = WorldTuning.ParticleMaxCount; // 軽量化: 粒子数の上限
            main.cullingMode = ParticleSystemCullingMode.PauseAndCatchup;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = particles.emission;
            emission.rateOverTime = rate * WorldTuning.ParticleRateScale;

            var shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = boxSize;

            var velocity = particles.velocityOverLifetime;
            velocity.enabled = true;
            velocity.y = new ParticleSystem.MinMaxCurve(riseSpeed * 0.6f, riseSpeed);
            velocity.x = new ParticleSystem.MinMaxCurve(-0.12f, 0.12f);
            velocity.z = new ParticleSystem.MinMaxCurve(-0.12f, 0.12f);

            var colorOverLifetime = particles.colorOverLifetime;
            colorOverLifetime.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[]
                {
                    new GradientColorKey(color, 0f),
                    new GradientColorKey(color, 1f),
                },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(color.a, 0.25f),
                    new GradientAlphaKey(0f, 1f),
                });
            colorOverLifetime.color = new ParticleSystem.MinMaxGradient(gradient);

            var renderer = particles.GetComponent<ParticleSystemRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            var mat = MaterialUtil.Unlit(Color.white, transparent: true);
            if (_particleTexture == null) _particleTexture = MakeRadialTexture();
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", _particleTexture);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", _particleTexture);
            renderer.sharedMaterial = mat;
        }

        private static Texture2D MakeRadialTexture()
        {
            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size * 2f - 1f;
                    float dy = (y + 0.5f) / size * 2f - 1f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - d);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, a * a);
                }
            }
            tex.SetPixels(pixels);
            tex.Apply();
            return tex;
        }

        // ---- 小物 ----

        private static GameObject AddMesh(
            Transform parent, string name, Mesh mesh, Material material,
            Vector3 position, Quaternion rotation, Vector3 scale, bool castShadow)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            go.transform.rotation = rotation;
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = castShadow ? ShadowCastingMode.On : ShadowCastingMode.Off;
            renderer.receiveShadows = true;
            return go;
        }

        private static void AddCapsuleCollider(Transform parent, Vector3 position, float radius, float height)
        {
            var go = new GameObject("[Kuutabi] TreeCollider");
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            var collider = go.AddComponent<CapsuleCollider>();
            collider.radius = radius;
            collider.height = Mathf.Max(height, radius * 2f);
            collider.center = new Vector3(0f, collider.height * 0.5f, 0f);
        }

        private static void AddSphereCollider(Transform parent, Vector3 position, float radius)
        {
            var go = new GameObject("[Kuutabi] RockCollider");
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            var collider = go.AddComponent<SphereCollider>();
            collider.radius = radius;
        }
    }
}
