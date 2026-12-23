using System;
using NUnit.Framework;
using TSim.Collections;

namespace TSim.Tests
{
    public class DynamicArrayTests
    {
        private static DynamicArray<int> Of(params int[] values)
        {
            var a = new DynamicArray<int>(2);
            foreach (int v in values) a.Add(v);
            return a;
        }

        [Test]
        public void Add_GrowsAndKeepsOrder()
        {
            var a = new DynamicArray<int>(1);
            for (int i = 0; i < 100; i++) a.Add(i);
            Assert.AreEqual(100, a.Count);
            for (int i = 0; i < 100; i++) Assert.AreEqual(i, a[i]);
        }

        [Test]
        public void Index_OutsideCount_Throws()
        {
            var a = new DynamicArray<int>(8);
            a.Add(5);
            Assert.Throws<ArgumentOutOfRangeException>(() => { int x = a[1]; });   // dizi 8'lik ama 1 dolu
            Assert.Throws<ArgumentOutOfRangeException>(() => a[-1] = 0);
        }

        [Test]
        public void Reverse_OddEvenAndEmpty()
        {
            var odd = Of(1, 2, 3); odd.Reverse();
            Assert.AreEqual(new[] { 3, 2, 1 }, odd.ToArray());
            var even = Of(1, 2, 3, 4); even.Reverse();
            Assert.AreEqual(new[] { 4, 3, 2, 1 }, even.ToArray());
            var empty = Of(); empty.Reverse();
            Assert.AreEqual(0, empty.Count);
        }

        [Test]
        public void Clear_ThenReuse()
        {
            var a = Of(1, 2, 3);
            a.Clear();
            Assert.AreEqual(0, a.Count);
            a.Add(9);
            Assert.AreEqual(new[] { 9 }, a.ToArray());
        }

        [Test]
        public void AddRange_AlsoWithItself()
        {
            var a = Of(1, 2);
            a.AddRange(Of(3));
            a.AddRange(a);
            Assert.AreEqual(new[] { 1, 2, 3, 1, 2, 3 }, a.ToArray());
        }

        [Test]
        public void Foreach_VisitsOnlyFilledItems()
        {
            int sum = 0, n = 0;
            foreach (int v in Of(4, 5, 6)) { sum += v; n++; }
            Assert.AreEqual(3, n);
            Assert.AreEqual(15, sum);
        }
    }
}
