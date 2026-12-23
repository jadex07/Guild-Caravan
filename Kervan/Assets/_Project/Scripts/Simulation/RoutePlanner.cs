using System;
using Game.Collections;

namespace Game.Simulation
{
    /// <summary>
    /// Cities joined by two-way roads. BFS finds the route with the fewest roads, Dijkstra the shortest one; a storm
    /// changes what a road costs (an endless cost closes it) and Dijkstra finds the way round.
    /// </summary>
    /// <remarks>
    /// Big-O for V cities and E roads: BFS — O(V + E) with a <see cref="RingQueue{T}"/>;
    /// Dijkstra — O((V + E) log V) with a <see cref="MinHeap{TItem, TPriority}"/> (lazy: stale entries are skipped).
    /// </remarks>
    public sealed class RoutePlanner
    {
        private readonly string[] cities;
        private int[] roadA = new int[8], roadB = new int[8];
        private float[] length = new float[8], factor = new float[8];

        public RoutePlanner(string[] cities) => this.cities = cities;

        public int CityCount => cities.Length;
        public int RoadCount { get; private set; }
        public string City(int i) => cities[i];

        public int IndexOf(string city) => Array.IndexOf(cities, city);

        public int AddRoad(int a, int b, float roadLength)
        {
            if (RoadCount == roadA.Length)
            {
                Array.Resize(ref roadA, RoadCount * 2);
                Array.Resize(ref roadB, RoadCount * 2);
                Array.Resize(ref length, RoadCount * 2);
                Array.Resize(ref factor, RoadCount * 2);
            }
            roadA[RoadCount] = a;
            roadB[RoadCount] = b;
            length[RoadCount] = roadLength;
            factor[RoadCount] = 1f;
            return RoadCount++;
        }

        public int RoadEndA(int road) => roadA[road];
        public int RoadEndB(int road) => roadB[road];

        /// <summary>What a road costs to drive now: its length times the weather.</summary>
        public float Cost(int road) => length[road] * factor[road];

        /// <summary>Storm: the road gets <paramref name="times"/> harder to drive; infinity closes it.</summary>
        public void SetWeather(int road, float times) => factor[road] = times;

        public void ClearWeather()
        {
            for (int i = 0; i < RoadCount; i++)
                factor[i] = 1f;
        }

        /// <summary>
        /// Where on the drive from city <paramref name="from"/> to <paramref name="to"/> (0–1) the spot <paramref name="t"/> of
        /// the way from <paramref name="a"/> to <paramref name="b"/> lies; -1 when that is another road. O(1).
        /// </summary>
        public static float SpotOn(int from, int to, int a, int b, float t) =>
            from == a && to == b ? t : from == b && to == a ? 1f - t : -1f;

        /// <summary>The road joining two cities, or -1.</summary>
        public int RoadBetween(int a, int b)
        {
            for (int r = 0; r < RoadCount; r++)
                if ((roadA[r] == a && roadB[r] == b) || (roadA[r] == b && roadB[r] == a))
                    return r;
            return -1;
        }

        private int Other(int road, int city) => roadA[road] == city ? roadB[road] : roadA[road];

        /// <summary>Fewest roads from <paramref name="from"/> to <paramref name="to"/>. Fills <paramref name="path"/> (cities, both ends included); returns its length, 0 if unreachable.</summary>
        public int Bfs(int from, int to, int[] path)
        {
            var prev = new int[cities.Length];
            for (int i = 0; i < prev.Length; i++)
                prev[i] = -1;
            prev[from] = from;
            var frontier = new RingQueue<int>(cities.Length);
            frontier.Enqueue(from);
            while (frontier.Count > 0)
            {
                int city = frontier.Dequeue();
                if (city == to)
                    break;
                for (int r = 0; r < RoadCount; r++)
                {
                    if (roadA[r] != city && roadB[r] != city)
                        continue;
                    int next = Other(r, city);
                    if (prev[next] >= 0)
                        continue;
                    prev[next] = city;
                    frontier.Enqueue(next);
                }
            }
            return Trace(prev, from, to, path);
        }

