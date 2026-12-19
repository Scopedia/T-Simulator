using NUnit.Framework;
using TSim.Simulation;

namespace TSim.Tests
{
    public class GpsTests
    {
        // 0 ---e0---> 1 ---e1---> 2      e2: 1'den geriye sola keskin ayrılan hat (V makas) -> 3
        private static RailNetwork VNet()
        {
            var net = new RailNetwork(4, 3);
            net.SetEdge(0, 0, 1, new Polyline2D(new[] { 0f, 0f, 200f, 0f }), 20f, true);
            net.SetEdge(1, 1, 2, new Polyline2D(new[] { 200f, 0f, 400f, 0f }), 20f, true);
            net.SetEdge(2, 1, 3, new Polyline2D(new[] { 200f, 0f, 0f, 80f }), 20f, true);
            net.BuildTurns(RouteFollower.MaxTurnAngle);
            return net;
        }

        [Test]
        public void Turns_VJunctionIsNotEnterable()
        {
            var net = VNet();
            int arc = RailNetwork.Arc(0, true);                // e0, 1'e doğru
            bool toE1 = false, toE2 = false;
            for (int i = 0; i < net.TurnCount(arc); i++)
            {
                int to = RailNetwork.ArcEdge(net.Turn(arc, i));
                if (to == 1) toE1 = true;
                if (to == 2) toE2 = true;
            }
            Assert.IsTrue(toE1, "düz devam edilebilmeli");
            Assert.IsFalse(toE2, "V makasa girilememeli");
        }

        [Test]
        public void ArcPath_UsesReverseManeuverThroughV()
        {
            var net = VNet();
            var planner = new RoutePlanner(net.Graph);
            var arcs = new int[net.ArcCount * 2];
            Assert.IsTrue(planner.ShortestArcPath(net, RailNetwork.Arc(0, true), 50f, 3, arcs, out int n, out float len, 800f));
            Assert.AreEqual(3, n);
            Assert.AreEqual(RailNetwork.Arc(1, true), arcs[0]);  // makası geç
            Assert.AreEqual(RailNetwork.Arc(1, false), arcs[1]); // dur, geri gel
            Assert.AreEqual(RailNetwork.Arc(2, true), arcs[2]);  // V hattına gir
            Assert.Greater(len, 800f);                           // geri manevra bedeli dahil
        }

        [Test]
        public void ArcPath_TurnBackNow_WhenGoalIsBehind()
        {
            var net = VNet();
            var planner = new RoutePlanner(net.Graph);
            var arcs = new int[net.ArcCount * 2];
            int start = RailNetwork.Arc(1, true);                // 2'ye doğru gidiyoruz, hedef 0 arkada
            Assert.IsTrue(planner.ShortestArcPath(net, start, 100f, 0, arcs, out int n, out float len, 800f));
            Assert.AreEqual(800f + 100f + 200f, len, 1f);        // bedel + arkadaki 100 m + e0 (200 m)
            Assert.AreEqual(2, n);                               // geri dön, sonra e0'dan 0'a
            Assert.AreEqual(RailNetwork.Reverse(start), arcs[0]); // ilk adım: geri dön
        }

        [Test]
        public void ArcPath_StraightNeedsNoReverse()
        {
            var net = VNet();
            var planner = new RoutePlanner(net.Graph);
            var arcs = new int[net.ArcCount * 2];
            Assert.IsTrue(planner.ShortestArcPath(net, RailNetwork.Arc(0, true), 50f, 2, arcs, out int n, out float len, 800f));
            Assert.AreEqual(1, n);
            Assert.AreEqual(RailNetwork.Arc(1, true), arcs[0]);
            Assert.AreEqual(250f, len, 1f);
        }
    
        [Test]
        public void ArcPath_ShuntsPastSwitch_InsteadOfDrivingWholeLine()
        {
            // Uzun hat: e1 3 km. V koluna geçmek için 3 km gidip dönmek yerine makası geçip geri gelmeli.
            var net = new RailNetwork(4, 3);
            net.SetEdge(0, 0, 1, new Polyline2D(new[] { 0f, 0f, 200f, 0f }), 20f, true);
            net.SetEdge(1, 1, 2, new Polyline2D(new[] { 200f, 0f, 3200f, 0f }), 20f, true);
            net.SetEdge(2, 1, 3, new Polyline2D(new[] { 200f, 0f, 0f, 80f }), 20f, true);
            net.BuildTurns(RouteFollower.MaxTurnAngle);
            var planner = new RoutePlanner(net.Graph);
            var arcs = new int[net.ArcCount * 2];
            Assert.IsTrue(planner.ShortestArcPath(net, RailNetwork.Arc(0, true), 50f, 3, arcs, out int n, out float len, 800f, 300f));
            Assert.AreEqual(3, n);
            Assert.AreEqual(RailNetwork.Arc(1, true), arcs[0]);
            Assert.AreEqual(RailNetwork.Arc(1, false), arcs[1]);
            Assert.AreEqual(RailNetwork.Arc(2, true), arcs[2]);
            Assert.Less(len, 2000f);                             // 50 + 800 + 300 + e2 (~215 m)
        }
    }
}
