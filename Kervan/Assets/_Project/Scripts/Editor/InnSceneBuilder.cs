using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Game.Editor
{
    public static class InnSceneBuilder
    {
        internal const string VDir = "Assets/ThirdParty/Quaternius/Village/Models/", NDir = "Assets/ThirdParty/Quaternius/Nature/Models/", PDir = "Assets/ThirdParty/Quaternius/Props/Models/";
        private const string ScenePath = "Assets/_Project/Scenes/Inn.unity", NoiseTexPath = "Assets/ThirdParty/Quaternius/Village/Textures/T_Noise_Terrain.png";
        private const string TerrainDataPath = "Assets/_Project/Art/Terrain/InnTerrain.asset", GrassLayerPath = "Assets/_Project/Art/Terrain/Grass.terrainlayer", DirtLayerPath = "Assets/_Project/Art/Terrain/Dirt.terrainlayer";
        private const float MapHalf = 60f, HillAmp = 1.5f;
        private static Terrain terrain;

        internal static readonly string[] Trees = { "CommonTree_1.fbx", "CommonTree_2.fbx", "CommonTree_3.fbx", "CommonTree_4.fbx", "CommonTree_5.fbx", "Pine_1.fbx", "Pine_2.fbx", "Pine_3.fbx", "Pine_4.fbx", "Pine_5.fbx", "DeadTree_1.fbx", "DeadTree_2.fbx" }; // TwistedTree skipped: red leaves
        internal static readonly string[] Bushes = { "Fern_1.fbx", "Plant_1_Big.fbx", "Plant_7_Big.fbx", "Bush_Common_Flowers.fbx" }, Rocks = { "Rock_Medium_1.fbx", "Rock_Medium_2.fbx", "Rock_Medium_3.fbx" };
        internal static readonly string[] Grass = { "Grass_Common_Short.fbx", "Grass_Common_Tall.fbx", "Grass_Wispy_Short.fbx" }, Flowers = { "Flower_3_Group.fbx", "Flower_3_Single.fbx", "Flower_4_Group.fbx", "Clover_1.fbx" };
        internal static readonly string[] RoadPieces = { "RockPath_Round_Wide.fbx", "RockPath_Square_Wide.fbx", "RockPath_Round_Thin.fbx", "RockPath_Round_Small_1.fbx", "RockPath_Round_Small_2.fbx" };

        [MenuItem("Kervan/Han Sahnesini Kur")]
        public static void Build()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var rng = new System.Random(42);
            var blocked = new List<Bounds>();
            Transform env = new GameObject("Environment").transform;
            Transform ground = Group("Ground", env), road = Group("Road", env), houses = Group("Houses", env);
            Transform market = Group("Market", env), props = Group("Props", env), nature = Group("Nature", env), lighting = Group("Lighting", env);

            terrain = null;
            BuildRoad(road, rng, blocked);
            BuildCaravanAndMarket(market, props, blocked);
            BuildHouses(houses, props, blocked);
            BuildTerrain(ground, new List<Bounds>(blocked)); // zones = road, market, houses
            BuildNature(nature, rng, blocked);
            BuildBorder(nature, rng);
            BuildLightingAndCamera(lighting);

            EnsureFolder("Assets/_Project/Scenes");
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
        }

        public static void BuildAndCapture()
        {
            Build();
            Camera cam = Camera.main;
            if (cam == null) { Debug.LogWarning("InnSceneBuilder: Main Camera not found."); return; }
            const int w = 1920, h = 1080;
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            RenderTexture prevActive = RenderTexture.active, prevTarget = cam.targetTexture;
            try
            {
                cam.targetTexture = rt; cam.Render(); RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply();
                string logsDir = Path.Combine(Path.GetDirectoryName(Application.dataPath), "Logs");
                Directory.CreateDirectory(logsDir);
                string outPath = Path.Combine(logsDir, "inn_preview.png");
                File.WriteAllBytes(outPath, tex.EncodeToPNG());
                Debug.Log("InnSceneBuilder: Preview saved to " + outPath);
            }
            finally { cam.targetTexture = prevTarget; RenderTexture.active = prevActive; Object.DestroyImmediate(tex); Object.DestroyImmediate(rt); }
        }

        // Terrain: flat at y=0 inside zones (road, market, houses), Perlin hills outside,
        // dirt layer fading smoothly into grass with distance from the zones.
        private static void BuildTerrain(Transform parent, List<Bounds> zones)
        {
            TerrainLayer[] layers = { Layer(GrassLayerPath, new Color(0.30f, 0.42f, 0.22f), 8f), Layer(DirtLayerPath, new Color(0.50f, 0.38f, 0.26f), 4f) };
            terrain = MakeTerrain(parent, zones, TerrainDataPath, layers, MapHalf, HillAmp, 100f);
        }

        /// <summary>
        /// A terrain flat at y=0 inside <paramref name="zones"/> with Perlin hills outside; layer 0 (grass) fades into
        /// layer 1 (dirt) towards the zones. Saved to <paramref name="dataPath"/>. Shared with <see cref="CitySceneBuilder"/>.
        /// </summary>
        internal static Terrain MakeTerrain(Transform parent, List<Bounds> zones, string dataPath, TerrainLayer[] layers, float half, float hillAmp, float noiseOffset)
        {
            const int res = 129; float size = half * 2f;
            var data = new TerrainData { heightmapResolution = res, alphamapResolution = 128 };
            data.size = new Vector3(size, hillAmp * 2f, size);
            data.terrainLayers = layers;
            var heights = new float[res, res];
            for (int y = 0; y < res; y++) for (int x = 0; x < res; x++)
            {
                float px = x / (res - 1f) * size - half, pz = y / (res - 1f) * size - half;
                float t = Mathf.SmoothStep(0f, 1f, ZoneDist(px, pz, zones) / 6f);
                heights[y, x] = 0.5f + 0.5f * t * (Mathf.PerlinNoise(px * 0.06f + noiseOffset, pz * 0.06f + noiseOffset) * 2f - 1f);
            }
            data.SetHeights(0, 0, heights);

            int ar = data.alphamapResolution; var alpha = new float[ar, ar, 2];
            for (int y = 0; y < ar; y++) for (int x = 0; x < ar; x++)
            {
                float dirt = 1f - Mathf.SmoothStep(0f, 1f, ZoneDist(x / (ar - 1f) * size - half, y / (ar - 1f) * size - half, zones) / 7f);
                alpha[y, x, 0] = 1f - dirt; alpha[y, x, 1] = dirt;
            }
            data.SetAlphamaps(0, 0, alpha);

            // Save the asset, then attach the splatmap textures to it explicitly so they are not lost.
            EnsureFolder("Assets/_Project/Art/Terrain");
            AssetDatabase.DeleteAsset(dataPath);
            AssetDatabase.CreateAsset(data, dataPath);
            foreach (Texture2D splat in data.alphamapTextures)
                if (!AssetDatabase.Contains(splat)) AssetDatabase.AddObjectToAsset(splat, data);
            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssetIfDirty(data);
            GameObject go = Terrain.CreateTerrainGameObject(data);
            go.name = "Terrain"; go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(-half, -hillAmp, -half); // height 0.5 -> world y 0
            var made = go.GetComponent<Terrain>();
            if (GraphicsSettings.currentRenderPipeline != null) made.materialTemplate = GraphicsSettings.currentRenderPipeline.defaultTerrainMaterial;
            return made;
        }

        internal static TerrainLayer Layer(string path, Color tint, float tile)
        {
            TerrainLayer l = AssetDatabase.LoadAssetAtPath<TerrainLayer>(path);
            if (l == null) { EnsureFolder("Assets/_Project/Art/Terrain"); l = new TerrainLayer(); AssetDatabase.CreateAsset(l, path); }
            l.diffuseTexture = Tinted(Path.ChangeExtension(path, ".png"), tint); // URP terrain ignores layer tint, so bake it
            l.tileSize = Vector2.one * tile;
            EditorUtility.SetDirty(l);
            return l;
        }

        // Grayscale of the noise texture multiplied by tint, saved as a PNG asset.
        private static Texture2D Tinted(string path, Color tint)
        {
            const int n = 256;
            RenderTexture rt = RenderTexture.GetTemporary(n, n, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            Graphics.Blit(AssetDatabase.LoadAssetAtPath<Texture2D>(NoiseTexPath), rt);
            RenderTexture prev = RenderTexture.active; RenderTexture.active = rt;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            tex.ReadPixels(new Rect(0, 0, n, n), 0, 0);
            RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt);
            Color[] px = tex.GetPixels();
            for (int i = 0; i < px.Length; i++) { Color c = tint * (0.6f + 0.8f * px[i].grayscale); c.a = 1f; px[i] = c; }
            tex.SetPixels(px);
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        // XZ distance from a point to the nearest zone (0 inside).
        private static float ZoneDist(float x, float z, List<Bounds> zones)
        {
            float best = float.MaxValue;
            for (int i = 0; i < zones.Count; i++)
            {
                Bounds b = zones[i];
                float dx = Mathf.Max(Mathf.Abs(x - b.center.x) - b.extents.x, 0f), dz = Mathf.Max(Mathf.Abs(z - b.center.z) - b.extents.z, 0f);
                best = Mathf.Min(best, Mathf.Sqrt(dx * dx + dz * dz));
            }
            return best;
        }

        private static float H(float x, float z) => terrain != null ? terrain.SampleHeight(new Vector3(x, 0f, z)) + terrain.transform.position.y : 0f;

        // Dense tree/rock ring that hides the map edge; leaves a gap where the road exits.
        private static void BuildBorder(Transform nature, System.Random rng)
        {
            for (int i = 0; i < 90; i++)
            {
                float a = Range(rng, 0f, Mathf.PI * 2f), r = Range(rng, 38f, 48f);
                float x = Mathf.Cos(a) * r, z = Mathf.Sin(a) * r;
                string asset = i % 6 == 5 ? Rocks[rng.Next(Rocks.Length)] : Trees[rng.Next(10)]; // CommonTree + Pine only
                if (Mathf.Abs(x) < 6f) continue;
                Spawn(NDir + asset, nature, new Vector3(x, H(x, z), z), Quaternion.Euler(0f, Range(rng, 0f, 360f), 0f), Vector3.one * Range(rng, 1f, 1.4f));
            }
        }

        private static void BuildRoad(Transform parent, System.Random rng, List<Bounds> blocked)
        {
            // Keep central Z-axis road corridor clear of houses and nature.
            blocked.Add(new Bounds(new Vector3(0f, 1f, 0f), new Vector3(6.0f, 12f, MapHalf * 2f + 4f)));
            // Two columns of main pieces, packed by their measured bounds so nothing overlaps.
            var placed = new List<Bounds>();
            float roadHalf = 0f;
            for (float z = -MapHalf; z <= MapHalf - 2f;)
            {
                float rowDepth = 0f;
                for (int s = -1; s <= 1; s += 2)
                {
                    GameObject go = Spawn(NDir + RoadPieces[rng.Next(0, 3)], parent, Vector3.zero, Quaternion.Euler(0f, rng.Next(0, 2) * 180f, 0f));
                    if (go == null) continue;
                    Bounds b = MeasureBounds(go);
                    go.transform.position += new Vector3(s * (b.extents.x + 0.05f) - b.center.x, 0.01f, z + b.extents.z - b.center.z);
                    placed.Add(MeasureBounds(go));
                    rowDepth = Mathf.Max(rowDepth, b.size.z);
                    roadHalf = Mathf.Max(roadHalf, b.size.x + 0.05f);
                }
                if (rowDepth < 0.1f) break;
                z += rowDepth + 0.1f;
            }
            // Small stones only along the road edges, skipped if they would overlap anything.
            for (int i = 0; i < 30; i++)
            {
                float x = (rng.Next(0, 2) == 0 ? -1f : 1f) * Range(rng, roadHalf + 0.2f, roadHalf + 0.9f);
                GameObject go = Spawn(NDir + RoadPieces[rng.Next(3, RoadPieces.Length)], parent, new Vector3(x, 0.01f, Range(rng, -MapHalf + 2f, MapHalf - 2f)), Quaternion.Euler(0f, Range(rng, 0f, 360f), 0f));
                if (go == null) continue;
                Bounds b = MeasureBounds(go);
                if (OverlapsAny(b, placed)) Object.DestroyImmediate(go); else placed.Add(b);
            }
        }

        private static void BuildCaravanAndMarket(Transform market, Transform props, List<Bounds> blocked)
        {
            var caravan = new (string p, float x, float z, float yaw)[] {
                (VDir + "Prop_Wagon.fbx", 0.4f, -6.5f, 10f), (VDir + "Prop_Wagon.fbx", -0.6f, -14.0f, -7f),
                (PDir + "Barrel.fbx", 2.2f, -6.8f, 0f), (PDir + "Barrel.fbx", 2.8f, -6.2f, 40f),
                (VDir + "Prop_Crate.fbx", 2.4f, -7.8f, 18f), (PDir + "Bag.fbx", 1.8f, -8.3f, -25f),
                (PDir + "Crate_Wooden.fbx", -2.3f, -14.2f, 15f), (PDir + "Bag.fbx", -2.4f, -13.1f, 65f),
                (PDir + "Barrel.fbx", -2.0f, -15.3f, 0f), (PDir + "Bench.fbx", 4.3f, -5.2f, 90f)
            };
            for (int i = 0; i < caravan.Length; i++) Spawn(caravan[i].p, props, new Vector3(caravan[i].x, 0f, caravan[i].z), Quaternion.Euler(0f, caravan[i].yaw, 0f));

            var stalls = new (string p, float x, float y, float z, float yaw)[] {
                (PDir + "Stall_Cart_Empty.fbx", 5.6f, 0f, -3.5f, -90f), (PDir + "Stall_Empty.fbx", 5.5f, 0f, -0.3f, -82f),
                (PDir + "Stall_Empty.fbx", 5.3f, 0f, 2.1f, -98f), (PDir + "FarmCrate_Apple.fbx", 4.3f, 0f, -2.5f, 12f),
                (PDir + "FarmCrate_Carrot.fbx", 4.2f, 0f, -1.6f, -8f), (PDir + "Barrel_Apples.fbx", 4.3f, 0f, 0.7f, 30f),
                (PDir + "Barrel_Apples.fbx", 4.5f, 0f, 3.0f, 0f), (PDir + "Banner_1.fbx", 5.5f, 2.2f, -0.3f, 180f)
            };
            for (int i = 0; i < stalls.Length; i++) Spawn(stalls[i].p, market, new Vector3(stalls[i].x, stalls[i].y, stalls[i].z), Quaternion.Euler(0f, stalls[i].yaw, 0f));
            blocked.Add(new Bounds(new Vector3(5.4f, 1.5f, -1.0f), new Vector3(5.2f, 8f, 10.5f)));
        }

        private static void BuildHouses(Transform houses, Transform props, List<Bounds> blocked)
        {
            var specs = new (string n, Vector3 p, float y, int c, int r, string wp, string ca, string ra, string ga, bool b)[] {
                ("Inn_Main", new Vector3(11.5f, 0f, 9.0f), 90f, 3, 4, "Wall_UnevenBrick", "Corner_Exterior_Brick.fbx", "Roof_RoundTiles_6x8.fbx", "Roof_Front_Brick6.fbx", true),
                ("House_Merchant", new Vector3(11.0f, 0f, -11.5f), 90f, 2, 3, "Wall_Plaster", "Corner_Exterior_Wood.fbx", "Roof_RoundTiles_4x6.fbx", "Roof_Front_Brick4.fbx", true),
                ("House_Smithy", new Vector3(-9.5f, 0f, 6.5f), 0f, 2, 3, "Wall_Plaster", "Corner_Exterior_Wood.fbx", "Roof_RoundTiles_4x6.fbx", "Roof_Front_Brick4.fbx", false),
                ("House_Cottage", new Vector3(-9.5f, 0f, -11.5f), 0f, 2, 2, "Wall_UnevenBrick", "Corner_Exterior_Brick.fbx", "Roof_RoundTiles_4x4.fbx", "Roof_Front_Brick4.fbx", false)
            };
            for (int k = 0; k < specs.Length; k++)
            {
                var s = specs[k];
                Transform root = Group(s.n, houses);
                GameObject sample = Spawn(VDir + s.wp + "_Straight.fbx", root, Vector3.zero, Quaternion.identity);
                if (sample == null) continue;
                Bounds wb = MeasureBounds(sample); // Measure actual wall module size from renderers.
                float w = wb.size.x > 0.1f ? wb.size.x : 2f, h = wb.size.y > 0.1f ? wb.size.y : 3.1f;
                float halfW = s.c * w * 0.5f, halfD = s.r * w * 0.5f;
                int doorCol = s.c / 2;

                for (int i = 0; i < s.c; i++)
                {
                    float x = -halfW + (i + 0.5f) * w; Vector3 fp = new Vector3(x, 0f, -halfD);
                    if (i == doorCol)
                    {
                        Spawn(VDir + s.wp + "_Door_Flat.fbx", root, fp, Quaternion.identity);
                        Spawn(VDir + "DoorFrame_Flat_WoodDark.fbx", root, fp, Quaternion.identity);
                        Spawn(VDir + "Door_1_Flat.fbx", root, fp + new Vector3(-0.52f, 0f, -0.04f), Quaternion.Euler(0f, -15f, 0f));
                        AddLight(Spawn(PDir + "Lantern_Wall.fbx", root, fp + new Vector3(0.85f, 1.75f, -0.22f), Quaternion.Euler(0f, 180f, 0f)), new Vector3(0f, 0.35f, 0.95f));
                        AddLight(Spawn(PDir + "Torch_Metal.fbx", root, fp + new Vector3(-0.85f, 1.85f, -0.22f), Quaternion.Euler(0f, 180f, 0f)), new Vector3(0f, 0.35f, 0.35f));
                    }
                    else
                    {
                        Spawn(VDir + s.wp + "_Window_Wide_Flat.fbx", root, fp, Quaternion.identity);
                        Spawn(VDir + "Window_Wide_Flat1.fbx", root, fp, Quaternion.identity);
                        Spawn(VDir + "Prop_WoodenFence_Single.fbx", root, new Vector3(x, 0f, -halfD - 1.75f), Quaternion.identity);
                    }
                    if (i == 0) sample.transform.SetLocalPositionAndRotation(new Vector3(x, 0f, halfD), Quaternion.Euler(0f, 180f, 0f) * sample.transform.localRotation);
                    else Spawn(VDir + s.wp + (i % 2 == 1 ? "_Window_Wide_Flat.fbx" : "_Straight.fbx"), root, new Vector3(x, 0f, halfD), Quaternion.Euler(0f, 180f, 0f));
                }
                for (int j = 0; j < s.r; j++)
                {
                    float z = -halfD + (j + 0.5f) * w; bool win = j == s.r / 2;
                    string side = VDir + s.wp + (win ? "_Window_Wide_Flat.fbx" : "_Straight.fbx");
                    Spawn(side, root, new Vector3(-halfW, 0f, z), Quaternion.Euler(0f, 90f, 0f));
                    Spawn(side, root, new Vector3(halfW, 0f, z), Quaternion.Euler(0f, -90f, 0f));
                    if (win) { Spawn(VDir + "Window_Wide_Flat1.fbx", root, new Vector3(-halfW, 0f, z), Quaternion.Euler(0f, 90f, 0f)); Spawn(VDir + "Window_Wide_Flat1.fbx", root, new Vector3(halfW, 0f, z), Quaternion.Euler(0f, -90f, 0f)); }
                }
                float cw = halfW + 0.1f, cd = halfD + 0.1f, roofY = h - 0.12f;
                for (int cx = -1; cx <= 1; cx += 2) for (int cz = -1; cz <= 1; cz += 2) Spawn(VDir + s.ca, root, new Vector3(cx * cw, 0f, cz * cd), Quaternion.identity);
                Spawn(VDir + s.ra, root, new Vector3(0f, roofY, 0f), Quaternion.identity);
                Spawn(VDir + s.ga, root, new Vector3(0f, roofY, -halfD), Quaternion.identity);
                Spawn(VDir + s.ga, root, new Vector3(0f, roofY, halfD), Quaternion.Euler(0f, 180f, 0f));
                Spawn(VDir + "Prop_Chimney.fbx", root, new Vector3(halfW * 0.45f, roofY + 0.4f, halfD * 0.3f), Quaternion.identity);
                if (s.b) Spawn(PDir + "Banner_2.fbx", root, new Vector3(-halfW * 0.5f, 2.35f, -halfD - 0.25f), Quaternion.Euler(0f, 90f, 0f));

                root.SetPositionAndRotation(s.p, Quaternion.Euler(0f, s.y, 0f));
                Spawn(PDir + "Bench.fbx", props, root.TransformPoint(new Vector3(-halfW + w * 0.5f, 0f, -halfD - 0.85f)), Quaternion.Euler(0f, s.y, 0f), Vector3.one * 0.75f);
                Bounds hb = MeasureBounds(root.gameObject); hb.Expand(new Vector3(3.2f, 4f, 3.2f)); blocked.Add(hb);
            }
        }

        private static void BuildNature(Transform nature, System.Random rng, List<Bounds> blocked)
        {
            // Scatter ~120 nature props outside road, market, and house bounds.
            for (int i = 0; i < 120; i++)
            {
                bool outer = i >= 24 && i < 30;
                string asset = i < 30 ? Trees[rng.Next(Trees.Length)] : i < 52 ? Bushes[rng.Next(Bushes.Length)] : i < 70 ? Rocks[rng.Next(Rocks.Length)] : i < 100 ? Grass[rng.Next(Grass.Length)] : Flowers[rng.Next(Flowers.Length)];
                for (int attempt = 0; attempt < 30; attempt++)
                {
                    float x = Range(rng, -38f, 38f), z = Range(rng, -38f, 38f);
                    if (outer && Mathf.Abs(x) < 17f && Mathf.Abs(z) < 18f) continue;
                    GameObject go = Spawn(NDir + asset, nature, new Vector3(x, H(x, z), z), Quaternion.Euler(0f, Range(rng, 0f, 360f), 0f), Vector3.one * Range(rng, 0.8f, 1.2f));
                    if (go == null) break;
                    Bounds b = MeasureBounds(go);
                    if (!OverlapsAny(b, blocked)) { if (i < 70) blocked.Add(b); break; }
                    Object.DestroyImmediate(go);
                }
            }
        }

        private static void BuildLightingAndCamera(Transform lighting)
        {
            // Warm sunset directional light, evening fog, and isometric main camera.
            Transform sunT = Group("Directional Light", lighting); sunT.rotation = Quaternion.Euler(35f, -35f, 0f);
            Light sun = sunT.gameObject.AddComponent<Light>();
            sun.type = LightType.Directional; sun.color = new Color(1f, 0.72f, 0.45f); sun.intensity = 1.8f; sun.shadows = LightShadows.Soft;
            RenderSettings.sun = sun; RenderSettings.fog = true; RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.24f, 0.18f, 0.20f); RenderSettings.fogDensity = 0.005f;
            RenderSettings.ambientMode = AmbientMode.Trilight; RenderSettings.ambientSkyColor = new Color(0.45f, 0.30f, 0.25f);
            RenderSettings.ambientEquatorColor = new Color(0.32f, 0.22f, 0.20f); RenderSettings.ambientGroundColor = new Color(0.12f, 0.09f, 0.08f);

            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            camGo.transform.rotation = Quaternion.Euler(32f, 45f, 0f); // lowish pitch so relief reads; top of view stays inside the map
            // Narrow-FOV perspective: still reads as isometric but shows depth/height.
            // 55 m keeps the top edge of the view (~49 m past centre) inside the 60 m map.
            camGo.transform.position = -camGo.transform.forward * 55f;
            Camera cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 30f; cam.nearClipPlane = 1f; cam.farClipPlane = 250f;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = RenderSettings.fogColor; // blend the far edge into fog
        }

        private static GameObject Spawn(string path, Transform parent, Vector3 pos, Quaternion rot, Vector3? scale = null)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null) { Debug.LogWarning("InnSceneBuilder: Missing prefab at " + path); return null; }
            var go = PrefabUtility.InstantiatePrefab(prefab, parent) as GameObject;
            if (go == null) return null;
            // Keep the FBX root's axis-conversion rotation/scale (e.g. -90 X) and apply ours on top.
            go.transform.SetLocalPositionAndRotation(pos, rot * prefab.transform.localRotation);
            if (scale.HasValue) go.transform.localScale = Vector3.Scale(prefab.transform.localScale, scale.Value);
            return go;
        }

        private static void AddLight(GameObject owner, Vector3 offset)
        {
            if (owner == null) return;
            Transform t = Group("Point Light", owner.transform); t.localPosition = offset;
            Light l = t.gameObject.AddComponent<Light>();
            l.type = LightType.Point; l.color = new Color(1f, 0.55f, 0.16f); l.range = 6f; l.intensity = 4.5f;
        }

        private static Bounds MeasureBounds(GameObject go)
        {
            Renderer[] rs = go.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
            Bounds b = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
            return b;
        }

        private static bool OverlapsAny(Bounds b, List<Bounds> list) { for (int i = 0; i < list.Count; i++) if (b.Intersects(list[i])) return true; return false; }
        private static Transform Group(string name, Transform parent) { var go = new GameObject(name); go.transform.SetParent(parent, false); return go.transform; }
        private static float Range(System.Random rng, float min, float max) => min + (float)rng.NextDouble() * (max - min);
        private static void EnsureFolder(string path)
        {
            string[] parts = path.Split('/'); string cur = parts[0];
            for (int i = 1; i < parts.Length; i++) { string next = cur + "/" + parts[i]; if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(cur, parts[i]); cur = next; }
        }
    }
}
