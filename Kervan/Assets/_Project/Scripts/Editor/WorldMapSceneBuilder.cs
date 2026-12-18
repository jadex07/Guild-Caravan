using Game.Runtime;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.Editor
{
    public static class WorldMapSceneBuilder
    {
        public const string ScenePath = "Assets/_Project/Scenes/WorldMap.unity";

        private static readonly (string name, Vector3 pos, int houses)[] Cities =
        {
            (SceneNames.HomeCity, new Vector3(0f, 0f, 0f), 2),
            ("Kumkale", new Vector3(-30f, 0f, -22f), 3),
            ("Demirgecit", new Vector3(28f, 0f, -18f), 3),
            ("Yesilvadi", new Vector3(-24f, 0f, 26f), 4),
            ("Tuzla", new Vector3(32f, 0f, 24f), 3)
        };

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

        private static readonly string[] Trees = { "CommonTree_1.fbx", "CommonTree_2.fbx", "CommonTree_3.fbx", "Pine_1.fbx", "Pine_2.fbx", "Pine_3.fbx" };
        private static readonly string[] Rocks = { "Rock_Medium_1.fbx", "Rock_Medium_2.fbx", "Rock_Medium_3.fbx" };

        [MenuItem("Kervan/Dunya Haritasini Kur")]
        public static void Build()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            AssetUtil.Sun(new Vector3(50f, -30f, 0f), new Color(1f, 0.95f, 0.85f), 1.2f);

            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            // 300 m: wider than the camera frustum so no void shows past the edges.
            ground.transform.localScale = new Vector3(30f, 1f, 30f);
            ground.GetComponent<Renderer>().sharedMaterial = AssetUtil.ColorMaterial("Assets/_Project/Art/Materials/MapGround.mat", new Color(0.62f, 0.66f, 0.42f));

            string[] housePaths = BuildingPrefabs.Paths;
            Transform cityGroup = AssetUtil.Group("Cities");
            for (int i = 0; i < Cities.Length; i++)
                BuildCity(cityGroup, Cities[i].name, Cities[i].pos, Cities[i].houses, housePaths, i);

            Scatter(AssetUtil.Group("Nature"));
            RoadData roadData = BuildRoads(AssetUtil.Group("Roads"));

            var caravanGo = new GameObject("Caravan");
            caravanGo.transform.position = Cities[0].pos;
            CaravanMover mover = caravanGo.AddComponent<CaravanMover>();
            // The wagon model's body trails behind its origin (-Z); shift it so the caravan pivot is its centre.
            AssetUtil.Spawn(AssetUtil.Village + "Prop_Wagon.fbx", caravanGo.transform, new Vector3(0f, 0f, 2.3f), Quaternion.identity, 2f);

            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            camGo.transform.SetPositionAndRotation(new Vector3(0f, 85f, -62f), Quaternion.Euler(58f, 0f, 0f));
            Camera cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 40f;
            cam.nearClipPlane = 1f;
            cam.farClipPlane = 400f;

            WorldMapInput input = new GameObject("WorldMap").AddComponent<WorldMapInput>();
            input.cam = cam;
            input.caravan = mover;
            input.ambush = AssetDatabase.LoadAssetAtPath<EncounterData>("Assets/_Project/Data/Encounters/TestAmbush.asset");
            input.roads = roadData;
            input.cave = AssetDatabase.LoadAssetAtPath<CaveData>("Assets/_Project/Data/Caves/GoblinCave.asset");
            CaveMarker(input.cave);
            LineRenderer line = input.gameObject.AddComponent<LineRenderer>();
            // Unlit: a line renderer has no normals, and a lit shader turns that into NaN pixels that bloom spreads.
            Material routeMat = AssetUtil.ColorMaterial("Assets/_Project/Art/Materials/RouteLine.mat", new Color(1f, 0.82f, 0.25f));
            routeMat.shader = Shader.Find("Universal Render Pipeline/Unlit");
            routeMat.SetColor("_BaseColor", new Color(1f, 0.82f, 0.25f));
            line.sharedMaterial = routeMat;
            line.widthMultiplier = 0.9f;
            line.positionCount = 0;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            input.routeLine = line;

            EditorSceneManager.SaveScene(scene, ScenePath);
        }

        /// <summary>Saves the road asset and lays a dirt strip along each road.</summary>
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
            Material dirt = AssetUtil.ColorMaterial("Assets/_Project/Art/Materials/MapRoad.mat", new Color(0.55f, 0.45f, 0.3f));
            for (int i = 0; i < Roads.Length; i++)
            {
                data.roads[i] = new RoadData.Road { a = Roads[i].a, b = Roads[i].b };
                Vector3 a = CityPos(Roads[i].a), b = CityPos(Roads[i].b);
                GameObject strip = GameObject.CreatePrimitive(PrimitiveType.Cube);
                strip.name = "Road_" + Roads[i].a + "_" + Roads[i].b;
                Object.DestroyImmediate(strip.GetComponent<Collider>());
                strip.transform.SetParent(parent, false);
                strip.transform.SetPositionAndRotation((a + b) * 0.5f + Vector3.up * 0.02f, Quaternion.LookRotation(b - a));
                strip.transform.localScale = new Vector3(2.2f, 0.04f, Vector3.Distance(a, b));
                strip.GetComponent<Renderer>().sharedMaterial = dirt;
            }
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
            col.center = new Vector3(0f, 3f, 0f);
            col.size = new Vector3(14f, 6f, 14f);

            var rng = new System.Random(seed * 7919 + 13);
            for (int h = 0; h < houses; h++)
            {
                float angle = h * Mathf.PI * 2f / houses + (float)rng.NextDouble() * 0.6f;
                Vector3 offset = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * 4.5f;
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(housePaths[rng.Next(housePaths.Length)]);
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root);
                go.transform.SetLocalPositionAndRotation(offset, Quaternion.Euler(0f, rng.Next(4) * 90f, 0f));
            }
        }

        private static void Scatter(Transform parent)
        {
            var rng = new System.Random(42);
            int placed = 0;
            for (int attempt = 0; attempt < 2000 && placed < 260; attempt++)
            {
                var p = new Vector3((float)rng.NextDouble() * 160f - 80f, 0f, (float)rng.NextDouble() * 120f - 60f);
                if (!Clear(p))
                    continue;
                bool rock = rng.NextDouble() < 0.12;
                string path = AssetUtil.Nature + (rock ? Rocks[rng.Next(Rocks.Length)] : Trees[rng.Next(Trees.Length)]);
                float scale = rock ? 1f + (float)rng.NextDouble() * 1.2f : 1.2f + (float)rng.NextDouble() * 0.8f;
                AssetUtil.Spawn(path, parent, p, Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f), scale);
                placed++;
            }
        }

        /// <summary>Keeps trees off city plots and off the straight routes the caravan drives.</summary>
        private static bool Clear(Vector3 p)
        {
            for (int i = 0; i < Cities.Length; i++)
            {
                if ((p - Cities[i].pos).sqrMagnitude < 11f * 11f)
                    return false;
                for (int j = i + 1; j < Cities.Length; j++)
                    if (DistToSegment(p, Cities[i].pos, Cities[j].pos) < 4f)
                        return false;
            }
            return true;
        }

        private static float DistToSegment(Vector3 p, Vector3 a, Vector3 b)
        {
            Vector3 ab = b - a;
            float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude);
            return Vector3.Distance(p, a + ab * t);
        }
    }
}
