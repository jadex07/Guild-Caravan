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
    /// The inn's first-come-first-served quest line on a <see cref="RingQueue{T}"/>; VIP envoys wait on a
    /// <see cref="MinHeap{TItem, TPriority}"/> (best reward first) and are served before the line. The caravan carries one quest at a time.
    /// </summary>
    /// <remarks>Big-O: Arrive, TakeNext — O(1) for the line, O(log v) for v envoys; Deliver, indexing — O(1).</remarks>
    public sealed class InnQueue
    {
        private readonly RingQueue<Quest> waiting = new RingQueue<Quest>(8);
        private readonly MinHeap<Quest, int> envoys = new MinHeap<Quest, int>(2);

        /// <summary>The quest the caravan is carrying, or null.</summary>
        public Quest Active { get; private set; }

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

        /// <summary>Takes the quest at the front of the line, if the caravan is free.</summary>
        public bool TakeNext()
        {
            if (Active != null || Count == 0)
                return false;
            Active = envoys.Count > 0 ? envoys.Pop() : waiting.Dequeue();
            return true;
        }

        /// <summary>Hands the active quest over if the caravan reached its destination; returns the reward (0 if none).</summary>
        public int Deliver(string city)
        {
            if (Active == null || Active.Destination != city)
                return 0;
            int reward = Active.Reward;
            Active = null;
            return reward;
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
