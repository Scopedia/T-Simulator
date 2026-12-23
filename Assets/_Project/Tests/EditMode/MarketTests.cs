using System;
using NUnit.Framework;
using TSim.Simulation;

namespace TSim.Tests
{
    public class MarketTests
    {
        // Düz bir hat: 0 (maden) -- 1 (sehir) -- 2 (liman) -- 3 (sehir), her aralık 10 km.
        private static readonly string[] Types = { "maden", "sehir", "liman", "sehir" };
        private static readonly string[] Names = { "Ocak", "Merkez", "Liman", "Kuzey" };

        private static RoutePlanner Planner()
        {
            var net = new RailNetwork(4, 3);
            for (int e = 0; e < 3; e++)
                net.SetEdge(e, e, e + 1, new Polyline2D(new[] { e * 10000f, 0f, (e + 1) * 10000f, 0f }), 20f, true);
            return new RoutePlanner(net.Graph);
        }

        private static CargoInfo[] Cargos() => new[]
        {
            new CargoInfo { Name = "Komur", WagonKind = 1, TonsPerWagon = 60f, PayPerKm = 4f,
                            ProducedAt = new[] { "maden" }, AcceptedAt = new[] { "liman", "sehir" } },
            new CargoInfo { Name = "Konteyner", WagonKind = 2, TonsPerWagon = 30f, PayPerKm = 6f,
                            ProducedAt = new[] { "liman" }, AcceptedAt = new[] { "sehir" } },
        };

        private static MarketBoard Board(int perStation = 6)
        {
            var b = new MarketBoard(64);
            b.Generate(new Random(3), Types, Names, Cargos(), Planner(), perStation, 12);
            return b;
        }

        [Test]
        public void Generate_JobsGoFromProducerToAcceptor()
        {
            var b = Board();
            Assert.Greater(b.Count, 0);
            var cargos = Cargos();
            for (int i = 0; i < b.Count; i++)
            {
                var j = b[i];
                Assert.IsTrue(cargos[j.Cargo].Produces(Types[j.From]));
                Assert.IsTrue(cargos[j.Cargo].Accepts(Types[j.To]));
                Assert.Greater(j.Km, 0f);
                Assert.Greater(j.Pay, 0);
            }
        }

        [Test]
        public void SortBy_Pay_IsDescending()
        {
            var b = Board();
            b.SortBy(MarketBoard.Column.Pay);
            for (int i = 1; i < b.Count; i++) Assert.GreaterOrEqual(b[i - 1].Pay, b[i].Pay);
        }

        [Test]
        public void SortBy_IsStable_MultiColumn()
        {
            var b = Board();
            b.SortBy(MarketBoard.Column.Pay);
            b.SortBy(MarketBoard.Column.To);                        // varışa göre; aynı varışta ücret sırası kalmalı
            for (int i = 1; i < b.Count; i++)
                if (b[i - 1].To == b[i].To) Assert.GreaterOrEqual(b[i - 1].Pay, b[i].Pay);
        }

        [Test]
        public void TopByPay_ReturnsHighestFirst()
        {
            var b = Board();
            var top = new Job[5];
            int n = b.TopByPay(5, top);
            Assert.AreEqual(Math.Min(5, b.Count), n);
            b.SortBy(MarketBoard.Column.Pay);
            for (int i = 0; i < n; i++) Assert.AreEqual(b[i].Pay, top[i].Pay);   // tam sıralamayla aynı ilk 5
        }

        [Test]
        public void AutoLoad_FitsCapacity_BestRatioFirst()
        {
            var b = Board(10);
            var picked = new Job[16];
            int n = b.AutoLoad(0, 4, picked);                    // madenden, en fazla 4 vagon
            int wagons = 0;
            for (int i = 0; i < n; i++)
            {
                Assert.AreEqual(0, picked[i].From);
                wagons += picked[i].Wagons;
                if (i > 0) Assert.GreaterOrEqual(picked[i - 1].PayPerTon, picked[i].PayPerTon);
            }
            Assert.LessOrEqual(wagons, 4);
            Assert.Greater(n, 0);
        }

        [Test]
        public void AutoLoad_SkipsCargoWithoutLicense()
        {
            var b = Board(10);
            var picked = new Job[16];
            Assert.AreEqual(0, b.AutoLoad(0, 12, picked, new[] { false, true }));   // kömür ruhsatı yok: madenden iş yok
            Assert.Greater(b.AutoLoad(0, 12, picked, new[] { true, true }), 0);
        }

        [Test]
        public void DeliveryLog_StaysSortedByPay()
        {
            var log = new DeliveryLog(8);
            foreach (var pay in new[] { 300, 900, 100, 500, 900, 200 }) log.Add(new DeliveryLog.Entry { Pay = pay });
            for (int i = 1; i < log.Count; i++) Assert.GreaterOrEqual(log[i - 1].Pay, log[i].Pay);
            Assert.AreEqual(2900, log.Total);
        }

        [Test]
        public void Leaderboard_SortsTenThousand_AndRanksPlayer()
        {
            var lb = new Leaderboard(10000, 1);
            int rank = lb.Update(60000);                         // herkesten fazla
            Assert.AreEqual(1, rank);
            for (int i = 1; i < lb.Count; i++) Assert.GreaterOrEqual(lb[i - 1].Score, lb[i].Score);
            Assert.AreEqual(lb.Count, lb.Update(-1));            // herkesten az: sonuncu
        }
    }
}
