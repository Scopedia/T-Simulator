using NUnit.Framework;
using TSim.Simulation;

namespace TSim.Tests
{
    public class RouteFollowerTests
    {
        // Arti seklinde kavsak. Tren hat 0'da guneyden kuzeye (+z) gidiyor:
        //
        //                 (2) kuzey
        //                  |  hat 1
        //  (3) bati --hat 2-- (1) --hat 3-- (4) dogu
        //                  |  hat 0
        //                 (0) guney
        //
        // Kuzeye bakan biri icin bati (-x) sol, dogu (+x) sag.
        private static RailNetwork Cross(bool westUsable = true)
        {
            var net = new RailNetwork(5, 4);
            net.SetEdge(0, 0, 1, new Polyline2D(new float[] { 0f, 0f, 0f, 1000f }), 20f, true);
            net.SetEdge(1, 1, 2, new Polyline2D(new float[] { 0f, 1000f, 0f, 2000f }), 20f, true);
            net.SetEdge(2, 1, 3, new Polyline2D(new float[] { 0f, 1000f, -1000f, 1000f }), 20f, westUsable);
            net.SetEdge(3, 1, 4, new Polyline2D(new float[] { 0f, 1000f, 1000f, 1000f }), 20f, true);
            return net;
        }

        private static RouteFollower StartSouth(RailNetwork net) =>
            new RouteFollower(net, 0, 900f, true, 30f, 2f, 3f, 0.1f);

        private static void DriveForward(RouteFollower f, float seconds)
        {
            for (float t = 0f; t < seconds; t += 0.05f) f.Drive(true, false, 0.05f);
        }

        [Test]
        public void StopOnCurve_ThenReverse_BacksOntoOldLine()
        {
            var f = new RouteFollower(Cross(), 0, 960f, true, 30f, 2f, 3f, 0.1f);   // virajın hemen önü
            f.ToggleChoice(1);                                                     // sağa (doğu)
            for (int i = 0; i < 200 && !f.OnCurve; i++) f.Drive(true, false, 0.05f);
            Assert.IsTrue(f.OnCurve, "viraja girmeli");
            for (int i = 0; i < 600; i++) f.Drive(false, true, 0.05f);             // dur, geri git
            Assert.IsFalse(f.OnCurve, "virajdan geri çıkmalı");
            Assert.AreEqual(0, f.Edge);                                            // eski hat
            Assert.AreEqual(0, f.NodeAhead);                                       // güneye gidiyor
        }

        [Test]
        public void SharpCurve_HasLowSafeSpeed_AndIsAnnounced()
        {
            var f = new RouteFollower(Cross(), 0, 700f, true, 30f, 2f, 3f, 0.1f);
            f.ToggleChoice(1);                                                     // sağa: 90 derece
            for (int i = 0; i < 40; i++) f.Drive(false, false, 0.05f);
            float ahead = f.UpcomingSafeSpeed(400f, out float dist);               // makas 300 m önde
            Assert.Less(ahead, 15f);                                               // ~10 m/s (37 km/s)
            Assert.Greater(dist, 0f);
            for (int i = 0; i < 2000 && !f.OnCurve; i++) f.Drive(true, false, 0.05f);
            Assert.IsTrue(f.OnCurve);
            Assert.AreEqual(ahead, f.CurveSafeSpeed, 1.5f);                        // tahmin ≈ gerçek viraj
            Assert.AreEqual(RouteFollower.SafeSpeed(35f), f.CurveSafeSpeed, 1.5f); // r ≈ 35 m: √(3·35)
        }

        [Test]
        public void Straight_HasNoCurveWarning()
        {
            var f = new RouteFollower(Cross(), 0, 700f, true, 30f, 2f, 3f, 0.1f);  // seçim yok: düz devam
            Assert.IsTrue(float.IsPositiveInfinity(f.UpcomingSafeSpeed(400f, out _)));
        }

        [Test]
        public void NoChoice_GoesStraight()
        {
            var f = StartSouth(Cross());
            DriveForward(f, 20f);
            Assert.AreEqual(1, f.Edge);
        }

