using NUnit.Framework;
using TSim.Collections;

namespace TSim.Tests
{
    public class EventSchedulerTests
    {
        [Test]
        public void Bos_HicOlayVermez()
        {
            var s = new EventScheduler<string>(3);
            Assert.AreEqual(0, s.Count);
            Assert.IsFalse(s.TryPopDue(100f, out _));
            Assert.IsFalse(s.TryPeekTime(out _));
        }

        [Test]
        public void EnErkenOnceCikar_ZamaniGelmeyenBekler()
        {
            var s = new EventScheduler<string>(3);
            s.Schedule("A", 10f);
            s.Schedule("B", 5f);
            s.Schedule("C", 7f);
            Assert.IsTrue(s.TryPopDue(6f, out string x));
            Assert.AreEqual("B", x);
            Assert.IsFalse(s.TryPopDue(6f, out _));          // 7 > 6: henüz değil
            Assert.IsTrue(s.TryPeekTime(out float t));
            Assert.AreEqual(7f, t);
        }

        [Test]
        public void Dolunca_Reddeder_CikincaYuvaYenidenKullanilir()
        {
            var s = new EventScheduler<string>(3);
            Assert.IsTrue(s.Schedule("A", 10f));
            Assert.IsTrue(s.Schedule("B", 5f));
            Assert.IsTrue(s.Schedule("C", 7f));
            Assert.IsFalse(s.Schedule("X", 1f));              // yer yok
            s.TryPopDue(6f, out _);                            // B çıktı, yuvası boşaldı
            Assert.IsTrue(s.Schedule("D", 9f));                // tablodaki örnek
            Assert.AreEqual(3, s.Count);
            string[] order = new string[3];
            for (int i = 0; i < 3; i++) s.TryPopDue(100f, out order[i]);
            Assert.AreEqual(new[] { "C", "D", "A" }, order);
        }

        [Test]
        public void AyniAnda_HepsiCikar()
        {
            var s = new EventScheduler<int>(8);
            for (int i = 0; i < 5; i++) s.Schedule(i, 3f);
            int n = 0;
            while (s.TryPopDue(3f, out _)) n++;
            Assert.AreEqual(5, n);
        }
    }
}
