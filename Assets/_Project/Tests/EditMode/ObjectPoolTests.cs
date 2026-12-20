using NUnit.Framework;
using TSim.Collections;

namespace TSim.Tests
{
    public class ObjectPoolTests
    {
        private sealed class Engel { public bool Acik; }

        private static ObjectPool<Engel> Havuz() =>
            new ObjectPool<Engel>(() => new Engel(), e => e.Acik = true, e => e.Acik = false);

        [Test]
        public void Prewarm_BastaYaratir_HepsiKapali()
        {
            var p = Havuz();
            p.Prewarm(2);
            Assert.AreEqual(2, p.FreeCount);
            Assert.AreEqual(2, p.CreatedCount);
        }

        [Test]
        public void Get_YigindanAlir_YeniYaratmaz()
        {
            var p = Havuz();
            p.Prewarm(2);
            var a = p.Get();
            Assert.IsTrue(a.Acik);                  // onGet çalıştı
            Assert.AreEqual(1, p.FreeCount);
            Assert.AreEqual(2, p.CreatedCount);     // new yok
        }

        [Test]
        public void YiginBosken_Get_YeniYaratir()
        {
            var p = Havuz();
            p.Get();
            Assert.AreEqual(1, p.CreatedCount);
            Assert.AreEqual(0, p.FreeCount);
        }

        [Test]
        public void Release_SonraGet_AyniNesneyiVerir()
        {
            var p = Havuz();
            var a = p.Get();
            p.Release(a);
            Assert.IsFalse(a.Acik);                 // onRelease çalıştı
            var b = p.Get();
            Assert.AreSame(a, b);                   // yeniden kullanıldı
            Assert.AreEqual(1, p.CreatedCount);
        }

        [Test]
        public void TablodakiOrnek()
        {
            var p = Havuz();
            p.Prewarm(2);
            var a = p.Get(); p.Get(); p.Get();      // üçüncüsü yeni
            Assert.AreEqual(3, p.CreatedCount);
            p.Release(a);
            Assert.AreSame(a, p.Get());
            Assert.AreEqual(0, p.FreeCount);
            Assert.AreEqual(3, p.CreatedCount);
        }

        [Test]
        public void YaraticiYoksa_Hata()
        {
            Assert.Throws<System.ArgumentNullException>(() => new ObjectPool<Engel>(null));
        }
    }
}
