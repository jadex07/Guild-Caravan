using System;
using Game.Collections;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    public sealed class RingBufferDequeTests
    {
        [Test]
        public void PushBackPopBack_IsLifo()
        {
            var d = new RingBufferDeque<int>(4);
            d.PushBack(1);
            d.PushBack(2);
            d.PushBack(3);
            Assert.AreEqual(3, d.PopBack());
            Assert.AreEqual(2, d.PopBack());
            Assert.AreEqual(1, d.Count);
        }

        [Test]
        public void PushBackPopFront_IsFifo()
        {
            var d = new RingBufferDeque<int>(4);
            d.PushBack(1);
            d.PushBack(2);
            Assert.AreEqual(1, d.PopFront());
            Assert.AreEqual(2, d.PopFront());
            Assert.AreEqual(0, d.Count);
        }

        [Test]
        public void PushFront_AddsBeforeOldest()
        {
            var d = new RingBufferDeque<int>(4);
            d.PushBack(2);
            d.PushFront(1);
            Assert.AreEqual(1, d.PeekFront());
            Assert.AreEqual(2, d.PeekBack());
            Assert.AreEqual(1, d[0]);
            Assert.AreEqual(2, d[1]);
        }

        [Test]
        public void PushBack_WhenFull_DropsOldest()
        {
            var d = new RingBufferDeque<int>(3);
            for (int i = 1; i <= 3; i++)
                Assert.IsFalse(d.PushBack(i, out _));
            Assert.IsTrue(d.IsFull);
            Assert.IsTrue(d.PushBack(4, out int dropped));
            Assert.AreEqual(1, dropped);
            Assert.AreEqual(3, d.Count);
            Assert.AreEqual(2, d[0]);
            Assert.AreEqual(4, d[2]);
        }

        [Test]
        public void PushFront_WhenFull_DropsNewest()
        {
            var d = new RingBufferDeque<int>(2);
            d.PushBack(1);
            d.PushBack(2);
            Assert.IsTrue(d.PushFront(0, out int dropped));
            Assert.AreEqual(2, dropped);
            Assert.AreEqual(0, d[0]);
            Assert.AreEqual(1, d[1]);
        }

        [Test]
        public void ManyWrapArounds_KeepLatestInOrder()
        {
            var d = new RingBufferDeque<int>(5);
            for (int i = 0; i < 103; i++)
                d.PushBack(i);
            for (int i = 0; i < 5; i++)
                Assert.AreEqual(98 + i, d[i]);
            Assert.AreEqual(102, d.PopBack());
            Assert.AreEqual(98, d.PopFront());
        }

        [Test]
        public void Empty_ThrowsOrReturnsFalse()
        {
            var d = new RingBufferDeque<string>(2);
            Assert.Throws<InvalidOperationException>(() => d.PopBack());
            Assert.Throws<InvalidOperationException>(() => d.PopFront());
            Assert.Throws<InvalidOperationException>(() => d.PeekBack());
            Assert.Throws<ArgumentOutOfRangeException>(() => { string _ = d[0]; });
            Assert.IsFalse(d.TryPopBack(out _));
            Assert.Throws<ArgumentOutOfRangeException>(() => new RingBufferDeque<int>(0));
        }

        [Test]
        public void Clear_EmptiesAndReleasesReferences()
        {
            var d = new RingBufferDeque<object>(3);
            d.PushBack(new object());
            d.PushBack(new object());
            d.Clear();
            Assert.AreEqual(0, d.Count);
            d.PushBack("x");
            Assert.AreEqual("x", d.PeekFront());
        }
    }
}
