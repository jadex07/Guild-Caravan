using Game.Simulation;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.Runtime
{
    /// <summary>
    /// Run-wide state that survives scene loads. Created before the first scene loads, so playing any
    /// scene directly in the editor still has it.
    /// </summary>
    public sealed class GameState : MonoBehaviour
    {
        public static GameState Instance { get; private set; }

        public string CurrentCity = SceneNames.HomeCity;
        public int Gold = 100;

        /// <summary>The quest the caravan carries, or null: one at a time.</summary>
        public Quest Active { get; private set; }

        /// <summary>The quest lines, one per town of <see cref="TradeData.towns"/>, and which quest comes to each next.</summary>
        private InnQueue[] lines;
        private int[] nextArrival;
        private static readonly InnQueue Nobody = new InnQueue();
        /// <summary>The town whose line the carried quest came from; it gets the next one.</summary>
        private string takenAt;

        /// <summary>The quest line at the inn.</summary>
        public InnQueue Inn => Line(SceneNames.HomeCity);

        /// <summary>The quest line of <paramref name="city"/>; an empty one on the road.</summary>
        public InnQueue Line(string city)
        {
            if (lines == null)
                ClearLines();
            int i = Trade.IndexOf(city);
            return i < 0 ? Nobody : lines[i];
        }

        /// <summary>A trip cut short by an ambush fight: where it was heading and where the caravan stood. Null when none.</summary>
        public string TripTo;
        public Vector3 TripAt;
        /// <summary>The city the caravan was driving to when the ambush struck, and the distance covered so far.</summary>
        public string TripNext;
        /// <summary>The city it had left behind.</summary>
        public string TripLast;
        public float TripTravelled;
        /// <summary>Road events still ahead on the cut trip, nearest first.</summary>
        public RoadEvent[] TripEvents = new RoadEvent[0];
        public float[] TripEventAt = new float[0];
        /// <summary>Road events already met on the current trip, one bit per <see cref="RoadEvent"/>: a storm can send the caravan back past them.</summary>
        public int TripMet;

        /// <summary>The cave being explored and the room being fought (0 = first); null outside a cave.</summary>
        public CaveData Cave;
        public int CaveRoom;
        /// <summary>Party HP at the end of the last cave room, by roster index; the next room starts with it.</summary>
        public int[] CaveHp;
        /// <summary>The cave's treasure is taken; its entrance is not offered again this run.</summary>
        public bool CaveCleared;

        /// <summary>The road a storm struck on the current trip, or -1.</summary>
        public int StormRoad = -1;
        /// <summary>The player chose to drive through the storm instead of going round.</summary>
        public bool StormBraved;

        /// <summary>Where the travellers who move about wait, by <see cref="RoadEvent"/>; null until they are dealt out. New after every trip.</summary>
        public RoadSpot[] Spots;

        /// <summary>The road's dice, and their odds. Tests put in their own.</summary>
        public System.Random Luck = new System.Random();
        private RoadOddsData odds;
        public RoadOddsData Odds
        {
            get => odds != null ? odds : odds = Resources.Load<RoadOddsData>("RoadOdds");
            set => odds = value;
        }

        private TradeData trade;
        /// <summary>What every town sells and asks for, the prices and the guild's Great Order.</summary>
        public TradeData Trade => trade != null ? trade : trade = Resources.Load<TradeData>("Trade");

        /// <summary>True with the given <paramref name="chance"/> (0–1).</summary>
        public bool Roll(float chance) => Luck.NextDouble() < chance;

        /// <summary>The party's marching order from the last fight (roster indices, front first); null before the first.</summary>
        public int[] Formation;

        /// <summary>The caravan's goods and loot; every wagon carries <see cref="Verdict.WagonLoad"/>.</summary>
        public GuildMarketBoard Bag = new GuildMarketBoard(Verdict.StartCargo * Verdict.WagonLoad);

        /// <summary>What is to stay behind, while the player picks because the load is too heavy; null otherwise.</summary>
        public GuildMarketBoard LeftBehind;

        /// <summary>The caravan cannot go on: the load is too heavy, or the player is still picking what stays.</summary>
        public bool PickingLoad => LeftBehind != null || Bag.Overloaded;

        private int cargo = Verdict.StartCargo;
        /// <summary>Cargo wagons the caravan has; an ambush fled leaves one behind, and its room with it.</summary>
        public int Cargo
        {
            get => cargo;
            set
            {
                cargo = value;
                Bag.Capacity = Mathf.Max(0, value) * Verdict.WagonLoad;
            }
        }

        /// <summary>Road covered since the carried quest was taken, against its Blood Moon deadline.</summary>
        public float QuestTravelled;

        /// <summary>What wounded travellers riding along pay when the caravan reaches the next city.</summary>
        public int PassengerGold;

        /// <summary>The end screen's title once the run is won or lost; null while it goes on.</summary>
        public string Ended;

        /// <summary>Soldiers the party has room for besides the Leader Knight: six a side fit the battlefield.</summary>
        public const int MaxHired = 5;

        /// <summary>The hired soldiers, in order; they come after the Leader Knight (roster index 0). A run starts without any.</summary>
        public UnitData[] Hired = new UnitData[0];

        /// <summary>What the soldiers cost at the end of every trip.</summary>
        public int Wages
        {
            get
            {
                int sum = 0;
                foreach (UnitData u in Hired)
                    sum += u.wage;
                return sum;
            }
        }

        /// <summary>The last arrival: wages paid, and the soldiers who left because there was no gold for theirs.</summary>
        public int WagesPaid;
        public UnitData[] Deserted = new UnitData[0];

        /// <summary>Every delivered quest and what its trip earned; kept across new runs.</summary>
        public readonly Leaderboard Runs = new Leaderboard();

        /// <summary>Gold when the carried quest was taken, to work out what the trip earned.</summary>
        public int GoldAtTakeOff;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Create()
        {
            if (Instance != null)
                return;
            var go = new GameObject("GameState");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<GameState>();
            Instance.SeedLines();
            go.AddComponent<SceneNav>();
        }

        private void ClearLines()
        {
            lines = new InnQueue[Trade.towns.Length];
            nextArrival = new int[lines.Length];
            for (int i = 0; i < lines.Length; i++)
                lines[i] = new InnQueue();
        }

        /// <summary>Fresh lines everywhere, each with its first quests.</summary>
        private void SeedLines()
        {
            ClearLines();
            foreach (TradeData.Town town in Trade.towns)
                for (int i = 0; i < town.waiting; i++)
                    NextArrival(town.city);
        }

        /// <summary>Starts a new run at the inn; the leaderboard stays.</summary>
        public void NewRun()
        {
            CurrentCity = SceneNames.HomeCity;
            Gold = 100;
            Active = null;
            TripTo = TripNext = TripLast = null;
            TripMet = 0;
            StormRoad = -1;
            StormBraved = false;
            Spots = null;
            Formation = null;
            Hired = new UnitData[0];
            WagesPaid = 0;
            Deserted = new UnitData[0];
            Bag = new GuildMarketBoard(0);
            LeftBehind = null;
            GoldAtTakeOff = 0;
            Cargo = Verdict.StartCargo;
            QuestTravelled = 0f;
            PassengerGold = 0;
            Ended = null;
            Cave = null;
            CaveRoom = 0;
            CaveHp = null;
            CaveCleared = false;
            SeedLines();
            GetComponent<SceneNav>().HideEnd();
            SceneManager.LoadScene(SceneNames.Inn);
        }

        /// <summary>The caravan takes the quest at <paramref name="place"/> in this town's line (0: the front), if it carries none.</summary>
        public bool TakeQuest(int place = 0)
        {
            if (Active != null)
                return false;
            Active = Line(CurrentCity).Take(place);
            if (Active == null)
                return false;
            takenAt = CurrentCity;
            GoldAtTakeOff = Gold;
            QuestTravelled = 0f;
            return true;
        }

        /// <summary>What <paramref name="good"/> costs, and brings, in the town the caravan is in: cheap where it is made.</summary>
        public int PriceHere(Loot good) => Trade.PriceIn(CurrentCity, good);

        /// <summary>Buys a piece of <paramref name="good"/>; false without the gold or the room.</summary>
        public bool Buy(LootData good)
        {
            Loot piece = good.ToLoot();
            int price = PriceHere(piece);
            if (Gold < price || !Bag.Fits(piece))
                return false;
            Spend(price);
            Bag.Add(piece);
            return true;
        }

        /// <summary>Sells the piece at place <paramref name="i"/> of the load; returns what it brought.</summary>
        public int SellAt(int i)
        {
            int price = PriceHere(Bag.RemoveAt(i));
            Spend(-price);
            return price;
        }

        /// <summary>Buys a wagon; false without the gold or with a full train.</summary>
        public bool BuyWagon()
        {
            if (Gold < Trade.wagonPrice || Cargo >= Verdict.MaxCargo)
                return false;
            Spend(Trade.wagonPrice);
            Cargo++;
            return true;
        }

        /// <summary>Pays for goods and wagons (below zero: is paid); it leaves what the carried quest's trip earned as it is.</summary>
        public void Spend(int gold)
        {
            Gold -= gold;
            GoldAtTakeOff -= gold;
        }

        /// <summary>Hires a soldier, who joins at the back of the formation; false without the gold or the room.</summary>
        public bool Hire(UnitData unit, int price)
        {
            if (Gold < price || Hired.Length >= MaxHired)
                return false;
            Gold -= price;
            System.Array.Resize(ref Hired, Hired.Length + 1);
            Hired[Hired.Length - 1] = unit;
            if (Formation != null)
            {
                System.Array.Resize(ref Formation, Formation.Length + 1);
                Formation[Formation.Length - 1] = Formation.Length - 1;
            }
            return true;
        }

        /// <summary>Sends the hired soldier at <paramref name="place"/> away, without a refund; the others keep their order. O(n).</summary>
        public bool Dismiss(int place)
        {
            if (place < 0 || place >= Hired.Length)
                return false;
            var left = new UnitData[Hired.Length - 1];
            for (int i = 0; i < left.Length; i++)
                left[i] = Hired[i < place ? i : i + 1];
            Hired = left;
            if (Formation == null)
                return true;
            // Close the gap in the marching order: the roster behind the one who left moves up by one.
            int gone = place + 1;
            var order = new int[Formation.Length - 1];
            for (int i = 0, k = 0; i < Formation.Length; i++)
                if (Formation[i] != gone)
                    order[k++] = Formation[i] > gone ? Formation[i] - 1 : Formation[i];
            Formation = order;
            return true;
        }

        /// <summary>Pays every soldier for the trip; while the gold does not cover it, the one hired last leaves unpaid.</summary>
        private void PayWages()
        {
            Deserted = new UnitData[0];
            while (Wages > Gold)
            {
                System.Array.Resize(ref Deserted, Deserted.Length + 1);
                Deserted[Deserted.Length - 1] = Hired[Hired.Length - 1];
                Dismiss(Hired.Length - 1);
            }
            WagesPaid = Wages;
            Gold -= WagesPaid;
        }

        /// <summary>Ends the run if a lose rule is met; true when it did.</summary>
        public bool CheckLost(bool leaderAlive = true)
        {
            string reason = Verdict.LoseReason(leaderAlive, Cargo, QuestTravelled, Active != null ? Active.Deadline : 0);
            if (reason != null)
                End("Kervan Düştü", reason, false);
            return reason != null;
        }

        private void End(string title, string reason, bool won)
        {
            Ended = title;
            GetComponent<SceneNav>().ShowEnd(title, reason, won);
        }

        /// <summary>The next client joins the line of <paramref name="city"/>; its clients come round in turn.</summary>
        private void NextArrival(string city)
        {
            int i = Trade.IndexOf(city);
            if (i < 0 || Trade.towns[i].quests.Length == 0)
                return;
            TradeData.Client[] clients = Trade.towns[i].quests;
            for (int tries = 0; tries < clients.Length; tries++)
            {
                TradeData.Client next = clients[nextArrival[i]];
                nextArrival[i] = (nextArrival[i] + 1) % clients.Length;
                if (Waits(next, lines[i]))
                    continue; // passed over so far: nobody stands in line twice
                lines[i].Arrive(next.ToQuest());
                return;
            }
        }

        private static bool Waits(TradeData.Client client, InnQueue line)
        {
            for (int k = 0; k < line.Count; k++)
                if (line[k].Title == client.title)
                    return true;
            return false;
        }

        /// <summary>The whole Great Order is on board: reaching the inn wins the run.</summary>
        public bool OrderReady => Verdict.Won(Bag, Trade.OrderNames, Cargo);

        /// <summary>
        /// The caravan reached <paramref name="city"/>: hand over the quest if it was going there, pay the soldiers, and
        /// at the inn see whether the Great Order is complete. Returns the reward.
        /// </summary>
        public int Arrive(string city)
        {
            CurrentCity = city;
            Quest quest = Active != null && Active.Destination == city ? Active : null;
            int reward = quest != null ? quest.Reward : 0;
            Gold += reward;
            PayWages();
            if (quest != null)
            {
                Active = null;
                Runs.Add(new RunRecord(takenAt + " → " + city + "  (" + quest.Title + ")", Gold - GoldAtTakeOff));
                NextArrival(takenAt);
            }
            if (city == SceneNames.HomeCity && OrderReady)
                End("Zafer!", "Büyük Sipariş tamamlandı!\n" + string.Join(", ", Trade.OrderNames) + "\nLider Şövalye ve " + Cargo + " yük vagonuyla Han'a ulaştı.", true);
            return reward;
        }
    }
}
