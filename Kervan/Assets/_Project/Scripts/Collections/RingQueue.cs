using System;

namespace Game.Collections
{
    /// <summary>
    /// Circular-buffer FIFO queue with doubling growth.
    /// </summary>
    public sealed class RingQueue<T>
    {
        private T[] items;
        private int head;
        private int tail;
        private int count;

        public int Count => count;
        public int Capacity => items.Length;

        public RingQueue(int capacity = 8)
        {
            if (capacity <= 0)
                throw new ArgumentOutOfRangeException(nameof(capacity));

            items = new T[capacity];
        }

        public T this[int i]
        {
            get
            {
                if (i < 0 || i >= count)
                    throw new ArgumentOutOfRangeException(nameof(i));

                int offset = items.Length - head;
                return i < offset ? items[head + i] : items[i - offset];
            }
        }

        public void Enqueue(T item)
        {
            if (count == items.Length)
                Grow();

            items[tail] = item;
            if (++tail == items.Length)
                tail = 0;
            count++;
        }

        public T Dequeue()
        {
            if (count == 0)
                throw new InvalidOperationException("Queue is empty.");

            T item = items[head];
            items[head] = default;
            if (++head == items.Length)
                head = 0;
            count--;
            return item;
        }

        public T Peek()
        {
            if (count == 0)
                throw new InvalidOperationException("Queue is empty.");

            return items[head];
        }

        public bool TryDequeue(out T item)
        {
            if (count == 0)
            {
                item = default;
                return false;
            }

            item = Dequeue();
            return true;
        }

        public void Clear()
        {
            if (count == 0)
                return;

            if (head < tail)
            {
                Array.Clear(items, head, count);
            }
            else
            {
                Array.Clear(items, head, items.Length - head);
                if (tail > 0)
                    Array.Clear(items, 0, tail);
            }

            head = 0;
            tail = 0;
            count = 0;
        }

        private void Grow()
        {
            var next = new T[items.Length * 2];
            if (head < tail)
            {
                Array.Copy(items, head, next, 0, count);
            }
            else
            {
                int firstPart = items.Length - head;
                Array.Copy(items, head, next, 0, firstPart);
                if (tail > 0)
                    Array.Copy(items, 0, next, firstPart, tail);
            }

            items = next;
            head = 0;
            tail = count;
        }
    }
}
