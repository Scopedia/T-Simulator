using NUnit.Framework;
using TSim.Collections;

namespace TSim.Tests
{
    public class DoublyLinkedListTests
    {
        private static DoublyLinkedList<string> Train()
        {
            var list = new DoublyLinkedList<string>();
            list.AddLast("Lok");
            list.AddLast("Komur");
            list.AddLast("Yolcu");
            return list;
        }

        [Test]
        public void AddLast_KeepsOrder()
        {
            var list = Train();
            CollectionAssert.AreEqual(new[] { "Lok", "Komur", "Yolcu" }, list.ToArray());
            Assert.AreEqual(3, list.Count);
            Assert.AreEqual("Lok", list.First.Value);
            Assert.AreEqual("Yolcu", list.Last.Value);
        }

        [Test]
        public void Links_GoBothWays()
        {
            var list = Train();
            Assert.AreEqual("Komur", list.Last.Prev.Value);
            Assert.AreEqual("Komur", list.First.Next.Value);
            Assert.IsNull(list.First.Prev);
            Assert.IsNull(list.Last.Next);
        }

        [Test]
        public void AddFirst_PutsInFront()
        {
            var list = Train();
            list.AddFirst("Yeni");
            CollectionAssert.AreEqual(new[] { "Yeni", "Lok", "Komur", "Yolcu" }, list.ToArray());
        }

        [Test]
        public void Remove_Middle()
        {
            var list = Train();
            Assert.IsTrue(list.Remove(list.First.Next));
            CollectionAssert.AreEqual(new[] { "Lok", "Yolcu" }, list.ToArray());
            Assert.AreEqual("Lok", list.Last.Prev.Value);
        }

        [Test]
        public void Remove_HeadAndTail()
        {
            var list = Train();
            list.Remove(list.First);
            list.Remove(list.Last);
            CollectionAssert.AreEqual(new[] { "Komur" }, list.ToArray());
            Assert.AreSame(list.First, list.Last);
            list.Remove(list.First);
            Assert.AreEqual(0, list.Count);
            Assert.IsNull(list.First);
            Assert.IsNull(list.Last);
        }

        [Test]
        public void Remove_NodeFromOtherList_IsRejected()
        {
            var a = Train();
            var b = Train();
            Assert.IsFalse(a.Remove(b.First));
            Assert.AreEqual(3, a.Count);
            Assert.AreEqual(3, b.Count);
        }

        [Test]
        public void RemovedNode_IsDetached()
        {
            var list = Train();
            var mid = list.First.Next;
            list.Remove(mid);
            Assert.IsNull(mid.Prev);
            Assert.IsNull(mid.Next);
            Assert.IsNull(mid.List);
        }
    }
}
