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
    /// Persistent HUD: gold, wagons and place on a wooden bar, the quest board under it (the inn's line and the carried
    /// quest; click one at the inn to pick it), the one navigation button <see cref="SceneFlow"/> asks for, and the menu (Esc),
    /// whose screens stack on a <see cref="UIScreenStack"/> so Esc / Geri goes back one screen at a time.
    /// </summary>
    public sealed class SceneNav : MonoBehaviour
    {
        private Text goldText, cargoText, cityText;
        private Button button;
        private Image board;
        private GameObject innLine;
        private Text innLineTitle;
        private Button takeQuest;

        /// <summary>One quest on the board: what and where, what it pays, and the Blood Moon's limit if it has one.</summary>
        private sealed class QuestRow
        {
            public GameObject Root, Pay, Moon;
            public Image Icon;
            public Text Title, Reward, Deadline;
            public Button Pick;
        }

        private const int QueueShown = 3;
        private QuestRow carried;
        private readonly QuestRow[] queue = new QuestRow[QueueShown];
        private Quest picked;           // the quest "Görevi Al" will take
        private GameObject marker;      // gold frame and arrow on the picked quest
        private readonly UIScreenStack screens = new UIScreenStack();
        private GameObject menuScreen, controlsScreen, marketScreen, boardScreen, marketButton, endScreen, shade, recruitScreen, recruitButton;
        private Text endTitle, endReason;
        private Image endArt;

        // Guild market table: one row per bag slot shown, sorted by a clicked column.
        private const int MarketRows = 8;
        private readonly Text[] rowName = new Text[MarketRows], rowPrice = new Text[MarketRows], rowWeight = new Text[MarketRows];
        private readonly GameObject[] marketRow = new GameObject[MarketRows];
        private readonly Text[] headers = new Text[3];
        private static readonly string[] HeaderNames = { "Eşya", "Fiyat", "Ağırlık" };
        private Text marketEmpty, marketLoad, marketValue;
        private RectTransform marketFill;

        private const int LeaderRows = 5;
        private readonly GameObject[] leaderRow = new GameObject[LeaderRows];
        private readonly Text[] leaderRoute = new Text[LeaderRows], leaderGold = new Text[LeaderRows];
        private GameObject leaderEmpty;

        // Soldiers for hire where the caravan is (left), and the ones it has (right).
        private const int RecruitRows = 2;
        private readonly GameObject[] recruitRow = new GameObject[RecruitRows];
        private readonly Text[] recruitName = new Text[RecruitRows], recruitStats = new Text[RecruitRows], recruitNote = new Text[RecruitRows], recruitPrice = new Text[RecruitRows];
        private readonly Button[] recruitHire = new Button[RecruitRows];
        private readonly GameObject[] soldierRow = new GameObject[GameState.MaxHired];
        private readonly Text[] soldierName = new Text[GameState.MaxHired], soldierWage = new Text[GameState.MaxHired];
        private Text recruitTitle, recruitCount, recruitWages;
        private GameObject soldiersNone;
        private RecruitData recruits;
        private RecruitData.Offer[] offers = new RecruitData.Offer[0];
        private int sortColumn = 1;
        private bool sortDescending = true;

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
            Transform root = UIKit.MakeCanvas("HUD", transform, 0).transform;
            UITheme look = UIKit.Theme;
            var topLeft = new Vector2(0f, 1f);

            Transform bar = UIKit.Framed(root, "Status", topLeft, new Vector2(16f, -16f), new Vector2(BoardWidth, 56f), look.bar).transform;
            UIKit.Icon(bar, look.coin, 18f, -10f, 36f);
            goldText = UIKit.TextAt(bar, 62f, 0f, 90f, 56f, 24, TextAnchor.MiddleLeft, look.gold, look.bold);
            UIKit.Icon(bar, look.wagon, 164f, -9f, 38f);
            cargoText = UIKit.TextAt(bar, 210f, 0f, 50f, 56f, 24, TextAnchor.MiddleLeft, look.cream, look.bold);
            UIKit.Icon(bar, look.pin, 268f, -10f, 36f);
            cityText = UIKit.TextAt(bar, 312f, 0f, 200f, 56f, 24, TextAnchor.MiddleLeft, look.cream, look.bold);

            button = UIKit.MakeButton(root, "NavButton", new Vector2(0.5f, 0f), new Vector2(-210f, 28f), new Vector2(420f, 68f), "", Go, icon: look.pin, fontSize: 26);
            buttonText = button.GetComponentInChildren<Text>();

            board = UIKit.Framed(root, "Quests", topLeft, new Vector2(16f, -80f), new Vector2(BoardWidth, 66f), look.parchment, 1.9f);
            carried = MakeQuestRow(board.transform, -16f, look.quest);
            innLine = new GameObject("InnLine", typeof(RectTransform));
            innLine.transform.SetParent(board.transform, false);
            UIKit.Stretch((RectTransform)innLine.transform);
            UIKit.Line(innLine.transform, 24f, -56f, BoardWidth - 48f);
            innLineTitle = UIKit.TextAt(innLine.transform, 24f, -62f, 400f, 26f, 18, TextAnchor.MiddleLeft, look.inkMuted, look.bold);
            for (int i = 0; i < QueueShown; i++)
                queue[i] = MakePickRow(innLine.transform, i);
            marker = MakeMarker(innLine.transform);
            takeQuest = UIKit.MakeButton(innLine.transform, "TakeQuest", topLeft, new Vector2(24f, -224f), new Vector2(220f, 52f), "Görevi Al", TakeQuest, ButtonLook.Green, look.quest);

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
            picked = null;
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
            shade.SetActive(screens.Count > 0 || GameState.Instance.Ended != null);

            GameState state = GameState.Instance;
            if (state.Gold != shownGold || state.CurrentCity != shownCity || state.Cargo != shownCargo)
            {
                shownGold = state.Gold;
                shownCity = state.CurrentCity;
                shownCargo = state.Cargo;
                goldText.text = shownGold.ToString();
                cargoText.text = shownCargo.ToString();
                cityText.text = SceneNames.Shown(shownCity);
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
            // The inn has no market: the recruit button takes its place.
            recruitButton.SetActive(sceneName == SceneNames.City || sceneName == SceneNames.Inn);
            ((RectTransform)recruitButton.transform).anchoredPosition = new Vector2(sceneName == SceneNames.Inn ? -396f : -690f, -16f);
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

        /// <summary>The soldiers this city, or the inn, offers.</summary>
        public void OpenRecruits()
        {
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

        /// <summary>Sends away the caravan's own soldier on a row.</summary>
        public void Dismiss(int row)
        {
            GameState.Instance.Dismiss(row);
            RefreshRecruits();
        }

        private void RefreshRecruits()
        {
            GameState state = GameState.Instance;
            bool full = state.Hired.Length >= GameState.MaxHired;
            UITheme look = UIKit.Theme;
            recruitTitle.text = "Asker Al — " + SceneNames.Shown(state.CurrentCity);
            for (int i = 0; i < RecruitRows; i++)
            {
                bool has = i < offers.Length;
                recruitRow[i].SetActive(has);
                if (!has)
                    continue;
                UnitData u = offers[i].unit;
                bool rich = state.Gold >= offers[i].price;
                recruitName[i].text = u.displayName;
                recruitStats[i].text = "Can " + u.hp + "   ·   Güç " + u.power + "   ·   Hız " + u.speed + "   ·   Yolculuk ücreti " + u.wage;
                recruitNote[i].text = Describe(u);
                recruitPrice[i].text = offers[i].price.ToString();
                recruitPrice[i].color = rich ? look.ink : look.danger;
                recruitHire[i].interactable = !full && rich;
            }
            for (int i = 0; i < soldierRow.Length; i++)
            {
                bool has = i < state.Hired.Length;
                soldierRow[i].SetActive(has);
                if (!has)
                    continue;
                soldierName[i].text = state.Hired[i].displayName;
                soldierWage[i].text = "Ücret " + state.Hired[i].wage;
            }
            soldiersNone.SetActive(state.Hired.Length == 0);
            recruitCount.text = "Askerlerin: " + state.Hired.Length + " / " + GameState.MaxHired + (full ? "  (dolu)" : "");
            recruitWages.text = "Altın: " + state.Gold + "     Her yolculuğun ücreti: " + state.Wages;
            recruitWages.color = state.Wages > state.Gold ? look.danger : look.ink;
        }

        private static string Describe(UnitData u) => (u.reach == Reach.Melee ? "Yakın dövüş: yalnız en öndeyken vurur" : "Menzilli: her sıradan vurur")
            + (u.special == Move.Defend ? " · Savunabilir" : u.special == Move.Spell ? " · Büyüsü tüm düşmanlara vurur" : "");

        public void OpenLeaderboard()
        {
            var top = new RunRecord[LeaderRows];
            int n = GameState.Instance.Runs.Top(top);
            for (int i = 0; i < LeaderRows; i++)
            {
                leaderRow[i].SetActive(i < n);
                if (i >= n)
                    continue;
                leaderRoute[i].text = SceneNames.Shown(top[i].Route);
                leaderGold[i].text = (top[i].Gold >= 0 ? "+" : "") + top[i].Gold;
                leaderGold[i].color = top[i].Gold >= 0 ? UIKit.Theme.good : UIKit.Theme.danger;
            }
            leaderEmpty.SetActive(n == 0);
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
                marketRow[i].SetActive(has);
                if (!has)
                    continue;
                rowName[i].text = bag[i].Name;
                rowPrice[i].text = bag[i].Price.ToString();
                rowWeight[i].text = bag[i].Weight.ToString();
            }
            marketEmpty.gameObject.SetActive(bag.Count == 0);
            marketLoad.text = "Yük: " + bag.Weight + " / " + bag.Capacity;
            marketFill.anchorMax = new Vector2(Mathf.Clamp01((float)bag.Weight / bag.Capacity), 1f);
            marketValue.text = "Toplam değer: " + bag.Value + " altın";
        }

        /// <summary>The run is over: shows why, with a button for a new run.</summary>
        public void ShowEnd(string title, string reason, bool won)
        {
            screens.Clear();
            endTitle.text = title;
            endTitle.color = won ? UIKit.Theme.good : UIKit.Theme.danger;
            endReason.text = reason;
            endArt.sprite = won ? UIKit.Theme.victory : UIKit.Theme.defeat;
            endScreen.SetActive(true);
            navDirty = true;
        }

        public void HideEnd() => endScreen.SetActive(false);

        /// <summary>Esc / Geri: closes the top menu screen; false when none is open.</summary>
        public bool Back() => screens.Pop();

        private void MakeMenu()
        {
            Transform root = UIKit.MakeCanvas("Menu", transform, 10).transform;
            UITheme look = UIKit.Theme;
            var topRight = new Vector2(1f, 1f);

            UIKit.MakeButton(root, "MenuButton", topRight, new Vector2(-196f, -16f), new Vector2(180f, 54f), "Menü (Esc)", OpenMenu);
            marketButton = UIKit.MakeButton(root, "MarketButton", topRight, new Vector2(-490f, -16f), new Vector2(284f, 54f), "Lonca Pazarı (Tab)", OpenMarket, icon: look.coin).gameObject;
            recruitButton = UIKit.MakeButton(root, "RecruitButton", topRight, new Vector2(-690f, -16f), new Vector2(190f, 54f), "Asker Al", OpenRecruits, icon: look.helmet).gameObject;

            // Behind the open screen, over everything else: clicks do not reach the game.
            Image shadeBg = UIKit.Panel(root, "Shade", Vector2.zero, Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0.55f));
            UIKit.Stretch(shadeBg.rectTransform);
            shade = shadeBg.gameObject;
            shade.SetActive(false);

            menuScreen = UIKit.Screen(root, "MenuScreen", new Vector2(460f, 420f), "Menü");
            var middle = new Vector2(0.5f, 1f);
            UIKit.MakeButton(menuScreen.transform, "Controls", middle, new Vector2(-150f, -126f), new Vector2(300f, 64f), "Kontroller", OpenControls, icon: look.quest, fontSize: 24);
            UIKit.MakeButton(menuScreen.transform, "Leaderboard", middle, new Vector2(-150f, -206f), new Vector2(300f, 64f), "Liderlik Tablosu", OpenLeaderboard, icon: look.crown, fontSize: 24);
            UIKit.MakeButton(menuScreen.transform, "Resume", middle, new Vector2(-150f, -298f), new Vector2(300f, 64f), "Devam", screens.Clear, ButtonLook.Green, fontSize: 24);

            MakeControls(root);
            MakeLeaderboard(root);
            MakeEnd(root);
            MakeMarket(root);
            MakeRecruits(root);
        }

        private void MakeControls(Transform root)
        {
            controlsScreen = UIKit.Screen(root, "ControlsScreen", new Vector2(1160f, 730f), "Kontroller");
            Transform s = controlsScreen.transform;
            float y = -112f;
            Group(s, 56f, ref y, "Yolculuk",
                ("Şehre tıkla", "Kervan yola çıkar", 1),
                ("Görevi Al", "Handa tıklayıp seçtiğin görevi alır; hedefe varınca altın verir", 2),
                ("Asker Al", "Handa ve şehirde; en fazla " + GameState.MaxHired + " asker. Her yolculuk sonunda ücret alırlar", 2),
                ("Esc", "Menü ya da bir önceki ekran", 1));
            Group(s, 56f, ref y, "Kazanmak için",
                ("Hedef", "VIP elçiyi Kanlı Ay dolmadan teslim et", 2),
                ("Kaybedersin", "Lider Şövalye düşerse ya da 3 vagon da giderse", 2),
                ("İpucu", "Çok duraklı rotada fırtına çıkabilir: elçiyi şehir şehir götür", 2));
            y = -112f;
            Group(s, 600f, ref y, "Diziliş",
                ("Dosta tıkla", "Seçer; başka dosta tıklarsan yer değiştirirler", 2),
                ("Q", "Seçilinin arkasından böler, öne alır", 1),
                ("R", "Sırayı ters çevirir", 1),
                ("Ctrl+Z / Ctrl+Y", "Geri alır / yineler", 1));
            Group(s, 600f, ref y, "Savaş",
                ("Düşmana tıkla", "Saldırır", 1),
                ("Dosta tıkla", "Yanındaki dostla yer değiştirir", 1),
                ("Z", "Zaman Rünü: son hamleyi geri sarar", 1));
            Group(s, 600f, ref y, "Lonca Pazarı",
                ("Tab", "Şehirde pazarı açar", 1),
                ("Sütun başlığı", "Tabloyu ona göre sıralar", 1));
            BackButton(s);
        }

        /// <summary>A heading and its lines: what to press, what it does, and how many lines that takes.</summary>
        private static void Group(Transform parent, float x, ref float y, string title, params (string key, string what, int lines)[] rows)
        {
            UITheme look = UIKit.Theme;
            UIKit.TextAt(parent, x, y, 480f, 36f, 28, TextAnchor.MiddleLeft, look.danger, look.heading).text = title;
            y -= 40f;
            foreach ((string key, string what, int lines) in rows)
            {
                float h = lines * 24f;
                UIKit.TextAt(parent, x, y, 170f, h, 19, TextAnchor.UpperLeft, look.ink, look.bold).text = key;
                UIKit.TextAt(parent, x + 176f, y, 328f, h, 19, TextAnchor.UpperLeft, look.ink, look.body).text = what;
                y -= h + 8f;
            }
            y -= 12f;
        }

        private void MakeLeaderboard(Transform root)
        {
            boardScreen = UIKit.Screen(root, "LeaderboardScreen", new Vector2(900f, 540f), "En Kazançlı Yolculuklar");
            UITheme look = UIKit.Theme;
            for (int i = 0; i < LeaderRows; i++)
            {
                Transform row = Row(boardScreen.transform, 50f, -114f - i * 62f, 800f, 56f, i);
                leaderRow[i] = row.gameObject;
                if (i == 0) UIKit.Icon(row, look.crown, 12f, -10f, 36f);
                else UIKit.TextAt(row, 0f, 0f, 60f, 56f, 24, TextAnchor.MiddleCenter, look.inkMuted, look.bold).text = (i + 1).ToString();
                leaderRoute[i] = UIKit.TextAt(row, 64f, 0f, 560f, 56f, 22, TextAnchor.MiddleLeft, look.ink, look.body);
                UIKit.Icon(row, look.coin, 640f, -10f, 36f);
                leaderGold[i] = UIKit.TextAt(row, 684f, 0f, 110f, 56f, 24, TextAnchor.MiddleLeft, look.good, look.bold);
            }
            Text empty = UIKit.TextAt(boardScreen.transform, 50f, -200f, 800f, 60f, 24, TextAnchor.MiddleCenter, look.inkMuted, look.body);
            empty.text = "Henüz teslim edilen görev yok.";
            leaderEmpty = empty.gameObject;
            BackButton(boardScreen.transform);
        }

        private void MakeEnd(Transform root)
        {
            endScreen = UIKit.Screen(root, "EndScreen", new Vector2(1080f, 610f));
            UITheme look = UIKit.Theme;
            endArt = UIKit.Icon(endScreen.transform, look.defeat, 62f, -60f, 100f);
            endArt.rectTransform.sizeDelta = new Vector2(413f, 490f);
            endTitle = UIKit.TextAt(endScreen.transform, 500f, -96f, 520f, 90f, 68, TextAnchor.MiddleCenter, look.danger, look.heading);
            UIKit.Line(endScreen.transform, 560f, -200f, 400f);
            endReason = UIKit.TextAt(endScreen.transform, 520f, -224f, 480f, 180f, 26, TextAnchor.UpperCenter, look.ink, look.body);
            UIKit.MakeButton(endScreen.transform, "Restart", new Vector2(0f, 0f), new Vector2(610f, 74f), new Vector2(300f, 72f), "Yeniden Başla", () => GameState.Instance.NewRun(), ButtonLook.Green, fontSize: 26);
        }

        private void MakeMarket(Transform root)
        {
            marketScreen = UIKit.Screen(root, "MarketScreen", new Vector2(960f, 740f), "Lonca Pazarı");
            Transform s = marketScreen.transform;
            UITheme look = UIKit.Theme;
            float[] colX = { 50f, 490f, 670f };
            float[] colW = { 432f, 172f, 130f };
            for (int c = 0; c < 3; c++)
            {
                int column = c;
                Image head = UIKit.Band(s, colX[c], -112f, colW[c], 44f, 0.38f);
                Button b = head.gameObject.AddComponent<Button>();
                UIKit.Tint(b);
                b.onClick.AddListener(() => SortMarket(column));
                headers[c] = UIKit.Label(head.transform, 22, TextAnchor.MiddleLeft, look.ink, look.bold);
                ((RectTransform)headers[c].transform).offsetMin = new Vector2(14f, 0f);
            }
            for (int i = 0; i < MarketRows; i++)
            {
                Transform row = Row(s, 50f, -162f - i * 52f, 860f, 50f, i);
                marketRow[i] = row.gameObject;
                rowName[i] = UIKit.TextAt(row, 14f, 0f, 410f, 50f, 22, TextAnchor.MiddleLeft, look.ink, look.body);
                UIKit.Icon(row, look.coin, 452f, -9f, 32f);
                rowPrice[i] = UIKit.TextAt(row, 492f, 0f, 110f, 50f, 22, TextAnchor.MiddleLeft, look.ink, look.bold);
                UIKit.Icon(row, look.weight, 632f, -9f, 32f);
                rowWeight[i] = UIKit.TextAt(row, 672f, 0f, 70f, 50f, 22, TextAnchor.MiddleLeft, look.ink, look.bold);
                int at = i;
                UIKit.MakeButton(row, "Sell", new Vector2(0f, 1f), new Vector2(752f, -3f), new Vector2(104f, 44f), "Sat", () => Sell(at), ButtonLook.Green, fontSize: 20);
            }
            marketEmpty = UIKit.TextAt(s, 50f, -300f, 860f, 60f, 24, TextAnchor.MiddleCenter, look.inkMuted, look.body);
            marketEmpty.text = "Çanta boş — pusuları yenince ganimet düşer.";

            UIKit.Line(s, 56f, -590f, 848f);
            UIKit.Icon(s, look.weight, 58f, -612f, 40f);
            marketLoad = UIKit.TextAt(s, 108f, -604f, 170f, 30f, 22, TextAnchor.MiddleLeft, look.ink, look.bold);
            Image track = UIKit.Panel(s, "Load", new Vector2(0f, 1f), new Vector2(108f, -640f), new Vector2(220f, 14f), look.ink);
            Image fill = UIKit.Panel(track.transform, "Fill", Vector2.zero, Vector2.zero, Vector2.zero, look.gold);
            marketFill = fill.rectTransform;
            UIKit.Stretch(marketFill);
            marketValue = UIKit.TextAt(s, 356f, -612f, 330f, 40f, 22, TextAnchor.MiddleLeft, look.ink, look.bold);
            BackButton(s, new Vector2(1f, 0f), -260f);
        }

        private const float RecruitWidth = 1440f, SoldiersX = 942f, SoldiersWidth = 448f;

        private void MakeRecruits(Transform root)
        {
            recruits = Resources.Load<RecruitData>("Recruits");
            recruitScreen = UIKit.Screen(root, "RecruitScreen", new Vector2(RecruitWidth, 640f), "Asker Al");
            Transform s = recruitScreen.transform;
            UITheme look = UIKit.Theme;
            recruitTitle = s.GetComponentInChildren<Text>(true);
            for (int i = 0; i < RecruitRows; i++)
            {
                Transform row = Row(s, 50f, -162f - i * 116f, 860f, 108f, 0);
                recruitRow[i] = row.gameObject;
                UIKit.Icon(row, look.helmet, 16f, -18f, 72f);
                recruitName[i] = UIKit.TextAt(row, 106f, -8f, 480f, 36f, 30, TextAnchor.MiddleLeft, look.ink, look.heading);
                recruitStats[i] = UIKit.TextAt(row, 106f, -46f, 480f, 26f, 20, TextAnchor.MiddleLeft, look.ink, look.bold);
                recruitNote[i] = UIKit.TextAt(row, 106f, -73f, 510f, 26f, 18, TextAnchor.MiddleLeft, look.inkMuted, look.body);
                UIKit.Icon(row, look.coin, 624f, -34f, 40f);
                recruitPrice[i] = UIKit.TextAt(row, 670f, -30f, 60f, 48f, 26, TextAnchor.MiddleLeft, look.ink, look.bold);
                int at = i;
                recruitHire[i] = UIKit.MakeButton(row, "Hire", new Vector2(0f, 1f), new Vector2(734f, -26f), new Vector2(112f, 56f), "Al", () => Hire(at), ButtonLook.Green, fontSize: 24);
            }
            UIKit.TextAt(s, 54f, -112f, 600f, 40f, 28, TextAnchor.MiddleLeft, look.danger, look.heading).text = "Satılık askerler";
            recruitWages = UIKit.TextAt(s, 58f, -408f, 840f, 36f, 24, TextAnchor.MiddleLeft, look.ink, look.bold);
            UIKit.TextAt(s, 58f, -450f, 850f, 120f, 19, TextAnchor.UpperLeft, look.inkMuted, look.body).text =
                "Ücretler her yolculuğun sonunda ödenir; altın yetmezse en son aldığın asker ayrılır.\n"
                + "Kovduğun askerin parası geri gelmez.\n"
                + "Üç kişiden kalabalık partiye daha çok düşman çıkar; fazladan her düşman " + EncounterData.RewardPerExtraEnemy + " altın kazandırır.\n"
                + "İpucu: savaştan önce Lider Şövalye'yi arkaya al; o düşerse oyun biter.";
            UIKit.TextAt(s, 58f, -550f, 850f, 30f, 20, TextAnchor.MiddleLeft, look.ink, look.bold).text =
                "Menzilli askerler   " + SceneNames.Shown(recruits.RangedSellers());

            recruitCount = UIKit.TextAt(s, SoldiersX + 4f, -112f, SoldiersWidth, 40f, 28, TextAnchor.MiddleLeft, look.danger, look.heading);
            for (int i = 0; i < soldierRow.Length; i++)
            {
                Transform row = Row(s, SoldiersX, -162f - i * 66f, SoldiersWidth, 60f, 0);
                soldierRow[i] = row.gameObject;
                UIKit.Icon(row, look.helmet, 12f, -10f, 40f);
                soldierName[i] = UIKit.TextAt(row, 64f, 0f, 170f, 60f, 24, TextAnchor.MiddleLeft, look.ink, look.heading);
                soldierWage[i] = UIKit.TextAt(row, 236f, 0f, 100f, 60f, 20, TextAnchor.MiddleLeft, look.inkMuted, look.bold);
                int at = i;
                UIKit.MakeButton(row, "Dismiss" + i, new Vector2(0f, 1f), new Vector2(340f, -8f), new Vector2(98f, 44f), "Kov", () => Dismiss(at), ButtonLook.Red, fontSize: 20);
            }
            Text none = UIKit.TextAt(s, SoldiersX + 4f, -162f, SoldiersWidth, 60f, 20, TextAnchor.MiddleLeft, look.inkMuted, look.body);
            none.text = "Lider Şövalye tek başına.";
            soldiersNone = none.gameObject;
            BackButton(s, new Vector2(1f, 0f), -260f);
        }

        /// <summary>A table row: an empty box with every other one shaded.</summary>
        private static Transform Row(Transform parent, float x, float y, float width, float height, int index)
        {
            Image band = UIKit.Band(parent, x, y, width, height, index % 2 == 0 ? 0.14f : 0f);
            band.raycastTarget = false;
            return band.transform;
        }

        private void BackButton(Transform screen) => BackButton(screen, new Vector2(0.5f, 0f), -110f);

        private void BackButton(Transform screen, Vector2 anchor, float x) =>
            UIKit.MakeButton(screen, "Back", anchor, new Vector2(x, 46f), new Vector2(220f, 60f), "Geri", () => Back(), fontSize: 24);

        /// <summary>Inn: the caravan takes the picked quest. Public so tests can press it.</summary>
        public void TakeQuest() => GameState.Instance.TakeQuest(PickedPlace(GameState.Instance.Inn));

        /// <summary>Inn: picks the quest on a row of the board; "Görevi Al" takes it.</summary>
        public void PickQuest(int row)
        {
            InnQueue inn = GameState.Instance.Inn;
            if (inn.Active != null || row < 0 || row >= inn.Count)
                return;
            picked = inn[row];
            RefreshBoard(inn);
        }

        /// <summary>Where the picked quest stands in the line; the front if nothing is picked.</summary>
        private int PickedPlace(InnQueue inn)
        {
            for (int i = 0; i < inn.Count; i++)
                if (inn[i] == picked)
                    return i;
            return 0;
        }

        private void RefreshBoard(InnQueue inn)
        {
            shownQueued = inn.Count;
            shownActive = inn.Active;
            board.gameObject.SetActive(sceneName != SceneNames.Battle && sceneName != SceneNames.Boot);
            bool atInn = sceneName == SceneNames.Inn, free = inn.Active == null;
            Fill(carried, inn.Active, atInn ? "Görev yok — listeden seç" : "Görev yok — handan al");
            innLine.SetActive(atInn);
            takeQuest.gameObject.SetActive(free && inn.Count > 0);
            if (atInn)
            {
                innLineTitle.text = inn.Count == 0 ? "Handa bekleyen yok" : free ? "Almak istediğin göreve tıkla" : "Handa sırada bekleyenler";
                for (int i = 0; i < QueueShown; i++)
                {
                    queue[i].Root.SetActive(i < inn.Count);
                    queue[i].Pick.interactable = free;
                    if (i < inn.Count)
                        Fill(queue[i], inn[i], null);
                }
                PlaceMarker(free && inn.Count > 0 ? queue[PickedPlace(inn)].Root.transform : null);
            }
            board.rectTransform.sizeDelta = new Vector2(BoardWidth, !atInn ? 66f : free ? 294f : 232f);
        }

        private static void Fill(QuestRow row, Quest quest, string none)
        {
            UITheme look = UIKit.Theme;
            bool has = quest != null, timed = has && quest.Deadline > 0;
            row.Title.text = has ? quest.Title + " → " + SceneNames.Shown(quest.Destination) : none;
            row.Title.color = has ? look.ink : look.inkMuted;
            row.Icon.sprite = has && quest.Vip ? look.crown : look.quest;
            row.Pay.SetActive(has);
            row.Moon.SetActive(timed);
            if (has) row.Reward.text = "+" + quest.Reward;
            if (timed) row.Deadline.text = quest.Deadline.ToString();
        }

        /// <summary>A row of the inn's line: click it to pick that quest.</summary>
        private QuestRow MakePickRow(Transform parent, int i)
        {
            Image band = UIKit.Band(parent, 22f, -92f - i * 43f, BoardWidth - 44f, 40f, 0.3f);
            band.name = "Quest" + i;
            Button pick = band.gameObject.AddComponent<Button>();
            ColorBlock c = pick.colors;
            c.normalColor = c.selectedColor = new Color(1f, 1f, 1f, 0.35f);
            c.highlightedColor = Color.white;
            c.pressedColor = new Color(0.7f, 0.7f, 0.7f);
            c.disabledColor = Color.clear;
            pick.colors = c;
            pick.onClick.AddListener(() => PickQuest(i));

            var content = new GameObject("Content", typeof(RectTransform));
            content.transform.SetParent(band.transform, false);
            var rt = (RectTransform)content.transform;
            UIKit.Stretch(rt);
            rt.offsetMin = new Vector2(16f, 0f); // room for the marker's arrow
            rt.offsetMax = new Vector2(0f, -3f);
            QuestRow row = FillRow(content.transform, UIKit.Theme.quest, 298f, 374f);
            row.Root = band.gameObject;
            row.Pick = pick;
            return row;
        }

        /// <summary>The picked quest's mark: a gold wash, a gold frame around the row and an arrow at its left.</summary>
        private static GameObject MakeMarker(Transform parent)
        {
            Color gold = UIKit.Theme.gold, edge = new Color(0.72f, 0.45f, 0.06f); // plain gold is too pale for a line on parchment
            gold.a = 0.45f;
            Image wash = UIKit.Panel(parent, "Marker", Vector2.zero, Vector2.zero, Vector2.zero, gold);
            wash.raycastTarget = false;
            wash.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            UIKit.Stretch(wash.rectTransform);
            const float w = 3f;
            Edge(Vector2.zero, new Vector2(1f, 0f), new Vector2(-w, -w), new Vector2(w, 0f));
            Edge(new Vector2(0f, 1f), Vector2.one, new Vector2(-w, 0f), new Vector2(w, w));
            Edge(Vector2.zero, new Vector2(0f, 1f), new Vector2(-w, 0f), Vector2.zero);
            Edge(new Vector2(1f, 0f), Vector2.one, Vector2.zero, new Vector2(w, 0f));
            Text arrow = UIKit.TextAt(wash.transform, 0f, 0f, 22f, 40f, 18, TextAnchor.MiddleCenter, UIKit.Theme.danger, UIKit.Theme.bold);
            arrow.text = "▶";
            wash.gameObject.AddComponent<PopIn>();
            wash.gameObject.SetActive(false);
            return wash.gameObject;

            void Edge(Vector2 min, Vector2 max, Vector2 offsetMin, Vector2 offsetMax)
            {
                Image line = UIKit.Panel(wash.transform, "Edge", Vector2.zero, Vector2.zero, Vector2.zero, edge);
                line.raycastTarget = false;
                line.rectTransform.anchorMin = min;
                line.rectTransform.anchorMax = max;
                line.rectTransform.offsetMin = offsetMin;
                line.rectTransform.offsetMax = offsetMax;
            }
        }

        /// <summary>Moves the marker behind a row's text; null hides it. It pops in again only when it moves.</summary>
        private void PlaceMarker(Transform row)
        {
            if (marker.activeSelf == (row != null) && (row == null || marker.transform.parent == row))
                return;
            marker.SetActive(false);
            if (row == null)
                return;
            marker.transform.SetParent(row, false);
            marker.transform.SetAsFirstSibling();
            marker.SetActive(true);
        }

        private static QuestRow MakeQuestRow(Transform parent, float y, Sprite icon)
        {
            Transform box = Row(parent, 16f, y, BoardWidth - 32f, 34f, 1);
            QuestRow row = FillRow(box, icon, 330f, 410f);
            row.Root = box.gameObject;
            return row;
        }

        private static QuestRow FillRow(Transform row, Sprite icon, float moonX, float payX)
        {
            UITheme look = UIKit.Theme;
            var filled = new QuestRow
            {
                Icon = UIKit.Icon(row, icon, 6f, -2f, 30f),
                Title = UIKit.TextAt(row, 44f, 0f, moonX - 48f, 34f, 20, TextAnchor.MiddleLeft, look.ink, look.body),
                Moon = Tag(row, look.moon, moonX, look.danger, out Text deadline),
                Deadline = deadline,
                Pay = Tag(row, look.coin, payX, look.ink, out Text reward),
                Reward = reward
            };
            filled.Title.horizontalOverflow = HorizontalWrapMode.Overflow; // one line, whatever the names
            return filled;
        }

        /// <summary>A small icon with a number next to it.</summary>
        private static GameObject Tag(Transform parent, Sprite icon, float x, Color color, out Text number)
        {
            Image img = UIKit.Icon(parent, icon, x, -3f, 28f);
            number = UIKit.TextAt(img.transform, 33f, 0f, 60f, 28f, 20, TextAnchor.MiddleLeft, color, UIKit.Theme.bold);
            return img.gameObject;
        }

        private const float BoardWidth = 520f;
    }
}
