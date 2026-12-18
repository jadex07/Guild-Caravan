using System;

namespace Game.Collections
{
    /// <summary>A link in a <see cref="DoublyLinkedList{T}"/>. Value is writable so two nodes can trade places in O(1).</summary>
    public sealed class ListNode<T>
    {
        public T Value;
        public ListNode<T> Next { get; internal set; }
        public ListNode<T> Prev { get; internal set; }
        internal DoublyLinkedList<T> Owner;

        internal ListNode(T value) => Value = value;
    }

    /// <summary>
    /// Doubly linked list that can be split, joined and reversed: the caravan's marching order.
    /// </summary>
    /// <remarks>
    /// Big-O: AddFirst, AddLast, InsertAfter, Remove, Concat — O(1). SplitAfter, Find, Reverse — O(n). MergeSort — O(n log n).
    /// Concat moves the other list's nodes without copying; SplitAfter walks the tail once to re-own its nodes.
    /// </remarks>
    public sealed class DoublyLinkedList<T>
    {
        public ListNode<T> First { get; private set; }
        public ListNode<T> Last { get; private set; }
        public int Count { get; private set; }

        public ListNode<T> AddLast(T value)
        {
            var node = new ListNode<T>(value) { Owner = this, Prev = Last };
            if (Last == null) First = node;
            else Last.Next = node;
            Last = node;
            Count++;
            return node;
        }

        public ListNode<T> AddFirst(T value)
        {
            if (First == null)
                return AddLast(value);
            var node = new ListNode<T>(value) { Owner = this, Next = First };
            First.Prev = node;
            First = node;
            Count++;
            return node;
        }

        /// <summary>Puts a value right behind <paramref name="node"/> — taking a unit into the middle of the line.</summary>
        public ListNode<T> InsertAfter(ListNode<T> node, T value)
        {
            Check(node);
            if (node == Last)
                return AddLast(value);
            var added = new ListNode<T>(value) { Owner = this, Prev = node, Next = node.Next };
            node.Next.Prev = added;
            node.Next = added;
            Count++;
            return added;
        }

        public void Remove(ListNode<T> node)
        {
            Check(node);
            if (node.Prev == null) First = node.Next;
            else node.Prev.Next = node.Next;
            if (node.Next == null) Last = node.Prev;
            else node.Next.Prev = node.Prev;
            node.Next = node.Prev = null;
            node.Owner = null;
            Count--;
        }

        /// <summary>First node holding <paramref name="value"/>. Boxes value types, so keep it off per-frame paths.</summary>
        public ListNode<T> Find(T value)
        {
            for (ListNode<T> n = First; n != null; n = n.Next)
                if (Equals(n.Value, value))
                    return n;
            return null;
        }

        /// <summary>Cuts the line behind <paramref name="node"/>; the cut-off tail comes back as a new list.</summary>
        public DoublyLinkedList<T> SplitAfter(ListNode<T> node)
        {
            Check(node);
            var tail = new DoublyLinkedList<T>();
            if (node.Next == null)
                return tail;
            tail.First = node.Next;
            tail.Last = Last;
            tail.First.Prev = null;
            for (ListNode<T> n = tail.First; n != null; n = n.Next)
            {
                n.Owner = tail;
                tail.Count++;
            }
            node.Next = null;
            Last = node;
            Count -= tail.Count;
            return tail;
        }

        /// <summary>Appends every node of <paramref name="other"/> to the end of this list and leaves it empty.</summary>
        public void Concat(DoublyLinkedList<T> other)
        {
            if (other == this)
                throw new ArgumentException("Cannot concat a list onto itself.", nameof(other));
            if (other.First == null)
                return;
            for (ListNode<T> n = other.First; n != null; n = n.Next)
                n.Owner = this;
            if (Last == null) First = other.First;
            else
            {
                Last.Next = other.First;
                other.First.Prev = Last;
            }
            Last = other.Last;
            Count += other.Count;
            other.First = other.Last = null;
            other.Count = 0;
        }

        public void Reverse()
        {
            for (ListNode<T> n = First; n != null; n = n.Prev)
            {
                ListNode<T> next = n.Next;
                n.Next = n.Prev;
                n.Prev = next;
            }
            ListNode<T> first = First;
            First = Last;
            Last = first;
        }

        /// <summary>
        /// Linked-list merge sort: relinks the nodes in place — no array, no copied values, nodes keep their identity.
        /// Stable, so equal keys keep their order.
        /// </summary>
        /// <remarks>Big-O: O(n log n) time, O(log n) recursion depth, O(1) extra memory otherwise.</remarks>
        public void MergeSort(Comparison<T> cmp)
        {
            if (Count < 2)
                return;
            First = SortRun(First, Count, cmp);
            ListNode<T> prev = null;
            for (ListNode<T> n = First; n != null; prev = n, n = n.Next)
                n.Prev = prev;
            Last = prev;
        }

        /// <summary>Sorts the <paramref name="count"/> nodes from <paramref name="head"/>, following Next only.</summary>
        private static ListNode<T> SortRun(ListNode<T> head, int count, Comparison<T> cmp)
        {
            if (count < 2)
                return head;
            int half = count / 2;
            ListNode<T> mid = head;
            for (int i = 1; i < half; i++)
                mid = mid.Next;
            ListNode<T> right = mid.Next;
            mid.Next = null;
            return Merge(SortRun(head, half, cmp), SortRun(right, count - half, cmp), cmp);
        }

        private static ListNode<T> Merge(ListNode<T> a, ListNode<T> b, Comparison<T> cmp)
        {
            ListNode<T> head = null, tail = null;
            while (a != null && b != null)
            {
                ListNode<T> take;
                if (cmp(a.Value, b.Value) <= 0) { take = a; a = a.Next; }  // <= keeps it stable
                else { take = b; b = b.Next; }
                if (tail == null) head = take;
                else tail.Next = take;
                tail = take;
            }
            ListNode<T> rest = a ?? b;
            if (tail == null)
                return rest;
            tail.Next = rest;
            return head;
        }

        private void Check(ListNode<T> node)
        {
            if (node == null)
                throw new ArgumentNullException(nameof(node));
            if (node.Owner != this)
                throw new InvalidOperationException("Node belongs to another list.");
        }
    }
}
