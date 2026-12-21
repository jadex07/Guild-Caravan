using Game.Runtime;
using Game.Simulation;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.Editor
{
    public static class WorldMapSceneBuilder
    {
        public const string ScenePath = "Assets/_Project/Scenes/WorldMap.unity";

        /// <summary>
        /// The first build's city assets; after that Data/Map/Cities is the data. The order is kept: the region tables
        /// below follow it. Positions are in road units: road costs are these distances, the map draws them MapScale bigger.
        /// </summary>
        private static readonly (string name, Vector2 pos, int houses)[] Seed =
        {
            (SceneNames.HomeCity, new Vector2(0f, 0f), 2),
            ("Kumkale", new Vector2(-30f, -22f), 3),
            ("Demirgecit", new Vector2(28f, -18f), 3),
            ("Yesilvadi", new Vector2(-24f, 26f), 4),
            ("Tuzla", new Vector2(32f, 24f), 3)
        };

        /// <summary>The cities in map units, loaded from their assets when the map is built.</summary>
        private static (string name, Vector3 pos, int houses)[] Cities = new (string, Vector3, int)[0];

        private static (string name, Vector3 pos, int houses)[] LoadCities()
        {
            const string dir = "Assets/_Project/Data/Map/Cities";
            AssetUtil.EnsureFolder(dir);
            var cities = new (string name, Vector3 pos, int houses)[Seed.Length];
            for (int i = 0; i < Seed.Length; i++)
            {
                string path = dir + "/" + Seed[i].name + ".asset";
                var d = AssetDatabase.LoadAssetAtPath<CityData>(path);
                if (d == null)
                {
                    d = ScriptableObject.CreateInstance<CityData>();
                    d.cityName = Seed[i].name;
                    d.position = Seed[i].pos;
                    d.houses = Seed[i].houses;
                    AssetDatabase.CreateAsset(d, path);
                }
                cities[i] = (d.cityName, new Vector3(d.position.x, 0f, d.position.y) * WorldMapInput.MapScale, d.houses);
            }
            return cities;
        }

        /// <summary>The road network: no road between Han and Tuzla, so Tuzla has two ways in.</summary>
        private static readonly (string a, string b)[] Roads =
        {
            (SceneNames.HomeCity, "Kumkale"),
            (SceneNames.HomeCity, "Demirgecit"),
            (SceneNames.HomeCity, "Yesilvadi"),
            ("Kumkale", "Yesilvadi"),
            ("Yesilvadi", "Tuzla"),
            ("Demirgecit", "Tuzla")
        };

        /// <summary>A heap of rocks beside the road where the cave opens.</summary>
        private static void CaveMarker(CaveData cave)
        {
            if (cave == null)
                return;
            Vector3 a = Vector3.zero, b = Vector3.zero;
            foreach (var c in Cities)
            {
                if (c.name == cave.roadA) a = c.pos;
                if (c.name == cave.roadB) b = c.pos;
            }
            Vector3 at = Vector3.Lerp(a, b, cave.along);
            Vector3 side = Vector3.Cross(Vector3.up, (b - a).normalized) * 3.5f;
            Transform group = AssetUtil.Group("Cave");
            AssetUtil.Spawn(AssetUtil.Nature + "Rock_Medium_1.fbx", group, at + side, Quaternion.Euler(0f, 20f, 0f), 2.6f);
            AssetUtil.Spawn(AssetUtil.Nature + "Rock_Medium_2.fbx", group, at + side * 1.4f + Vector3.forward * 1.6f, Quaternion.Euler(0f, 130f, 0f), 2.2f);
            AssetUtil.Spawn(AssetUtil.Nature + "Rock_Medium_3.fbx", group, at + side * 1.3f - Vector3.forward * 1.6f, Quaternion.Euler(0f, 250f, 0f), 2f);
        }

        /// <summary>Loads the wayside events and puts who waits there beside the road: a keeper at a fence gate, a fallen traveller, a trader's cart.</summary>
        private static RoadEventData[] WaysideMarkers()
        {
            string[] guids = AssetDatabase.FindAssets("t:RoadEventData", new[] { "Assets/_Project/Data/Wayside" });
            var events = new RoadEventData[guids.Length];
            Transform group = AssetUtil.Group("Wayside");
            const string units = "Assets/_Project/Prefabs/Units/";
            for (int i = 0; i < guids.Length; i++)
            {
                RoadEventData e = events[i] = AssetDatabase.LoadAssetAtPath<RoadEventData>(AssetDatabase.GUIDToAssetPath(guids[i]));
                Vector3 a = Vector3.zero, b = Vector3.zero;
                foreach (var c in Cities)
                {
                    if (c.name == e.roadA) a = c.pos;
                    if (c.name == e.roadB) b = c.pos;
                }
                Vector3 at = Vector3.Lerp(a, b, e.along), dir = (b - a).normalized;
                Vector3 side = Vector3.Cross(Vector3.up, dir);
                Quaternion faceRoad = Quaternion.LookRotation(-side);
                GameObject who;
                if (e.kind == RoadEvent.Bridge)
                {
                    who = AssetUtil.Spawn(units + "Guard.prefab", group, at + side * 2.6f, faceRoad, 1.6f);
                    AssetUtil.Spawn(AssetUtil.Village + "Prop_WoodenFence_Single.fbx", group, at + side * 3.6f, Quaternion.LookRotation(dir), 1.6f);
                    AssetUtil.Spawn(AssetUtil.Village + "Prop_WoodenFence_Single.fbx", group, at - side * 3.6f, Quaternion.LookRotation(dir), 1.6f);
                }
                else if (e.kind == RoadEvent.Wounded)
                    who = AssetUtil.Spawn(units + "Archer.prefab", group, at + side * 2.6f + Vector3.up * 0.3f, faceRoad * Quaternion.Euler(0f, 0f, 80f), 1.6f);
                else
                {
                    who = AssetUtil.Spawn(units + "Merchant.prefab", group, at + side * 2.4f, faceRoad, 1.6f);
                    AssetUtil.Spawn(AssetUtil.Props + "Stall_Cart_Empty.fbx", group, at + side * 4.6f, faceRoad, 1.4f);
                }
                Animator anim = who != null ? who.GetComponentInChildren<Animator>() : null;
                if (anim != null)
                    anim.runtimeAnimatorController = MarchController(); // idle, not a T-pose
            }
            return events;
        }

        private static readonly string[] Rocks = { "Rock_Medium_1.fbx", "Rock_Medium_2.fbx", "Rock_Medium_3.fbx" };

        [MenuItem("Kervan/Dunya Haritasini Kur")]
        public static void Build()
        {
            Cities = LoadCities();
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            AssetUtil.Sun(new Vector3(38f, -40f, 0f), new Color(1f, 0.95f, 0.85f), 1.3f); // low enough for the hills to cast shade

            BuildTerrain(AssetUtil.Group("Ground"));

            string[] housePaths = BuildingPrefabs.Paths;
            Transform cityGroup = AssetUtil.Group("Cities");
            for (int i = 0; i < Cities.Length; i++)
                BuildCity(cityGroup, Cities[i].name, Cities[i].pos, Cities[i].houses, housePaths, i);

            Scatter(AssetUtil.Group("Nature"));
            RoadData roadData = BuildRoads(AssetUtil.Group("Roads"));

            // The caravan: an invisible head that drives the roads, and the train of people and wagons behind it.
            var caravanGo = new GameObject("Caravan");
            caravanGo.transform.position = Cities[0].pos;
            CaravanMover mover = caravanGo.AddComponent<CaravanMover>();
            mover.speed = 9f;
            EncounterData ambush = AssetDatabase.LoadAssetAtPath<EncounterData>("Assets/_Project/Data/Encounters/TestAmbush.asset");
            CaravanTrain train = new GameObject("CaravanTrain").AddComponent<CaravanTrain>();
            train.head = mover;
            train.party = ambush;
            train.wagon = AssetUtil.Model(AssetUtil.Village + "Prop_Wagon.fbx");
            train.puller = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Units/Goblin.prefab");
            train.march = MarchController();

            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            camGo.transform.SetPositionAndRotation(new Vector3(2f, 120f, -130f), Quaternion.Euler(42f, 0f, 0f)); // the edge mountains form the skyline
            Camera cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 45f;
            cam.nearClipPlane = 1f;
            cam.farClipPlane = 600f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Haze;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = Haze;
            RenderSettings.fogStartDistance = 220f;
            RenderSettings.fogEndDistance = 430f;

            WorldMapInput input = new GameObject("WorldMap").AddComponent<WorldMapInput>();
            input.cam = cam;
            input.caravan = mover;
            input.train = train;
            input.ambush = ambush;
            MapCamera follow = camGo.AddComponent<MapCamera>();
            follow.input = input;
            follow.target = caravanGo.transform;
            input.roads = roadData;
            input.cave = AssetDatabase.LoadAssetAtPath<CaveData>("Assets/_Project/Data/Caves/GoblinCave.asset");
            CaveMarker(input.cave);
            input.wayside = WaysideMarkers();
            LineRenderer line = input.gameObject.AddComponent<LineRenderer>();
            // Unlit: a line renderer has no normals, and a lit shader turns that into NaN pixels that bloom spreads.
            Material routeMat = AssetUtil.ColorMaterial("Assets/_Project/Art/Materials/RouteLine.mat", new Color(1f, 0.82f, 0.25f));
            routeMat.shader = Shader.Find("Universal Render Pipeline/Unlit");
            routeMat.SetColor("_BaseColor", new Color(1f, 0.82f, 0.25f));
            line.sharedMaterial = routeMat;
            line.widthMultiplier = 0.5f; // on the ground, under the marching feet
            line.positionCount = 0;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            input.routeLine = line;

            EditorSceneManager.SaveScene(scene, ScenePath);
        }

        /// <summary>Saves the road asset; the roads themselves are painted on the terrain.</summary>
        private static RoadData BuildRoads(Transform parent)
        {
            const string path = "Assets/_Project/Data/Map/Roads.asset";
            AssetUtil.EnsureFolder("Assets/_Project/Data/Map");
            var data = AssetDatabase.LoadAssetAtPath<RoadData>(path);
            if (data == null)
            {
                data = ScriptableObject.CreateInstance<RoadData>();
                AssetDatabase.CreateAsset(data, path);
            }
            data.roads = new RoadData.Road[Roads.Length];
            for (int i = 0; i < Roads.Length; i++)
                data.roads[i] = new RoadData.Road { a = Roads[i].a, b = Roads[i].b };
            EditorUtility.SetDirty(data);
            return data;
        }

        private static Vector3 CityPos(string name)
        {
            foreach (var c in Cities)
                if (c.name == name)
                    return c.pos;
            throw new System.ArgumentException(name);
        }

        private static void BuildCity(Transform parent, string name, Vector3 pos, int houses, string[] housePaths, int seed)
        {
            Transform root = AssetUtil.Group(name, parent);
            root.position = pos;
            root.gameObject.AddComponent<City>().cityName = name;
            BoxCollider col = root.gameObject.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 4f, 0f);
            col.size = new Vector3(24f, 8f, 24f);

            var rng = new System.Random(seed * 7919 + 13);
            for (int h = 0; h < houses; h++)
            {
                float angle = h * Mathf.PI * 2f / houses + (float)rng.NextDouble() * 0.6f;
                Vector3 offset = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * 4.5f * WorldMapInput.MapScale;
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(housePaths[rng.Next(housePaths.Length)]);
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root);
                go.transform.SetLocalPositionAndRotation(offset, Quaternion.Euler(0f, rng.Next(4) * 90f, 0f));
            }
        }

        private static readonly Color Haze = new Color(0.74f, 0.80f, 0.84f);
        private const float Half = 180f, Peak = 90f;
        private const string TerrainDir = "Assets/_Project/Art/Terrain/";

        /// <summary>Metres from the nearest road, or from the edge of a town's 14 m plot.</summary>
        private static float Clearance(float x, float z)
        {
            var p = new Vector3(x, 0f, z);
            float best = float.MaxValue;
            foreach (var c in Cities)
                best = Mathf.Min(best, Vector3.Distance(p, c.pos) - 14f);
            foreach (var r in Roads)
                best = Mathf.Min(best, DistToSegment(p, CityPos(r.a), CityPos(r.b)));
            return best;
        }

        private static float Blob(float x, float z, float cx, float cz, float sigma)
            => Mathf.Exp(-((x - cx) * (x - cx) + (z - cz) * (z - cz)) / (2f * sigma * sigma));

        /// <summary>
        /// Ground height: flat along the roads and in the towns; rolling hills elsewhere; a mountain between Han and
        /// Tuzla (why no road joins them), dunes by Kumkale, hills in the south and a ring of mountains round the edge.
        /// </summary>
        private static float Height(float x, float z)
        {
            float mask = Mathf.SmoothStep(0f, 1f, (Clearance(x, z) - 3f) / 16f);
            float hills = Mathf.PerlinNoise(x * 0.025f + 7f, z * 0.025f + 7f) * 5f;
            float massif = 46f * Blob(x, z, 26f, 18f, 13f) * (0.75f + 0.5f * Mathf.PerlinNoise(x * 0.08f, z * 0.08f));
            float dunes = 8f * Blob(x, z, -36f, 3f, 9f);
            float south = 16f * Blob(x, z, 0f, -58f, 16f);
            float r = new Vector2(x / 100f, z / 86f).magnitude;
            float rim = 75f * Mathf.SmoothStep(0f, 1f, (r - 1f) / 0.45f) * (0.6f + 0.6f * Mathf.PerlinNoise(x * 0.04f + 50f, z * 0.04f + 50f));
            return mask * (hills + massif + dunes + south + rim);
        }

        /// <summary>Which town's land a spot belongs to: the nearest one.</summary>
        private static int Region(float x, float z)
        {
            int best = 0;
            for (int i = 1; i < Cities.Length; i++)
                if (Vector2.Distance(new Vector2(x, z), new Vector2(Cities[i].pos.x, Cities[i].pos.z)) < Vector2.Distance(new Vector2(x, z), new Vector2(Cities[best].pos.x, Cities[best].pos.z)))
                    best = i;
            return best;
        }

        /// <summary>
        /// The ground: <see cref="Height"/> as a terrain, painted with each town's own ground (the layers the city
        /// scenes use, only read here), rock on the heights and dirt on the roads.
        /// </summary>
        private static void BuildTerrain(Transform parent)
        {
            AssetUtil.EnsureFolder(TerrainDir + "Map");
            var layers = new List<TerrainLayer> { InnSceneBuilder.Layer(TerrainDir + "Map/Grass.terrainlayer", new Color(0.42f, 0.55f, 0.28f), 8f) };
            int[] townLayer = new int[Cities.Length];
            for (int i = 0; i < Cities.Length; i++)
            {
                TerrainLayer own = AssetDatabase.LoadAssetAtPath<TerrainLayer>(TerrainDir + "City/" + Cities[i].name + "_Ground.terrainlayer");
                townLayer[i] = own != null ? layers.Count : 0;
                if (own != null)
                    layers.Add(own);
            }
            int rock = Cities.Length - 1;
            for (int i = 0; i < Cities.Length; i++)
                if (Cities[i].name == "Demirgecit")
                    rock = townLayer[i];
            int road = layers.Count;
            layers.Add(InnSceneBuilder.Layer(TerrainDir + "Map/Road.terrainlayer", new Color(0.56f, 0.45f, 0.30f), 4f));

            const int res = 257;
            float size = Half * 2f;
            var data = new TerrainData { heightmapResolution = res, alphamapResolution = 256 };
            data.size = new Vector3(size, Peak, size);
            data.terrainLayers = layers.ToArray();
            var heights = new float[res, res];
            for (int y = 0; y < res; y++)
                for (int x = 0; x < res; x++)
                    heights[y, x] = Mathf.Clamp01(Height(x / (res - 1f) * size - Half, y / (res - 1f) * size - Half) / Peak);
            data.SetHeights(0, 0, heights);

            int ar = data.alphamapResolution;
            var alpha = new float[ar, ar, layers.Count];
            var w = new float[layers.Count];
            for (int y = 0; y < ar; y++)
                for (int x = 0; x < ar; x++)
                {
                    float px = x / (ar - 1f) * size - Half, pz = y / (ar - 1f) * size - Half;
                    System.Array.Clear(w, 0, w.Length);
                    w[0] = 0.3f;
                    for (int i = 0; i < Cities.Length; i++)
                        w[townLayer[i]] += Blob(px, pz, Cities[i].pos.x, Cities[i].pos.z, 26f);
                    w[rock] += 2f * Mathf.SmoothStep(0f, 1f, (Height(px, pz) - 10f) / 14f);
                    float dirt = 1f - Mathf.SmoothStep(0f, 1f, (Clearance(px, pz) + 14f - 8f) / 4f); // town squares
                    var p = new Vector3(px, 0f, pz);
                    foreach (var r in Roads)
                        dirt = Mathf.Max(dirt, 1f - Mathf.SmoothStep(0f, 1f, (DistToSegment(p, CityPos(r.a), CityPos(r.b)) - 2.2f) / 1.8f));
                    float sum = 0f;
                    for (int l = 0; l < road; l++)
                        sum += w[l];
                    for (int l = 0; l < road; l++)
                        alpha[y, x, l] = (1f - dirt) * w[l] / sum;
                    alpha[y, x, road] = dirt;
                }
            data.SetAlphamaps(0, 0, alpha);

            string path = TerrainDir + "Map/MapTerrain.asset";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(data, path);
            foreach (Texture2D splat in data.alphamapTextures)
                if (!AssetDatabase.Contains(splat))
                    AssetDatabase.AddObjectToAsset(splat, data);
            data.SetAlphamaps(0, 0, alpha); // again: with more than one splat texture the first write does not survive the save
            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssets();
            GameObject go = Terrain.CreateTerrainGameObject(data);
            go.name = "Terrain";
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(-Half, -0.05f, -Half);
            var t = go.GetComponent<Terrain>();
            if (UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline != null)
                t.materialTemplate = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline.defaultTerrainMaterial;
        }

        // What grows in each town's land (same order as Cities): Han, Kumkale, Demirgecit, Yesilvadi, Tuzla.
        private static readonly string[][] RegionTrees =
        {
            new[] { "CommonTree_1.fbx", "CommonTree_2.fbx", "CommonTree_3.fbx", "Pine_1.fbx", "Pine_2.fbx" },
            new[] { "DeadTree_1.fbx", "DeadTree_2.fbx", "DeadTree_3.fbx", "DeadTree_4.fbx" },
            new[] { "Pine_1.fbx", "Pine_2.fbx", "Pine_3.fbx", "Pine_4.fbx", "Pine_5.fbx" },
            new[] { "CommonTree_1.fbx", "CommonTree_2.fbx", "CommonTree_3.fbx", "CommonTree_4.fbx", "CommonTree_5.fbx", "Bush_Common_Flowers.fbx", "Bush_Common.fbx" },
            new[] { "Pine_3.fbx", "Pine_4.fbx", "Pine_5.fbx" }
        };
        private static readonly float[] RegionDensity = { 0.8f, 0.3f, 0.75f, 1f, 0.45f };
        private static readonly float[] RegionRocks = { 0.08f, 0.3f, 0.35f, 0.05f, 0.25f };

        /// <summary>Trees and rocks by region and height, kept off the roads and the towns.</summary>
        private static void Scatter(Transform parent)
        {
            var rng = new System.Random(42);
            int placed = 0;
            for (int attempt = 0; attempt < 12000 && placed < 950; attempt++)
            {
                float x = (float)rng.NextDouble() * 300f - 150f, z = (float)rng.NextDouble() * 270f - 120f;
                if (Clearance(x, z) < 5f)
                    continue;
                float h = Height(x, z);
                int region = Region(x, z);
                if (h < 10f && rng.NextDouble() > RegionDensity[region])
                    continue;
                bool rock = h > 30f ? rng.NextDouble() < 0.5 : rng.NextDouble() < (h > 12f ? 0.25 : RegionRocks[region]);
                if (h > 30f && !rock && rng.NextDouble() < 0.6)
                    continue; // bare tops
                string[] trees = h > 12f ? RegionTrees[2] : RegionTrees[region];
                string path = AssetUtil.Nature + (rock ? Rocks[rng.Next(Rocks.Length)] : trees[rng.Next(trees.Length)]);
                float scale = rock ? (h > 12f ? 2f + (float)rng.NextDouble() * 2.5f : 1f + (float)rng.NextDouble() * 1.2f) : 1.4f + (float)rng.NextDouble() * 0.9f;
                AssetUtil.Spawn(path, parent, new Vector3(x, h - 0.1f, z), Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f), scale);
                placed++;
            }
        }

        /// <summary>Idle while waiting, walking while "Moving"; for the caravan and the inn's line. Made once, kept after.</summary>
        internal static AnimatorController MarchController()
        {
            const string path = "Assets/_Project/Art/Generated/March.controller", anims = "Assets/ThirdParty/Quaternius/Animations/UAL1_Standard.fbx";
            AnimatorController made = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            if (made != null)
                return made;
            AnimatorController c = AnimatorController.CreateAnimatorControllerAtPath(path);
            c.AddParameter("Moving", AnimatorControllerParameterType.Bool);
            AnimatorStateMachine sm = c.layers[0].stateMachine;
            AnimatorState idle = sm.AddState("Idle");
            idle.motion = AssetUtil.Clip(anims, "Idle_Loop");
            AnimatorState walk = sm.AddState("Walk");
            walk.motion = AssetUtil.Clip(anims, "Walk_Loop");
            walk.speed = 1.8f;
            sm.defaultState = idle;
            AnimatorStateTransition go = idle.AddTransition(walk);
            go.AddCondition(AnimatorConditionMode.If, 0f, "Moving");
            go.hasExitTime = false;
            go.duration = 0.15f;
            AnimatorStateTransition stop = walk.AddTransition(idle);
            stop.AddCondition(AnimatorConditionMode.IfNot, 0f, "Moving");
            stop.hasExitTime = false;
            stop.duration = 0.2f;
            return c;
        }

        private static float DistToSegment(Vector3 p, Vector3 a, Vector3 b)
        {
            Vector3 ab = b - a;
            float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude);
            return Vector3.Distance(p, a + ab * t);
        }
    }
}
