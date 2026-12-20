using NUnit.Framework;
using TSim.Simulation;

namespace TSim.Tests
{
    public class TrainChainTests
    {
        // Lokomotif 20 m, bosluk 1 m, en fazla 6 vagon; iki tur (0: yolcu 15 m, 1: komur 10 m), her turden 4 vagon.
        private static TrainChain Chain()
        {
            var c = new TrainChain(20f, 1f, 6, 2);
            for (int i = 0; i < 4; i++) c.AddToYard(i, 0, 15f);
            for (int i = 0; i < 4; i++) c.AddToYard(10 + i, 1, 10f);
            return c;
        }

        [Test]
        public void Attach_AddsWagonsBehindLoco()
        {
            var c = Chain();
            Assert.AreEqual(3, c.Attach(0, 3));
            Assert.AreEqual(3, c.WagonCount);
            Assert.AreEqual(0, c.KindAt(0));
            Assert.AreEqual(0, c.KindAt(2));
        }

        [Test]
        public void Attach_RespectsMaxAndYard()
        {
            var c = Chain();
            Assert.AreEqual(4, c.Attach(0, 10));               // havuzda sadece 4 yolcu var
            Assert.AreEqual(2, c.Attach(1, 10));               // en fazla 6 vagon
            Assert.AreEqual(0, c.Attach(1, 1));
            Assert.AreEqual(6, c.WagonCount);
        }

        [Test]
        public void DetachLast_ReturnsWagonToYard()
        {
            var c = Chain();
            c.Attach(0, 2);
            c.Attach(1, 1);
            Assert.AreEqual(1, c.DetachLast());
            Assert.AreEqual(2, c.WagonCount);
            Assert.AreEqual(0, c.KindAt(1));
            Assert.AreEqual(4, c.Attach(1, 10));               // birakilan komur vagonu havuza dondu
        }

        [Test]
        public void DetachAll_LeavesOnlyLoco()
        {
            var c = Chain();
            c.Attach(0, 3);
            Assert.AreEqual(3, c.DetachAll());
            Assert.AreEqual(0, c.WagonCount);
            Assert.AreEqual(0, c.DetachAll());
            Assert.AreEqual(4, c.Attach(0, 4));                // hepsi havuzda
        }

        [Test]
        public void ReverseWagons_FlipsOrder()
        {
            var c = Chain();
            c.Attach(0, 1);                                    // id 3 (yigin: son giren ilk cikar)
            c.Attach(1, 2);                                    // id 13, 12
            int first = c.IdAt(0), last = c.IdAt(2);
            Assert.IsTrue(c.ReverseWagons());
            Assert.AreEqual(last, c.IdAt(0));
            Assert.AreEqual(first, c.IdAt(2));
            Assert.AreEqual(3, c.WagonCount);
        }

        [Test]
        public void Layout_PlacesWagonsBackToBack()
        {
            var c = Chain();
            c.Attach(0, 1);                                    // 15 m
            c.Attach(1, 1);                                    // 10 m
            var ids = new int[8];
            var centers = new float[8];
            var lengths = new float[8];
            Assert.AreEqual(2, c.Layout(100f, ids, centers, lengths));
            // lokomotif 90..110; bosluk 1; yolcu 74..89 (orta 81.5); bosluk 1; komur 63..73 (orta 68)
            Assert.AreEqual(81.5f, centers[0], 1e-4f);
            Assert.AreEqual(68f, centers[1], 1e-4f);
            Assert.AreEqual(20f + 15f + 10f + 3f, c.Length(), 1e-4f);
        }

        [Test]
        public void StationIndex_FindsNearestWithinRadius()
        {
            var s = new StationIndex(2);
            s.Set(0, 5, 0f, 0f);
            s.Set(1, 7, 100f, 0f);
            Assert.AreEqual(7, s.Nearest(90f, 0f, 50f));
            Assert.AreEqual(-1, s.Nearest(50f, 200f, 50f));
        }

