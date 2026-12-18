using Game.Simulation;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Game.Runtime
{
    /// <summary>
    /// Persistent HUD: a status line, the quest board under it (the inn's line and the carried quest; take the next one
    /// at the inn), the one navigation button <see cref="SceneFlow"/> asks for, and the menu (Esc), whose screens stack on a
    /// <see cref="UIScreenStack"/> so Esc / Geri goes back one screen at a time.
    /// </summary>
    public sealed class SceneNav : MonoBehaviour
    {
        private Text status;
        private Button button;
        private GameObject board;
        private Text boardText;
        private Button takeQuest;
        private readonly UIScreenStack screens = new UIScreenStack();
        private GameObject menuScreen, controlsScreen;
        private Font font;

        public UIScreenStack Screens => screens;
        private Text buttonText;
        private string target;
        private CaravanMover caravan;

        // Last values drawn, so Update only builds strings when something changed (zero-GC idle frames).
        private string sceneName;
        private int shownGold = int.MinValue;
        private string shownCity;
        private bool shownMoving;
        private int shownQueued = -1;
        private Quest shownActive;
        private bool navDirty = true;

        private void Awake()
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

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

            Image boardBg = Panel(canvasGo.transform, "Quests", new Vector2(0f, 1f), new Vector2(16f, -72f), new Vector2(420f, 150f));
            board = boardBg.gameObject;
            boardText = Label(boardBg.transform, font, 20, TextAnchor.UpperLeft);
            var brt = (RectTransform)boardText.transform;
            brt.offsetMin = new Vector2(14f, 6f);
            brt.offsetMax = new Vector2(-10f, -10f);

            Image takeBg = Panel(boardBg.transform, "TakeQuest", new Vector2(0f, 0f), new Vector2(0f, -54f), new Vector2(200f, 46f));
            takeBg.color = new Color(0.25f, 0.17f, 0.1f, 0.9f);
            takeQuest = takeBg.gameObject.AddComponent<Button>();
            takeQuest.onClick.AddListener(TakeQuest);
            Label(takeBg.transform, font, 22, TextAnchor.MiddleCenter).text = "Görevi Al";

            MakeMenu();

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
            Keyboard keys = Keyboard.current;
            if (keys != null && keys.escapeKey.wasPressedThisFrame && !Back())
                OpenMenu();

            GameState state = GameState.Instance;
            if (state.Gold != shownGold || state.CurrentCity != shownCity)
            {
                shownGold = state.Gold;
                shownCity = state.CurrentCity;
                status.text = "  Altın: " + shownGold + "   |   Konum: " + shownCity;
                navDirty = true;
            }

            InnQueue inn = state.Inn;
            if (inn.Count != shownQueued || inn.Active != shownActive || navDirty)
                RefreshBoard(inn);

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
            if (show)
                buttonText.text = label;
        }

        /// <summary>Follows the current navigation action. Public so tests can press the button.</summary>
        public void Go()
        {
            if (target != null)
                SceneManager.LoadScene(target);
        }

        public void OpenMenu() => screens.Push(menuScreen);
        public void OpenControls() => screens.Push(controlsScreen);

        /// <summary>Esc / Geri: closes the top menu screen; false when none is open.</summary>
        public bool Back() => screens.Pop();

        private void MakeMenu()
        {
            var canvasGo = new GameObject("Menu", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(transform, false);
            canvasGo.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            canvasGo.GetComponent<Canvas>().sortingOrder = 10;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600f, 900f);
            Transform root = canvasGo.transform;

            MenuButton(root, new Vector2(1f, 1f), new Vector2(-196f, -16f), new Vector2(180f, 48f), "Menü (Esc)", OpenMenu);

            menuScreen = Panel(root, "MenuScreen", new Vector2(0.5f, 0.5f), new Vector2(-200f, 0f), new Vector2(400f, 300f)).gameObject;
            menuScreen.GetComponent<Image>().color = new Color(0.08f, 0.06f, 0.05f, 0.92f);
            Text title = Label(menuScreen.transform, font, 34, TextAnchor.UpperCenter);
            ((RectTransform)title.transform).offsetMax = new Vector2(0f, -24f);
            title.text = "Menü";
            MenuButton(menuScreen.transform, new Vector2(0.5f, 0.5f), new Vector2(-140f, -10f), new Vector2(280f, 56f), "Kontroller", OpenControls);
            MenuButton(menuScreen.transform, new Vector2(0.5f, 0.5f), new Vector2(-140f, -80f), new Vector2(280f, 56f), "Devam", screens.Clear);
            menuScreen.SetActive(false);

            controlsScreen = Panel(root, "ControlsScreen", new Vector2(0.5f, 0.5f), new Vector2(-460f, 0f), new Vector2(920f, 440f)).gameObject;
            controlsScreen.GetComponent<Image>().color = new Color(0.08f, 0.06f, 0.05f, 0.92f);
            Text help = Label(controlsScreen.transform, font, 24, TextAnchor.UpperLeft);
            var hrt = (RectTransform)help.transform;
            hrt.offsetMin = new Vector2(30f, 90f);
            hrt.offsetMax = new Vector2(-30f, -26f);
            help.text = "Kontroller\n\n"
                + "Harita: bir şehre tıkla, kervan yola çıkar. Yolda pusu: Kaç ya da Savaş.\n"
                + "Han: \"Görevi Al\" sıradaki görevi kervana katar; hedefe varınca altın.\n"
                + "Diziliş: dosta tıkla seç · Q arkasından böl, öne al · R ters çevir ·\n"
                + "    başka dosta tıkla yer değiştir · Ctrl+Z geri al · Ctrl+Y yinele\n"
                + "Savaş: düşmana tıkla saldır · yanındaki dosta tıkla yer değiştir ·\n"
                + "    Zaman Rünü son hamleyi geri sarar\n"
                + "Esc: menü / bir önceki ekran";
            MenuButton(controlsScreen.transform, new Vector2(0.5f, 0f), new Vector2(-120f, 24f), new Vector2(240f, 56f), "Geri", () => Back());
            controlsScreen.SetActive(false);
        }

        private void MenuButton(Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, string text, UnityEngine.Events.UnityAction onClick)
        {
            Image bg = Panel(parent, text, anchor, pos, size);
            bg.color = new Color(0.25f, 0.17f, 0.1f, 0.95f);
            bg.gameObject.AddComponent<Button>().onClick.AddListener(onClick);
            Label(bg.transform, font, 24, TextAnchor.MiddleCenter).text = text;
        }

        /// <summary>Inn: the caravan takes the quest at the front of the line. Public so tests can press it.</summary>
        public void TakeQuest() => GameState.Instance.Inn.TakeNext();

        private void RefreshBoard(InnQueue inn)
        {
            shownQueued = inn.Count;
            shownActive = inn.Active;
            board.SetActive(sceneName != SceneNames.Battle && sceneName != SceneNames.Boot);
            bool atInn = sceneName == SceneNames.Inn;
            takeQuest.gameObject.SetActive(atInn && inn.Active == null && inn.Count > 0);

            string text = "Görev: " + (inn.Active == null ? "yok" : Describe(inn.Active));
            if (atInn)
            {
                text += "\nHanda sırada bekleyenler:";
                for (int i = 0; i < inn.Count && i < 3; i++)
                    text += "\n  " + (i + 1) + ". " + Describe(inn[i]);
                if (inn.Count == 0)
                    text += "\n  (kimse yok)";
            }
            boardText.text = text;
            ((RectTransform)board.transform).sizeDelta = new Vector2(420f, atInn ? 150f : 44f);
        }

        private static string Describe(Quest q) => q.Title + " → " + q.Destination + "  (+" + q.Reward + " altın)";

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
