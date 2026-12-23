using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Game.Runtime
{
    /// <summary>What pressing a button means: an ordinary step, a fight or a loss, a yes.</summary>
    public enum ButtonLook { Wood, Red, Green }

    /// <summary>Builds the pieces every screen is made of, all dressed by the <see cref="UITheme"/>.</summary>
    internal static class UIKit
    {
        private static UITheme theme;
        public static UITheme Theme => theme != null ? theme : theme = Resources.Load<UITheme>("UITheme");

        public static Canvas MakeCanvas(string name, Transform parent, int order)
        {
            var go = new GameObject(name, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.transform.SetParent(parent, false);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = order;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600f, 900f);
            return canvas;
        }

        /// <summary>A plain box; <paramref name="pos"/> is its left edge, measured from the anchor.</summary>
        public static Image Panel(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = new Vector2(0f, anchor.y);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            Image img = go.GetComponent<Image>();
            img.color = color;
            return img;
        }

        /// <summary>A panel cut from a 9-slice sprite; a higher <paramref name="thin"/> draws a thinner frame.</summary>
        public static Image Framed(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, Sprite sprite, float thin = 1f)
        {
            Image img = Panel(parent, name, anchor, pos, size, Color.white);
            img.sprite = sprite;
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = thin;
            return img;
        }

        /// <summary>A parchment window in the middle of the screen, closed until something opens it.</summary>
        public static GameObject Screen(Transform root, string name, Vector2 size, string title = null)
        {
            GameObject go = Framed(root, name, new Vector2(0.5f, 0.5f), new Vector2(-size.x / 2f, 0f), size, Theme.parchment).gameObject;
            // Grow from the middle, not from the left edge the other panels hang on.
            var rt = (RectTransform)go.transform;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            go.AddComponent<PopIn>();
            if (title != null)
            {
                TextAt(go.transform, 0f, -34f, size.x, 56f, 44, TextAnchor.MiddleCenter, Theme.ink, Theme.heading).text = title;
                Line(go.transform, 56f, -96f, size.x - 112f);
            }
            go.SetActive(false);
            return go;
        }

        /// <summary>An ink rule across a parchment.</summary>
        public static void Line(Transform parent, float x, float y, float width)
        {
            Color c = Theme.inkMuted;
            c.a = 0.55f;
            Panel(parent, "Line", new Vector2(0f, 1f), new Vector2(x, y), new Vector2(width, 2f), c).raycastTarget = false;
        }

        /// <summary>A faint band behind a table row.</summary>
        public static Image Band(Transform parent, float x, float y, float width, float height, float strength)
        {
            Color c = Theme.inkMuted;
            c.a = strength;
            return Panel(parent, "Band", new Vector2(0f, 1f), new Vector2(x, y), new Vector2(width, height), c);
        }

        /// <summary>Text filling its parent.</summary>
        public static Text Label(Transform parent, int size, TextAnchor align, Color color, Font font)
        {
            var go = new GameObject("Text", typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            Stretch((RectTransform)go.transform);
            Text t = go.GetComponent<Text>();
            t.font = font;
            t.fontSize = size;
            t.alignment = align;
            t.color = color;
            t.verticalOverflow = VerticalWrapMode.Overflow; // a tight box must not swallow the line
            t.raycastTarget = false;
            return t;
        }

        /// <summary>Text in a box measured from the parent's top left corner.</summary>
        public static Text TextAt(Transform parent, float x, float y, float width, float height, int size, TextAnchor align, Color color, Font font)
        {
            Text t = Label(parent, size, align, color, font);
            var rt = (RectTransform)t.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(width, height);
            return t;
        }

        /// <summary>A square icon measured from the parent's top left corner.</summary>
        public static Image Icon(Transform parent, Sprite sprite, float x, float y, float size)
        {
            Image img = Panel(parent, "Icon", new Vector2(0f, 1f), new Vector2(x, y), new Vector2(size, size), Color.white);
            img.sprite = sprite;
            img.preserveAspect = true;
            img.raycastTarget = false;
            return img;
        }

        public static Button MakeButton(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, string text, UnityAction onClick,
            ButtonLook look = ButtonLook.Wood, Sprite icon = null, int fontSize = 22)
        {
            Image bg = Framed(parent, name, anchor, pos, size, Look(look));
            Button b = bg.gameObject.AddComponent<Button>();
            Tint(b);
            b.onClick.AddListener(onClick);
            Text label = Label(bg.transform, fontSize, TextAnchor.MiddleCenter, Theme.cream, Theme.bold);
            label.text = text;
            label.gameObject.AddComponent<Shadow>().effectColor = new Color(0f, 0f, 0f, 0.7f);
            if (icon != null)
            {
                float s = size.y - 20f;
                Icon(bg.transform, icon, 14f, -10f, s);
                ((RectTransform)label.transform).offsetMin = new Vector2(14f + s, 0f);
                ((RectTransform)label.transform).offsetMax = new Vector2(-10f, 0f);
            }
            return b;
        }

        /// <summary>Resting a little dark, bright under the mouse, dark when pressed, grey when it cannot be used.</summary>
        public static void Tint(Button b)
        {
            ColorBlock c = b.colors;
            c.normalColor = c.selectedColor = new Color(0.88f, 0.88f, 0.88f);
            c.highlightedColor = Color.white;
            c.pressedColor = new Color(0.65f, 0.65f, 0.65f);
            c.disabledColor = new Color(0.42f, 0.42f, 0.46f);
            c.fadeDuration = 0.12f;
            b.colors = c;
        }

        public static Sprite Look(ButtonLook look) =>
            look == ButtonLook.Red ? Theme.buttonRed : look == ButtonLook.Green ? Theme.buttonGreen : Theme.buttonWood;

        public static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }
    }
}