        [Test]
        public void LeftChoice_TakesLeftLine()
        {
            var f = StartSouth(Cross());
            f.ToggleChoice(-1);
            DriveForward(f, 20f);
            Assert.AreEqual(2, f.Edge);
            Assert.AreEqual(0, f.Choice);           // makas gecilince secim sifirlanir
        }

        [Test]
        public void RightChoice_TakesRightLine()
        {
            var f = StartSouth(Cross());
            f.ToggleChoice(1);
            DriveForward(f, 20f);
            Assert.AreEqual(3, f.Edge);
        }

        [Test]
        public void GpsPreferredEdge_IsFollowedWithoutChoice()
        {
            var f = StartSouth(Cross());
            f.PreferredEdge = 3;                    // GPS: saga
            DriveForward(f, 20f);
            Assert.AreEqual(3, f.Edge);
        }

        [Test]
        public void PlayerChoice_OverridesGps()
        {
            var f = StartSouth(Cross());
            f.PreferredEdge = 3;                    // GPS saga diyor
            f.ToggleChoice(-1);                     // oyuncu sola
            DriveForward(f, 20f);
            Assert.AreEqual(2, f.Edge);
        }

        [Test]
        public void UnusableLine_IsNeverChosen()
        {
            var f = StartSouth(Cross(westUsable: false));
            f.ToggleChoice(-1);
            DriveForward(f, 20f);
            Assert.AreNotEqual(2, f.Edge);
        }

        [Test]
        public void Turn_HasNoJumps()
        {
            var f = StartSouth(Cross());
            f.ToggleChoice(1);
            f.GetBodyPose(out float px, out float pz, out _, out _);
            for (int i = 0; i < 400; i++)
            {
                f.Drive(true, false, 0.05f);
                f.GetBodyPose(out float x, out float z, out _, out _);
                float step = (float)System.Math.Sqrt((x - px) * (x - px) + (z - pz) * (z - pz));
                Assert.Less(step, 20f * 0.05f + 0.5f);   // en fazla hiz * dt (+ kucuk pay)
                px = x; pz = z;
            }
        }

        [Test]
        public void DeadEnd_Stops()
        {
            var net = new RailNetwork(2, 1);
            net.SetEdge(0, 0, 1, new Polyline2D(new float[] { 0f, 0f, 0f, 200f }), 20f, true);
            var f = new RouteFollower(net, 0, 100f, true, 30f, 2f, 3f, 0.1f);
            DriveForward(f, 30f);
            Assert.AreEqual(0f, f.Speed);
        }

        [Test]
        public void BackwardKey_BrakesThenReverses()
        {
            var f = StartSouth(Cross());
            DriveForward(f, 2f);
            Assert.Greater(f.Speed, 0f);
            for (int i = 0; i < 200; i++) f.Drive(false, true, 0.05f);   // once fren, sonra geri
            Assert.IsFalse(f.NoseFirst);
            Assert.Greater(f.Speed, 0f);
        }

        [Test]
        public void LocomotiveLimit_CapsLineSpeed()
        {
            var f = new RouteFollower(Cross(), 0, 0f, true, 10f, 2f, 3f, 0.1f);   // lokomotif 10 m/s
            DriveForward(f, 15f);
            Assert.LessOrEqual(f.Speed, 10f + 0.001f);
        }

        [Test]
        public void Drive_AllocatesNothing()
        {
            var f = StartSouth(Cross());
            f.ToggleChoice(1);
            DriveForward(f, 1f);                                     // isinma (ilk cagrilar)
            long before = System.GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 400; i++)                            // viraj dahil
            {
                f.Drive(true, false, 0.05f);
                f.GetBodyPose(out _, out _, out _, out _);
            }
            long after = System.GC.GetAllocatedBytesForCurrentThread();
            Assert.AreEqual(0, after - before, "Drive bellek ayirdi (sifir GC kurali)");
        }
    }
}
