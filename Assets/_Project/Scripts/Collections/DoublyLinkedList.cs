using Codice.Client.BaseCommands.Merge.Restorer;
using Codice.CM.Common.Import;
using Mono.Cecil.Cil;

namespace TSim.Collections
{
    // Cift yonlu bagli liste: her dugum hem onundekini (Prev) hem arkasindakini (Next) bilir.
    // Trenin vagon dizisi (TrainChain) bunun uzerinde duracak: lokomotif basta, vagonlar arkada.
    //
    // Neden dizi degil? Ortadan vagon cikarmak ya da treni ikiye bolmek dizide O(n) kaydirma ister;
    // bagli listede sadece birkac Prev/Next baglantisini degistirmek yeter: O(1).
    //
    // AddFirst O(1) | AddLast O(1) | Remove(dugum) O(1) | Count O(1)
    // SplitAfter O(k) | Concat O(m) | Reverse O(n)   (k, m: tasinan dugum sayisi)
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

        // Sona ekle. O(1) - _tail tutuldugu icin listeyi gezmeye gerek yok.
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

        // Herhangi bir dugumu cikar. O(1) - komsularin iki baglantisi degisir, kaydirma yok.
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

        // ------------------------------------------------------------ tren islemleri
        // Bu uc islem TrainChain'in (vagon dizisi) kalbi: Q ile vagon birakmak, E ile vagon
        // baglamak, doner platformda sirayi ters cevirmek.

        // Treni ikiye bol: 'node'dan SONRAKI butun dugumler yeni bir listeye gecer, 'node' bu listenin
        // son dugumu olur.   Ornek: [Lok, A, B, C].SplitAfter(A)  ->  bu liste [Lok, A], donen [B, C]
        //
        // Big-O: baglantiyi koparmak O(1) (iki Prev/Next). Ama kopan kismin Count'unu ve her dugumun
        // List sahipligini guncellemek icin o kismi bir kez geziyoruz: O(k), k = kopan dugum sayisi.
        // Dizide ayni is k elemani yeni diziye kopyalamak olurdu.
        
       
        public DoublyLinkedList<T> SplitAfter(Node node)

        {

            if (node == null || node.List != this) return null;
            var rest = new DoublyLinkedList<T>();
            if (node.Next == null) return rest;
            rest._head = node.Next;
            rest._tail = _tail;
            rest._head.Prev = null;
            node.Next = null;
            _tail = node;
            for (var n = rest._head; n != null; n = n.Next)
            {
                n.List = rest;
                rest._count++;
            }
            _count -= rest._count;
            return rest;
        }

        public void Concat(DoublyLinkedList<T> other)
        {
            if (other == null || other._count == 0 || other == this) return;
            for(var n = other._head; n != null; n = n.Next)
            {
                n.List = this;
            }
            if(_head == null)
            {
                _head = other._head;
            }
            else
            {
                _tail.Next = other._head;
                other._head.Prev = _tail;
            }
            _tail = other._tail;
            _count += other._count;
            other._head = null;
            other._tail = null;
            other._count = 0;
        }

        // Sirayi ters cevir: [A, B, C] -> [C, B, A]. O(n), ek bellek yok.
      
        public void Reverse()
        {
           for(var n = _head; n!=null;n = n.Prev)
            {
                var tmp = n.Next;
                n.Next = n.Prev;
                n.Prev = tmp;
            }
            var t = _head;
            _head =_tail;
            _tail = t; 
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
