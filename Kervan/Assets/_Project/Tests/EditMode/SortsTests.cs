using System;
using Game.Collections;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    public sealed class SortsTests
    {
        private static readonly Comparison<int> Ascending = (a, b) => a.CompareTo(b);

        private static int[] RandomInts(int n, int seed)
        {
            var rng = new Random(seed);
            var a = new int[n];
            for (int i = 0; i < n; i++)
                a[i] = rng.Next(-50, 50);
            return a;
        }

        /// <summary>The test oracle may use the library sort; gameplay code may not.</summary>
        private static int[] Expected(int[] a)
        {
            var e = (int[])a.Clone();
            Array.Sort(e);
            return e;
        }

        [TestCase(0)] [TestCase(1)] [TestCase(7)] [TestCase(8)] [TestCase(9)] [TestCase(100)] [TestCase(1000)]
        public void MergeAndHybridQuick_SortLikeTheLibrary(int n)
        {
            int[] a = RandomInts(n, n), b = (int[])a.Clone();
            Sorts.MergeSort(a, n, Ascending);
            Sorts.HybridQuickSort(b, n, Ascending);
            CollectionAssert.AreEqual(Expected(a), a);
            CollectionAssert.AreEqual(Expected(b), b);
        }

        [Test]
        public void HybridQuick_HandlesSortedReversedAndEqualInput()
        {
            var sorted = new int[200];
            var reversed = new int[200];
            var same = new int[200];
            for (int i = 0; i < 200; i++)
            {
                sorted[i] = i;
                reversed[i] = 200 - i;
                same[i] = 7;
            }
            foreach (int[] a in new[] { sorted, reversed, same })
            {
                int[] expected = Expected(a);
                Sorts.HybridQuickSort(a, a.Length, Ascending);
                CollectionAssert.AreEqual(expected, a);
            }
        }

        [Test]
        public void MergeSort_IsStable()
        {
            // Sort by the tens digit only; within a tens group the original order must stay.
            int[] a = { 31, 12, 35, 18, 33, 10 };
            Sorts.MergeSort(a, a.Length, (x, y) => (x / 10).CompareTo(y / 10));
            CollectionAssert.AreEqual(new[] { 12, 18, 10, 31, 35, 33 }, a);
        }

        [Test]
        public void MergeSort_OnlyTouchesTheFirstCountSlots()
        {
            int[] a = { 3, 1, 2, 0, -9 };
            Sorts.MergeSort(a, 3, Ascending);
            CollectionAssert.AreEqual(new[] { 1, 2, 3, 0, -9 }, a);
        }

        [Test]
        public void InsertSorted_KeepsThePrefixSorted()
        {
            var a = new int[5];
            int n = 0;
            foreach (int x in new[] { 5, 1, 4, 1, 9 })
                n = Sorts.InsertSorted(a, n, x, Ascending);
            CollectionAssert.AreEqual(new[] { 1, 1, 4, 5, 9 }, a);
            Assert.Throws<ArgumentException>(() => Sorts.InsertSorted(a, n, 0, Ascending));
        }

        [Test]
        public void TopK_ReturnsTheBestKInOrder()
        {
            int[] a = RandomInts(300, 3);
            var top = new int[5];
            Comparison<int> descending = (x, y) => y.CompareTo(x);
            Assert.AreEqual(5, Sorts.TopK(a, a.Length, 5, descending, top));

            int[] e = Expected(a);
            CollectionAssert.AreEqual(new[] { e[299], e[298], e[297], e[296], e[295] }, top);
        }

        [Test]
        public void TopK_WithFewerItemsThanK()
        {
            int[] a = { 4, 9, 2 };
            var top = new int[5];
            Assert.AreEqual(3, Sorts.TopK(a, a.Length, 5, (x, y) => y.CompareTo(x), top));
            CollectionAssert.AreEqual(new[] { 9, 4, 2 }, new[] { top[0], top[1], top[2] });
            Assert.AreEqual(0, Sorts.TopK(a, 0, 5, Ascending, top));
        }
    }
}
