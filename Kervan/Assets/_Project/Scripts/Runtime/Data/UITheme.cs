using UnityEngine;

namespace Game.Runtime
{
    /// <summary>The look of every screen in one place: fonts, colours, panels, buttons and icons. Lives in Resources; <see cref="UIKit"/> reads it.</summary>
    [CreateAssetMenu(menuName = "Kervan/UI Theme", fileName = "UITheme")]
    public sealed class UITheme : ScriptableObject
    {
        [Header("Fonts")]
        public Font heading;
        public Font body, bold;

        [Header("On parchment")]
        public Color ink = new Color(0.17f, 0.11f, 0.07f);
        public Color inkMuted = new Color(0.40f, 0.28f, 0.18f);
        public Color good = new Color(0.18f, 0.35f, 0.10f);
        public Color danger = new Color(0.60f, 0.13f, 0.10f);

        [Header("On wood")]
        public Color cream = new Color(0.98f, 0.93f, 0.82f);
        public Color gold = new Color(1f, 0.82f, 0.30f);

        [Header("Panels and buttons (9-slice)")]
        public Sprite parchment;
        public Sprite bar, buttonWood, buttonRed, buttonGreen;

        [Header("Icons")]
        public Sprite coin;
        public Sprite wagon, pin, quest, moon, rune, swords, shield, boot, weight, helmet, crown;

        [Header("End screen")]
        public Sprite victory;
        public Sprite defeat;
    }
}
