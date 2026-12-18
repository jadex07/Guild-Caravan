using Game.Collections;

namespace Game.Simulation
{
    /// <summary>
    /// Who acts next in a battle: one round of fighter indices, fastest first, on a <see cref="RingQueue{T}"/>.
    /// </summary>
    /// <remarks>
    /// Big-O: Current, Advance — O(1). BuildRound — O(n²) insertion sort, fine for a handful of fighters and stable,
    /// so equal speeds keep roster order. No allocation after construction.
    /// </remarks>
    public sealed class TurnQueue
    {
        private readonly RingQueue<int> queue;
        private readonly int[] order;

        public TurnQueue(int fighters)
        {
            queue = new RingQueue<int>(fighters);
            order = new int[fighters];
        }

        public int Count => queue.Count;
        public int this[int i] => queue[i];
        public int Current => queue.Peek();

        public void Advance() => queue.Dequeue();

        public void Clear() => queue.Clear();

        public void Enqueue(int fighter) => queue.Enqueue(fighter);

        /// <summary>Queues every living fighter for a new round, ordered by speed (descending) with insertion sort.</summary>
        public void BuildRound(Fighter[] fighters)
        {
            int n = 0;
            for (int i = 0; i < fighters.Length; i++)
            {
                if (!fighters[i].Alive)
                    continue;
                int j = n++;
                while (j > 0 && fighters[order[j - 1]].Speed < fighters[i].Speed)
                {
                    order[j] = order[j - 1];
                    j--;
                }
                order[j] = i;
            }
            for (int k = 0; k < n; k++)
                queue.Enqueue(order[k]);
        }
    }
}
