using System;

namespace Game.Collections
{
    /// <summary>
    /// Reuses objects instead of creating new ones: released items wait on an <see cref="ArrayStack{T}"/>
    /// and <see cref="Get"/> hands back the most recently released one.
    /// Get / Release: O(1) amortised (a new object is only created when the stack is empty).
    /// </summary>
    public sealed class ObjectPool<T> where T : class
    {
        private readonly ArrayStack<T> free;
        private readonly Func<T> create;

        /// <summary>Objects created so far (in use + waiting in the pool).</summary>
        public int Created { get; private set; }

        /// <summary>Objects waiting to be reused.</summary>
        public int Free => free.Count;

        public ObjectPool(Func<T> create, int capacity = 8)
        {
            this.create = create ?? throw new ArgumentNullException(nameof(create));
            free = new ArrayStack<T>(capacity);
        }

        public T Get()
        {
            if (free.TryPop(out T item))
                return item;
            Created++;
            return create();
        }

        public void Release(T item)
        {
            if (item == null)
                throw new ArgumentNullException(nameof(item));
            free.Push(item);
        }
    }
}
