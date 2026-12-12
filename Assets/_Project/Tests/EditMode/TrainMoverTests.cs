using NUnit.Framework;
using TSim.Simulation;

namespace TSim.Tests
{
    public class TrainMoverTests
    {
        // 1000 m duz ray; azami hiz 20 m/s, hizlanma 1, fren 2, surtunme 0.1
        private static TrainMover NewTrain() =>
            new TrainMover(new Polyline2D(new float[] { 0f, 0f, 0f, 1000f }), 20f, 1f, 2f, 0.1f);

        [Test]
        public void Throttle_IncreasesSpeed()
        {
            var t = NewTrain();
            t.Tick(1f, 0f, 1f);
            Assert.AreEqual(1f, t.Speed, 0.0001f);
            Assert.Greater(t.Distance, 0f);
        }

        [Test]
        public void Speed_NeverExceedsMax()
        {
            var t = NewTrain();
            for (int i = 0; i < 100; i++) t.Tick(1f, 0f, 0.5f);
            Assert.AreEqual(20f, t.Speed, 0.0001f);
        }

        [Test]
        public void Brake_StopsAndNeverGoesNegative()
        {
            var t = NewTrain();
            for (int i = 0; i < 5; i++) t.Tick(1f, 0f, 1f);    // 5 m/s
            for (int i = 0; i < 10; i++) t.Tick(0f, 1f, 1f);   // fren
            Assert.AreEqual(0f, t.Speed, 0.0001f);
        }

        [Test]
        public void Brake_WinsOverThrottle()
        {
            var t = NewTrain();
            t.Tick(1f, 1f, 1f);
            Assert.AreEqual(0f, t.Speed, 0.0001f);
        }

        [Test]
        public void StopsAtEndOfLine()
        {
            var t = NewTrain();
            for (int i = 0; i < 1000; i++) t.Tick(1f, 0f, 0.5f);
            Assert.AreEqual(1000f, t.Distance, 0.0001f);
            Assert.IsTrue(t.AtEnd);
        }
    
        [Test]
        public void Backward_DistanceDecreases()
        {
            var t = NewTrain();
            t.EnterLine(new Polyline2D(new float[] { 0f, 0f, 0f, 1000f }), false, 20f);   // B ucundan gir
            t.Tick(1f, 0f, 1f);
            Assert.AreEqual(999f, t.Distance, 0.0001f);
            t.GetPose(out _, out _, out _, out float dirZ);
            Assert.Less(dirZ, 0f);                       // yon ters: -z
        }

        [Test]
        public void Overshoot_CarriesIntoNextLine()
        {
            var t = NewTrain();
            for (int i = 0; i < 1000 && !t.AtEnd; i++) t.Tick(1f, 0f, 0.5f);
            float speed = t.Speed;
            Assert.Greater(speed, 0f);                   // ucta hiz sifirlanmaz
            t.EnterLine(new Polyline2D(new float[] { 0f, 1000f, 500f, 1000f }), true, 20f);
            Assert.Less(t.Distance, speed);              // yeni hatta, gecilen kadar ilerden baslar
            Assert.IsFalse(t.AtEnd);
        }

        [Test]
        public void Stop_HaltsAtDeadEnd()
        {
            var t = NewTrain();
            for (int i = 0; i < 1000 && !t.AtEnd; i++) t.Tick(1f, 0f, 0.5f);
            t.Stop();
            Assert.AreEqual(0f, t.Speed);
        }
    
        [Test]
        public void Reverse_OnlyWhenStopped()
        {
            var t = NewTrain();
            t.Tick(1f, 0f, 1f);                          // hareket halinde
            Assert.IsFalse(t.Reverse());
            Assert.IsTrue(t.Forward);
            for (int i = 0; i < 10; i++) t.Tick(0f, 1f, 1f);   // durdu
            Assert.IsTrue(t.Reverse());
            Assert.IsFalse(t.Forward);
        }
    }
}
