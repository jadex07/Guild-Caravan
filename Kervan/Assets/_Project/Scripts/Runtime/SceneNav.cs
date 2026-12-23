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
        private GameObject menuScreen, controlsScreen, marketScreen, boardScreen, marketButton, endScreen, shade, recruitScreen, recruitButton;
        private Text endText;

        // Guild market table: one row per bag slot shown, sorted by a clicked column.
        private const int MarketRows = 8;
        private readonly Text[] rowName = new Text[MarketRows], rowPrice = new Text[MarketRows], rowWeight = new Text[MarketRows];
        private readonly GameObject[] rowSell = new GameObject[MarketRows];
        private readonly Text[] headers = new Text[3];
        private static readonly string[] HeaderNames = { "Eşya", "Fiyat", "Ağırlık" };
        private Text marketFooter, leaderText;

        // Soldiers for hire in the city the caravan is in.
        private const int RecruitRows = 3;
        private readonly Text[] recruitText = new Text[RecruitRows], recruitPrice = new Text[RecruitRows];
        private readonly Button[] recruitHire = new Button[RecruitRows];
        private Text recruitTitle, recruitFooter;
        private RecruitData recruits;
        private RecruitData.Offer[] offers = new RecruitData.Offer[0];
        private int sortColumn = 1;
        private bool sortDescending = true;
        private Font font;

        public UIScreenStack Screens => screens;
        private Text buttonText;
        private string target;
        private CaravanMover caravan;

        // Last values drawn, so Update only builds strings when something changed (zero-GC idle frames).
        private string sceneName;
        private int shownGold = int.MinValue, shownCargo = -1;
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

            Image statusBg = Panel(canvasGo.transform, "Status", new Vector2(0f, 1f), new Vector2(16f, -16f), new Vector2(BoardWidth, 48f));
            status = Label(statusBg.transform, font, 22, TextAnchor.MiddleLeft);

            Image buttonBg = Panel(canvasGo.transform, "NavButton", new Vector2(0.5f, 0f), new Vector2(-170f, 32f), new Vector2(340f, 64f));
            button = buttonBg.gameObject.AddComponent<Button>();
            button.onClick.AddListener(Go);
            buttonText = Label(buttonBg.transform, font, 26, TextAnchor.MiddleCenter);

            Image boardBg = Panel(canvasGo.transform, "Quests", new Vector2(0f, 1f), new Vector2(16f, -72f), new Vector2(BoardWidth, 150f));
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
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private void OnDestroy() => SceneManager.sceneLoaded -= OnSceneLoaded;

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            screens.Clear();
            caravan = FindAnyObjectByType<CaravanMover>();
            sceneName = scene.name;
            navDirty = true;
        }

        private void Update()
        {
            Keyboard keys = Keyboard.current;
            if (keys != null && keys.escapeKey.wasPressedThisFrame && !Back())
                OpenMenu();
            if (keys != null && keys.tabKey.wasPressedThisFrame && sceneName == SceneNames.City)
            {
                if (screens.Top == marketScreen) Back();
                else OpenMarket();
            }
            shade.SetActive(screens.Count > 0);

            GameState state = GameState.Instance;
            if (state.Gold != shownGold || state.CurrentCity != shownCity || state.Cargo != shownCargo)
            {
                shownGold = state.Gold;
                shownCity = state.CurrentCity;
                shownCargo = state.Cargo;
                status.text = "  Altın: " + shownGold + "   |   Vagon: " + shownCargo + "   |   Konum: " + shownCity;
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

            bool show = SceneFlow.TryGetAction(sceneName, shownCity, moving, out string label, out target) && state.Ended == null;
            button.gameObject.SetActive(show);
            marketButton.SetActive(sceneName == SceneNames.City);
            recruitButton.SetActive(sceneName == SceneNames.City);
            if (show)
                buttonText.text = label;
        }

        /// <summary>Follows the current navigation action. Public so tests can press the button.</summary>
        public void Go()
        {
            if (target != null)
                SceneManager.LoadScene(target);
        }

        public void OpenMenu() => Open(menuScreen);
        public void OpenControls() => Open(controlsScreen);

        /// <summary>Opens a screen, unless the run is over: the end screen would hide it.</summary>
        private void Open(GameObject screen)
        {
            if (GameState.Instance.Ended == null)
                screens.Push(screen);
        }

        public void OpenMarket()
        {
            RefreshMarket();
            Open(marketScreen);
        }

        /// <summary>The soldiers this city offers.</summary>
        public void OpenRecruits()
        {
            if (recruits == null)
                recruits = Resources.Load<RecruitData>("Recruits");
            offers = recruits.In(GameState.Instance.CurrentCity);
            RefreshRecruits();
            Open(recruitScreen);
        }

        /// <summary>Hires the soldier on a row.</summary>
        public void Hire(int row)
        {
            if (row < 0 || row >= offers.Length)
                return;
            GameState.Instance.Hire(offers[row].unit, offers[row].price);
            RefreshRecruits();
        }

        private void RefreshRecruits()
        {
            GameState state = GameState.Instance;
            bool full = state.Hired.Length >= GameState.MaxHired;
            recruitTitle.text = "Asker Al — " + state.CurrentCity;
            for (int i = 0; i < RecruitRows; i++)
            {
                bool has = i < offers.Length;
                recruitText[i].text = has ? Describe(offers[i].unit) : "";
                recruitPrice[i].text = has ? offers[i].price + " altın" : "";
                recruitHire[i].gameObject.SetActive(has);
                recruitHire[i].interactable = has && !full && state.Gold >= offers[i].price;
            }
            recruitFooter.text = "Asker: " + state.Hired.Length + " / " + GameState.MaxHired + (full ? "  (parti dolu)" : "") + "     Altın: " + state.Gold
                + "\n<size=20>Her askerle düşmanlar da bir kişi artar; zafer " + EncounterData.RewardPerSoldier + " altın fazla kazandırır.</size>";
        }

        private static string Describe(UnitData u) => u.displayName + "   <size=20>Can " + u.hp + " · Güç " + u.power + " · Hız " + u.speed + "\n"
            + (u.reach == Reach.Melee ? "Yakın dövüş: yalnız en öndeyken vurur" : "Menzilli: her sıradan vurur")
            + (u.special == Move.Defend ? " · Savunabilir" : u.special == Move.Spell ? " · Büyüsü tüm düşmanlara vurur" : "") + "</size>";

        public void OpenLeaderboard()
        {
            var top = new RunRecord[5];
            int n = GameState.Instance.Runs.Top(top);
            string text = "Liderlik Tablosu — en kazançlı 5 yolculuk\n";
            for (int i = 0; i < n; i++)
                text += "\n" + (i + 1) + ".  " + top[i].Route + "   " + (top[i].Gold >= 0 ? "+" : "") + top[i].Gold + " altın";
            if (n == 0)
                text += "\n(henüz teslim edilen görev yok)";
            leaderText.text = text;
            Open(boardScreen);
        }

        /// <summary>Market column click: the same column again flips the direction.</summary>
        public void SortMarket(int column)
        {
            sortDescending = column == sortColumn ? !sortDescending : column != 0;
            sortColumn = column;
            GuildMarketBoard bag = GameState.Instance.Bag;
            if (column == 0) bag.SortBy(sortDescending ? GuildMarketBoard.ByNameDesc : GuildMarketBoard.ByNameAsc);
            else if (column == 1) bag.SortBy(sortDescending ? GuildMarketBoard.ByPriceDesc : GuildMarketBoard.ByPriceAsc);
            else bag.SortBy(sortDescending ? GuildMarketBoard.ByWeightDesc : GuildMarketBoard.ByWeightAsc);
            RefreshMarket();
        }

        /// <summary>Sells the loot on a market row.</summary>
        public void Sell(int row)
        {
            GameState state = GameState.Instance;
            if (row < 0 || row >= state.Bag.Count)
                return;
            state.Gold += state.Bag.RemoveAt(row).Price;
            RefreshMarket();
        }

        private void RefreshMarket()
        {
            GuildMarketBoard bag = GameState.Instance.Bag;
            for (int c = 0; c < headers.Length; c++)
                headers[c].text = HeaderNames[c] + (c == sortColumn ? (sortDescending ? " ↓" : " ↑") : "");
            for (int i = 0; i < MarketRows; i++)
            {
                bool has = i < bag.Count;
                rowName[i].text = has ? bag[i].Name : "";
                rowPrice[i].text = has ? bag[i].Price + " altın" : "";
                rowWeight[i].text = has ? bag[i].Weight.ToString() : "";
                rowSell[i].SetActive(has);
            }
            marketFooter.text = bag.Count == 0 ? "Çanta boş — pusuları yenince ganimet düşer."
                : "Yük: " + bag.Weight + " / " + bag.Capacity + "     Toplam değer: " + bag.Value + " altın";
        }

        /// <summary>The run is over: shows why, with a button for a new run.</summary>
        public void ShowEnd(string title, string reason)
        {
            screens.Clear();
            endText.text = title + "\n\n<size=26>" + reason + "</size>";
            endScreen.SetActive(true);
            navDirty = true;
        }

        public void HideEnd() => endScreen.SetActive(false);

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
            marketButton = MenuButton(root, new Vector2(1f, 1f), new Vector2(-452f, -16f), new Vector2(240f, 48f), "Lonca Pazarı (Tab)", OpenMarket);

            recruitButton = MenuButton(root, new Vector2(1f, 1f), new Vector2(-648f, -16f), new Vector2(180f, 48f), "Asker Al", OpenRecruits);

            // Behind the open screen, over everything else: clicks do not reach the game.
            Image shadeBg = Panel(root, "Shade", Vector2.zero, Vector2.zero, Vector2.zero);
            shadeBg.rectTransform.anchorMax = Vector2.one;
            shadeBg.color = new Color(0f, 0f, 0f, 0.4f);
            shade = shadeBg.gameObject;
            shade.SetActive(false);

            menuScreen = Panel(root, "MenuScreen", new Vector2(0.5f, 0.5f), new Vector2(-200f, 0f), new Vector2(400f, 300f)).gameObject;
            menuScreen.GetComponent<Image>().color = new Color(0.08f, 0.06f, 0.05f, 0.92f);
            Text title = Label(menuScreen.transform, font, 34, TextAnchor.UpperCenter);
            ((RectTransform)title.transform).offsetMax = new Vector2(0f, -24f);
            title.text = "Menü";
            MenuButton(menuScreen.transform, new Vector2(0.5f, 0.5f), new Vector2(-140f, 60f), new Vector2(280f, 56f), "Kontroller", OpenControls);
            MenuButton(menuScreen.transform, new Vector2(0.5f, 0.5f), new Vector2(-140f, -10f), new Vector2(280f, 56f), "Liderlik Tablosu", OpenLeaderboard);
            MenuButton(menuScreen.transform, new Vector2(0.5f, 0.5f), new Vector2(-140f, -80f), new Vector2(280f, 56f), "Devam", screens.Clear);
            menuScreen.SetActive(false);

            controlsScreen = Panel(root, "ControlsScreen", new Vector2(0.5f, 0.5f), new Vector2(-460f, 0f), new Vector2(920f, 590f)).gameObject;
            controlsScreen.GetComponent<Image>().color = new Color(0.08f, 0.06f, 0.05f, 0.92f);
            Text help = Label(controlsScreen.transform, font, 24, TextAnchor.UpperLeft);
            var hrt = (RectTransform)help.transform;
            hrt.offsetMin = new Vector2(30f, 90f);
            hrt.offsetMax = new Vector2(-30f, -26f);
            help.text = "Kontroller\n\n"
                + "Harita: bir şehre tıkla, kervan yola çıkar. Yolda pusu: Kaç ya da Savaş.\n"
                + "Han: \"Görevi Al\" sıradaki görevi kervana katar; hedefe varınca altın.\n"
                + "Kazan: VIP elçiyi Kanlı Ay dolmadan teslim et. Kaybet: Lider Şövalye düşer ya da 3 vagon da gider.\n"
                + "    Çok duraklı rotada fırtına çıkar ve yol uzar: elçiyi şehir şehir götür.\n"
                + "Şehir: Tab → Lonca Pazarı; sütun başlığına tıkla sırala, Sat ile ganimeti sat.\n"
                + "    Asker Al → partiyi büyüt (en fazla " + GameState.MaxHired + " asker); düşmanlar da çoğalır.\n"
                + "Diziliş: dosta tıkla seç · Q arkasından böl, öne al · R ters çevir ·\n"
                + "    başka dosta tıkla yer değiştir · Otomatik Diz · Ctrl+Z geri al · Ctrl+Y yinele\n"
                + "Savaş: düşmana tıkla saldır · yanındaki dosta tıkla yer değiştir ·\n"
                + "    Zaman Rünü son hamleyi geri sarar\n"
                + "Esc: menü / bir önceki ekran";
            MenuButton(controlsScreen.transform, new Vector2(0.5f, 0f), new Vector2(-120f, 24f), new Vector2(240f, 56f), "Geri", () => Back());
            controlsScreen.SetActive(false);

            boardScreen = MakeScreen(root, "LeaderboardScreen", new Vector2(820f, 380f));
            leaderText = Label(boardScreen.transform, font, 26, TextAnchor.UpperLeft);
            var brt2 = (RectTransform)leaderText.transform;
            brt2.offsetMin = new Vector2(30f, 90f);
            brt2.offsetMax = new Vector2(-30f, -26f);
            MenuButton(boardScreen.transform, new Vector2(0.5f, 0f), new Vector2(-120f, 24f), new Vector2(240f, 56f), "Geri", () => Back());
            boardScreen.SetActive(false);

            endScreen = MakeScreen(root, "EndScreen", new Vector2(760f, 320f));
            endText = Label(endScreen.transform, font, 44, TextAnchor.UpperCenter);
            var ert = (RectTransform)endText.transform;
            ert.offsetMin = new Vector2(30f, 100f);
            ert.offsetMax = new Vector2(-30f, -30f);
            MenuButton(endScreen.transform, new Vector2(0.5f, 0f), new Vector2(-140f, 28f), new Vector2(280f, 60f), "Yeniden Başla", () => GameState.Instance.NewRun());
            endScreen.SetActive(false);

            marketScreen = MakeScreen(root, "MarketScreen", new Vector2(900f, 620f));
            Text mtitle = Label(marketScreen.transform, font, 34, TextAnchor.UpperCenter);
            ((RectTransform)mtitle.transform).offsetMax = new Vector2(0f, -18f);
            mtitle.text = "Lonca Pazarı";
            float[] colX = { 40f, 470f, 640f };
            float[] colW = { 420f, 160f, 120f };
            for (int c = 0; c < 3; c++)
            {
                int column = c;
                MenuButton(marketScreen.transform, new Vector2(0f, 1f), new Vector2(colX[c] - 10f, -70f), new Vector2(colW[c], 44f), HeaderNames[c], () => SortMarket(column));
                headers[c] = marketScreen.transform.GetChild(marketScreen.transform.childCount - 1).GetComponentInChildren<Text>();
                headers[c].alignment = TextAnchor.MiddleLeft;
                ((RectTransform)headers[c].transform).offsetMin = new Vector2(12f, 0f);
            }
            for (int i = 0; i < MarketRows; i++)
            {
                float y = -130f - i * 50f;
                rowName[i] = Cell(marketScreen.transform, colX[0], y, colW[0]);
                rowPrice[i] = Cell(marketScreen.transform, colX[1], y, colW[1]);
                rowWeight[i] = Cell(marketScreen.transform, colX[2], y, colW[2]);
                int row = i;
                rowSell[i] = MenuButton(marketScreen.transform, new Vector2(0f, 1f), new Vector2(770f, y), new Vector2(100f, 42f), "Sat", () => Sell(row));
            }
            marketFooter = Label(marketScreen.transform, font, 24, TextAnchor.LowerLeft);
            var frt = (RectTransform)marketFooter.transform;
            frt.offsetMin = new Vector2(40f, 40f);
            frt.offsetMax = new Vector2(-300f, 0f);
            MenuButton(marketScreen.transform, new Vector2(1f, 0f), new Vector2(-270f, 24f), new Vector2(240f, 56f), "Geri", () => Back());
            marketScreen.SetActive(false);

            recruitScreen = MakeScreen(root, "RecruitScreen", new Vector2(900f, 470f));
            recruitTitle = Label(recruitScreen.transform, font, 34, TextAnchor.UpperCenter);
            ((RectTransform)recruitTitle.transform).offsetMax = new Vector2(0f, -18f);
            for (int i = 0; i < RecruitRows; i++)
            {
                float y = -80f - i * 84f;
                recruitText[i] = Cell(recruitScreen.transform, 40f, y, 560f, 70f);
                recruitPrice[i] = Cell(recruitScreen.transform, 610f, y, 130f, 70f);
                int row = i;
                recruitHire[i] = MenuButton(recruitScreen.transform, new Vector2(0f, 1f), new Vector2(760f, y - 11f), new Vector2(110f, 48f), "Al", () => Hire(row)).GetComponent<Button>();
            }
            recruitFooter = Label(recruitScreen.transform, font, 24, TextAnchor.LowerLeft);
            var rrt = (RectTransform)recruitFooter.transform;
            rrt.offsetMin = new Vector2(40f, 90f);
            MenuButton(recruitScreen.transform, new Vector2(1f, 0f), new Vector2(-270f, 24f), new Vector2(240f, 56f), "Geri", () => Back());
            recruitScreen.SetActive(false);
        }

        private GameObject MakeScreen(Transform root, string name, Vector2 size)
        {
            GameObject go = Panel(root, name, new Vector2(0.5f, 0.5f), new Vector2(-size.x / 2f, 0f), size).gameObject;
            go.GetComponent<Image>().color = new Color(0.08f, 0.06f, 0.05f, 0.94f);
            return go;
        }

        private Text Cell(Transform parent, float x, float y, float width, float height = 42f)
        {
            Image bg = Panel(parent, "Cell", new Vector2(0f, 1f), new Vector2(x, y), new Vector2(width, height));
            bg.color = new Color(0f, 0f, 0f, 0f);
            Text t = Label(bg.transform, font, 24, TextAnchor.MiddleLeft);
            return t;
        }

        private GameObject MenuButton(Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, string text, UnityEngine.Events.UnityAction onClick)
        {
            Image bg = Panel(parent, text, anchor, pos, size);
            bg.color = new Color(0.25f, 0.17f, 0.1f, 0.95f);
            bg.gameObject.AddComponent<Button>().onClick.AddListener(onClick);
            Label(bg.transform, font, 24, TextAnchor.MiddleCenter).text = text;
            return bg.gameObject;
        }

        /// <summary>Inn: the caravan takes the quest at the front of the line. Public so tests can press it.</summary>
        public void TakeQuest() => GameState.Instance.TakeQuest();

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
            ((RectTransform)board.transform).sizeDelta = new Vector2(BoardWidth, atInn ? 150f : 44f);
        }

        private static string Describe(Quest q) => (q.Vip ? "[VIP] " : "") + q.Title + " → " + q.Destination + "  (+" + q.Reward + " altın"
            + (q.Deadline > 0 ? ", Kanlı Ay: " + q.Deadline + " birim" : "") + ")";

        // Wide enough for the VIP line with its Blood Moon note on one line.
        private const float BoardWidth = 690f;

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
            img.color = new Color(0.08f, 0.06f, 0.05f, 0.85f);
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
