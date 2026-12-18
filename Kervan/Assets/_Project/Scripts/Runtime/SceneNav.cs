using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Game.Runtime
{
    /// <summary>Persistent HUD: a status line and the one navigation button <see cref="SceneFlow"/> asks for.</summary>
    public sealed class SceneNav : MonoBehaviour
    {
        private Text status;
        private Button button;
        private Button testBattle;
        private Text buttonText;
        private string target;
        private CaravanMover caravan;

        // Last values drawn, so Update only builds strings when something changed (zero-GC idle frames).
        private string sceneName;
        private int shownGold = int.MinValue;
        private string shownCity;
        private bool shownMoving;
        private bool navDirty = true;

        private void Awake()
        {
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            var canvasGo = new GameObject("HUD", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(transform, false);
            canvasGo.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600f, 900f);

            Image statusBg = Panel(canvasGo.transform, "Status", new Vector2(0f, 1f), new Vector2(16f, -16f), new Vector2(420f, 48f));
            status = Label(statusBg.transform, font, 22, TextAnchor.MiddleLeft);

            Image buttonBg = Panel(canvasGo.transform, "NavButton", new Vector2(0.5f, 0f), new Vector2(-170f, 32f), new Vector2(340f, 64f));
            button = buttonBg.gameObject.AddComponent<Button>();
            button.onClick.AddListener(Go);
            buttonText = Label(buttonBg.transform, font, 26, TextAnchor.MiddleCenter);

            // Temporary way into a battle until road ambushes (Sprint 5) exist.
            Image testBg = Panel(canvasGo.transform, "TestBattle", new Vector2(1f, 1f), new Vector2(-236f, -16f), new Vector2(220f, 48f));
            testBattle = testBg.gameObject.AddComponent<Button>();
            testBattle.onClick.AddListener(StartTestBattle);
            Label(testBg.transform, font, 22, TextAnchor.MiddleCenter).text = "Test Savaşı";

            if (FindAnyObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
                es.transform.SetParent(transform, false);
            }

            sceneName = SceneManager.GetActiveScene().name;
            SceneManager.sceneLoaded += (scene, _) =>
            {
                caravan = FindAnyObjectByType<CaravanMover>();
                sceneName = scene.name;
                navDirty = true;
            };
        }

        private void Update()
        {
            GameState state = GameState.Instance;
            if (state.Gold != shownGold || state.CurrentCity != shownCity)
            {
                shownGold = state.Gold;
                shownCity = state.CurrentCity;
                status.text = "  Altın: " + shownGold + "   |   Konum: " + shownCity;
                navDirty = true;
            }

            bool moving = caravan != null && caravan.IsMoving;
            if (moving != shownMoving)
            {
                shownMoving = moving;
                navDirty = true;
            }
            if (!navDirty)
                return;
            navDirty = false;

            bool show = SceneFlow.TryGetAction(sceneName, shownCity, moving, out string label, out target);
            button.gameObject.SetActive(show);
            testBattle.gameObject.SetActive(sceneName == SceneNames.WorldMap && !moving);
            if (show)
                buttonText.text = label;
        }

        /// <summary>Follows the current navigation action. Public so tests can press the button.</summary>
        public void Go()
        {
            if (target != null)
                SceneManager.LoadScene(target);
        }

        public void StartTestBattle() => SceneManager.LoadScene(SceneNames.Battle);

        internal static Image Panel(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = new Vector2(0f, anchor.y);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            Image img = go.GetComponent<Image>();
            img.color = new Color(0.08f, 0.06f, 0.05f, 0.75f);
            return img;
        }

        internal static Text Label(Transform parent, Font font, int size, TextAnchor align)
        {
            var go = new GameObject("Text", typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            Text t = go.GetComponent<Text>();
            t.font = font;
            t.fontSize = size;
            t.alignment = align;
            t.color = new Color(0.96f, 0.9f, 0.78f);
            return t;
        }
    }
}
