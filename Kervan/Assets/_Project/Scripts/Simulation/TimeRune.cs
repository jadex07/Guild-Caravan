using Game.Collections;

namespace Game.Simulation
{
    /// <summary>Battle state before one player move: everything the Time Rune needs to put back.</summary>
    public sealed class BattleSnapshot
    {
        public readonly int[] Hp;
        public readonly bool[] Defending;
        /// <summary>Both lines' marching order, party first.</summary>
        public readonly int[] Order;
        public readonly int[] Turns;
        public int TurnCount;

        public BattleSnapshot(int fighters)
        {
            Hp = new int[fighters];
            Defending = new bool[fighters];
            Order = new int[fighters];
            Turns = new int[fighters];
        }
    }

    /// <summary>
    /// The Time Rune: remembers the last <see cref="History"/> player moves on a <see cref="RingBufferDeque{T}"/> and
    /// rewinds them while charges last. Snapshots are allocated once and recycled, so recording a move is zero-GC.
    /// </summary>
    /// <remarks>Big-O: Record, TryRewind — O(1) besides the O(n) copy of n fighters' state.</remarks>
    public sealed class TimeRune
    {
        public const int History = 10;

        private readonly RingBufferDeque<BattleSnapshot> moves = new RingBufferDeque<BattleSnapshot>(History);
        private readonly ArrayStack<BattleSnapshot> spare = new ArrayStack<BattleSnapshot>(History);

        public int Charges { get; private set; }
        public int Recorded => moves.Count;
        public bool CanRewind => Charges > 0 && moves.Count > 0;

        public TimeRune(int fighters, int charges)
        {
            Charges = charges;
            for (int i = 0; i < History; i++)
                spare.Push(new BattleSnapshot(fighters));
        }

        /// <summary>Returns a snapshot slot to fill for the move about to be played. Overwrites the oldest when full.</summary>
        public BattleSnapshot Record()
        {
            BattleSnapshot slot = moves.IsFull ? moves.PopFront() : spare.Pop();
            moves.PushBack(slot);
            return slot;
        }

        /// <summary>Spends a charge and hands back the latest snapshot. Read it before the next <see cref="Record"/>.</summary>
        public bool TryRewind(out BattleSnapshot snapshot)
        {
            snapshot = null;
            if (!CanRewind)
                return false;
            snapshot = moves.PopBack();
            spare.Push(snapshot);
            Charges--;
            return true;
        }
    }
}
