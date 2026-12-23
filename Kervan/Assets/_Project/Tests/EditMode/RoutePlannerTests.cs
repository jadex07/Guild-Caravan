using Game.Simulation;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    public sealed class RoutePlannerTests
    {
        private const int Han = 0, Kumkale = 1, Demirgecit = 2, Yesilvadi = 3, Tuzla = 4;

        /// <summary>The game's map: no road between Han and Tuzla.</summary>
        private static RoutePlanner GameMap()
        {
            var map = new RoutePlanner(new[] { "Han", "Kumkale", "Demirgecit", "Yesilvadi", "Tuzla" });
            map.AddRoad(Han, Kumkale, 37f);
            map.AddRoad(Han, Demirgecit, 33f);
            map.AddRoad(Han, Yesilvadi, 35f);
            map.AddRoad(Kumkale, Yesilvadi, 48f);
            map.AddRoad(Yesilvadi, Tuzla, 56f);
            map.AddRoad(Demirgecit, Tuzla, 42f);
            return map;
        }

        private static int[] Route(int[] path, int n)
        {
            var r = new int[n];
            System.Array.Copy(path, r, n);
            return r;
        }

        [Test]
        public void Dijkstra_FindsTheShortestRoute()
        {
            RoutePlanner map = GameMap();
            var path = new int[5];
            int n = map.Dijkstra(Han, Tuzla, path, out float cost);
            CollectionAssert.AreEqual(new[] { Han, Demirgecit, Tuzla }, Route(path, n));
            Assert.AreEqual(75f, cost, 1e-4f);
        }

        [Test]
        public void Bfs_FindsTheFewestRoads_EvenWhenLonger()
        {
            // A long direct road and a short way round: BFS takes the direct one, Dijkstra the short one.
            var map = new RoutePlanner(new[] { "A", "B", "C" });
            map.AddRoad(0, 2, 100f);
            map.AddRoad(0, 1, 10f);
            map.AddRoad(1, 2, 10f);
            var path = new int[3];

            int n = map.Bfs(0, 2, path);
            CollectionAssert.AreEqual(new[] { 0, 2 }, Route(path, n));
            n = map.Dijkstra(0, 2, path, out float cost);
            CollectionAssert.AreEqual(new[] { 0, 1, 2 }, Route(path, n));
            Assert.AreEqual(20f, cost, 1e-4f);
        }

        [Test]
        public void Storm_MakesDijkstraGoAround()
        {
            RoutePlanner map = GameMap();
            map.SetWeather(map.RoadBetween(Demirgecit, Tuzla), 4f);
            var path = new int[5];
            int n = map.Dijkstra(Demirgecit, Tuzla, path, out float cost);
            CollectionAssert.AreEqual(new[] { Demirgecit, Han, Yesilvadi, Tuzla }, Route(path, n));
            Assert.AreEqual(124f, cost, 1e-4f);

            map.ClearWeather();
            n = map.Dijkstra(Demirgecit, Tuzla, path, out _);
            CollectionAssert.AreEqual(new[] { Demirgecit, Tuzla }, Route(path, n));
        }

        [Test]
        public void FromTheRoad_TurnsBack_OnlyWhenThatIsShorter()
        {
            // On the way Han → Demirgecit when the road after it closes.
            RoutePlanner map = GameMap();
            map.SetWeather(map.RoadBetween(Demirgecit, Tuzla), float.PositiveInfinity);
            var path = new int[5];
            int n = map.FromTheRoad(Han, Demirgecit, Tuzla, 19f, 14f, path, out float cost, out bool back);
            Assert.IsTrue(back);
            CollectionAssert.AreEqual(new[] { Han, Yesilvadi, Tuzla }, Route(path, n));
            Assert.AreEqual(19f + 35f + 56f, cost, 1e-4f);

            // Demirgecit → Han with Han–Yesilvadi closed: on to Han, then by Kumkale.
            map.ClearWeather();
            map.SetWeather(map.RoadBetween(Han, Yesilvadi), float.PositiveInfinity);
            n = map.FromTheRoad(Demirgecit, Han, Yesilvadi, 17f, 16f, path, out cost, out back);
            Assert.IsFalse(back);
            CollectionAssert.AreEqual(new[] { Han, Kumkale, Yesilvadi }, Route(path, n));
            Assert.AreEqual(16f + 37f + 48f, cost, 1e-4f);
        }

        [Test]
        public void SameCityOrUnreachable()
        {
            var map = new RoutePlanner(new[] { "A", "B", "C" });
            map.AddRoad(0, 1, 5f);
            var path = new int[3];
            Assert.AreEqual(1, map.Dijkstra(0, 0, path, out float zero));
            Assert.AreEqual(0f, zero);
            Assert.AreEqual(0, map.Dijkstra(0, 2, path, out _), "no road to C");
            Assert.AreEqual(0, map.Bfs(0, 2, path));
            Assert.AreEqual(-1, map.RoadBetween(0, 2));
        }

        [Test]
        public void Scheduler_GivesEventsInDistanceOrderWhenDue()
        {
            var s = new EventScheduler();
            s.Schedule(RoadEvent.Ambush, 40f);
            s.Schedule(RoadEvent.Storm, 20f);

            Assert.IsFalse(s.Due(10f, out _));
            Assert.IsTrue(s.Due(25f, out RoadEvent e));
            Assert.AreEqual(RoadEvent.Storm, e);
            Assert.IsFalse(s.Due(25f, out _));
            Assert.IsTrue(s.Due(100f, out e));
            Assert.AreEqual(RoadEvent.Ambush, e);
            Assert.AreEqual(0, s.Count);
        }

        [Test]
        public void Scheduler_Next_HandsOverEveryEventNearestFirst()
        {
            var events = new EventScheduler();
            events.Schedule(RoadEvent.Cave, 26f);
            events.Schedule(RoadEvent.Ambush, 17f);
            Assert.IsTrue(events.Next(out RoadEvent e, out float at));
            Assert.AreEqual(RoadEvent.Ambush, e);
            Assert.AreEqual(17f, at);
            Assert.IsTrue(events.Next(out e, out at));
            Assert.AreEqual(RoadEvent.Cave, e);
            Assert.IsFalse(events.Next(out _, out _));
        }

        [Test]
        public void SpotOn_CountsFromWhereTheCaravanSetOut()
        {
            Assert.AreEqual(0.3f, RoutePlanner.SpotOn(Han, Kumkale, Han, Kumkale, 0.3f), 1e-5f);
            Assert.AreEqual(0.7f, RoutePlanner.SpotOn(Kumkale, Han, Han, Kumkale, 0.3f), 1e-5f, "driven the other way");
            Assert.AreEqual(-1f, RoutePlanner.SpotOn(Han, Yesilvadi, Han, Kumkale, 0.3f), "another road");
        }

        [Test]
        public void Scheduler_WaysideEventsComeOutByDistance()
        {
            var events = new EventScheduler();
            events.Schedule(RoadEvent.Ambush, 18f);
            events.Schedule(RoadEvent.Trader, 30f);
            events.Schedule(RoadEvent.Bridge, 11f);
            Assert.IsTrue(events.Due(12f, out RoadEvent e));
            Assert.AreEqual(RoadEvent.Bridge, e);
            Assert.IsFalse(events.Due(12f, out _));
            Assert.IsTrue(events.Due(40f, out e));
            Assert.AreEqual(RoadEvent.Ambush, e);
            Assert.IsTrue(events.Due(40f, out e));
            Assert.AreEqual(RoadEvent.Trader, e);
        }
    }
}
