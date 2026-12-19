using System;
using NUnit.Framework;
using TSim.Collections;

namespace TSim.Tests
{
    public class SortingTests
    {
        private static readonly Comparison<int> Asc = (x, y) => x.CompareTo(y);

        // Rastgele ama her seferinde aynı sayılar (tohum sabit).
        private static int[] RandomInts(int n, int seed, int max = 1000)
        {
            var rng = new Random(seed);
            var a = new int[n];
            for (int i = 0; i < n; i++) a[i] = rng.Next(max);
            return a;
        }

        private static void AssertSorted(int[] a, int count)
        {
            for (int i = 1; i < count; i++)
                Assert.LessOrEqual(a[i - 1], a[i], $"{i - 1}. ve {i}. eleman sırasız");
        }

        private static long Sum(int[] a)
        {
            long s = 0;
            foreach (var v in a) s += v;
            return s;
        }

        // Kararlılığı görmek için: anahtar + geliş sırası.
        private struct Item
        {
            public int Key, Order;
            public Item(int key, int order) { Key = key; Order = order; }
        }

        private static readonly Comparison<Item> ByKey = (x, y) => x.Key.CompareTo(y.Key);

        private static Item[] Items()
        {
            int[] keys = { 3, 1, 3, 2, 1, 3, 2 };
            var a = new Item[keys.Length];
            for (int i = 0; i < keys.Length; i++) a[i] = new Item(keys[i], i);
            return a;
        }

        private static void AssertStable(Item[] a)
        {
            for (int i = 1; i < a.Length; i++)
            {
                Assert.LessOrEqual(a[i - 1].Key, a[i].Key);
                if (a[i - 1].Key == a[i].Key) Assert.Less(a[i - 1].Order, a[i].Order, "eşitlerde önceki sıra bozuldu");
            }
        }

        [Test]
        public void Insertion_SortsSmallArray()
        {
            var a = new[] { 5, 2, 9, 1, 5, 6 };
            Sorting.InsertionSort(a, a.Length, Asc);
            CollectionAssert.AreEqual(new[] { 1, 2, 5, 5, 6, 9 }, a);
        }

        [Test]
        public void Insertion_IsStable()
        {
            var a = Items();
            Sorting.InsertionSort(a, a.Length, ByKey);
            AssertStable(a);
        }

        [Test]
        public void Insertion_OnlyCountElements()
        {
            var a = new[] { 3, 1, 2, 0, 0 };
            Sorting.InsertionSort(a, 3, Asc);                  // sadece ilk 3
            CollectionAssert.AreEqual(new[] { 1, 2, 3, 0, 0 }, a);
        }

        [Test]
        public void Merge_SortsRandom()
        {
            var a = RandomInts(500, 1);
            long before = Sum(a);
            Sorting.MergeSort(a, a.Length, new int[a.Length], Asc);
            AssertSorted(a, a.Length);
            Assert.AreEqual(before, Sum(a));                   // eleman kaybolmadı
        }

        [Test]
        public void Merge_IsStable()
        {
            var a = Items();
            Sorting.MergeSort(a, a.Length, new Item[a.Length], ByKey);
            AssertStable(a);
        }

        [Test]
        public void Quick_Sorts10000()
        {
            var a = RandomInts(10000, 7, 100000);
            long before = Sum(a);
            Sorting.QuickSort(a, a.Length, Asc);
            AssertSorted(a, a.Length);
            Assert.AreEqual(before, Sum(a));
        }

        [Test]
        public void Quick_AlreadySortedAndReversed()
        {
            var a = new int[3000];
            for (int i = 0; i < a.Length; i++) a[i] = i;
            Sorting.QuickSort(a, a.Length, Asc);               // sıralı veri: üçün ortancası sayesinde hızlı
            AssertSorted(a, a.Length);
            for (int i = 0; i < a.Length; i++) a[i] = a.Length - i;
            Sorting.QuickSort(a, a.Length, Asc);
            AssertSorted(a, a.Length);
        }

        [Test]
        public void Quick_EmptyAndSingle()
        {
            var a = new int[0];
            Sorting.QuickSort(a, 0, Asc);
            var b = new[] { 4 };
            Sorting.QuickSort(b, 1, Asc);
            Assert.AreEqual(4, b[0]);
        }

        [Test]
        public void LinkedList_MergeSort_RelinksNodes()
        {
            var list = new DoublyLinkedList<int>();
            foreach (var v in new[] { 4, 1, 3, 1, 5, 2 }) list.AddLast(v);
            var firstNode = list.First;                        // 4'ün düğümü
            list.MergeSort(Asc);
            CollectionAssert.AreEqual(new[] { 1, 1, 2, 3, 4, 5 }, list.ToArray());
            Assert.AreEqual(6, list.Count);
            Assert.IsNull(list.First.Prev);
            Assert.IsNull(list.Last.Next);
            Assert.AreEqual(5, list.Last.Value);
            Assert.AreEqual(3, list.Last.Prev.Prev.Value);     // Prev'ler de düzeldi
            Assert.AreEqual(4, firstNode.Value);               // düğüm kopyalanmadı, yeri değişti
            Assert.AreSame(firstNode, list.Last.Prev);
        }

        [Test]
        public void LinkedList_MergeSort_IsStable()
        {
            var list = new DoublyLinkedList<Item>();
            foreach (var it in Items()) list.AddLast(it);
            list.MergeSort(ByKey);
            AssertStable(list.ToArray());
        }
    }
}
