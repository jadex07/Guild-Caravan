using System;
using Game.Collections;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    public sealed class MinHeapTests
    {
        [Test]
        public void Pop_GivesSmallestPriorityFirst()
        {
            var heap = new MinHeap<string, int>(2);
            heap.Push("c", 30);
            heap.Push("a", 10);
            heap.Push("d", 40);
            heap.Push("b", 20);

            Assert.AreEqual(4, heap.Count);
            Assert.AreEqual("a", heap.Peek());
            Assert.AreEqual(10, heap.PeekPriority());
            Assert.AreEqual("a", heap.Pop());
            Assert.AreEqual("b", heap.Pop());
            Assert.AreEqual("c", heap.Pop());
            Assert.AreEqual("d", heap.Pop());
            Assert.AreEqual(0, heap.Count);
        }

        [Test]
        public void EqualPriorities_ComeOutInArrivalOrder()
        {
            var heap = new MinHeap<string, int>();
            heap.Push("first", 5);
            heap.Push("vip", 1);
            heap.Push("second", 5);
            heap.Push("third", 5);

            Assert.AreEqual("vip", heap.Pop());
            Assert.AreEqual("first", heap.Pop());
            Assert.AreEqual("second", heap.Pop());
            Assert.AreEqual("third", heap.Pop());
        }

        [Test]
        public void ManyRandomItems_ComeOutSorted()
        {
            var rng = new Random(7);
            var heap = new MinHeap<int, float>();
            for (int i = 0; i < 500; i++)
            {
                float p = (float)rng.NextDouble() * 100f;
                heap.Push(i, p);
            }
            float last = float.MinValue;
            while (heap.Count > 0)
            {
                float p = heap.PeekPriority();
                heap.Pop();
                Assert.GreaterOrEqual(p, last);
                last = p;
            }
        }

        [Test]
        public void Empty_ThrowsOrFails()
        {
            var heap = new MinHeap<int, int>();
            Assert.Throws<InvalidOperationException>(() => heap.Pop());
            Assert.IsFalse(heap.TryPop(out _));
            heap.Push(1, 1);
            heap.Clear();
            Assert.AreEqual(0, heap.Count);
        }
    }
}
