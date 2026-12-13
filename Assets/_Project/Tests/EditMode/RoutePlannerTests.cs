using System.Diagnostics;
using NUnit.Framework;
using TSim.Simulation;

namespace TSim.Tests
{
    public class RoutePlannerTests
    {
        //        hat 0 (100)        hat 1 (100)
        //   0 ------------- 1 ------------- 2
        //    \                             /
        //     \--------- hat 2 (500) -----/
        //    hat 3 (50): 2 -- 3
        //
        // 0'dan 2'ye: en kisa 0-1-2 (200 m), en az durakli 0-2 (tek hat).
        private static RailGraph Sample()
        {
            var g = new RailGraph(5);                // dugum 4 hicbir yere bagli degil
            g.AddEdge(0, 0, 1, 100f);
            g.AddEdge(1, 1, 2, 100f);
            g.AddEdge(2, 0, 2, 500f);
            g.AddEdge(3, 2, 3, 50f);
            return g;
        }

        [Test]
        public void Dijkstra_FindsShortestByLength()
        {
            var p = new RoutePlanner(Sample());
            var route = new int[5];
            Assert.IsTrue(p.ShortestPath(0, 2, route, out int n, out float len));
            Assert.AreEqual(2, n);
            Assert.AreEqual(0, route[0]);
            Assert.AreEqual(1, route[1]);
            Assert.AreEqual(200f, len, 0.001f);
        }

        [Test]
        public void Bfs_FindsFewestStops()
        {
            var p = new RoutePlanner(Sample());
            var route = new int[5];
            Assert.IsTrue(p.FewestStops(0, 2, route, out int n));
            Assert.AreEqual(1, n);
            Assert.AreEqual(2, route[0]);
        }

        [Test]
        public void Dijkstra_SkipsUnusableAndExcludedLines()
        {
            var usable = new[] { true, false, true, true };       // hat 1 eski
            var p = new RoutePlanner(Sample(), usable);
            var route = new int[5];
            Assert.IsTrue(p.ShortestPath(0, 3, route, out int n, out float len));
            Assert.AreEqual(2, route[0]);                           // mecburen uzun hat
            Assert.AreEqual(550f, len, 0.001f);

            Assert.IsFalse(p.ShortestPath(0, 3, route, out _, out _, excludedEdge: 2));
        }

        [Test]
        public void Unreachable_ReturnsFalse()
        {
            var p = new RoutePlanner(Sample());
            Assert.IsFalse(p.ShortestPath(0, 4, new int[5], out _, out _));
            Assert.IsFalse(p.FewestStops(0, 4, new int[5], out _));
        }

        // Sunum sayfa 18: 200 istasyon, 600 hatlik haritada rota aramasi 1 ms'nin altinda.
        [Test]
        public void Dijkstra_IsFastOnBigMap()
        {
            const int nodes = 200, edges = 600;
            var g = new RailGraph(nodes);
            var rng = new System.Random(5);
            for (int e = 0; e < edges; e++)
            {
                int a = e < nodes - 1 ? e : rng.Next(nodes);          // once bagli bir zincir, sonra rastgele
                int b = e < nodes - 1 ? e + 1 : rng.Next(nodes);
                g.AddEdge(e, a, b, 10f + (float)rng.NextDouble() * 990f);
            }
            var p = new RoutePlanner(g);
            var route = new int[nodes];
            p.ShortestPath(0, nodes - 1, route, out _, out _);       // isinma

            var sw = Stopwatch.StartNew();
            const int runs = 200;
            for (int i = 0; i < runs; i++) p.ShortestPath(rng.Next(nodes), rng.Next(nodes), route, out _, out _);
            sw.Stop();
            double msPerSearch = sw.Elapsed.TotalMilliseconds / runs;
            Assert.Less(msPerSearch, 1.0, $"Bir arama {msPerSearch:0.000} ms surdu");
        }

        [Test]
        public void Search_AllocatesNothing()
        {
            var p = new RoutePlanner(Sample());
            var route = new int[5];
            p.ShortestPath(0, 3, route, out _, out _);                // isinma
            p.FewestStops(0, 3, route, out _);
            long before = System.GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 100; i++)
            {
                p.ShortestPath(0, 3, route, out _, out _);
                p.FewestStops(0, 3, route, out _);
            }
            Assert.AreEqual(0, System.GC.GetAllocatedBytesForCurrentThread() - before);
        }
    }
}
