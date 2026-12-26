using Game.Collections;

namespace Game.Simulation
{
    /// <summary>A passenger or errand waiting at the inn: carry it to <see cref="Destination"/> for <see cref="Reward"/> gold.</summary>
    public sealed class Quest
    {
        public readonly string Title;
        public readonly string Destination;
        public readonly int Reward;
        /// <summary>A royal envoy: goes ahead of everyone who is not one.</summary>
        public readonly bool Vip;
        /// <summary>Blood Moon: the most road the caravan may cover from taking the quest to delivering it; 0 for none.</summary>
        public readonly int Deadline;

        public Quest(string title, string destination, int reward, bool vip = false, int deadline = 0)
        {
            Title = title;
            Destination = destination;
            Reward = reward;
            Vip = vip;
            Deadline = deadline;
        }
    }

    /// <summary>
    /// The first-come-first-served quest line of the inn or a town on a <see cref="RingQueue{T}"/>; VIP envoys wait on a
    /// <see cref="MinHeap{TItem, TPriority}"/> (best reward first) and are served before the line. Any quest can be picked out; the others keep their order.
    /// </summary>
    /// <remarks>Big-O: Arrive — O(1) for the line, O(log v) for v envoys; Take — O(n) for the line (one full turn of the
    /// ring), O(v log v) for an envoy; indexing — O(1).</remarks>
    public sealed class InnQueue
    {
        private readonly RingQueue<Quest> waiting = new RingQueue<Quest>(8);
        private readonly MinHeap<Quest, int> envoys = new MinHeap<Quest, int>(2);

        public int Count => envoys.Count + waiting.Count;

        /// <summary>Envoys first (the next one served at 0), then the line.</summary>
        public Quest this[int i] => i == 0 && envoys.Count > 0 ? envoys.Peek() : i < envoys.Count ? envoys[i] : waiting[i - envoys.Count];

        /// <summary>A new quest joins the back of the line; an envoy goes ahead of it.</summary>
        public void Arrive(Quest quest)
        {
            if (quest.Vip)
                envoys.Push(quest, -quest.Reward);
            else
                waiting.Enqueue(quest);
        }

        /// <summary>
        /// Takes the quest at place <paramref name="i"/> (0: the front) out of the line; null when there is none. A queue
        /// only gives up its front, so the line turns once around: everyone leaves at the front and rejoins at the back,
        /// except the one that was picked.
        /// </summary>
        public Quest Take(int i = 0)
        {
            if (i < 0 || i >= Count)
                return null;
            Quest picked = this[i];
            if (picked.Vip)
            {
                var all = new Quest[envoys.Count];
                for (int k = 0; k < all.Length; k++)
                    all[k] = envoys.Pop();
                foreach (Quest q in all)
                    if (q != picked)
                        envoys.Push(q, -q.Reward);
            }
            else
                for (int k = waiting.Count; k > 0; k--)
                {
                    Quest q = waiting.Dequeue();
                    if (q != picked)
                        waiting.Enqueue(q);
                }
            return picked;
        }
    }

    /// <summary>Road ambush rules from the GDD.</summary>
    public static class Ambush
    {
        /// <summary>Gold lost when fleeing: gold × ambush / (ambush + caravan) × 50 %.</summary>
        public static int FleeLoss(int ambushPower, int caravanPower, int gold)
        {
            int total = ambushPower + caravanPower;
            return total <= 0 ? 0 : gold * ambushPower / (2 * total);
        }
    }
}
