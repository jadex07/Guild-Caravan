using Game.Runtime;
using UnityEditor;
using UnityEngine;

namespace Game.Editor
{
    /// <summary>Imports the pictures in Art/UI as sprites (9-slice where they stretch) and fills the <see cref="UITheme"/> asset.</summary>
    public static class UIThemeBuilder
    {
        private const string Sprites = "Assets/_Project/Art/UI/Sprites/", Fonts = "Assets/_Project/Art/UI/Fonts/";
        private const string ThemePath = "Assets/_Project/Resources/UITheme.asset";

        [MenuItem("Kervan/Arayuz Temasini Olustur")]
        public static void Build()
        {
            AssetUtil.EnsureFolder("Assets/_Project/Resources");
            var t = AssetDatabase.LoadAssetAtPath<UITheme>(ThemePath);
            if (t == null)
            {
                t = ScriptableObject.CreateInstance<UITheme>();
                AssetDatabase.CreateAsset(t, ThemePath);
            }
            t.heading = AssetDatabase.LoadAssetAtPath<Font>(Fonts + "EBGaramond-Bold.ttf");
            t.body = AssetDatabase.LoadAssetAtPath<Font>(Fonts + "Inter-Medium.ttf");
            t.bold = AssetDatabase.LoadAssetAtPath<Font>(Fonts + "Inter-Bold.ttf");

            t.parchment = Import("Parchment", new Vector2(100f, 100f));
            t.bar = Import("Bar", new Vector2(28f, 28f));
            t.buttonWood = Import("ButtonWood", new Vector2(40f, 30f));
            t.buttonRed = Import("ButtonRed", new Vector2(40f, 30f));
            t.buttonGreen = Import("ButtonGreen", new Vector2(40f, 30f));

            t.coin = Import("Coin");
            t.wagon = Import("Wagon");
            t.pin = Import("Pin");
            t.quest = Import("Quest");
            t.moon = Import("Moon");
            t.rune = Import("Rune");
            t.swords = Import("Swords");
            t.shield = Import("Shield");
            t.boot = Import("Boot");
            t.weight = Import("Weight");
            t.helmet = Import("Helmet");
            t.crown = Import("Crown");
            t.victory = Import("EndVictory");
            t.defeat = Import("EndDefeat");
            EditorUtility.SetDirty(t);
            AssetDatabase.SaveAssets();
        }

        /// <summary>The pictures are drawn at twice their size on the 1600×900 canvas, so they stay sharp on bigger screens.</summary>
        private static Sprite Import(string name, Vector2 border = default)
        {
            string path = Sprites + name + ".png";
            var im = (TextureImporter)AssetImporter.GetAtPath(path);
            im.textureType = TextureImporterType.Sprite;
            im.spriteImportMode = SpriteImportMode.Single;
            im.spritePixelsPerUnit = 200f;
            im.spriteBorder = new Vector4(border.x, border.y, border.x, border.y);
            im.alphaIsTransparency = true;
            im.mipmapEnabled = border == default; // icons shrink a lot, frames do not
            im.textureCompression = TextureImporterCompression.CompressedHQ;
            im.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }
    }
}
