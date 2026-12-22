using System;
using Game.Collections;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    public sealed class ArrayStackTests
    {
        [Test]
        public void PushAndPop_FollowsLifoOrder()
        {
            var stack = new ArrayStack<int>();
            stack.Push(10);
            stack.Push(20);
            stack.Push(30);

            Assert.AreEqual(3, stack.Count);
            Assert.AreEqual(30, stack.Pop());
            Assert.AreEqual(20, stack.Pop());
            Assert.AreEqual(10, stack.Pop());
            Assert.AreEqual(0, stack.Count);
        }

        [Test]
        public void Peek_ReturnsTopWithoutRemoving()
        {
            var stack = new ArrayStack<string>();
            stack.Push("a");
            stack.Push("b");

            Assert.AreEqual("b", stack.Peek());
            Assert.AreEqual(2, stack.Count);
            Assert.IsTrue(stack.TryPeek(out string peeked));
            Assert.AreEqual("b", peeked);
            Assert.AreEqual(2, stack.Count);
        }

        [Test]
        public void Push_PastInitialCapacity_GrowsAndPreservesOrder()
        {
            var stack = new ArrayStack<int>(2);
            for (int i = 1; i <= 10; i++)
                stack.Push(i);

            Assert.AreEqual(10, stack.Count);
            Assert.GreaterOrEqual(stack.Capacity, 10);

            for (int i = 10; i >= 1; i--)
                Assert.AreEqual(i, stack.Pop());
        }

        [Test]
        public void PopAndPeek_OnEmpty_ThrowInvalidOperationException()
        {
            var stack = new ArrayStack<int>();

            Assert.Throws<InvalidOperationException>(() => stack.Pop());
            Assert.Throws<InvalidOperationException>(() => stack.Peek());

            stack.Push(1);
            stack.Pop();

            Assert.Throws<InvalidOperationException>(() => stack.Pop());
            Assert.Throws<InvalidOperationException>(() => stack.Peek());
        }

        [Test]
        public void TryPop_OnEmptyReturnsFalse_OnNonEmptyReturnsTrue()
        {
            var stack = new ArrayStack<int>();

            Assert.IsFalse(stack.TryPop(out int emptyVal));
            Assert.AreEqual(0, emptyVal);

            stack.Push(42);
            Assert.IsTrue(stack.TryPop(out int popped));
            Assert.AreEqual(42, popped);
            Assert.AreEqual(0, stack.Count);
        }

        [Test]
        public void Contains_FindsOnlyWhatIsStillOnTheStack()
        {
            var stack = new ArrayStack<string>();
            stack.Push("a");
            stack.Push("b");
            stack.Pop();

            Assert.IsTrue(stack.Contains("a"));
            Assert.IsFalse(stack.Contains("b"));
            Assert.IsFalse(stack.Contains(null));
        }

        [Test]
        public void Clear_ResetsCountAndAllowsReuse()
        {
            var stack = new ArrayStack<int>(4);
            stack.Push(1);
            stack.Push(2);
            stack.Clear();

            Assert.AreEqual(0, stack.Count);
            Assert.IsFalse(stack.TryPop(out _));

            stack.Push(99);
            Assert.AreEqual(1, stack.Count);
            Assert.AreEqual(99, stack.Pop());
        }
    }
}
