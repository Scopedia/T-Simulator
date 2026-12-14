using Codice.Client.BaseCommands.Differences;
using Onigwrap;

namespace TSim.Collections
{
    // Cift yonlu bagli liste: her dugum hem onundekini (Prev) hem arkasindakini (Next) bilir.
    // Trenin vagon dizisi (TrainChain) bunun uzerinde duracak: lokomotif basta, vagonlar arkada.
    //
    // Neden dizi degil? Ortadan vagon cikarmak ya da treni ikiye bolmek dizide O(n) kaydirma ister;
    // bagli listede sadece birkac Prev/Next baglantisini degistirmek yeter: O(1).
    //
    // AddFirst O(1) | AddLast O(1) | Remove(dugum) O(1) | Count O(1) | Contains O(n)
    public sealed class DoublyLinkedList<T>
    {
        public sealed class Node
        {
            public T Value;
            public Node Prev { get; internal set; }
            public Node Next { get; internal set; }
            public DoublyLinkedList<T> List { get; internal set; }   // hangi listeye ait (yanlis listeden silmeyi onler)
            public Node(T value) { Value = value; }
        }

        private Node _head;   // ilk dugum (lokomotif)
        private Node _tail;   // son dugum (en arkadaki vagon)
        private int _count;

        public Node First => _head;
        public Node Last => _tail;
        public int Count => _count;

        // Basa ekle. O(1)
        public Node AddFirst(T value)
        {
            var node = new Node(value) { List = this };
            if (_head == null)
            {
                _head = _tail = node;              // bos liste: tek dugum hem bas hem son
            }
            else
            {
                node.Next = _head;
                _head.Prev = node;
                _head = node;
            }
            _count++;
            return node;
        }

       
        public Node AddLast(T value)
        {
            var node = new Node(value) { List = this };
            if (_head == null)
            {
                _head = _tail = node;
            }
            else
            {
                _tail.Next = node;
                node.Prev = _tail;
                _tail = node;
            }
            _count++;
            return node;
        }

        
        public bool Remove(Node node)
        {
            if (node == null || node.List != this) return false;
            if (node.Prev != null) node.Prev.Next = node.Next;
            else _head = node.Next;
            if (node.Next != null) node.Next.Prev = node.Prev;
            else _tail = node.Prev;
            node.Prev = null;
            node.Next = null;
            node.List = null;
            _count--;
            return true;
        }

        // Basa gore sirayla degerleri diziye yazar (testler ve hata ayiklama icin). O(n)
        public T[] ToArray()
        {
            var result = new T[_count];
            int i = 0;
            for (var n = _head; n != null; n = n.Next) result[i++] = n.Value;
            return result;
        }
    }
}
