using NUnit.Framework;
using TSim.Collections;

namespace TSim.Tests
{
    public class RingQueueTests
    {
        [Test]
        public void YeniKuyruk_Bos()
        {
            var q = new RingQueue<int>();
            Assert.AreEqual(0, q.Count);
            Assert.IsFalse(q.TryDequeue(out _));
        }

        [Test]
        public void IlkGirenIlkCikar_FIFO()
        {
            var q = new RingQueue<string>();
            q.Enqueue("Ayse");
            q.Enqueue("Mehmet");
            q.Enqueue("Zeynep");

            q.TryDequeue(out string a);
            q.TryDequeue(out string b);

            Assert.AreEqual("Ayse", a);     // perona ilk gelen ilk biner
            Assert.AreEqual("Mehmet", b);
            Assert.AreEqual(1, q.Count);
        }

        [Test]
        public void Peek_CikarmadanBakar()
        {
            var q = new RingQueue<int>();
            q.Enqueue(7);

            Assert.IsTrue(q.TryPeek(out int x));
            Assert.AreEqual(7, x);
            Assert.AreEqual(1, q.Count);
        }

        [Test]
        public void Sarma_DizininSonundanBasaDoner()
        {
            var q = new RingQueue<int>(capacity: 3);
            q.Enqueue(1); q.Enqueue(2); q.Enqueue(3);   // [1 2 3]
            q.TryDequeue(out _);                        // [_ 2 3]  bas = 1
            q.Enqueue(4);                               // [4 2 3]  4 basa sardi

            int[] beklenen = { 2, 3, 4 };
            foreach (int b in beklenen)
            {
                q.TryDequeue(out int x);
                Assert.AreEqual(b, x);
            }
        }

        // Slayttaki test: once sar, sonra buyut; sira bozulmamali.
        [Test]
        public void SarmaVeBuyume_SiraKorunur()
        {
            var q = new RingQueue<int>(capacity: 4);
            q.Enqueue(1); q.Enqueue(2); q.Enqueue(3);
            q.TryDequeue(out _);
            q.TryDequeue(out _);
            for (int i = 4; i <= 7; i++) q.Enqueue(i); // sarar, sonra buyur

            int[] beklenen = { 3, 4, 5, 6, 7 };
            Assert.AreEqual(5, q.Count);
            foreach (int b in beklenen)
            {
                q.TryDequeue(out int x);
                Assert.AreEqual(b, x);
            }
            Assert.AreEqual(0, q.Count);
        }
    }
}
