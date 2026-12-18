using UnityEditor;
using UnityEngine;

namespace Game.Editor
{
    /// <summary>
    /// Import rules for the Quaternius character packs: rigged models become Humanoid so the
    /// Universal Animation Library clips retarget onto outfits and monsters alike.
    /// </summary>
    public sealed class QuaterniusImportSettings : AssetPostprocessor
    {
        private const string Root = "Assets/ThirdParty/Quaternius/";

        // Bump when the rules change so Unity reimports the affected models.
        public override uint GetVersion() => 7;

        private static bool IsHumanoid(string path)
        {
            if (!path.StartsWith(Root) || path.Contains("/Hair/"))
                return false;
            return path.Contains("/Characters/") || path.Contains("/Monsters/") || path.Contains("/Animations/");
        }

        private void OnPreprocessModel()
        {
            // Outfit pieces carry partial skeletons; they stay Generic and get re-bound onto a base body.
            if (assetPath.StartsWith(Root + "Outfits/") || assetPath.StartsWith(Root + "Characters/Hair/"))
            {
                ((ModelImporter)assetImporter).animationType = ModelImporterAnimationType.Generic;
                return;
            }
            if (!IsHumanoid(assetPath))
                return;

            var importer = (ModelImporter)assetImporter;
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.importAnimation = assetPath.Contains("/Animations/");
        }

        private void OnPreprocessTexture()
        {
            // Only the character packs added in Sprint 2; the older packs keep their committed import settings.
            bool newPack = assetPath.StartsWith(Root + "Characters/") || assetPath.StartsWith(Root + "Outfits/") || assetPath.StartsWith(Root + "Monsters/");
            var importer = (TextureImporter)assetImporter;
            bool isNormal = System.IO.Path.GetFileNameWithoutExtension(assetPath).EndsWith("_Normal");
            if (newPack && isNormal)
                importer.textureType = TextureImporterType.NormalMap;
            // Colour maps such as Bark_NormalTree / Leaves_NormalTree_C were imported as normal maps, which tints trees pink.
            if (assetPath.StartsWith(Root + "Nature/") && !isNormal && importer.textureType == TextureImporterType.NormalMap)
                importer.textureType = TextureImporterType.Default;
        }

        /// <summary>Nature leaves arrive opaque with a pink tint; make them white-tinted, alpha-clipped and two-sided.</summary>
        private void OnPostprocessMaterial(Material m) => FixLeaves(m);

        private void OnPreprocessMaterialDescription(UnityEditor.AssetImporters.MaterialDescription description, Material m, AnimationClip[] clips) => FixLeaves(m);

        private void FixLeaves(Material m)
        {
            if (!assetPath.StartsWith(Root + "Nature/") || !(m.name.Contains("Leaves") || m.name.Contains("Leaf")))
                return;
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_AlphaClip", 1f);
            m.SetFloat("_Cutoff", 0.5f);
            m.EnableKeyword("_ALPHATEST_ON");
            m.SetFloat("_Cull", 0f);
            m.doubleSidedGI = true;
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
        }

        [MenuItem("Kervan/Nature Malzemelerini Yeniden Iceri Al")]
        public static void ReimportNature()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Texture t:Model", new[] { Root + "Nature" }))
                AssetDatabase.ImportAsset(AssetDatabase.GUIDToAssetPath(guid), ImportAssetOptions.ForceUpdate);
        }

        private void OnPreprocessAnimation()
        {
            if (!assetPath.StartsWith(Root + "Animations/"))
                return;

            var importer = (ModelImporter)assetImporter;
            ModelImporterClipAnimation[] clips = importer.defaultClipAnimations;
            for (int i = 0; i < clips.Length; i++)
            {
                string n = clips[i].name;
                int bar = n.LastIndexOf('|');
                if (bar >= 0)
                    clips[i].name = n.Substring(bar + 1);
                clips[i].loopTime = clips[i].name.EndsWith("_Loop") || clips[i].name == "Sword_Idle";
                clips[i].lockRootRotation = true;
                clips[i].lockRootHeightY = true;
                clips[i].lockRootPositionXZ = true;
            }
            importer.clipAnimations = clips;
        }
    }
}
