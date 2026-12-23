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

        /// <summary>The road a storm made harder on the current trip, or -1.</summary>
        public int StormRoad = -1;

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

        /// <summary>Soldiers the party has room for besides its first three: six a side fit the battlefield.</summary>
        public const int MaxHired = 3;

        /// <summary>Soldiers hired in the cities, in order; they come after the first three in roster order.</summary>
        public UnitData[] Hired = new UnitData[0];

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
            TripTo = TripNext = null;
            TripMet = 0;
            StormRoad = -1;
            Formation = null;
            Hired = new UnitData[0];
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

        /// <summary>The caravan reached <paramref name="city"/>: hand over the quest if it was going there. Returns the reward.</summary>
        public int Arrive(string city)
        {
            CurrentCity = city;
            Quest quest = Inn.Active;
            int reward = Inn.Deliver(city);
            if (reward > 0)
            {
                Gold += reward;
                Runs.Add(new RunRecord(SceneNames.HomeCity + " → " + city + "  (" + quest.Title + ")", Gold - GoldAtTakeOff));
                NextArrival();
                if (Verdict.Won(quest, Cargo))
                    End("Zafer!", quest.Title + " " + city + "'ya Lider Şövalye ve " + Cargo + " yük vagonuyla ulaştı.", true);
            }
            return reward;
        }
    }
}
