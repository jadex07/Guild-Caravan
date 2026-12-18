using Game.Collections;

namespace Game.Simulation
{
    /// <summary>A passenger or errand waiting at the inn: carry it to <see cref="Destination"/> for <see cref="Reward"/> gold.</summary>
    public sealed class Quest
    {
        public readonly string Title;
        public readonly string Destination;
        public readonly int Reward;

        public Quest(string title, string destination, int reward)
        {
            Title = title;
            Destination = destination;
            Reward = reward;
        }
    }

    /// <summary>
    /// The inn's first-come-first-served quest line on a <see cref="RingQueue{T}"/>; the caravan carries one quest at a time.
    /// </summary>
    /// <remarks>Big-O: Arrive, TakeNext, Deliver — O(1); indexing the line for the board — O(1).</remarks>
    public sealed class InnQueue
    {
        private readonly RingQueue<Quest> waiting = new RingQueue<Quest>(8);

        /// <summary>The quest the caravan is carrying, or null.</summary>
        public Quest Active { get; private set; }

        public int Count => waiting.Count;
        public Quest this[int i] => waiting[i];

        /// <summary>A new quest joins the back of the line.</summary>
        public void Arrive(Quest quest) => waiting.Enqueue(quest);

        /// <summary>Takes the quest at the front of the line, if the caravan is free.</summary>
        public bool TakeNext()
        {
            if (Active != null || waiting.Count == 0)
                return false;
            Active = waiting.Dequeue();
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
