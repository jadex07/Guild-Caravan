using UnityEditor;
using UnityEngine;

namespace Game.Editor
{
    public static class AssetUtil
    {
        public static void EnsureFolder(string path)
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

        public static AnimationClip Clip(string fbxPath, string clipName)
        {
            foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(fbxPath))
                if (o is AnimationClip c && c.name == clipName)
                    return c;
            throw new System.ArgumentException("Clip not found: " + clipName);
        }

        public static Texture2D FindTexture(string pathWithoutExt)
        {
            var t = AssetDatabase.LoadAssetAtPath<Texture2D>(pathWithoutExt + ".png");
            if (t == null) throw new System.ArgumentException("Texture not found: " + pathWithoutExt);
            return t;
        }

        public static GameObject Model(string path)
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (go == null) throw new System.ArgumentException("Model not found: " + path);
            return go;
        }

        public const string Village = "Assets/ThirdParty/Quaternius/Village/Models/";
        public const string Props = "Assets/ThirdParty/Quaternius/Props/Models/";
        public const string Nature = "Assets/ThirdParty/Quaternius/Nature/Models/";

        /// <summary>Instantiates a model/prefab keeping the FBX root's own axis rotation, with ours applied on top.</summary>
        public static GameObject Spawn(string path, Transform parent, Vector3 pos, Quaternion rot, float scale = 1f)
        {
            GameObject prefab = Model(path);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.transform.SetLocalPositionAndRotation(pos, rot * prefab.transform.localRotation);
            go.transform.localScale = prefab.transform.localScale * scale;
            return go;
        }

        public static Bounds MeasureBounds(GameObject go)
        {
            Renderer[] rs = go.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
            Bounds b = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
            return b;
        }

        public static Transform Group(string name, Transform parent = null)
        {
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            return go.transform;
        }

        public static Light Sun(Vector3 euler, Color color, float intensity)
        {
            var go = new GameObject("Directional Light");
            go.transform.rotation = Quaternion.Euler(euler);
            Light sun = go.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = color;
            sun.intensity = intensity;
            sun.shadows = LightShadows.Soft;
            RenderSettings.sun = sun;
            return sun;
        }

        public static Material ColorMaterial(string path, Color color)
        {
            EnsureFolder(path.Substring(0, path.LastIndexOf('/')));
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Smoothness", 0.1f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>Renders <paramref name="cam"/> into a PNG under the project's Logs/Screens folder.</summary>
        public static string Screenshot(Camera cam, string fileName, int width = 1600, int height = 900)
        {
            var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            RenderTexture prev = cam.targetTexture;
            cam.targetTexture = rt;
            // Batch mode has no frame loop: textures upload lazily, so warm up with a few renders first.
            QualitySettings.streamingMipmapsActive = false;
            for (int i = 0; i < 8; i++)
            {
                cam.Render();
                System.Threading.Thread.Sleep(100);
            }
            RenderTexture.active = rt;
            var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            tex.Apply();
            cam.targetTexture = prev;
            RenderTexture.active = null;
            Object.DestroyImmediate(rt);

            string dir = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(Application.dataPath), "Logs", "Screens");
            System.IO.Directory.CreateDirectory(dir);
            string file = System.IO.Path.Combine(dir, fileName);
            System.IO.File.WriteAllBytes(file, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            return file;
        }
    }
}
