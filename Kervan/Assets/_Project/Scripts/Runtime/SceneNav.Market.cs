using System;
using Game.Simulation;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Runtime
{
    /// <summary>The trade screens: the guild market (goods and wagons to buy, the load to sell), what stays behind when the load is too heavy, and the Great Order.</summary>
    public sealed partial class SceneNav
    {
        /// <summary>A piece of loot per row, with a button; more than fit go on further pages.</summary>
        private sealed class LootTable
        {
            private readonly GameObject[] row;
            private readonly Text[] name, price, weight;
            private readonly GameObject pager;
            private readonly Text pageText, empty;
            private int page;

            public LootTable(Transform parent, float x, float y, float width, int rows, string action, ButtonLook look, string whenEmpty, Action<int> onAction)
            {
                UITheme theme = UIKit.Theme;
                row = new GameObject[rows];
                name = new Text[rows];
                price = new Text[rows];
                weight = new Text[rows];
                for (int i = 0; i < rows; i++)
                {
                    Transform r = Row(parent, x, y - i * RowStep, width, RowStep - 2f, i);
                    row[i] = r.gameObject;
                    name[i] = UIKit.TextAt(r, 14f, 0f, width - 324f, 46f, 21, TextAnchor.MiddleLeft, theme.ink, theme.body);
                    UIKit.Icon(r, theme.coin, width - 310f, -8f, 30f);
                    price[i] = UIKit.TextAt(r, width - 274f, 0f, 60f, 46f, 21, TextAnchor.MiddleLeft, theme.ink, theme.bold);
                    UIKit.Icon(r, theme.weight, width - 206f, -8f, 30f);
                    weight[i] = UIKit.TextAt(r, width - 170f, 0f, 50f, 46f, 21, TextAnchor.MiddleLeft, theme.ink, theme.bold);
                    int at = i;
                    UIKit.MakeButton(r, action, new Vector2(0f, 1f), new Vector2(width - 112f, -2f), new Vector2(108f, 42f), action, () => onAction(page * row.Length + at), look, fontSize: 19);
                }
                empty = UIKit.TextAt(parent, x, y - 60f, width, 80f, 21, TextAnchor.MiddleCenter, theme.inkMuted, theme.body);
                empty.text = whenEmpty;

                pager = new GameObject("Pager", typeof(RectTransform));
                pager.transform.SetParent(parent, false);
                UIKit.Stretch((RectTransform)pager.transform);
                float below = y - rows * RowStep - 4f;
                var corner = new Vector2(0f, 1f);
                UIKit.MakeButton(pager.transform, "Prev", corner, new Vector2(x + width - 214f, below), new Vector2(50f, 38f), "<", () => Turn(-1), fontSize: 20);
                pageText = UIKit.TextAt(pager.transform, x + width - 160f, below, 106f, 38f, 19, TextAnchor.MiddleCenter, theme.ink, theme.bold);
                UIKit.MakeButton(pager.transform, "Next", corner, new Vector2(x + width - 50f, below), new Vector2(50f, 38f), ">", () => Turn(1), fontSize: 20);
            }

            private const float RowStep = 48f;
            private GuildMarketBoard shown;
            private Func<Loot, int> priceOf;

            public void Show(GuildMarketBoard load, Func<Loot, int> price)
            {
                shown = load;
                priceOf = price;
                Turn(0);
            }

            /// <summary>The next <see cref="Show"/> starts from the first page.</summary>
            public void FirstPage() => page = 0;

            private void Turn(int by)
            {
                int n = shown.Count, pages = Mathf.Max(1, (n + row.Length - 1) / row.Length);
                page = Mathf.Clamp(page + by, 0, pages - 1);
                for (int i = 0; i < row.Length; i++)
                {
                    int at = page * row.Length + i;
                    row[i].SetActive(at < n);
                    if (at >= n)
                        continue;
                    Loot l = shown[at];
                    name[i].text = Ordered(l.Name) ? l.Name + "  ★" : l.Name;
                    price[i].text = priceOf(l).ToString();
                    weight[i].text = l.Weight.ToString();
                }
                empty.gameObject.SetActive(n == 0);
                pager.SetActive(pages > 1);
                pageText.text = (page + 1) + " / " + pages;
            }
        }

        /// <summary>How much of the wagons is full: numbers and a bar.</summary>
        private sealed class LoadBar
        {
            private readonly Text text;
            private readonly Image fill;

            public LoadBar(Transform parent, float x, float y)
            {
                UITheme look = UIKit.Theme;
                UIKit.Icon(parent, look.weight, x, y, 40f);
                text = UIKit.TextAt(parent, x + 50f, y + 8f, 220f, 30f, 22, TextAnchor.MiddleLeft, look.ink, look.bold);
                Image track = UIKit.Panel(parent, "Load", new Vector2(0f, 1f), new Vector2(x + 50f, y - 28f), new Vector2(220f, 14f), look.ink);
                fill = UIKit.Panel(track.transform, "Fill", Vector2.zero, Vector2.zero, Vector2.zero, look.gold);
                UIKit.Stretch(fill.rectTransform);
            }

            public void Show(GuildMarketBoard bag)
            {
                UITheme look = UIKit.Theme;
                text.text = "Yük: " + bag.Weight + " / " + bag.Capacity;
                text.color = bag.Overloaded ? look.danger : look.ink;
                fill.color = bag.Overloaded ? look.danger : look.gold;
                fill.rectTransform.anchorMax = new Vector2(bag.Capacity > 0 ? Mathf.Clamp01((float)bag.Weight / bag.Capacity) : 1f, 1f);
            }
        }

        private static bool Ordered(string good) => Array.IndexOf(GameState.Instance.Trade.OrderNames, good) >= 0;

        // ---- Guild market: goods and wagons on the left, the caravan's load on the right ----

        private const int GoodRows = 3, SellRows = 8;
        private const float LoadX = 640f, LoadWidth = 750f;
        private GameObject marketScreen;
        private Text marketTitle, marketGold, marketValue, wagonNote, wagonPrice;
        private Button buyWagon;
        private readonly GameObject[] goodRow = new GameObject[GoodRows];
        private readonly Text[] goodName = new Text[GoodRows], goodNote = new Text[GoodRows], goodPrice = new Text[GoodRows];
        private readonly Button[] goodBuy = new Button[GoodRows];
        private LootData[] goods = new LootData[0];
        private LootTable sellTable;
        private LoadBar marketLoad;
        private readonly Text[] headers = new Text[3];
        private static readonly string[] HeaderNames = { "Yükün", "Fiyat", "Ağırlık" };
        private int sortColumn = 1;
        private bool sortDescending = true;

        /// <summary>The guild market of the town the caravan is in.</summary>
        public void OpenMarket()
        {
            GameState state = GameState.Instance;
            goods = state.Trade.GoodsOf(state.CurrentCity);
            SortLoad(); // prices differ from town to town
            sellTable.FirstPage();
            RefreshMarket();
            Open(marketScreen);
        }

        /// <summary>Buys one of the goods on a row.</summary>
        public void Buy(int row)
        {
            if (row < 0 || row >= goods.Length)
                return;
            GameState.Instance.Buy(goods[row]);
            RefreshMarket();
        }

        public void BuyWagon()
        {
            GameState.Instance.BuyWagon();
            RefreshMarket();
        }

        /// <summary>Sells the piece at place <paramref name="i"/> of the load.</summary>
        public void Sell(int i)
        {
            GameState state = GameState.Instance;
            if (i < 0 || i >= state.Bag.Count)
                return;
            state.SellAt(i);
            RefreshMarket();
        }

        /// <summary>Market column click: the same column again flips the direction.</summary>
        public void SortMarket(int column)
        {
            sortDescending = column == sortColumn ? !sortDescending : column != 0;
            sortColumn = column;
            SortLoad();
            RefreshMarket();
        }

        private void SortLoad()
        {
            GuildMarketBoard bag = GameState.Instance.Bag;
            if (sortColumn == 0) bag.SortBy(sortDescending ? GuildMarketBoard.ByNameDesc : GuildMarketBoard.ByNameAsc);
            else if (sortColumn == 1) bag.SortBy(sortDescending ? ByPriceHereDesc : ByPriceHereAsc);
            else bag.SortBy(sortDescending ? GuildMarketBoard.ByWeightDesc : GuildMarketBoard.ByWeightAsc);
        }

        private static readonly Comparison<Loot> ByPriceHereAsc = (a, b) => PriceHere(a).CompareTo(PriceHere(b));
        private static readonly Comparison<Loot> ByPriceHereDesc = (a, b) => PriceHere(b).CompareTo(PriceHere(a));
        private static int PriceHere(Loot l) => GameState.Instance.PriceHere(l);
        private static int FullPrice(Loot l) => l.Price;

        private void RefreshMarket()
        {
            GameState state = GameState.Instance;
            GuildMarketBoard bag = state.Bag;
            UITheme look = UIKit.Theme;
            marketTitle.text = "Lonca Pazarı — " + SceneNames.Shown(state.CurrentCity);
            for (int i = 0; i < GoodRows; i++)
            {
                bool has = i < goods.Length;
                goodRow[i].SetActive(has);
                if (!has)
                    continue;
                Loot l = goods[i].ToLoot();
                int price = state.PriceHere(l);
                bool rich = state.Gold >= price, fits = bag.Fits(l);
                goodName[i].text = Ordered(l.Name) ? l.Name + "  ★" : l.Name;
                goodNote[i].text = "Ağırlık " + l.Weight + "   ·   " + (!fits ? "Vagonlarda yer yok" : !rich ? "Altının yetmiyor" : "Başka yerde " + l.Price + " altın");
                goodNote[i].color = fits && rich ? look.inkMuted : look.danger;
                goodPrice[i].text = price.ToString();
                goodPrice[i].color = rich ? look.ink : look.danger;
                goodBuy[i].interactable = rich && fits;
            }
            bool full = state.Cargo >= Verdict.MaxCargo, canPay = state.Gold >= state.Trade.wagonPrice;
            wagonNote.text = full ? "En fazla " + Verdict.MaxCargo + " vagonun olabilir" : "+" + Verdict.WagonLoad + " yük   ·   Vagonların: " + state.Cargo + " / " + Verdict.MaxCargo;
            wagonPrice.text = state.Trade.wagonPrice.ToString();
            wagonPrice.color = canPay ? look.ink : look.danger;
            buyWagon.interactable = canPay && !full;
            marketGold.text = "Altın: " + state.Gold;

            for (int c = 0; c < headers.Length; c++)
                headers[c].text = HeaderNames[c] + (c == sortColumn ? (sortDescending ? " ↓" : " ↑") : "");
            sellTable.Show(bag, PriceHere);
            marketLoad.Show(bag);
            int value = 0;
            for (int i = 0; i < bag.Count; i++)
                value += PriceHere(bag[i]);
            marketValue.text = "Hepsi: " + value + " altın";
        }

        private void MakeMarket(Transform root)
        {
            marketScreen = UIKit.Screen(root, "MarketScreen", new Vector2(1440f, 760f), "Lonca Pazarı");
            Transform s = marketScreen.transform;
            UITheme look = UIKit.Theme;
            marketTitle = s.GetComponentInChildren<Text>(true);

            UIKit.TextAt(s, 54f, -112f, 500f, 40f, 28, TextAnchor.MiddleLeft, look.danger, look.heading).text = "Satılık mallar";
            for (int i = 0; i < GoodRows; i++)
            {
                int at = i;
                goodBuy[i] = OfferRow(s, "Buy" + i, -160f - i * 92f, look.weight, () => Buy(at), out goodName[i], out goodNote[i], out goodPrice[i]);
                goodRow[i] = goodBuy[i].transform.parent.gameObject;
            }
            UIKit.TextAt(s, 54f, -444f, 500f, 40f, 28, TextAnchor.MiddleLeft, look.danger, look.heading).text = "Vagon";
            buyWagon = OfferRow(s, "BuyWagon", -492f, look.wagon, BuyWagon, out Text wagonName, out wagonNote, out wagonPrice);
            wagonName.text = "Yük Vagonu";
            UIKit.Icon(s, look.coin, 58f, -606f, 40f);
            marketGold = UIKit.TextAt(s, 108f, -606f, 240f, 40f, 24, TextAnchor.MiddleLeft, look.ink, look.bold);
            UIKit.TextAt(s, 58f, -656f, 560f, 30f, 19, TextAnchor.MiddleLeft, look.inkMuted, look.body).text = "★  Büyük Sipariş için gerekli";

            float[] colX = { LoadX, LoadX + LoadWidth - 314f, LoadX + LoadWidth - 210f };
            float[] colW = { LoadWidth - 318f, 100f, 210f };
            for (int c = 0; c < 3; c++)
            {
                int column = c;
                Image head = UIKit.Band(s, colX[c], -112f, colW[c], 44f, 0.38f);
                Button b = head.gameObject.AddComponent<Button>();
                UIKit.Tint(b);
                b.onClick.AddListener(() => SortMarket(column));
                headers[c] = UIKit.Label(head.transform, 21, TextAnchor.MiddleLeft, look.ink, look.bold);
                ((RectTransform)headers[c].transform).offsetMin = new Vector2(14f, 0f);
            }
            sellTable = new LootTable(s, LoadX, -160f, LoadWidth, SellRows, "Sat", ButtonLook.Green, "Vagonlar boş — mal al ya da pusuları yen.", Sell);
            UIKit.Line(s, LoadX, -596f, LoadWidth);
            marketLoad = new LoadBar(s, LoadX, -620f);
            marketValue = UIKit.TextAt(s, LoadX + 290f, -618f, 230f, 40f, 21, TextAnchor.MiddleLeft, look.ink, look.bold);
            BackButton(s, new Vector2(1f, 0f), -270f);
        }

        /// <summary>Something for sale: icon, name, a line about it, its price and a buy button.</summary>
        private static Button OfferRow(Transform parent, string name, float y, Sprite icon, UnityEngine.Events.UnityAction onBuy, out Text title, out Text note, out Text price)
        {
            UITheme look = UIKit.Theme;
            Transform row = Row(parent, 50f, y, 560f, 86f, 0);
            UIKit.Icon(row, icon, 12f, -15f, 56f);
            title = UIKit.TextAt(row, 82f, -8f, 280f, 38f, 27, TextAnchor.MiddleLeft, look.ink, look.heading);
            note = UIKit.TextAt(row, 82f, -48f, 300f, 26f, 18, TextAnchor.MiddleLeft, look.inkMuted, look.body);
            UIKit.Icon(row, look.coin, 372f, -26f, 34f);
            price = UIKit.TextAt(row, 410f, -19f, 50f, 48f, 24, TextAnchor.MiddleLeft, look.ink, look.bold);
            return UIKit.MakeButton(row, name, new Vector2(0f, 1f), new Vector2(456f, -17f), new Vector2(94f, 52f), "Al", onBuy, ButtonLook.Green, fontSize: 22);
        }

        // ---- Too heavy: the player picks what stays behind ----

        private const int LoadRows = 8;
        private GameObject loadScreen;
        private LootTable keepTable, leaveTable;
        private LoadBar loadBar;
        private Button loadDone;

        /// <summary>On the map with more than the wagons carry: opens the load screen. The caravan waits (<see cref="WorldMapInput"/>).</summary>
        private void AskForLoad()
        {
            GameState state = GameState.Instance;
            if (sceneName != SceneNames.WorldMap || state.Ended != null || !state.PickingLoad || screens.Top == loadScreen)
                return;
            if (state.LeftBehind == null)
                state.LeftBehind = new GuildMarketBoard(int.MaxValue);
            SortLoad();
            keepTable.FirstPage();
            leaveTable.FirstPage();
            RefreshLoad();
            Open(loadScreen);
        }

        /// <summary>Puts the piece at place <paramref name="i"/> of the load on the ground.</summary>
        public void LeaveBehind(int i) => Shift(GameState.Instance.Bag, GameState.Instance.LeftBehind, i);

        /// <summary>Takes the piece at place <paramref name="i"/> on the ground back on board.</summary>
        public void TakeBack(int i) => Shift(GameState.Instance.LeftBehind, GameState.Instance.Bag, i);

        private void Shift(GuildMarketBoard from, GuildMarketBoard to, int i)
        {
            if (from == null || to == null || i < 0 || i >= from.Count)
                return;
            to.Add(from.RemoveAt(i));
            RefreshLoad();
        }

        /// <summary>Auto-Load: everything back on board, then the greedy pick decides what stays.</summary>
        public void AutoLoad()
        {
            GameState state = GameState.Instance;
            if (state.LeftBehind == null)
                return;
            while (state.LeftBehind.Count > 0)
                state.Bag.Add(state.LeftBehind.RemoveAt(0));
            foreach (Loot l in state.Bag.AutoLoad())
                state.LeftBehind.Add(l);
            RefreshLoad();
        }

        /// <summary>The caravan drives on with what is on board; not while that is too heavy.</summary>
        public void KeepLoad()
        {
            GameState state = GameState.Instance;
            if (state.Bag.Overloaded || screens.Top != loadScreen)
                return;
            state.LeftBehind = null;
            screens.Pop();
        }

        private void RefreshLoad()
        {
            GameState state = GameState.Instance;
            keepTable.Show(state.Bag, FullPrice);
            leaveTable.Show(state.LeftBehind, FullPrice);
            loadBar.Show(state.Bag);
            loadDone.interactable = !state.Bag.Overloaded;
        }

        private void MakeLoad(Transform root)
        {
            loadScreen = UIKit.Screen(root, "LoadScreen", new Vector2(1440f, 760f), "Vagonlara Sığmıyor");
            Transform s = loadScreen.transform;
            UITheme look = UIKit.Theme;
            UIKit.TextAt(s, 54f, -112f, 640f, 40f, 28, TextAnchor.MiddleLeft, look.danger, look.heading).text = "Kervanda";
            UIKit.TextAt(s, 739f, -112f, 640f, 40f, 28, TextAnchor.MiddleLeft, look.danger, look.heading).text = "Geride kalacak";
            keepTable = new LootTable(s, 50f, -160f, 655f, LoadRows, "Bırak", ButtonLook.Red, "Kervanda yük yok.", LeaveBehind);
            leaveTable = new LootTable(s, 735f, -160f, 655f, LoadRows, "Geri Al", ButtonLook.Green, "Neyin geride kalacağını seç.", TakeBack);
            UIKit.Line(s, 56f, -596f, 1328f);
            loadBar = new LoadBar(s, 58f, -620f);
            UIKit.TextAt(s, 350f, -618f, 420f, 40f, 19, TextAnchor.MiddleLeft, look.inkMuted, look.body).text = "★  Büyük Sipariş için gerekli";
            UIKit.TextAt(s, 350f, -656f, 490f, 30f, 19, TextAnchor.MiddleLeft, look.ink, look.body).text = "Yük sığınca Yola Devam'a bas.";
            UIKit.MakeButton(s, "AutoLoad", new Vector2(1f, 0f), new Vector2(-580f, 46f), new Vector2(270f, 60f), "Otomatik Yükle", AutoLoad, icon: look.weight, fontSize: 23);
            loadDone = UIKit.MakeButton(s, "LoadDone", new Vector2(1f, 0f), new Vector2(-290f, 46f), new Vector2(240f, 60f), "Yola Devam", KeepLoad, ButtonLook.Green, fontSize: 23);
        }

        // ---- The Great Order, under the quest board ----

        private Image orderBoard;
        private Text orderTitle;
        private Text[] orderLine;
        private int shownOrder = -1;

        private void MakeOrder(Transform root)
        {
            UITheme look = UIKit.Theme;
            LootData[] order = GameState.Instance.Trade.order;
            orderLine = new Text[order.Length];
            int lines = (order.Length + 1) / 2;
            orderBoard = UIKit.Framed(root, "GreatOrder", new Vector2(0f, 1f), new Vector2(16f, -154f), new Vector2(BoardWidth, 62f + lines * 28f), look.parchment, 1.9f);
            UIKit.Icon(orderBoard.transform, look.crown, 22f, -14f, 28f);
            orderTitle = UIKit.TextAt(orderBoard.transform, 60f, -14f, 440f, 28f, 20, TextAnchor.MiddleLeft, look.ink, look.bold);
            for (int i = 0; i < order.Length; i++)
                orderLine[i] = UIKit.TextAt(orderBoard.transform, 26f + i % 2 * 242f, -46f - i / 2 * 28f, 240f, 28f, 18, TextAnchor.MiddleLeft, look.ink, look.body);
        }

        /// <summary>Ticks off what is on board; builds text only when that changed.</summary>
        private void RefreshOrder()
        {
            GameState state = GameState.Instance;
            string[] names = state.Trade.OrderNames;
            int have = 0, count = 0;
            for (int i = 0; i < names.Length; i++)
                if (state.Bag.Has(names[i]))
                {
                    have |= 1 << i;
                    count++;
                }
            if (have == shownOrder)
                return;
            shownOrder = have;
            UITheme look = UIKit.Theme;
            int weight = 0;
            foreach (LootData good in state.Trade.order)
                weight += good.weight;
            int wagons = (weight + Verdict.WagonLoad - 1) / Verdict.WagonLoad;
            orderTitle.text = "Büyük Sipariş → Han  " + count + "/" + names.Length + "  ·  en az " + wagons + " vagon";
            for (int i = 0; i < names.Length; i++)
            {
                bool got = (have & (1 << i)) != 0;
                orderLine[i].text = (got ? "✓ " : "• ") + names[i] + " (" + SceneNames.Shown(state.Trade.MakerOf(state.Trade.order[i])) + ")";
                orderLine[i].color = got ? look.good : look.ink;
                orderLine[i].font = got ? look.bold : look.body;
            }
        }
    }
}
