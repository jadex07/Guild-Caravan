using System;
using Game.Collections;

namespace Game.Simulation
{
    /// <summary>A piece of loot: sells for <see cref="Price"/> gold, takes <see cref="Weight"/> of the caravan's load.</summary>
    public sealed class Loot
    {
        public readonly string Name;
        public readonly int Price;
        public readonly int Weight;

        public Loot(string name, int price, int weight)
        {
            if (weight <= 0)
                throw new ArgumentOutOfRangeException(nameof(weight));
            Name = name;
            Price = price;
            Weight = weight;
        }
    }

    /// <summary>
    /// The guild market board: the caravan's loot, kept in the order the table shows. New loot is inserted in place (insertion step),
    /// re-sorting by a column is a stable merge sort, and Auto-Load is a greedy value-per-weight pick.
    /// </summary>
    public sealed class GuildMarketBoard
    {
        public static readonly Comparison<Loot> ByPriceDesc = (a, b) => b.Price.CompareTo(a.Price);
        public static readonly Comparison<Loot> ByPriceAsc = (a, b) => a.Price.CompareTo(b.Price);
        public static readonly Comparison<Loot> ByWeightDesc = (a, b) => b.Weight.CompareTo(a.Weight);
        public static readonly Comparison<Loot> ByWeightAsc = (a, b) => a.Weight.CompareTo(b.Weight);
        public static readonly Comparison<Loot> ByNameAsc = (a, b) => string.CompareOrdinal(a.Name, b.Name);
        public static readonly Comparison<Loot> ByNameDesc = (a, b) => string.CompareOrdinal(b.Name, a.Name);
        /// <summary>Best gold per weight first: a.Price / a.Weight &gt; b.Price / b.Weight, compared without division.</summary>
        public static readonly Comparison<Loot> ByValuePerWeight = (a, b) => (b.Price * a.Weight).CompareTo(a.Price * b.Weight);

        private Loot[] items = new Loot[8];
        private int count;

        public GuildMarketBoard(int capacity) => Capacity = capacity;

        /// <summary>Most weight the caravan can carry; it changes with the wagons.</summary>
        public int Capacity { get; set; }
        /// <summary>Too much on board: something has to stay behind.</summary>
        public bool Overloaded => Weight > Capacity;
        public int Count => count;
        public Loot this[int i] => i >= 0 && i < count ? items[i] : throw new ArgumentOutOfRangeException(nameof(i));

        /// <summary>The order the table is sorted by; new loot goes in its place.</summary>
        public Comparison<Loot> Order { get; private set; } = ByPriceDesc;

        public int Weight
        {
            get
            {
                int w = 0;
                for (int i = 0; i < count; i++) w += items[i].Weight;
                return w;
            }
        }

        public int Value
        {
            get
            {
                int v = 0;
                for (int i = 0; i < count; i++) v += items[i].Price;
                return v;
            }
        }

        /// <summary>True when <paramref name="loot"/> still fits the load. O(n).</summary>
        public bool Fits(Loot loot) => Weight + loot.Weight <= Capacity;

        /// <summary>True when a piece called <paramref name="name"/> is on board. O(n).</summary>
        public bool Has(string name)
        {
            for (int i = 0; i < count; i++)
                if (items[i].Name == name)
                    return true;
            return false;
        }

        /// <summary>Insertion: O(n), the bag stays sorted by <see cref="Order"/>.</summary>
        public void Add(Loot loot)
        {
            if (count == items.Length)
                Array.Resize(ref items, items.Length * 2);
            count = Sorts.InsertSorted(items, count, loot, Order);
        }

        public Loot RemoveAt(int i)
        {
            Loot loot = this[i];
            Array.Copy(items, i + 1, items, i, count - i - 1);
            items[--count] = null;
            return loot;
        }

        /// <summary>Market table column click: stable merge sort, so equal values keep the previous column's order.</summary>
        public void SortBy(Comparison<Loot> order)
        {
            Order = order;
            Sorts.MergeSort(items, count, order);
        }

        /// <summary>
        /// Greedy Auto-Load: when the loot is too heavy, keep the best gold per weight first, skip what no longer fits
        /// (a lighter one further down may still fit) and leave the rest behind. Returns what was left; empty if all fits.
        /// O(n log n) for the sort plus O(n²) to put the kept ones back in table order.
        /// </summary>
        public Loot[] AutoLoad()
        {
            if (Weight <= Capacity)
                return Array.Empty<Loot>();
            var byRatio = new Loot[count];
            Array.Copy(items, byRatio, count);
            Sorts.HybridQuickSort(byRatio, count, ByValuePerWeight);

            var left = new Loot[count];
            int leftCount = 0, load = 0, n = count;
            Array.Clear(items, 0, count);
            count = 0;
            for (int i = 0; i < n; i++)
            {
                if (load + byRatio[i].Weight <= Capacity)
                {
                    load += byRatio[i].Weight;
                    count = Sorts.InsertSorted(items, count, byRatio[i], Order);
                }
                else
                    left[leftCount++] = byRatio[i];
            }
            Array.Resize(ref left, leftCount);
            return left;
        }
    }

    /// <summary>One finished quest: the route and what the trip earned.</summary>
    public readonly struct RunRecord
    {
        public readonly string Route;
        public readonly int Gold;

        public RunRecord(string route, int gold)
        {
            Route = route;
            Gold = gold;
        }
    }

    /// <summary>Local leaderboard: every delivery is kept; the board shows the best five via heap partial sort.</summary>
    public sealed class Leaderboard
    {
        private static readonly Comparison<RunRecord> MostGold = (a, b) => b.Gold.CompareTo(a.Gold);

        private RunRecord[] runs = new RunRecord[8];
        public int Count { get; private set; }

        public void Add(RunRecord run)
        {
            if (Count == runs.Length)
                Array.Resize(ref runs, runs.Length * 2);
            runs[Count++] = run;
        }

        /// <summary>Fills <paramref name="result"/> with the best runs, most gold first; O(n log k). Returns how many.</summary>
        public int Top(RunRecord[] result) => Sorts.TopK(runs, Count, result.Length, MostGold, result);
    }

    /// <summary>
    /// Auto-Arrange: the toughest (most max HP) party member to the front, by linked-list merge sort on the chain
    /// itself. Stable, so equal HP keep the player's order. Undoable.
    /// </summary>
    public sealed class AutoArrangeCommand : IEditorCommand
    {
        private readonly Battle battle;
        private int[] before;

        public AutoArrangeCommand(Battle battle) => this.battle = battle;

        public bool Do()
        {
            if (!battle.Arranging)
                return false;
            before = new int[battle.PartyCount];
            battle.CopyPartyOrder(before);
            Fighter[] f = battle.Fighters;
            battle.SortParty((a, b) => f[b].MaxHp.CompareTo(f[a].MaxHp));
            var order = new int[before.Length];
            battle.CopyPartyOrder(order);
            for (int i = 0; i < order.Length; i++)
                if (order[i] != before[i])
                    return true;
            return false;
        }

        public void Undo() => battle.LoadPartyOrder(before);
    }
}
