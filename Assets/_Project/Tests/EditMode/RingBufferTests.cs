using NUnit.Framework;
using TSim.Collections;

namespace TSim.Tests
{
    public class RingBufferTests
    {
        [Test]
        public void Yeni_Bos()
        {
            var r = new RingBuffer<int>(3);
            Assert.AreEqual(0, r.Count);
            Assert.AreEqual(3, r.Capacity);
            Assert.IsFalse(r.TryPopNewest(out _));
        }

        [Test]
        public void EnYeniOnceCikar()
        {
            var r = new RingBuffer<string>(3);
            r.Push("A");
            r.Push("B");
            Assert.IsTrue(r.TryPopNewest(out string x));
            Assert.AreEqual("B", x);                 // geri sarma: en son kayıt önce
            Assert.AreEqual(1, r.Count);
        }

        [Test]
        public void Dolunca_EnEskiyiEzer()
        {
            var r = new RingBuffer<string>(3);
            r.Push("A"); r.Push("B"); r.Push("C"); r.Push("D");   // A ezildi
            Assert.AreEqual(3, r.Count);
            r.TryPopNewest(out string a);
            r.TryPopNewest(out string b);
            r.TryPopNewest(out string c);
            Assert.AreEqual("D", a);
            Assert.AreEqual("C", b);
            Assert.AreEqual("B", c);
            Assert.IsFalse(r.TryPopNewest(out _));
        }

        [Test]
        public void CokTurSarar_SonKapasiteKadariKalir()
        {
            var r = new RingBuffer<int>(100);
            for (int i = 0; i < 1050; i++) r.Push(i);          // 10,5 tur
            Assert.AreEqual(100, r.Count);
            r.TryPopNewest(out int newest);
            Assert.AreEqual(1049, newest);
            int last = -1;
            while (r.TryPopNewest(out int v)) last = v;
            Assert.AreEqual(950, last);                        // en eski kalan
        }

        [Test]
        public void PopSonrasiPush_DogruYereYazar()
        {
            var r = new RingBuffer<int>(3);
            r.Push(1); r.Push(2); r.Push(3); r.Push(4);        // [4,2,3], en eski 2
            r.TryPopNewest(out _);                             // 4 çıktı
            r.Push(5);                                         // 4'ün yerine
            r.TryPopNewest(out int x);
            Assert.AreEqual(5, x);
            r.TryPopNewest(out int y);
            Assert.AreEqual(3, y);
        }

        [Test]
        public void Clear_HepsiniSiler()
        {
            var r = new RingBuffer<int>(4);
            r.Push(1); r.Push(2);
            r.Clear();
            Assert.AreEqual(0, r.Count);
            r.Push(9);
            r.TryPopNewest(out int x);
            Assert.AreEqual(9, x);
        }
    }
}
