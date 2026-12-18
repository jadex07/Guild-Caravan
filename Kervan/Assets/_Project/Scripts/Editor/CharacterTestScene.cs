using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.Editor
{
    /// <summary>Dev scene that lines up every unit prefab for a visual check.</summary>
    public static class CharacterTestScene
    {
        private const string ScenePath = "Assets/_Project/Scenes/Dev/CharacterTest.unity";

        [MenuItem("Kervan/Karakter Test Sahnesi")]
        public static void Build()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.transform.localScale = new Vector3(4f, 1f, 2f);
            ground.GetComponent<Renderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/Materials/MapGround.mat");

            string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/_Project/Prefabs/Units" });
            for (int i = 0; i < guids.Length; i++) guids[i] = AssetDatabase.GUIDToAssetPath(guids[i]);
            System.Array.Sort(guids);
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            for (int i = 0; i < guids.Length; i++)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(guids[i]);
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                go.transform.position = new Vector3((i - (guids.Length - 1) * 0.5f) * 1.6f, 0f, 0f);

                var label = new GameObject(prefab.name + "_Label");
                label.transform.position = go.transform.position + new Vector3(0f, -0.35f, -0.6f);
                TextMesh tm = label.AddComponent<TextMesh>();
                tm.text = prefab.name;
                tm.font = font;
                tm.fontSize = 48;
                tm.characterSize = 0.05f;
                tm.anchor = TextAnchor.MiddleCenter;
                tm.color = Color.black;
                label.GetComponent<MeshRenderer>().sharedMaterial = font.material;
            }

            Camera cam = Camera.main;
            cam.transform.SetPositionAndRotation(new Vector3(0f, 1.4f, -8f), Quaternion.Euler(6f, 0f, 0f));
            cam.fieldOfView = 50f;

            AssetUtil.EnsureFolder("Assets/_Project/Scenes/Dev");
            EditorSceneManager.SaveScene(scene, ScenePath);
        }

        /// <summary>Batch entry: build prefabs + scene, pose everyone mid-idle, render a PNG.</summary>
        public static void BuildAndCapture()
        {
            CharacterAssembler.BuildAll();
            Build();
            Capture();
        }

        /// <summary>Batch entry: reopen the saved scene and render it (fresh assets render reliably only after a reload).</summary>
        public static void Capture()
        {
            EditorSceneManager.OpenScene(ScenePath);
            AnimationClip idle = AssetUtil.Clip("Assets/ThirdParty/Quaternius/Animations/UAL1_Standard.fbx", "Sword_Idle");
            foreach (Animator a in Object.FindObjectsByType<Animator>(FindObjectsSortMode.None))
            {
                idle.SampleAnimation(a.gameObject, 0.4f);
            }
            foreach (Renderer r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                Material m = r.sharedMaterial;
                Texture t = m != null ? m.GetTexture("_BaseMap") : null;
                Debug.Log("[CAP] " + r.transform.root.name + "/" + r.name + " mat=" + (m != null ? m.name + ":" + m.shader.name : "null") + " tex=" + (t != null ? t.name + " " + t.width + "x" + t.height + " " + t.graphicsFormat : "null"));
            }
            AssetUtil.Screenshot(Camera.main, "characters.png");
        }
    }
}
