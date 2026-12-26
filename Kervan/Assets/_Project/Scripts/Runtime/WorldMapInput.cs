using Game.Simulation;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Game.Runtime
{
    /// <summary>
    /// Map clicks send the caravan to a city along the shortest road route (Dijkstra; BFS gives the fewest roads for
    /// the route note). Road events wait on an <see cref="EventScheduler"/> by distance; <see cref="RoadOddsData"/> says
    /// how likely they are. A storm (multi-road trips) strikes the road after the next city: drive through it slowly and
    /// maybe lose a wagon, or go round by the shortest other way, turning back on the spot if that is shorter. Goblins
    /// ambush the caravan: flee and lose part of the gold, or fight (the trip goes on after a won battle). The bridge
    /// keeper stands at his bridge; the wounded traveller and the trader wait on another road after every trip. They are
    /// put on the scheduler as each road starts. Arriving hands over the carried quest.
    /// </summary>
    public sealed class WorldMapInput : MonoBehaviour
    {
        public Camera cam;
        public CaravanMover caravan;

        /// <summary>The walking caravan behind <see cref="caravan"/>. Set by the scene builder.</summary>
        public CaravanTrain train;

        /// <summary>World metres per unit of game distance: the map is drawn this much bigger than the road costs.</summary>
        public const float MapScale = 2f;

        /// <summary>The fight a road ambush starts. Set by the scene builder.</summary>
        public EncounterData ambush;

        /// <summary>The cave whose entrance lies on one of the roads. Set by the scene builder.</summary>
        public CaveData cave;

        /// <summary>The bridge keeper, wounded traveller and trader, each on its road. Set by the scene builder.</summary>
        public RoadEventData[] wayside = new RoadEventData[0];

        /// <summary>Which cities the roads join. Set by the scene builder.</summary>
        public RoadData roads;

        /// <summary>Draws the planned route. Set by the scene builder.</summary>
        public LineRenderer routeLine;

        private RoutePlanner map;
        private City[] cities;              // by map index
        private int[] route = new int[0];   // cities still ahead, route[leg] is the one being driven to
        private int leg;
        private int behind;                 // the city the caravan last left
        private int[] detour;               // the way round the storm being asked about
        private int detourStops;
        private float detourCost;
        private bool detourBack;
        private City destination;
        private float travelled;
        private Vector3 lastPos;
        private readonly EventScheduler events = new EventScheduler();

        private GameObject prompt, choices, routePanel;
        private Text promptTitle, promptText, routeText, leftText, rightText;
        private Image promptIcon, rightButton;
        private RoadEvent asking;
        private RoadEventData waysideNow;
        private float noticeUntil;
        private string routeNote;
        private int shownLeft = int.MinValue;
        private RectTransform[] cityNames = new RectTransform[0];
        private Transform[] figures = new Transform[0]; // who and what stands at the wayside events
        private int[] figureOf = new int[0];            // which of the wayside events each belongs to
        private RoadSpot[] shown = new RoadSpot[0];     // where they stand now, by wayside event

        private bool heldForLoad;                      // the caravan waits while the player picks what stays behind

        private bool Asking => choices != null && choices.activeSelf && prompt.activeSelf;
        public bool AmbushShown => Asking && asking == RoadEvent.Ambush;
        public bool StormShown => Asking && asking == RoadEvent.Storm;
        public bool CaveShown => Asking && asking == RoadEvent.Cave;
        /// <summary>The bridge keeper, wounded traveller or trader is waiting for an answer.</summary>
        public bool WaysideShown => Asking && waysideNow != null;
        /// <summary>What the open question is about.</summary>
        public RoadEvent Asked => asking;
        public bool Travelling => destination != null;
        public RoutePlanner Map => map;

        /// <summary>Cities still to pass, the next one first. For tests and the route line.</summary>
        public string RouteAhead
        {
            get
            {
                string s = "";
                for (int i = leg; i < route.Length; i++)
                    s += (s.Length > 0 ? " → " : "") + map.City(route[i]);
                return s;
            }
        }

        private void Awake()
        {
            City[] found = FindObjectsByType<City>(FindObjectsSortMode.None);
            var names = new string[found.Length];
            for (int i = 0; i < found.Length; i++)
                names[i] = found[i].cityName;
            map = new RoutePlanner(names);
            cities = found;
            if (roads != null)
                foreach (RoadData.Road r in roads.roads)
                {
                    int a = map.IndexOf(r.a), b = map.IndexOf(r.b);
                    if (a >= 0 && b >= 0)
                        map.AddRoad(a, b, Flat(cities[a].transform.position - cities[b].transform.position).magnitude / MapScale);
                }
            int storm = GameState.Instance.StormRoad;
            if (storm >= 0 && storm < map.RoadCount && !GameState.Instance.StormBraved)
                map.SetWeather(storm, float.PositiveInfinity);
            FindFigures();
        }

        private void Start()
        {
            MakePrompt();
            GameState state = GameState.Instance;
            if (state.Spots == null)
                DealSpots();
            PlaceFigures();
            if (state.TripTo != null)
            {
                // Back from an ambush fight: carry on from where it struck, towards the city it was driving to.
                caravan.Teleport(state.TripAt);
                City dest = FindCity(state.TripTo), next = FindCity(state.TripNext);
                if (next != null && train != null)
                    train.Seed(state.TripAt - next.transform.position); // the road it came along lies behind it
                state.TripTo = null;
                if (dest != null && next != null)
                {
                    behind = map.IndexOf(state.TripLast);
                    Plan(map.IndexOf(next.cityName), dest, state.TripTravelled);
                    for (int i = 0; i < state.TripEvents.Length; i++)
                        events.Schedule(state.TripEvents[i], state.TripEventAt[i]);
                }
                state.TripEvents = new RoadEvent[0];
                state.TripEventAt = new float[0];
                return;
            }
            City here = FindCity(state.CurrentCity);
            if (here != null && caravan != null)
            {
                caravan.Teleport(here.transform.position);
                if (train != null)
                    train.Seed(OutOf(here)); // wait in town lined up along a road out of it
            }
        }

        /// <summary>The way along the first road out of <paramref name="city"/>.</summary>
        private Vector3 OutOf(City city)
        {
            int at = map.IndexOf(city.cityName);
            for (int r = 0; roads != null && r < roads.roads.Length; r++)
            {
                RoadData.Road road = roads.roads[r];
                string other = road.a == city.cityName ? road.b : road.b == city.cityName ? road.a : null;
                City o = other != null ? FindCity(other) : null;
                if (at >= 0 && o != null)
                    return o.transform.position - city.transform.position;
            }
            return Vector3.back;
        }

        private void LateUpdate()
        {
            // The camera follows the caravan on the road, so the names move with the cities.
            for (int i = 0; i < cityNames.Length && cam != null; i++)
            {
                Vector3 vp = cam.WorldToViewportPoint(cities[i].transform.position);
                cityNames[i].gameObject.SetActive(vp.z > 0f);
                cityNames[i].anchorMin = cityNames[i].anchorMax = new Vector2(vp.x, vp.y);
            }
        }

        private void Update()
        {
            if (noticeUntil > 0f && Time.time > noticeUntil)
            {
                noticeUntil = 0f;
                prompt.SetActive(false);
            }

            if (GameState.Instance.Ended != null)
            {
                prompt.SetActive(false); // the end screen takes over; no notice shows through it
                return;
            }
            if (GameState.Instance.PickingLoad)
            {
                caravan.Paused = heldForLoad = true;
                return;
            }
            if (heldForLoad)
            {
                heldForLoad = false;
                caravan.Paused = Asking; // a question may have come up at the same time
            }
            if (destination != null)
                Drive();

            Mouse mouse = Mouse.current;
            if (mouse == null || !mouse.leftButton.wasPressedThisFrame || cam == null || caravan == null)
                return;
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
                return;

            Ray ray = cam.ScreenPointToRay(mouse.position.ReadValue());
            if (Physics.Raycast(ray, out RaycastHit hit) && hit.collider.TryGetComponent(out City city))
                TravelTo(city);
        }

        private void Drive()
        {
            GameState state = GameState.Instance;
            Vector3 pos = caravan.transform.position;
            float step = Flat(pos - lastPos).magnitude / MapScale;
            travelled += step;
            lastPos = pos;
            bool storm = state.StormRoad >= 0 && map.RoadBetween(behind, route[leg]) == state.StormRoad;
            caravan.pace = storm ? state.Odds.stormSpeed : 1f;
            if (state.Active != null)
                state.QuestTravelled += storm ? step * state.Odds.stormDelay : step;
            ShowDeadline(state);
            if (state.CheckLost())
            {
                caravan.Paused = true;
                return;
            }

            while (!caravan.Paused && events.Due(travelled, out RoadEvent e))
            {
                state.TripMet |= 1 << (int)e;
                if (e == RoadEvent.Storm)
                    Storm();
                else if (e == RoadEvent.Wreck)
                {
                    if (Wreck())
                        return;
                }
                else if (e == RoadEvent.Cave)
                    CaveEntrance();
                else if (e == RoadEvent.Ambush)
                {
                    if (ambush != null)
                        Ambush();
                }
                else
                    Wayside(e);
            }

            // An open question holds the arrival too: a slow frame can reach the city and an event at once.
            if (caravan.IsMoving || caravan.Paused)
                return;
            bool won = map.City(route[leg]) == SceneNames.HomeCity && state.OrderReady; // no driving past the inn with the whole order
            if (leg < route.Length - 1 && !won)
            {
                behind = route[leg++];
                caravan.Go(cities[route[leg]].transform.position);
                ScheduleLeg();
                DrawRoute();
                return;
            }
            City arrived = cities[route[leg]];
            destination = null;
            routeLine.positionCount = 0;
            routePanel.SetActive(false);
            map.ClearWeather();
            state.StormRoad = -1;
            state.StormBraved = false;
            caravan.pace = 1f;
            int fare = state.PassengerGold;
            state.Gold += fare;
            state.PassengerGold = 0;
            int reward = state.Arrive(arrived.cityName);
            if (state.Ended != null)
                return;
            DealSpots();
            PlaceFigures();
            foreach (UnitData gone in state.Deserted)
                if (train != null)
                    train.Leave(gone);
            string note = reward > 0 ? "Görev teslim edildi:  +" + reward + " altın" + (fare > 0 ? ",  yaralı yolcu:  +" + fare : "")
                : fare > 0 ? "Yaralı yolcu şifacıya ulaştı:  +" + fare + " altın" : "";
            if (state.WagesPaid > 0)
                note += (note.Length > 0 ? "\n" : "") + "Asker ücreti:  -" + state.WagesPaid + " altın";
            if (state.Deserted.Length > 0)
                note += (note.Length > 0 ? "\n" : "") + "Ücretini ödeyemediğin " + state.Deserted.Length + " asker ayrıldı";
            if (note.Length > 0)
                Notice(note);
        }

        /// <summary>Sends the caravan to <paramref name="city"/> along the shortest route; the arrival updates <see cref="GameState.CurrentCity"/>.</summary>
        public bool TravelTo(City city)
        {
            if (destination != null || caravan.IsMoving)
                return false;
            int from = map.IndexOf(GameState.Instance.CurrentCity);
            if (from < 0 || city.cityName == GameState.Instance.CurrentCity)
                return false;
            behind = from;
            if (!Plan(from, city, 0f))
                return false;

            float total = 0f;
            for (int i = 0; i + 1 < route.Length; i++)
                total += map.Cost(map.RoadBetween(route[i], route[i + 1]));
            GameState state = GameState.Instance;
            RoadOddsData odds = state.Odds;
            if (route.Length > 2 && state.Roll(odds.stormChance))
                events.Schedule(RoadEvent.Storm, total * RoadOddsData.Between(state.Luck, odds.stormFrom, odds.stormTo));
            if (state.Roll(odds.ambushChance))
                events.Schedule(RoadEvent.Ambush, total * RoadOddsData.Between(state.Luck, odds.ambushFrom, odds.ambushTo));
            state.TripMet = 0;
            ScheduleLeg();
            state.CurrentCity = "Yolda";
            return true;
        }

        /// <summary>Works out the route from city <paramref name="from"/> and starts driving to its next stop.</summary>
        private bool Plan(int from, City dest, float alreadyTravelled)
        {
            var path = new int[map.CityCount];
            int n = map.Dijkstra(from, map.IndexOf(dest.cityName), path, out float cost);
            if (n == 0)
                return false;
            var fewest = new int[map.CityCount];
            int hops = map.Bfs(from, map.IndexOf(dest.cityName), fewest) - 1;

            route = new int[n];
            System.Array.Copy(path, route, n);
            // From a city the first stop is the next one; from the road (after a fight) it is the city being driven to.
            leg = (cities[from].transform.position - caravan.transform.position).sqrMagnitude < 0.01f && n > 1 ? 1 : 0;
            destination = dest;
            travelled = alreadyTravelled;
            lastPos = caravan.transform.position;
            caravan.Go(cities[route[leg]].transform.position);
            if (leg == 0)
            {
                cost += FromCaravan(route[0]); // on from the middle of a road
                hops++;
            }

            ShowRoute("En kısa yol: " + Mathf.RoundToInt(cost) + " birim   ·   Yol sayısı: en az " + hops);
            return true;
        }

        /// <summary>Puts the route on the map and in the bar at the bottom.</summary>
        private void ShowRoute(string about)
        {
            routeNote = "Rota: " + SceneNames.Shown(Names(route, 0)) + "   ·   " + about;
            routeText.text = routeNote;
            shownLeft = int.MinValue;
            ShowDeadline(GameState.Instance);
            routePanel.SetActive(true);
            DrawRoute();
        }

        private float FromCaravan(int city) => Flat(cities[city].transform.position - caravan.transform.position).magnitude / MapScale;

        /// <summary>A storm strikes the road after the next city: asks whether to drive through it or go round.</summary>
        private void Storm()
        {
            if (leg + 1 >= route.Length)
                return;
            GameState state = GameState.Instance;
            int road = map.RoadBetween(route[leg], route[leg + 1]);
            float rest = FromCaravan(route[leg]), on = rest;
            for (int i = leg; i + 1 < route.Length; i++)
                on += map.Cost(map.RoadBetween(route[i], route[i + 1]));
            float counted = on + map.Cost(road) * (state.Odds.stormDelay - 1f);

            map.SetWeather(road, float.PositiveInfinity);
            detour = new int[map.CityCount];
            detourStops = map.FromTheRoad(behind, route[leg], map.IndexOf(destination.cityName), FromCaravan(behind), rest,
                detour, out detourCost, out detourBack);
            if (detourStops == 0)
            {
                map.ClearWeather(); // no other way: the storm passes
                return;
            }
            state.StormRoad = road;
            caravan.Paused = true;
            asking = RoadEvent.Storm;
            waysideNow = null;
            bool timed = state.Active != null && state.Active.Deadline > 0;
            System.Array.Resize(ref detour, detourStops);
            Ask(UIKit.Theme.wagon, "Fırtına!",
                SceneNames.Shown(map.City(route[leg]) + "–" + map.City(route[leg + 1])) + " yolunu fırtına vurdu.\n"
                + "Devam: " + Mathf.RoundToInt(on) + " birim" + (timed ? " (süreden " + Mathf.CeilToInt(counted) + ")" : "") + ", vagon kaybedebilirsin.\n"
                + "Dolaş: " + Mathf.RoundToInt(detourCost) + " birim (" + SceneNames.Shown(Names(detour, 0)) + ")."
                + LastWagon(state),
                "Dolaş", "Devam et", ButtonLook.Red);
        }

        private static string LastWagon(GameState state) =>
            state.Cargo == 1 ? "\nBu son vagonun: onu da kaybedersen oyun biter." : "";

        /// <summary>Storm choice: keep to the route; the struck road is slow, counts more against the Blood Moon and may cost a wagon.</summary>
        public void Brave()
        {
            if (!StormShown)
                return;
            GameState state = GameState.Instance;
            map.ClearWeather();
            state.StormBraved = true;
            if (state.Roll(state.Odds.stormWagonLoss))
                events.Schedule(RoadEvent.Wreck, travelled + FromCaravan(route[leg]) + map.Cost(state.StormRoad) * 0.5f);
            caravan.Paused = false;
            Notice("Fırtınaya doğru gidiyorsun:  o yolda yavaşlayacaksın.");
        }

        /// <summary>
        /// Storm choice: the shortest way round. Turning back leaves this road's events behind; an ambush still to come
        /// moves to the new route.
        /// </summary>
        public void GoRound()
        {
            if (!StormShown)
                return;
            GameState state = GameState.Instance;
            var kept = new RoadEvent[events.Count];
            var keptAt = new float[events.Count];
            for (int i = 0; events.Next(out RoadEvent e, out float at); i++)
            {
                kept[i] = e;
                keptAt[i] = at;
            }
            for (int i = 0; i < kept.Length; i++)
                if (kept[i] == RoadEvent.Ambush)
                    events.Schedule(kept[i], travelled + detourCost * RoadOddsData.Between(state.Luck, state.Odds.ambushFrom, state.Odds.ambushTo));
                else if (!detourBack)
                    events.Schedule(kept[i], keptAt[i]);

            if (detourBack)
                behind = route[leg];
            route = detour;
            leg = 0;
            caravan.Turn(cities[route[0]].transform.position);
            ShowRoute("Fırtınadan dolaşma: " + Mathf.RoundToInt(detourCost) + " birim");
            caravan.Paused = false;
            Notice((detourBack ? "Geri dönüyorsun:  " : "Dolaşıyorsun:  ") + SceneNames.Shown(Names(route, 0)));
        }

        /// <summary>The storm takes a wagon; true when that was the last one.</summary>
        private bool Wreck()
        {
            GameState state = GameState.Instance;
            state.Cargo--;
            if (state.CheckLost())
            {
                caravan.Paused = true;
                return true;
            }
            Notice("Fırtına bir vagonu devirdi:  1 vagon geride kaldı");
            return false;
        }

        // ---- Where the travellers wait ----

        private RoadSpot SpotOf(RoadEventData w)
        {
            RoadSpot[] dealt = GameState.Instance.Spots;
            return dealt != null && dealt[(int)w.kind].a != null ? dealt[(int)w.kind] : new RoadSpot { a = w.roadA, b = w.roadB, along = w.along };
        }

        /// <summary>Everyone who moves about goes to wait on another road, clear of the others and the cave.</summary>
        private void DealSpots()
        {
            GameState state = GameState.Instance;
            if (state.Spots == null)
                state.Spots = new RoadSpot[(int)RoadEvent.Wreck + 1];
            foreach (RoadEventData w in wayside)
            {
                if (roads == null || System.Array.IndexOf(state.Odds.roaming, w.kind) < 0)
                    continue;
                var taken = new RoadSpot[wayside.Length];
                for (int i = 0; i < wayside.Length; i++)
                    if (wayside[i] != w)
                        taken[i] = SpotOf(wayside[i]);
                    else if (cave != null)
                        taken[i] = new RoadSpot { a = cave.roadA, b = cave.roadB, along = cave.along };
                state.Spots[(int)w.kind] = state.Odds.Roam(state.Luck, roads.roads, SpotOf(w), taken);
            }
        }

        /// <summary>Works out which of the scene's "Wayside" figures belongs to which event: the one whose own spot is nearest.</summary>
        private void FindFigures()
        {
            GameObject group = GameObject.Find("Wayside");
            if (group == null || wayside.Length == 0)
                return;
            shown = new RoadSpot[wayside.Length];
            for (int i = 0; i < wayside.Length; i++)
                shown[i] = new RoadSpot { a = wayside[i].roadA, b = wayside[i].roadB, along = wayside[i].along };
            figures = new Transform[group.transform.childCount];
            figureOf = new int[figures.Length];
            for (int f = 0; f < figures.Length; f++)
            {
                figures[f] = group.transform.GetChild(f);
                float nearest = float.PositiveInfinity;
                for (int i = 0; i < shown.Length; i++)
                {
                    float d = (PoseOf(shown[i]).position - figures[f].position).sqrMagnitude;
                    if (d >= nearest)
                        continue;
                    nearest = d;
                    figureOf[f] = i;
                }
            }
        }

        /// <summary>Moves the figures along with their events, keeping how they stand to the road.</summary>
        private void PlaceFigures()
        {
            for (int f = 0; f < figures.Length; f++)
            {
                Pose from = PoseOf(shown[figureOf[f]]), to = PoseOf(SpotOf(wayside[figureOf[f]]));
                Quaternion turn = to.rotation * Quaternion.Inverse(from.rotation);
                figures[f].SetPositionAndRotation(to.position + turn * (figures[f].position - from.position), turn * figures[f].rotation);
            }
            for (int i = 0; i < shown.Length; i++)
                shown[i] = SpotOf(wayside[i]);
        }

        /// <summary>A spot in the world, facing along its road.</summary>
        private Pose PoseOf(RoadSpot s)
        {
            Vector3 a = cities[map.IndexOf(s.a)].transform.position, b = cities[map.IndexOf(s.b)].transform.position;
            return new Pose(Vector3.Lerp(a, b, s.along), Quaternion.LookRotation(Flat(b - a)));
        }

        /// <summary>
        /// Puts the wayside events and the cave on the road the caravan just set out on, by where they wait along it.
        /// Done road by road, so it stays right when a storm changes the route.
        /// </summary>
        private void ScheduleLeg()
        {
            if (leg < 1)
                return;
            foreach (RoadEventData w in wayside)
            {
                RoadSpot s = SpotOf(w);
                ScheduleOnLeg(w.kind, s.a, s.b, s.along);
            }
            if (cave != null && !GameState.Instance.CaveCleared)
                ScheduleOnLeg(RoadEvent.Cave, cave.roadA, cave.roadB, cave.along);
        }

        /// <summary>Schedules an event if it waits on the current road and was not met on this trip yet.</summary>
        private void ScheduleOnLeg(RoadEvent kind, string roadA, string roadB, float along)
        {
            int from = route[leg - 1], to = route[leg];
            float t = RoutePlanner.SpotOn(from, to, map.IndexOf(roadA), map.IndexOf(roadB), along);
            if (t < 0f || (GameState.Instance.TripMet & (1 << (int)kind)) != 0)
                return;
            float length = Flat(cities[from].transform.position - cities[to].transform.position).magnitude / MapScale;
            events.Schedule(kind, travelled + t * length);
        }

        private void Wayside(RoadEvent kind)
        {
            waysideNow = null;
            foreach (RoadEventData w in wayside)
                if (w.kind == kind)
                    waysideNow = w;
            if (waysideNow == null)
                return;
            RoadEventData e = waysideNow;
            caravan.Paused = true;
            asking = kind;
            if (kind == RoadEvent.Bridge)
                Ask(UIKit.Theme.coin, e.displayName, "Geçiş " + e.gold + " altın.\nDolaşırsan yol " + e.delay + " birim uzar.", "Dolaş", "Öde", ButtonLook.Green);
            else if (kind == RoadEvent.Wounded)
                Ask(UIKit.Theme.shield, e.displayName, "Kervana alırsan yol " + e.delay + " birim uzar,\nşehirde " + e.gold + " altın öder.", "Bırak", "Kervana al", ButtonLook.Green);
            else
                Ask(UIKit.Theme.wagon, e.displayName, e.loot.displayName + " (değeri " + e.loot.price + ", ağırlık " + e.loot.weight + ")\n" + e.gold + " altına senin.", "Geç", "Takas et", ButtonLook.Green);
        }

        /// <summary>
        /// Answers the waiting wayside event: <paramref name="yes"/> pays the toll, takes the traveller along or trades.
        /// Going round and carrying the traveller cost road against the Blood Moon.
        /// </summary>
        public bool Answer(bool yes)
        {
            if (!WaysideShown)
                return false;
            RoadEventData e = waysideNow;
            waysideNow = null;
            GameState state = GameState.Instance;
            string note;
            if (e.kind == RoadEvent.Bridge)
            {
                if (yes && state.Gold >= e.gold)
                {
                    state.Gold -= e.gold;
                    note = "Köprüden geçtin:  -" + e.gold + " altın";
                }
                else
                {
                    Delay(state, e.delay);
                    note = (yes ? "Altın yetmedi;  " : "") + "dolaştın:  yol " + e.delay + " birim uzadı";
                }
            }
            else if (e.kind == RoadEvent.Wounded)
            {
                if (yes)
                {
                    Delay(state, e.delay);
                    state.PassengerGold += e.gold;
                    note = "Yaralı yolcu kervanda:  şehirde +" + e.gold + " altın";
                }
                else
                    note = "Yaralı yolcuyu geride bıraktın.";
            }
            else
            {
                Loot loot = e.loot.ToLoot();
                if (!yes)
                    note = "Tüccarın yanından geçtin.";
                else if (state.Gold < e.gold || !state.Bag.Fits(loot))
                    note = "Takas olmadı:  altın ya da vagonlarda yer yetmiyor.";
                else
                {
                    state.Spend(e.gold);
                    state.Bag.Add(loot);
                    note = loot.Name + " vagonda:  -" + e.gold + " altın";
                }
            }
            caravan.Paused = false;
            Notice(note);
            return true;
        }

        /// <summary>A detour: more road counted against the carried quest's Blood Moon.</summary>
        private static void Delay(GameState state, float road)
        {
            if (state.Active != null)
                state.QuestTravelled += road;
        }

        /// <summary>A question on the road: two answers, the second one coloured by what it leads to.</summary>
        private void Ask(Sprite icon, string title, string text, string no, string yes, ButtonLook yesLook)
        {
            leftText.text = no;
            rightText.text = yes;
            rightButton.sprite = UIKit.Look(yesLook);
            promptTitle.text = title;
            Show(icon, text, true);
        }

        private void Ambush()
        {
            caravan.Paused = true;
            asking = RoadEvent.Ambush;
            waysideNow = null;
            int loss = FleeLoss();
            Ask(UIKit.Theme.swords, "Goblin pususu!", "Güçleri " + EnemyPower + ", kervanın " + PartyPower
                + ".\nKaçarsan " + loss + " altın ve 1 yük vagonu kaybedersin." + LastWagon(GameState.Instance), "Kaç", "Savaş", ButtonLook.Red);
        }

        /// <summary>Adds the Blood Moon countdown to the route note; rebuilds the text only when the number changes.</summary>
        private void ShowDeadline(GameState state)
        {
            Quest quest = state.Active;
            if (quest == null || quest.Deadline <= 0)
                return;
            int left = Mathf.Max(0, Mathf.CeilToInt(quest.Deadline - state.QuestTravelled));
            if (left == shownLeft)
                return;
            shownLeft = left;
            // Only a trip over more than one road can meet a storm; the way round can miss the deadline.
            string warn = route != null && route.Length > 2 ? "   ·   Uyarı: çok duraklı rotada fırtına çıkabilir, elçiyi şehir şehir götür" : "";
            routeText.text = routeNote + "\n<color=#FFD24D>Kanlı Ay: kalan " + left + " birim</color>" + warn;
        }

        private void CaveEntrance()
        {
            caravan.Paused = true;
            asking = RoadEvent.Cave;
            waysideNow = null;
            Ask(UIKit.Theme.helmet, "Mağara: " + cave.displayName, cave.rooms.Length + " oda. Oda oda savaş;\nsonunda hazine.", "Girme", "Gir", ButtonLook.Red);
        }

        /// <summary>Cave choice: go in; the caravan waits on the road and the trip goes on after the cave.</summary>
        public void EnterCave()
        {
            if (!CaveShown)
                return;
            SaveTrip();
            GameState.Instance.Cave = cave;
            GameState.Instance.CaveRoom = 0;
            GameState.Instance.CaveHp = null;
            SceneManager.LoadScene(SceneNames.Battle);
        }

        /// <summary>Cave choice: drive past it.</summary>
        public void SkipCave()
        {
            if (!CaveShown)
                return;
            caravan.Paused = false;
            Notice("Mağarayı geride bıraktın.");
        }

        /// <summary>Keeps the trip, and the road events still ahead, for when the caravan comes back from a fight.</summary>
        private void SaveTrip()
        {
            GameState state = GameState.Instance;
            state.TripTo = destination.cityName;
            state.TripNext = map.City(route[leg]);
            state.TripLast = map.City(behind);
            state.TripAt = caravan.transform.position;
            state.TripTravelled = travelled;
            state.TripEvents = new RoadEvent[events.Count];
            state.TripEventAt = new float[events.Count];
            for (int i = 0; events.Next(out RoadEvent e, out float at); i++)
            {
                state.TripEvents[i] = e;
                state.TripEventAt[i] = at;
            }
        }

        private void DrawRoute()
        {
            int n = route.Length - leg + 1;
            routeLine.positionCount = n;
            routeLine.SetPosition(0, caravan.transform.position + Vector3.up * 0.15f);
            for (int i = leg; i < route.Length; i++)
                routeLine.SetPosition(i - leg + 1, cities[route[i]].transform.position + Vector3.up * 0.15f);
        }

        private string Names(int[] path, int start)
        {
            string s = "";
            for (int i = start; i < path.Length; i++)
                s += (s.Length > 0 ? " → " : "") + map.City(path[i]);
            return s;
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        public static City FindCity(string cityName)
        {
            foreach (City c in FindObjectsByType<City>(FindObjectsSortMode.None))
                if (c.cityName == cityName)
                    return c;
            return null;
        }

        private int PartyPower => EncounterData.Power(ambush.PartyWith(GameState.Instance.Hired));
        private int EnemyPower => EncounterData.Power(ambush.EnemiesAgainst(GameState.Instance.Hired.Length));

        private int FleeLoss() => Simulation.Ambush.FleeLoss(EnemyPower, PartyPower, GameState.Instance.Gold);

        /// <summary>Ambush choice: pay the loss and drive on.</summary>
        public void Flee()
        {
            if (!AmbushShown)
                return;
            int loss = FleeLoss();
            GameState state = GameState.Instance;
            state.Gold -= loss;
            state.Cargo--;
            if (state.CheckLost())
            {
                prompt.SetActive(false);
                return;
            }
            caravan.Paused = false;
            Notice("Kaçtın:  -" + loss + " altın, 1 vagon geride kaldı");
        }

        /// <summary>Ambush choice: fight; a won battle brings the caravan back here to finish the trip.</summary>
        public void Fight()
        {
            if (!AmbushShown)
                return;
            SaveTrip();
            GameState.Instance.Cave = null;
            SceneManager.LoadScene(SceneNames.Battle);
        }

        private void Notice(string text)
        {
            Show(UIKit.Theme.quest, text, false);
            noticeUntil = Time.time + 4f;
        }

        /// <summary>A question stands in the middle; a passing note sits higher up, off the caravan.</summary>
        private void Show(Sprite icon, string text, bool ask)
        {
            promptIcon.sprite = icon;
            promptText.text = text;
            promptTitle.gameObject.SetActive(ask);
            choices.SetActive(ask);
            var rt = (RectTransform)prompt.transform;
            float note = Mathf.Max(88f, 36f + 28f * text.Split('\n').Length);
            rt.anchoredPosition = new Vector2(-PromptWidth / 2f, ask ? -40f : 250f);
            float s = ask ? 84f : 44f;
            promptIcon.rectTransform.sizeDelta = new Vector2(s, s);
            promptIcon.rectTransform.anchoredPosition = new Vector2(ask ? 40f : 28f, ask ? -46f : -22f);
            var trt = (RectTransform)promptText.transform;
            trt.anchoredPosition = new Vector2(ask ? 150f : 88f, ask ? -82f : 0f);
            trt.sizeDelta = new Vector2(PromptWidth - (ask ? 190f : 116f), note);
            float lines = ask ? Mathf.Max(70f, promptText.preferredHeight) : note; // a long question makes the box taller
            trt.sizeDelta = new Vector2(trt.sizeDelta.x, lines);
            rt.sizeDelta = new Vector2(PromptWidth, ask ? 198f + lines : note);
            promptText.alignment = ask ? TextAnchor.UpperLeft : TextAnchor.MiddleLeft;
            prompt.SetActive(true);
            noticeUntil = ask ? 0f : noticeUntil;
        }

        private const float PromptWidth = 720f;

        private void MakePrompt()
        {
            UITheme look = UIKit.Theme;
            Transform root = UIKit.MakeCanvas("AmbushHUD", null, 1).transform;

            MakeCityNames(UIKit.MakeCanvas("CityNames", null, -1).transform); // under the HUD
            prompt = UIKit.Framed(root, "Prompt", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(PromptWidth, 268f), look.parchment, 1.5f).gameObject;
            promptIcon = UIKit.Icon(prompt.transform, look.quest, 40f, -46f, 84f);
            promptTitle = UIKit.TextAt(prompt.transform, 150f, -34f, PromptWidth - 190f, 44f, 34, TextAnchor.MiddleLeft, look.ink, look.heading);
            promptText = UIKit.TextAt(prompt.transform, 150f, -82f, PromptWidth - 190f, 70f, 23, TextAnchor.UpperLeft, look.ink, look.body);

            choices = new GameObject("Choices", typeof(RectTransform));
            choices.transform.SetParent(prompt.transform, false);
            UIKit.Stretch((RectTransform)choices.transform);
            var bottom = new Vector2(0.5f, 0f);
            leftText = UIKit.MakeButton(choices.transform, "No", bottom, new Vector2(-280f, 32f), new Vector2(270f, 64f), "",
                () => { if (WaysideShown) Answer(false); else if (CaveShown) SkipCave(); else if (StormShown) GoRound(); else Flee(); }, icon: look.boot, fontSize: 25).GetComponentInChildren<Text>();
            rightButton = UIKit.MakeButton(choices.transform, "Yes", bottom, new Vector2(10f, 32f), new Vector2(270f, 64f), "",
                () => { if (WaysideShown) Answer(true); else if (CaveShown) EnterCave(); else if (StormShown) Brave(); else Fight(); }, ButtonLook.Red, fontSize: 25).image;
            rightText = rightButton.GetComponentInChildren<Text>();
            prompt.SetActive(false);

            routePanel = UIKit.Framed(root, "Route", bottom, new Vector2(-580f, 28f), new Vector2(1160f, 78f), look.bar).gameObject;
            routeText = UIKit.Label(routePanel.transform, 20, TextAnchor.MiddleCenter, look.cream, look.body);
            routePanel.SetActive(false);
        }

        /// <summary>Each city's name under it; <see cref="LateUpdate"/> keeps them under their cities as the camera moves.</summary>
        private void MakeCityNames(Transform canvas)
        {
            if (cam == null)
                return;
            cityNames = new RectTransform[cities.Length];
            for (int i = 0; i < cities.Length; i++)
            {
                City c = cities[i];
                Vector3 vp = cam.WorldToViewportPoint(c.transform.position);
                Image sign = UIKit.Framed(canvas, "CityName", new Vector2(vp.x, vp.y), Vector2.zero, new Vector2(170f, 42f), UIKit.Theme.bar, 1.3f);
                sign.raycastTarget = false; // clicks go through to the city
                cityNames[i] = sign.rectTransform;
                cityNames[i].pivot = new Vector2(0.5f, 0.5f);
                cityNames[i].anchoredPosition = new Vector2(0f, -58f);
                UIKit.Label(sign.transform, 25, TextAnchor.MiddleCenter, UIKit.Theme.cream, UIKit.Theme.heading).text = SceneNames.Shown(c.cityName);
            }
        }
    }
}
