using Game.Collections;

namespace Game.Simulation
{
    /// <summary>
    /// One side's marching order, front first, as fighter indices on a <see cref="DoublyLinkedList{T}"/>.
    /// The fallen stay in the chain but are skipped when counting ranks, so the line closes up by itself and the
    /// Time Rune can put the exact order back.
    /// </summary>
    /// <remarks>Big-O: every query walks the chain once — O(n) for n units. Swap is O(1) once both nodes are found.</remarks>
    public sealed class CaravanChain
    {
        private readonly DoublyLinkedList<int> line = new DoublyLinkedList<int>();
        private readonly Fighter[] fighters;

        public CaravanChain(Fighter[] fighters) => this.fighters = fighters;

        public int Count => line.Count;

        public void Add(int fighter) => line.AddLast(fighter);

        public void Reverse() => line.Reverse();

        /// <summary>Stable linked-list merge sort of the chain itself, O(n log n).</summary>
        public void MergeSort(System.Comparison<int> cmp) => line.MergeSort(cmp);

        /// <summary>The fighter at the back of the chain, fallen or not.</summary>
        public int Last => line.Last.Value;

        /// <summary>
        /// Splits the caravan behind <paramref name="fighter"/> and joins the cut-off tail back on in front:
        /// A B C D, after B → C D A B. Two O(1) concats after the O(n) split.
        /// </summary>
        public void RotateAfter(int fighter)
        {
            DoublyLinkedList<int> tail = line.SplitAfter(line.Find(fighter));
            tail.Concat(line);
            line.Concat(tail);
        }

        /// <summary>0 is the front; the fallen have no rank (-1).</summary>
        public int RankOf(int fighter)
        {
            int rank = 0;
            for (ListNode<int> n = line.First; n != null; n = n.Next)
            {
                if (n.Value == fighter)
                    return fighters[fighter].Alive ? rank : -1;
                if (fighters[n.Value].Alive)
                    rank++;
            }
            return -1;
        }

        /// <summary>Place in the chain counting the fallen too, 0 at the front.</summary>
        public int IndexOf(int fighter)
        {
            int i = 0;
            for (ListNode<int> n = line.First; n != null; n = n.Next, i++)
                if (n.Value == fighter)
                    return i;
            return -1;
        }

        /// <summary>The living fighter standing at <paramref name="rank"/>, or -1.</summary>
        public int AtRank(int rank)
        {
            for (ListNode<int> n = line.First; n != null; n = n.Next)
                if (fighters[n.Value].Alive && rank-- == 0)
                    return n.Value;
            return -1;
        }

        public int AliveCount
        {
            get
            {
                int alive = 0;
                for (ListNode<int> n = line.First; n != null; n = n.Next)
                    if (fighters[n.Value].Alive)
                        alive++;
                return alive;
            }
        }

        /// <summary>Two fighters trade places in the line.</summary>
        public void Swap(int a, int b)
        {
            for (ListNode<int> n = line.First; n != null; n = n.Next)
                n.Value = n.Value == a ? b : n.Value == b ? a : n.Value;
        }

        public void CopyTo(int[] order, int start)
        {
            for (ListNode<int> n = line.First; n != null; n = n.Next)
                order[start++] = n.Value;
        }

        public void Load(int[] order, int start)
        {
            for (ListNode<int> n = line.First; n != null; n = n.Next)
                n.Value = order[start++];
        }
    }
}
