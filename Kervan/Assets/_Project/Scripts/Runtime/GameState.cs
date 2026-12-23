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

        /// <summary>The inn's quest line and the quest the caravan carries.</summary>
        public InnQueue Inn = new InnQueue();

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

        /// <summary>True with the given <paramref name="chance"/> (0–1).</summary>
        public bool Roll(float chance) => Luck.NextDouble() < chance;

        /// <summary>The party's marching order from the last fight (roster indices, front first); null before the first.</summary>
        public int[] Formation;

        /// <summary>The caravan's loot; it can carry 12 weight.</summary>
        public GuildMarketBoard Bag = new GuildMarketBoard(12);

        /// <summary>Cargo wagons the caravan still has; an ambush fled leaves one behind.</summary>
        public int Cargo = Verdict.StartCargo;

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

        // Quests that come to the inn, in turn; each delivery brings the next one.
        private static readonly Quest[] Arrivals =
        {
            new Quest("Tüccar Kerem", "Kumkale", 40),
            new Quest("Elçi Leyla", "Tuzla", 60),
            new Quest("Şifacı Nur", "Yesilvadi", 45),
            new Quest("Kraliyet Elçisi", "Tuzla", 120, vip: true, deadline: 120),
            new Quest("Demirci Ali", "Demirgecit", 50)
        };
        private int nextArrival;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Create()
        {
            if (Instance != null)
                return;
            var go = new GameObject("GameState");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<GameState>();
            Instance.SeedInn();
            go.AddComponent<SceneNav>();
        }

        private void SeedInn()
        {
            nextArrival = 0;
            for (int i = 0; i < 3; i++)
                NextArrival();
        }

        /// <summary>Starts a new run at the inn; the leaderboard stays.</summary>
        public void NewRun()
        {
            CurrentCity = SceneNames.HomeCity;
            Gold = 100;
            Inn = new InnQueue();
            TripTo = TripNext = TripLast = null;
            TripMet = 0;
            StormRoad = -1;
            StormBraved = false;
            Spots = null;
            Formation = null;
            Hired = new UnitData[0];
            WagesPaid = 0;
            Deserted = new UnitData[0];
            Bag = new GuildMarketBoard(12);
            GoldAtTakeOff = 0;
            Cargo = Verdict.StartCargo;
            QuestTravelled = 0f;
            PassengerGold = 0;
            Ended = null;
            Cave = null;
            CaveRoom = 0;
            CaveHp = null;
            CaveCleared = false;
            SeedInn();
            GetComponent<SceneNav>().HideEnd();
            SceneManager.LoadScene(SceneNames.Inn);
        }

        /// <summary>The caravan takes the quest at <paramref name="place"/> in the inn's line (0: the front) with a full train of wagons.</summary>
        public bool TakeQuest(int place = 0)
        {
            if (!Inn.Take(place))
                return false;
            GoldAtTakeOff = Gold;
            Cargo = Verdict.StartCargo;
            QuestTravelled = 0f;
            return true;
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
            string reason = Verdict.LoseReason(leaderAlive, Cargo, QuestTravelled, Inn.Active != null ? Inn.Active.Deadline : 0);
            if (reason != null)
                End("Kervan Düştü", reason, false);
            return reason != null;
        }

        private void End(string title, string reason, bool won)
        {
            Ended = title;
            GetComponent<SceneNav>().ShowEnd(title, reason, won);
        }

        private void NextArrival()
        {
            // A new Quest each time: one passed over can still be waiting when the same client comes round again.
            Quest q = Arrivals[nextArrival];
            Inn.Arrive(new Quest(q.Title, q.Destination, q.Reward, q.Vip, q.Deadline));
            nextArrival = (nextArrival + 1) % Arrivals.Length;
        }

        /// <summary>The caravan reached <paramref name="city"/>: hand over the quest if it was going there, then pay the soldiers. Returns the reward.</summary>
        public int Arrive(string city)
        {
            CurrentCity = city;
            Quest quest = Inn.Active;
            int reward = Inn.Deliver(city);
            Gold += reward;
            PayWages();
            if (reward > 0)
            {
                Runs.Add(new RunRecord(SceneNames.HomeCity + " → " + city + "  (" + quest.Title + ")", Gold - GoldAtTakeOff));
                NextArrival();
                if (Verdict.Won(quest, Cargo))
                    End("Zafer!", quest.Title + " " + city + "'ya Lider Şövalye ve " + Cargo + " yük vagonuyla ulaştı.", true);
            }
            return reward;
        }
    }
}
