using System;
using Game.Collections;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    public sealed class DoublyLinkedListTests
    {
        private static DoublyLinkedList<int> Of(params int[] values)
        {
            var list = new DoublyLinkedList<int>();
            foreach (int v in values)
                list.AddLast(v);
            return list;
        }

        /// <summary>Reads the list both ways, so broken Prev links fail too.</summary>
        private static void AssertList(DoublyLinkedList<int> list, params int[] expected)
        {
            Assert.AreEqual(expected.Length, list.Count);
            int i = 0;
            for (ListNode<int> n = list.First; n != null; n = n.Next)
                Assert.AreEqual(expected[i++], n.Value);
            Assert.AreEqual(expected.Length, i);
            for (ListNode<int> n = list.Last; n != null; n = n.Prev)
                Assert.AreEqual(expected[--i], n.Value);
        }

        [Test]
        public void AddFirstAndLast_KeepOrder()
        {
            var list = new DoublyLinkedList<int>();
            list.AddLast(2);
            list.AddFirst(1);
            list.AddLast(3);
            AssertList(list, 1, 2, 3);
        }

        [Test]
        public void InsertAfter_TakesAUnitIntoTheMiddle()
        {
            DoublyLinkedList<int> list = Of(1, 3);
            list.InsertAfter(list.First, 2);
            list.InsertAfter(list.Last, 4);
            AssertList(list, 1, 2, 3, 4);
        }

        [Test]
        public void Remove_WorksAtBothEndsAndInTheMiddle()
        {
            DoublyLinkedList<int> list = Of(1, 2, 3, 4);
            list.Remove(list.Find(2));
            list.Remove(list.First);
            list.Remove(list.Last);
            AssertList(list, 3);
            list.Remove(list.First);
            AssertList(list);
            Assert.IsNull(list.First);
            Assert.IsNull(list.Last);
        }

        [Test]
        public void SplitAfter_CutsTheTailOff()
        {
            DoublyLinkedList<int> list = Of(1, 2, 3, 4);
            DoublyLinkedList<int> tail = list.SplitAfter(list.Find(2));
            AssertList(list, 1, 2);
            AssertList(tail, 3, 4);
            AssertList(list.SplitAfter(list.Last));
        }

        [Test]
        public void Concat_JoinsAndEmptiesTheOther()
        {
            DoublyLinkedList<int> list = Of(1, 2);
            DoublyLinkedList<int> other = Of(3, 4);
            list.Concat(other);
            AssertList(list, 1, 2, 3, 4);
            AssertList(other);
            var empty = new DoublyLinkedList<int>();
            empty.Concat(list);
            AssertList(empty, 1, 2, 3, 4);
        }

        [Test]
        public void SplitThenConcat_RestoresTheLine()
        {
            DoublyLinkedList<int> list = Of(1, 2, 3, 4, 5);
            DoublyLinkedList<int> tail = list.SplitAfter(list.Find(3));
            list.Concat(tail);
            AssertList(list, 1, 2, 3, 4, 5);
        }

        [Test]
        public void Reverse_FlipsTheLine()
        {
            DoublyLinkedList<int> list = Of(1, 2, 3, 4);
            list.Reverse();
            AssertList(list, 4, 3, 2, 1);
            DoublyLinkedList<int> one = Of(7);
            one.Reverse();
            AssertList(one, 7);
            var none = new DoublyLinkedList<int>();
            none.Reverse();
            AssertList(none);
        }

        [Test]
        public void MergeSort_OrdersAndRelinksBothWays()
        {
            Comparison<int> asc = (a, b) => a.CompareTo(b);
            DoublyLinkedList<int> list = Of(5, 3, 9, 1, 7, 2, 8);
            list.MergeSort(asc);
            AssertList(list, 1, 2, 3, 5, 7, 8, 9);
            DoublyLinkedList<int> reversed = Of(4, 3, 2, 1);
            reversed.MergeSort(asc);
            AssertList(reversed, 1, 2, 3, 4);
            DoublyLinkedList<int> sorted = Of(1, 2, 3);
            sorted.MergeSort(asc);
            AssertList(sorted, 1, 2, 3);
            DoublyLinkedList<int> one = Of(7);
            one.MergeSort(asc);
            AssertList(one, 7);
            var none = new DoublyLinkedList<int>();
            none.MergeSort(asc);
            AssertList(none);
        }

        [Test]
        public void MergeSort_IsStable_AndKeepsTheNodes()
        {
            // Sort by tens only: 21 and 23 tie, as do 10, 14 and 12 — ties must keep their order.
            DoublyLinkedList<int> list = Of(21, 10, 33, 14, 23, 12);
            ListNode<int> node33 = list.Find(33);
            list.MergeSort((a, b) => (a / 10).CompareTo(b / 10));
            AssertList(list, 10, 14, 12, 21, 23, 33);
            Assert.AreSame(node33, list.Last, "nodes are relinked, not copied");
            list.Remove(node33);
            AssertList(list, 10, 14, 12, 21, 23);
        }

        [Test]
        public void NodesFromAnotherList_AreRejected()
        {
            DoublyLinkedList<int> a = Of(1, 2);
            DoublyLinkedList<int> b = Of(3);
            Assert.Throws<InvalidOperationException>(() => a.Remove(b.First));
            DoublyLinkedList<int> tail = a.SplitAfter(a.First);
            Assert.Throws<InvalidOperationException>(() => a.Remove(tail.First), "split nodes change owner");
            Assert.Throws<ArgumentException>(() => a.Concat(a));
        }
    }
}
