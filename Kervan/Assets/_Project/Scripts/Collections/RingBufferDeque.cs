using System;

namespace Game.Collections
{
    /// <summary>
    /// Fixed-capacity double-ended queue on a circular buffer. When full, pushing at one end drops the item at the
    /// other end, so it always holds the most recent <see cref="Capacity"/> items. Never allocates after construction.
    /// </summary>
    /// <remarks>
    /// Big-O: PushBack, PushFront, PopBack, PopFront, Peek*, indexer — O(1). Clear — O(n). Memory — O(capacity).
    /// </remarks>
    public sealed class RingBufferDeque<T>
    {
        private readonly T[] items;
        private int head; // index of the front item
        private int count;

        public int Count => count;
        public int Capacity => items.Length;
        public bool IsFull => count == items.Length;

        public RingBufferDeque(int capacity)
        {
            if (capacity <= 0)
                throw new ArgumentOutOfRangeException(nameof(capacity));

            items = new T[capacity];
        }

        /// <summary>Item <paramref name="i"/> counted from the front (0 = oldest).</summary>
        public T this[int i]
        {
            get
            {
                if (i < 0 || i >= count)
                    throw new ArgumentOutOfRangeException(nameof(i));

                return items[Wrap(head + i)];
            }
        }

        /// <summary>Adds at the back. When full, the front item is dropped and returned through <paramref name="dropped"/>.</summary>
        public bool PushBack(T item, out T dropped)
        {
            bool full = IsFull;
            dropped = full ? PopFront() : default;
            items[Wrap(head + count)] = item;
            count++;
            return full;
        }

        public void PushBack(T item) => PushBack(item, out _);

        /// <summary>Adds at the front. When full, the back item is dropped and returned through <paramref name="dropped"/>.</summary>
        public bool PushFront(T item, out T dropped)
        {
            bool full = IsFull;
            dropped = full ? PopBack() : default;
            head = Wrap(head - 1 + items.Length);
            items[head] = item;
            count++;
            return full;
        }

        public void PushFront(T item) => PushFront(item, out _);

        public T PopBack()
        {
            if (count == 0)
                throw new InvalidOperationException("Deque is empty.");

            count--;
            int i = Wrap(head + count);
            T item = items[i];
            items[i] = default;
            return item;
        }

        public T PopFront()
        {
            if (count == 0)
                throw new InvalidOperationException("Deque is empty.");

            T item = items[head];
            items[head] = default;
            head = Wrap(head + 1);
            count--;
            return item;
        }

        public bool TryPopBack(out T item)
        {
            if (count == 0)
            {
                item = default;
                return false;
            }

            item = PopBack();
            return true;
        }

        public T PeekBack()
        {
            if (count == 0)
                throw new InvalidOperationException("Deque is empty.");

            return items[Wrap(head + count - 1)];
        }

        public T PeekFront()
        {
            if (count == 0)
                throw new InvalidOperationException("Deque is empty.");

            return items[head];
        }

        public void Clear()
        {
            while (count > 0)
                PopBack();
            head = 0;
        }

        private int Wrap(int i) => i % items.Length;
    }
}
