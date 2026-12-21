using NUnit.Framework;
using TSim.Simulation;

namespace TSim.Tests
{
    public class RailGraphTests
    {
        //  0 ---(hat 0)--- 1 ---(hat 1)--- 2
        //   \__________(hat 2)____________/
        private static RailGraph Triangle()
        {
            var g = new RailGraph(4);           // dugum 3 bos kalsin
            g.AddEdge(0, 0, 1, 100f);
            g.AddEdge(1, 1, 2, 200f);
            g.AddEdge(2, 0, 2, 250f);
            return g;
        }

        [Test]
        public void AddEdge_AddsToBothEnds()
        {
            var g = Triangle();
            Assert.AreEqual(2, g.Degree(0));
            Assert.AreEqual(2, g.Degree(1));
            Assert.AreEqual(2, g.Degree(2));
            Assert.AreEqual(0, g.Degree(3));
        }

        [Test]
        public void Link_KnowsWhichEndWeEnterFrom()
        {
            var g = Triangle();
            var fromA = g.Links(0)[0];          // 0'dan hat 0'a: A ucundan gireriz
            Assert.AreEqual(1, fromA.To);
            Assert.IsTrue(fromA.FromStart);
            var fromB = g.Links(1)[0];          // 1'den hat 0'a: B ucundan gireriz
            Assert.AreEqual(0, fromB.To);
            Assert.IsFalse(fromB.FromStart);
        }

        [Test]
        public void FindEdge_FindsBothDirections()
        {
            var g = Triangle();
            Assert.AreEqual(1, g.FindEdge(1, 2));
            Assert.AreEqual(1, g.FindEdge(2, 1));
            Assert.AreEqual(2, g.FindEdge(0, 2));
        }

        [Test]
        public void ManyLinks_ArrayGrows()
        {
            var g = new RailGraph(8);           // dugum 0'dan 7 hat: dizi 4'ten 8'e buyumeli
            for (int i = 1; i < 8; i++) g.AddEdge(i - 1, 0, i, 10f * i);
            Assert.AreEqual(7, g.Degree(0));
            var links = g.Links(0);
            Assert.AreEqual(7, links.Count);
            for (int i = 0; i < 7; i++) Assert.AreEqual(i + 1, links[i].To);   // sira korunur
            Assert.AreEqual(6, g.FindEdge(0, 7));
        }

        [Test]
        public void FindEdge_ReturnsMinusOneWhenMissing()
        {
            var g = Triangle();
            Assert.AreEqual(-1, g.FindEdge(0, 3));
        }
    }
}
