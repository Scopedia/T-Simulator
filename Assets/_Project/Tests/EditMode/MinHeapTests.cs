using NUnit.Framework;
using TSim.Collections;

namespace TSim.Tests
{
    public class MinHeapTests
    {
        [Test]
        public void Pop_ReturnsSmallestFirst()
        {
            var h = new MinHeap(10);
            h.Push(3, 30f); h.Push(1, 10f); h.Push(4, 40f); h.Push(2, 20f);
            int[] expected = { 1, 2, 3, 4 };
            foreach (int e in expected)
            {
                Assert.IsTrue(h.TryPop(out int x, out _));
                Assert.AreEqual(e, x);
            }
            Assert.AreEqual(0, h.Count);
        }

        [Test]
        public void EqualPriority_KeepsArrivalOrder()
        {
            var h = new MinHeap(10);
            h.Push(7, 5f); h.Push(2, 5f); h.Push(9, 5f); h.Push(4, 1f);
            h.TryPop(out int x, out _); Assert.AreEqual(4, x);
            h.TryPop(out x, out _); Assert.AreEqual(7, x);    // esitler gelis sirasiyla
            h.TryPop(out x, out _); Assert.AreEqual(2, x);
            h.TryPop(out x, out _); Assert.AreEqual(9, x);
        }

        [Test]
        public void TryUpdatePriority_MovesItemUp()
        {
            var h = new MinHeap(10);
            for (int i = 0; i < 10; i++) h.Push(i, 10f + i);
            Assert.IsTrue(h.TryUpdatePriority(7, 1f));
            h.TryPop(out int first, out float p);
            Assert.AreEqual(7, first);
            Assert.AreEqual(1f, p);
        }

        [Test]
        public void TryUpdatePriority_RejectsLargerOrMissing()
        {
            var h = new MinHeap(10);
            h.Push(1, 5f);
            Assert.IsFalse(h.TryUpdatePriority(1, 9f));
            Assert.IsFalse(h.TryUpdatePriority(6, 1f));
        }

        [Test]
        public void ManyItems_ComeOutSorted()
        {
            var h = new MinHeap(500);
            var rng = new System.Random(3);
            for (int i = 0; i < 500; i++) h.Push(i, (float)rng.NextDouble() * 1000f);
            float last = float.MinValue;
            int n = 0;
            while (h.TryPop(out _, out float p)) { Assert.GreaterOrEqual(p, last); last = p; n++; }
            Assert.AreEqual(500, n);
        }

        [Test]
        public void Empty_TryPopReturnsFalse()
        {
            var h = new MinHeap(4);
            Assert.IsFalse(h.TryPop(out _, out _));
            Assert.IsFalse(h.TryPeek(out _, out _));
        }

        [Test]
        public void PoppedItem_CanBePushedAgain()
        {
            var h = new MinHeap(4);
            h.Push(2, 3f);
            h.TryPop(out _, out _);
            Assert.IsFalse(h.Contains(2));
            h.Push(2, 1f);
            Assert.IsTrue(h.TryPop(out int x, out float p));
            Assert.AreEqual(2, x);
            Assert.AreEqual(1f, p);
        }
    }
}
