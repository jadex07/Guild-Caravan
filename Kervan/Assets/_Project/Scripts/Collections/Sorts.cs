using System;

namespace Game.Collections
{
    /// <summary>
    /// Our own sorts over the first <c>count</c> slots of an array. <c>cmp(a, b) &lt; 0</c> means a comes first.
    /// </summary>
    /// <remarks>
    /// Big-O:
    /// InsertSorted — O(n) per item (shift right), in place.
    /// MergeSort — O(n log n) always, O(n) scratch, stable (equal keys keep their order).
    /// HybridQuickSort — O(n log n) average, O(n²) worst; median-of-three pivot, insertion sort below 8 items, in place, not stable.
    /// TopK (heap partial sort) — O(n log k) with a k-sized heap, O(k) scratch: the best k in order without sorting everything.
    /// </remarks>
    public static class Sorts
    {
        private const int InsertionCutoff = 8;

        /// <summary>Insertion step: puts <paramref name="item"/> into the sorted prefix; the array must have room. Returns the new count.</summary>
        public static int InsertSorted<T>(T[] items, int count, T item, Comparison<T> cmp)
        {
            if (count >= items.Length)
                throw new ArgumentException("No room left.", nameof(items));
            int i = count;
            while (i > 0 && cmp(item, items[i - 1]) < 0)
            {
                items[i] = items[i - 1];
                i--;
            }
            items[i] = item;
            return count + 1;
        }

        public static void MergeSort<T>(T[] items, int count, Comparison<T> cmp)
        {
            if (count < 2)
                return;
            var scratch = new T[count];
            MergeSort(items, scratch, 0, count, cmp);
        }

        private static void MergeSort<T>(T[] items, T[] scratch, int lo, int hi, Comparison<T> cmp)
        {
            if (hi - lo < 2)
                return;
            int mid = (lo + hi) / 2;
            MergeSort(items, scratch, lo, mid, cmp);
            MergeSort(items, scratch, mid, hi, cmp);
            int a = lo, b = mid, k = lo;
            while (a < mid && b < hi)
                scratch[k++] = cmp(items[b], items[a]) < 0 ? items[b++] : items[a++]; // ties take the left one: stable
            while (a < mid) scratch[k++] = items[a++];
            while (b < hi) scratch[k++] = items[b++];
            Array.Copy(scratch, lo, items, lo, hi - lo);
        }

        public static void HybridQuickSort<T>(T[] items, int count, Comparison<T> cmp) => Quick(items, 0, count - 1, cmp);

        private static void Quick<T>(T[] items, int lo, int hi, Comparison<T> cmp)
        {
            while (hi - lo + 1 > InsertionCutoff)
            {
                int mid = lo + (hi - lo) / 2;
                // Median of three to the middle, used as pivot.
                if (cmp(items[mid], items[lo]) < 0) Swap(items, mid, lo);
                if (cmp(items[hi], items[lo]) < 0) Swap(items, hi, lo);
                if (cmp(items[hi], items[mid]) < 0) Swap(items, hi, mid);
                T pivot = items[mid];
                int i = lo, j = hi;
                while (i <= j)
                {
                    while (cmp(items[i], pivot) < 0) i++;
                    while (cmp(pivot, items[j]) < 0) j--;
                    if (i <= j)
                        Swap(items, i++, j--);
                }
                // Recurse into the smaller half, loop on the larger: stack depth stays O(log n).
                if (j - lo < hi - i)
                {
                    Quick(items, lo, j, cmp);
                    lo = i;
                }
                else
                {
                    Quick(items, i, hi, cmp);
                    hi = j;
                }
            }
            InsertionSort(items, lo, hi, cmp);
        }

        private static void InsertionSort<T>(T[] items, int lo, int hi, Comparison<T> cmp)
        {
            for (int i = lo + 1; i <= hi; i++)
            {
                T item = items[i];
                int j = i;
                while (j > lo && cmp(item, items[j - 1]) < 0)
                {
                    items[j] = items[j - 1];
                    j--;
                }
                items[j] = item;
            }
        }

        /// <summary>
        /// Heap partial sort: copies the best <paramref name="k"/> of the first <paramref name="count"/> items, best first,
        /// into <paramref name="result"/>. Returns how many were copied (fewer when there are fewer items).
        /// </summary>
        public static int TopK<T>(T[] items, int count, int k, Comparison<T> cmp, T[] result)
        {
            k = Math.Min(k, Math.Min(count, result.Length));
            if (k <= 0)
                return 0;
            // A heap of the best k so far whose root is the worst of them, so a better item replaces the root.
            var heap = new T[k];
            int size = 0;
            for (int i = 0; i < count; i++)
            {
                if (size < k)
                {
                    heap[size] = items[i];
                    SiftUp(heap, size++, cmp);
                }
                else if (cmp(items[i], heap[0]) < 0)
                {
                    heap[0] = items[i];
                    SiftDown(heap, 0, size, cmp);
                }
            }
            // Popping the worst each time fills the result from the back.
            for (int n = size; n > 0; n--)
            {
                result[n - 1] = heap[0];
                heap[0] = heap[n - 1];
                SiftDown(heap, 0, n - 1, cmp);
            }
            return size;
        }

        // Heap order: a parent is never better than its children (cmp(parent, child) >= 0).
        private static void SiftUp<T>(T[] heap, int i, Comparison<T> cmp)
        {
            while (i > 0)
            {
                int parent = (i - 1) / 2;
                if (cmp(heap[parent], heap[i]) >= 0)
                    return;
                Swap(heap, parent, i);
                i = parent;
            }
        }

        private static void SiftDown<T>(T[] heap, int i, int size, Comparison<T> cmp)
        {
            while (true)
            {
                int worst = i, l = 2 * i + 1, r = l + 1;
                if (l < size && cmp(heap[l], heap[worst]) > 0) worst = l;
                if (r < size && cmp(heap[r], heap[worst]) > 0) worst = r;
                if (worst == i)
                    return;
                Swap(heap, i, worst);
                i = worst;
            }
        }

        private static void Swap<T>(T[] items, int a, int b)
        {
            T t = items[a];
            items[a] = items[b];
            items[b] = t;
        }
    }
}