        /// <summary>Cheapest route by <see cref="Cost"/>. Fills <paramref name="path"/>; returns its length, 0 if unreachable.</summary>
        public int Dijkstra(int from, int to, int[] path, out float cost)
        {
            var dist = new float[cities.Length];
            var prev = new int[cities.Length];
            for (int i = 0; i < dist.Length; i++)
            {
                dist[i] = float.PositiveInfinity;
                prev[i] = -1;
            }
            dist[from] = 0f;
            prev[from] = from;
            var open = new MinHeap<int, float>(cities.Length);
            open.Push(from, 0f);
            while (open.Count > 0)
            {
                float d = open.PeekPriority();
                int city = open.Pop();
                if (d > dist[city])
                    continue; // stale entry: a shorter way was found after it was pushed
                if (city == to)
                    break;
                for (int r = 0; r < RoadCount; r++)
                {
                    if (roadA[r] != city && roadB[r] != city)
                        continue;
                    int next = Other(r, city);
                    float nd = d + Cost(r);
                    if (nd >= dist[next])
                        continue;
                    dist[next] = nd;
                    prev[next] = city;
                    open.Push(next, nd);
                }
            }
            cost = dist[to];
            return Trace(prev, from, to, path);
        }

        /// <summary>
        /// The cheapest way on for a caravan standing on a road, <paramref name="back"/> from the city it left and
        /// <paramref name="rest"/> from the one ahead: two Dijkstras, one from each end. Fills <paramref name="path"/> from the
        /// end it drives to first and returns its length, 0 if there is no way; <paramref name="cost"/> counts from the caravan.
        /// </summary>
        public int FromTheRoad(int behind, int ahead, int to, float back, float rest, int[] path, out float cost, out bool turnBack)
        {
            var other = new int[path.Length];
            int n = Dijkstra(ahead, to, path, out float onward), m = Dijkstra(behind, to, other, out float homeward);
            turnBack = back + homeward < rest + onward;
            cost = turnBack ? back + homeward : rest + onward;
            if (!turnBack)
                return n;
            Array.Copy(other, path, m);
            return m;
        }

        private static int Trace(int[] prev, int from, int to, int[] path)
        {
            if (prev[to] < 0)
                return 0;
            int n = 1;
            for (int c = to; c != from; c = prev[c])
                n++;
            int i = n;
            for (int c = to; ; c = prev[c])
            {
                path[--i] = c;
                if (c == from)
                    break;
            }
            return n;
        }
    }

    /// <summary>What can happen on the road. Bridge, Wounded and Trader are the small wayside choices; Wreck is a wagon lost in a storm.</summary>
    public enum RoadEvent { Ambush, Storm, Cave, Bridge, Wounded, Trader, Wreck }

    /// <summary>
    /// Road events waiting for the caravan, keyed by the distance at which they happen, on a
    /// <see cref="MinHeap{TItem, TPriority}"/>: the nearest one is always on top.
    /// </summary>
    /// <remarks>Big-O: Schedule, Due — O(log n).</remarks>
    public sealed class EventScheduler
    {
        private readonly MinHeap<RoadEvent, float> events = new MinHeap<RoadEvent, float>(4);

        public int Count => events.Count;

        public void Schedule(RoadEvent e, float atDistance) => events.Push(e, atDistance);

        /// <summary>The next event whose distance has been reached, if any.</summary>
        public bool Due(float travelled, out RoadEvent e)
        {
            if (events.Count > 0 && events.PeekPriority() <= travelled)
            {
                e = events.Pop();
                return true;
            }
            e = default;
            return false;
        }

        /// <summary>Takes the nearest event whether due or not, to keep it across a scene change.</summary>
        public bool Next(out RoadEvent e, out float atDistance)
        {
            atDistance = events.Count > 0 ? events.PeekPriority() : 0f;
            return events.TryPop(out e);
        }

        public void Clear() => events.Clear();
    }
}
