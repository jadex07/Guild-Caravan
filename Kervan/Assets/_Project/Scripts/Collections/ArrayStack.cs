using System;

namespace Game.Collections
{
    /// <summary>
    /// Array-backed LIFO stack with doubling growth.
    /// </summary>
    public sealed class ArrayStack<T>
    {
        private T[] items;
        private int count;

        public int Count => count;
        public int Capacity => items.Length;

        public ArrayStack(int capacity = 8)
        {
            if (capacity <= 0)
                throw new ArgumentOutOfRangeException(nameof(capacity));

            items = new T[capacity];
        }

        public void Push(T item)
        {
            if (count == items.Length)
            {
                var next = new T[items.Length * 2];
                Array.Copy(items, next, count);
                items = next;
            }

            items[count++] = item;
        }

        public T Pop()
        {
            if (count == 0)
                throw new InvalidOperationException("Stack is empty.");

            count--;
            T item = items[count];
            items[count] = default;
            return item;
        }

        public T Peek()
        {
            if (count == 0)
                throw new InvalidOperationException("Stack is empty.");

            return items[count - 1];
        }

        public bool TryPop(out T item)
        {
            if (count == 0)
            {
                item = default;
                return false;
            }

            item = Pop();
            return true;
        }

        public bool TryPeek(out T item)
        {
            if (count == 0)
            {
                item = default;
                return false;
            }

            item = items[count - 1];
            return true;
        }

        /// <summary>O(n).</summary>
        public bool Contains(T item) => Array.IndexOf(items, item, 0, count) >= 0;

        public void Clear()
        {
            if (count == 0)
                return;

            Array.Clear(items, 0, count);
            count = 0;
        }
    }
}
