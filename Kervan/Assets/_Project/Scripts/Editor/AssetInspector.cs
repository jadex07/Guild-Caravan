using System.Text;
using UnityEditor;
using UnityEngine;

namespace Game.Editor
{
    /// <summary>Batch-mode helper: logs renderers, materials, textures and avatar state of the character packs.</summary>
    public static class AssetInspector
    {
        public static void Run()
        {
            string[] guids = AssetDatabase.FindAssets("t:Model", new[] { "Assets/ThirdParty/Quaternius" });
            var sb = new StringBuilder();
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!(path.Contains("/Characters/") || path.Contains("/Outfits/Outfits/") || path.Contains("/Monsters/") || path.Contains("/Animations/") || path.Contains("CommonTree_1") || path.Contains("Pine_1") || path.Contains("Prop_Wagon") || path.Contains("Wall_Plaster_Straight.") || path.Contains("Roof_RoundTiles_4x.")))
                    continue;
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                sb.AppendLine("== " + path);
                Animator anim = go.GetComponent<Animator>();
                if (anim != null && anim.avatar != null)
                    sb.AppendLine("  avatar human=" + anim.avatar.isHuman + " valid=" + anim.avatar.isValid);
                foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
                {
                    sb.Append("  R " + r.name + " bounds=" + r.bounds.size.ToString("F2") + " center=" + r.bounds.center.ToString("F2"));
                    foreach (Material m in r.sharedMaterials)
                    {
                        Texture t = m != null && m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : null;
                        if (t == null && m != null && m.HasProperty("_MainTex")) t = m.GetTexture("_MainTex");
                        sb.Append(" | mat=" + (m != null ? m.name + "(" + m.shader.name + ")" : "null") + " tex=" + (t != null ? t.name : "none")
                            + (m != null && m.HasProperty("_AlphaClip") ? " clip=" + m.GetFloat("_AlphaClip") + " col=" + m.GetColor("_BaseColor") + " kw=" + string.Join(",", m.shaderKeywords) : ""));
                    }
                    sb.AppendLine();
                }
                foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(path))
                    if (o is AnimationClip c && !c.name.StartsWith("__preview"))
                        sb.Append(c.name + "(" + c.length.ToString("F1") + (c.isLooping ? ",loop" : "") + ") ");
                sb.AppendLine();
            }
            System.IO.File.WriteAllText("Logs/asset_inspect.txt", sb.ToString());
        }
    }
}