        [Test]
        public void DeliverJob_RemovesOnlyThatJobFromAnywhere()
        {
            var c = Chain();
            c.Attach(0, 1, 7);                                 // iş 7
            c.Attach(1, 2, 9);                                 // iş 9 (ortada kalacak)
            c.Attach(0, 1, 7);                                 // yine iş 7
            Assert.AreEqual(2, c.CountJob(9));
            Assert.AreEqual(2, c.DeliverJob(9));
            Assert.AreEqual(2, c.WagonCount);
            Assert.AreEqual(0, c.CountJob(9));
            Assert.AreEqual(2, c.CountJob(7));
        }

        [Test]
        public void AutoArrange_SortsBySortKey_FarthestFirst()
        {
            var c = Chain();
            c.Attach(0, 3);
            float[] keys = { 5f, 40f, 12f };
            int i = 0;
            for (var n = c.FirstWagon; n != null; n = n.Next) n.Value.SortKey = keys[i++];
            Assert.IsTrue(c.AutoArrange());
            float prev = float.MaxValue;
            for (var n = c.FirstWagon; n != null; n = n.Next)
            {
                Assert.LessOrEqual(n.Value.SortKey, prev);     // büyükten küçüğe: en yakın en arkada
                prev = n.Value.SortKey;
            }
            Assert.AreEqual(3, c.WagonCount);
        }

        // ------------------------------------------------------------ tender (buharlı)
        [Test]
        public void Tender_GoesRightBehindLoco_EvenWithWagons()
        {
            var c = Chain();
            c.Attach(0, 2);                                    // [Lok, Y, Y]
            Assert.IsTrue(c.AttachTender(99, 8f));             // [Lok, Tender, Y, Y]  (InsertAfter)
            Assert.AreEqual(99, c.IdAt(0));
            Assert.AreEqual(TrainChain.TenderKind, c.KindAt(0));
            Assert.AreEqual(2, c.WagonCount);                  // tender yük vagonu sayılmaz
            Assert.IsFalse(c.AttachTender(98, 8f));            // ikinci tender olmaz
        }

        [Test]
        public void Tender_StaysWhenAllWagonsDetached()
        {
            var c = Chain();
            c.AttachTender(99, 8f);
            c.Attach(1, 3);
            Assert.AreEqual(3, c.DetachAll());
            Assert.AreEqual(0, c.WagonCount);
            Assert.AreEqual(99, c.IdAt(0));
            Assert.AreEqual(0, c.DetachLast());                // tender bırakılmaz
        }

        [Test]
        public void Tender_StaysFirst_OnReverseAndArrange()
        {
            var c = Chain();
            c.AttachTender(99, 8f);
            c.Attach(0, 1);
            c.Attach(1, 1);                                    // [Lok, T, Y, K]
            Assert.IsTrue(c.ReverseWagons());                  // [Lok, T, K, Y]
            Assert.AreEqual(99, c.IdAt(0));
            Assert.AreEqual(1, c.KindAt(1));
            Assert.IsTrue(c.AutoArrange());
            Assert.AreEqual(99, c.IdAt(0));
        }

        [Test]
        public void Tender_Layout_IsDrawnBehindLoco()
        {
            var c = Chain();
            c.AttachTender(99, 8f);
            var ids = new int[8];
            var centers = new float[8];
            var lengths = new float[8];
            Assert.AreEqual(1, c.Layout(100f, ids, centers, lengths));
            Assert.AreEqual(99, ids[0]);
            Assert.AreEqual(100f - 10f - 1f - 4f, centers[0], 1e-3f);   // lok yarısı + boşluk + tender yarısı
        }

        [Test]
        public void DetachTender_RemovesIt()
        {
            var c = Chain();
            c.AttachTender(99, 8f);
            c.Attach(0, 1);
            c.DetachTender();
            Assert.IsFalse(c.HasTender);
            Assert.AreEqual(0, c.KindAt(0));
            Assert.AreEqual(1, c.WagonCount);
        }

        [Test]
        public void Capacity_CanGrow()
        {
            var c = Chain();                                   // en fazla 6
            c.Attach(0, 4);
            Assert.AreEqual(2, c.Attach(1, 4));
            c.MaxWagons = 8;                                   // kapasite geliştirmesi
            Assert.AreEqual(2, c.Attach(1, 4));
            Assert.AreEqual(8, c.WagonCount);
        }
    }
}
