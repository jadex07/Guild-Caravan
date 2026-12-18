using System;
using Game.Collections;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    public sealed class RingQueueTests
    {
        [Test]
        public void EnqueueAndDequeue_FollowsFifoOrder()
        {
            var queue = new RingQueue<int>();
            queue.Enqueue(10);
            queue.Enqueue(20);
            queue.Enqueue(30);

            Assert.AreEqual(3, queue.Count);
            Assert.AreEqual(10, queue.Peek());
            Assert.AreEqual(10, queue.Dequeue());
            Assert.AreEqual(20, queue.Dequeue());
            Assert.AreEqual(30, queue.Dequeue());
            Assert.AreEqual(0, queue.Count);
        }

        [Test]
        public void WrapAround_InterleavedPastCapacity_PreservesOrder()
        {
            var queue = new RingQueue<int>(4);
            queue.Enqueue(1);
            queue.Enqueue(2);
            queue.Enqueue(3);
            Assert.AreEqual(1, queue.Dequeue());
            Assert.AreEqual(2, queue.Dequeue());

            queue.Enqueue(4);
            queue.Enqueue(5);
            queue.Enqueue(6);

            Assert.AreEqual(4, queue.Count);
            Assert.AreEqual(4, queue.Capacity);
            Assert.AreEqual(3, queue.Dequeue());
            Assert.AreEqual(4, queue.Dequeue());
            Assert.AreEqual(5, queue.Dequeue());
            Assert.AreEqual(6, queue.Dequeue());
            Assert.AreEqual(0, queue.Count);
        }

        [Test]
        public void Grow_WhileWrapped_PreservesOrder()
        {
            var queue = new RingQueue<int>(4);
            queue.Enqueue(1);
            queue.Enqueue(2);
            queue.Enqueue(3);
            Assert.AreEqual(1, queue.Dequeue());
            Assert.AreEqual(2, queue.Dequeue());

            queue.Enqueue(4);
            queue.Enqueue(5);
            queue.Enqueue(6); // buffer is now full and wrapped: [5, 6, 3, 4]
            queue.Enqueue(7); // triggers Grow()
            queue.Enqueue(8);

            Assert.AreEqual(6, queue.Count);
            Assert.AreEqual(8, queue.Capacity);

            int[] expected = { 3, 4, 5, 6, 7, 8 };
            for (int i = 0; i < expected.Length; i++)
                Assert.AreEqual(expected[i], queue[i]);
            for (int i = 0; i < expected.Length; i++)
                Assert.AreEqual(expected[i], queue.Dequeue());
        }

        [Test]
        public void Indexer_ReturnsRelativeToFront_AndThrowsOutOfRange()
        {
            var queue = new RingQueue<string>(3);
            queue.Enqueue("a");
            queue.Enqueue("b");
            Assert.AreEqual("a", queue.Dequeue());
            queue.Enqueue("c");
            queue.Enqueue("d");

            Assert.AreEqual("b", queue[0]);
            Assert.AreEqual("c", queue[1]);
            Assert.AreEqual("d", queue[2]);

            Assert.Throws<ArgumentOutOfRangeException>(() => { _ = queue[-1]; });
            Assert.Throws<ArgumentOutOfRangeException>(() => { _ = queue[3]; });
        }

        [Test]
        public void DequeueAndPeek_OnEmpty_ThrowInvalidOperationException()
        {
            var queue = new RingQueue<int>();

            Assert.Throws<InvalidOperationException>(() => queue.Dequeue());
            Assert.Throws<InvalidOperationException>(() => queue.Peek());
            Assert.IsFalse(queue.TryDequeue(out _));
        }

        [Test]
        public void Clear_ResetsCountAndAllowsReuse()
        {
            var queue = new RingQueue<int>(4);
            queue.Enqueue(1);
            queue.Enqueue(2);
            queue.Clear();

            Assert.AreEqual(0, queue.Count);
            Assert.Throws<InvalidOperationException>(() => queue.Dequeue());

            queue.Enqueue(5);
            queue.Enqueue(6);
            Assert.AreEqual(2, queue.Count);
            Assert.AreEqual(5, queue.Dequeue());
            Assert.AreEqual(6, queue.Dequeue());
        }
    }
}
