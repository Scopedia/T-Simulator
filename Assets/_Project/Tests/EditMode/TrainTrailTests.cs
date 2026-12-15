using NUnit.Framework;
using TSim.Simulation;

namespace TSim.Tests
{
    public class TrainTrailTests
    {
        // Lokomotifi x ekseninde 0'dan 'to' metreye, kare kare surer.
        private static TrainTrail DriveStraight(float to, float step = 0.7f, int capacity = 4096)
        {
            var trail = new TrainTrail(capacity, 1f);
            trail.Reset(0f, 0f, 0f);
            for (float s = step; s <= to; s += step) trail.PushFront(s, s, 0f);
            trail.PushFront(to, to, 0f);
            return trail;
        }

        [Test]
        public void Sample_BehindLoco_IsOnPath()
        {
            var trail = DriveStraight(100f);
            Assert.IsTrue(trail.Sample(60.5f, out float x, out float z));
            Assert.AreEqual(60.5f, x, 1e-3f);
            Assert.AreEqual(0f, z, 1e-3f);
        }

        [Test]
        public void Sample_BetweenLastMarkAndHead()
        {
            var trail = DriveStraight(10.4f);
            Assert.IsTrue(trail.Sample(10.2f, out float x, out _));
            Assert.AreEqual(10.2f, x, 1e-3f);
        }

        [Test]
        public void Sample_OutsideTrail_ClampsAndReturnsFalse()
        {
            var trail = DriveStraight(50f);
            Assert.IsFalse(trail.Sample(-20f, out float x, out _));
            Assert.AreEqual(0f, x, 1e-3f);                     // en eski noktaya yapisir
        }

        [Test]
        public void Reverse_ThenNewPath_OverwritesAhead()
        {
            var trail = DriveStraight(100f);
            // 30 m geri (ayni yol)...
            for (float s = 99f; s >= 70f; s -= 1f) trail.PushFront(s, s, 0f);
            // ...sonra baska bir hatta (z yukari) ileri: 70'ten sonrasi artik yeni yol
            for (float s = 71f; s <= 90f; s += 1f) trail.PushFront(s, 70f, s - 70f);
            Assert.IsTrue(trail.Sample(80f, out float x, out float z));
            Assert.AreEqual(70f, x, 1e-3f);
            Assert.AreEqual(10f, z, 1e-3f);
            Assert.IsTrue(trail.Sample(50f, out x, out _));    // eski kisim duruyor
            Assert.AreEqual(50f, x, 1e-3f);
        }

        [Test]
        public void PushBack_ExtendsOldEnd()
        {
            var trail = new TrainTrail(64, 1f);
            trail.Reset(0f, 0f, 0f);
            for (int i = 1; i <= 10; i++) Assert.IsTrue(trail.PushBack(-i, 0f));
            Assert.AreEqual(-10f, trail.MinOdo, 1e-4f);
            Assert.IsTrue(trail.Sample(-4.5f, out float x, out _));
            Assert.AreEqual(-4.5f, x, 1e-3f);
        }

        [Test]
        public void RingBuffer_KeepsOnlyNewest()
        {
            var trail = DriveStraight(300f, 1f, 64);           // 64 nokta yer var, 300 m gidildi
            Assert.IsTrue(trail.Wrapped);
            Assert.IsTrue(trail.Sample(260f, out float x, out _));
            Assert.AreEqual(260f, x, 1e-3f);
            Assert.IsFalse(trail.Sample(100f, out _, out _));  // cok eski: silindi
            Assert.IsFalse(trail.PushBack(0f, 0f));            // dolu tamponda geriye yer yok
        }

        // A(0) ---hat0--- B(1) ---hat1--- C(2), hepsi x ekseninde; 1'den ayrica kuzeye hat2.
        private static RailNetwork Net()
        {
            var net = new RailNetwork(4, 3);
            net.SetEdge(0, 0, 1, new Polyline2D(new[] { 0f, 0f, 100f, 0f }), 20f, true);
            net.SetEdge(1, 1, 2, new Polyline2D(new[] { 100f, 0f, 200f, 0f }), 20f, true);
            net.SetEdge(2, 1, 3, new Polyline2D(new[] { 100f, 0f, 110f, 100f }), 20f, true);
            return net;
        }

        [Test]
        public void Extender_CrossesNodeOnStraightestLine()
        {
            var ext = new TrailExtender(Net(), 0, 90f, true);  // hat 0, B'ye dogru
            float x = 0f, z = 0f;
            for (int i = 0; i < 30; i++) ext.Step(1f, out x, out z);
            Assert.AreEqual(120f, x, 0.01f);                   // kuzeye sapmadi, duz hat 1'e gecti
            Assert.AreEqual(0f, z, 0.01f);
        }

        [Test]
        public void Extender_DeadEnd_GoesStraight()
        {
            var ext = new TrailExtender(Net(), 0, 10f, false); // A'ya dogru; A cikmaz
            float x = 0f;
            for (int i = 0; i < 20; i++) ext.Step(1f, out x, out _);
            Assert.AreEqual(-10f, x, 0.01f);
        }
    }
}
