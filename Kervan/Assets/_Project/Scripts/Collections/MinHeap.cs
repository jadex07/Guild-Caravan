using System;

namespace Game.Collections
{
    /// <summary>
    /// Array-backed binary min-heap: the item with the smallest priority comes out first; equal priorities come out
    /// in the order they went in.
    /// </summary>
    /// <remarks>Big-O: Push, Pop — O(log n); Peek, Count — O(1); Clear — O(n).</remarks>
    public sealed class MinHeap<TItem, TPriority> where TPriority : IComparable<TPriority>
    {
        private TItem[] items;
        private TPriority[] priorities;
        private long[] order; // arrival number, breaks ties first-in-first-out
        private long arrivals;

        public int Count { get; private set; }

        public MinHeap(int capacity = 8)
        {
            if (capacity <= 0)
                throw new ArgumentOutOfRangeException(nameof(capacity));
            items = new TItem[capacity];
            priorities = new TPriority[capacity];
            order = new long[capacity];
        }

        public void Push(TItem item, TPriority priority)
        {
            if (Count == items.Length)
            {
                Array.Resize(ref items, Count * 2);
                Array.Resize(ref priorities, Count * 2);
                Array.Resize(ref order, Count * 2);
            }
            int i = Count++;
            items[i] = item;
            priorities[i] = priority;
            order[i] = arrivals++;
            while (i > 0)
            {
                int parent = (i - 1) / 2;
                if (!Less(i, parent))
                    break;
                Swap(i, parent);
                i = parent;
            }
        }

        public TItem Peek() => Count > 0 ? items[0] : throw new InvalidOperationException("Heap is empty.");

        public TPriority PeekPriority() => Count > 0 ? priorities[0] : throw new InvalidOperationException("Heap is empty.");

        public TItem Pop()
        {
            TItem top = Peek();
            Count--;
            Swap(0, Count);
            items[Count] = default;
            priorities[Count] = default;
            int i = 0;
            while (true)
            {
                int smallest = i, l = 2 * i + 1, r = l + 1;
                if (l < Count && Less(l, smallest)) smallest = l;
                if (r < Count && Less(r, smallest)) smallest = r;
                if (smallest == i)
                    break;
                Swap(i, smallest);
                i = smallest;
            }
            return top;
        }

        public bool TryPop(out TItem item)
        {
            if (Count == 0)
            {
                item = default;
                return false;
            }
            item = Pop();
            return true;
        }

        /// <summary>Item <paramref name="i"/> in heap (not sorted) order, for showing what is waiting.</summary>
        public TItem this[int i] => i >= 0 && i < Count ? items[i] : throw new ArgumentOutOfRangeException(nameof(i));

        public void Clear()
        {
            Array.Clear(items, 0, Count);
            Array.Clear(priorities, 0, Count);
            Count = 0;
        }

        private bool Less(int a, int b)
        {
            int c = priorities[a].CompareTo(priorities[b]);
            return c < 0 || (c == 0 && order[a] < order[b]);
        }

        private void Swap(int a, int b)
        {
            (items[a], items[b]) = (items[b], items[a]);
            (priorities[a], priorities[b]) = (priorities[b], priorities[a]);
            (order[a], order[b]) = (order[b], order[a]);
        }
    }
}
