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

        // ------------------------------------------------------------ SplitAfter / Concat / Reverse

        private static DoublyLinkedList<string> Long()
        {
            var list = new DoublyLinkedList<string>();
            foreach (var v in new[] { "Lok", "A", "B", "C" }) list.AddLast(v);
            return list;
        }

        [Test]
        public void SplitAfter_Middle_CutsInTwo()
        {
            var list = Long();
            var rest = list.SplitAfter(list.First.Next);              // A'dan sonrasi
            CollectionAssert.AreEqual(new[] { "Lok", "A" }, list.ToArray());
            CollectionAssert.AreEqual(new[] { "B", "C" }, rest.ToArray());
            Assert.AreEqual(2, list.Count);
            Assert.AreEqual(2, rest.Count);
            Assert.AreEqual("A", list.Last.Value);
            Assert.IsNull(list.Last.Next);
            Assert.IsNull(rest.First.Prev);
        }

        [Test]
        public void SplitAfter_Last_ReturnsEmpty()
        {
            var list = Long();
            var rest = list.SplitAfter(list.Last);
            Assert.IsNotNull(rest);
            Assert.AreEqual(0, rest.Count);
            Assert.AreEqual(4, list.Count);
        }

        [Test]
        public void SplitAfter_First_LeavesOnlyLoco()
        {
            var list = Long();
            var rest = list.SplitAfter(list.First);
            CollectionAssert.AreEqual(new[] { "Lok" }, list.ToArray());
            CollectionAssert.AreEqual(new[] { "A", "B", "C" }, rest.ToArray());
            Assert.AreSame(list.First, list.Last);
        }

        [Test]
        public void SplitAfter_MovesOwnership()
        {
            var list = Long();
            var rest = list.SplitAfter(list.First);
            Assert.AreSame(rest, rest.First.List);
            Assert.IsFalse(list.Remove(rest.First));               // artik baska listenin dugumu
            Assert.IsTrue(rest.Remove(rest.First));
        }

        [Test]
        public void SplitAfter_ForeignNode_ReturnsNull()
        {
            var a = Long();
            var b = Long();
            Assert.IsNull(a.SplitAfter(b.First));
            Assert.AreEqual(4, a.Count);
        }

        [Test]
        public void Concat_AppendsAndEmptiesOther()
        {
            var list = Train();                                    // Lok, Komur, Yolcu
            var cut = new DoublyLinkedList<string>();
            cut.AddLast("Tanker");
            cut.AddLast("Konteyner");
            list.Concat(cut);
            CollectionAssert.AreEqual(new[] { "Lok", "Komur", "Yolcu", "Tanker", "Konteyner" }, list.ToArray());
            Assert.AreEqual(5, list.Count);
            Assert.AreEqual("Yolcu", list.Last.Prev.Prev.Value);
            Assert.AreEqual(0, cut.Count);
            Assert.IsNull(cut.First);
            Assert.IsNull(cut.Last);
            Assert.AreSame(list, list.Last.List);
        }

        [Test]
        public void Concat_IntoEmpty_AndEmptyOther()
        {
            var empty = new DoublyLinkedList<string>();
            var list = Train();
            empty.Concat(list);
            CollectionAssert.AreEqual(new[] { "Lok", "Komur", "Yolcu" }, empty.ToArray());
            empty.Concat(new DoublyLinkedList<string>());          // bos eklemek bir sey degistirmez
            empty.Concat(empty);                                   // kendine eklemek de
            Assert.AreEqual(3, empty.Count);
        }

        [Test]
        public void Split_ThenConcat_RestoresTrain()
        {
            var list = Long();
            var rest = list.SplitAfter(list.First.Next);
            list.Concat(rest);
            CollectionAssert.AreEqual(new[] { "Lok", "A", "B", "C" }, list.ToArray());
            Assert.AreEqual(4, list.Count);
        }

        [Test]
        public void Reverse_FlipsOrderAndLinks()
        {
            var list = Long();
            list.Reverse();
            CollectionAssert.AreEqual(new[] { "C", "B", "A", "Lok" }, list.ToArray());
            Assert.AreEqual("C", list.First.Value);
            Assert.AreEqual("Lok", list.Last.Value);
            Assert.IsNull(list.First.Prev);
            Assert.IsNull(list.Last.Next);
            Assert.AreEqual("B", list.Last.Prev.Prev.Value);
            list.AddLast("D");                                     // ters cevirdikten sonra da calisir
            CollectionAssert.AreEqual(new[] { "C", "B", "A", "Lok", "D" }, list.ToArray());
        }

        [Test]
        public void Reverse_EmptyAndSingle()
        {
            var empty = new DoublyLinkedList<string>();
            empty.Reverse();
            Assert.AreEqual(0, empty.Count);
            var one = new DoublyLinkedList<string>();
            one.AddLast("Lok");
            one.Reverse();
            CollectionAssert.AreEqual(new[] { "Lok" }, one.ToArray());
        }

        // ------------------------------------------------------------ InsertAfter

        [Test]
        public void InsertAfter_Middle()
        {
            var list = Train();                                    // Lok, Komur, Yolcu
            var node = list.InsertAfter(list.First, "Zirhli");
            CollectionAssert.AreEqual(new[] { "Lok", "Zirhli", "Komur", "Yolcu" }, list.ToArray());
            Assert.AreEqual(4, list.Count);
            Assert.AreSame(list.First, node.Prev);
            Assert.AreEqual("Komur", node.Next.Value);
            Assert.AreSame(node, node.Next.Prev);
            Assert.AreSame(list, node.List);
        }

        [Test]
        public void InsertAfter_Last_BecomesTail()
        {
            var list = Train();
            var node = list.InsertAfter(list.Last, "Tanker");
            Assert.AreSame(node, list.Last);
            CollectionAssert.AreEqual(new[] { "Lok", "Komur", "Yolcu", "Tanker" }, list.ToArray());
        }

        [Test]
        public void InsertAfter_ForeignNode_ReturnsNull()
        {
            var a = Train();
            var b = Train();
            Assert.IsNull(a.InsertAfter(b.First, "X"));
            Assert.AreEqual(3, a.Count);
        }
    }
}
