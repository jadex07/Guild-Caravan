using Game.Runtime;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.Editor
{
    public static class WorldMapSceneBuilder
    {
        private const string ScenePath = "Assets/_Project/Scenes/WorldMap.unity";
        private const string GroundMatPath = "Assets/_Project/Art/Materials/MapGround.mat";
        private const string CaravanMatPath = "Assets/_Project/Art/Materials/MapCaravan.mat";

        private static readonly (string name, Vector3 pos)[] Cities =
        {
            ("Han", new Vector3(0f, 0.5f, 0f)),
            ("Kumkale", new Vector3(-30f, 0.5f, -22f)),
            ("Demirgecit", new Vector3(28f, 0.5f, -18f)),
            ("Yesilvadi", new Vector3(-24f, 0.5f, 26f)),
            ("Tuzliman", new Vector3(32f, 0.5f, 24f))
        };

        [MenuItem("Kervan/Dunya Haritasini Kur")]
        public static void Build()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var lightGo = new GameObject("Directional Light");
            lightGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            Light sun = lightGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.2f;
            sun.shadows = LightShadows.Soft;
            RenderSettings.sun = sun;

            Material groundMat = SaveMaterial(GroundMatPath, new Color(0.76f, 0.67f, 0.48f));
            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.position = Vector3.zero;
            // 300 m: wider than the camera frustum so no void shows past the edges.
            ground.transform.localScale = new Vector3(30f, 1f, 30f);
            ground.GetComponent<Renderer>().sharedMaterial = groundMat;

            for (int i = 0; i < Cities.Length; i++)
            {
                GameObject cityGo = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                cityGo.name = Cities[i].name;
                cityGo.transform.position = Cities[i].pos;
                cityGo.transform.localScale = new Vector3(3f, 0.5f, 3f);
                City city = cityGo.AddComponent<City>();
                city.cityName = Cities[i].name;
            }

            Material caravanMat = SaveMaterial(CaravanMatPath, new Color(0.8f, 0.2f, 0.2f));
            GameObject caravanGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            caravanGo.name = "Caravan";
            Vector3 hanPos = Cities[0].pos;
            caravanGo.transform.position = new Vector3(hanPos.x, 1f, hanPos.z);
            caravanGo.transform.localScale = new Vector3(1.5f, 1f, 1.5f);
            caravanGo.GetComponent<Renderer>().sharedMaterial = caravanMat;
            CaravanMover caravanMover = caravanGo.AddComponent<CaravanMover>();

            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            camGo.transform.SetPositionAndRotation(new Vector3(0f, 115f, -78f), Quaternion.Euler(60f, 0f, 0f));
            Camera cam = camGo.AddComponent<Camera>();
            cam.orthographic = false;
            cam.fieldOfView = 40f;
            cam.nearClipPlane = 1f;
            cam.farClipPlane = 500f;

            var worldMapGo = new GameObject("WorldMap");
            WorldMapInput input = worldMapGo.AddComponent<WorldMapInput>();
            input.cam = cam;
            input.caravan = caravanMover;

            EnsureFolder("Assets/_Project/Scenes");
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            AddSceneToBuildSettings(ScenePath);
        }

        private static Material SaveMaterial(string path, Color color)
        {
            EnsureFolder("Assets/_Project/Art/Materials");
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                mat.SetColor("_BaseColor", color);
                AssetDatabase.CreateAsset(mat, path);
            }
            else
            {
                if (shader != null)
                    mat.shader = shader;
                mat.SetColor("_BaseColor", color);
                EditorUtility.SetDirty(mat);
            }

            return mat;
        }

        private static void AddSceneToBuildSettings(string scenePath)
        {
            EditorBuildSettingsScene[] existing = EditorBuildSettings.scenes;
            for (int i = 0; i < existing.Length; i++)
            {
                if (existing[i].path == scenePath)
                    return;
            }

            var updated = new EditorBuildSettingsScene[existing.Length + 1];
            for (int i = 0; i < existing.Length; i++)
                updated[i] = existing[i];
            updated[existing.Length] = new EditorBuildSettingsScene(scenePath, true);
            EditorBuildSettings.scenes = updated;
        }

        private static void EnsureFolder(string path)
        {
            string[] parts = path.Split('/');
            string cur = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = cur + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next))
                    AssetDatabase.CreateFolder(cur, parts[i]);
                cur = next;
            }
        }
    }
}
