namespace TSim.Collections
{
    /// <summary>Dairesel dizi tabanli kuyruk (FIFO): ilk giren ilk cikar.</summary>
    public sealed class RingQueue<T>
    {
        private T[] _items;
        private int _head;     // kuyrugun basi: siradaki cikacak elemanin yeri
        private int _count;    // kuyrukta kac eleman var

        public int Count => _count;

        public RingQueue(int capacity = 8)
        {
            if (capacity < 1) capacity = 1;
            _items = new T[capacity];
        }

        /// <summary>Kuyrugun sonuna ekler. O(1) amortized.</summary>
        public void Enqueue(T item)
        {
            if (_count == _items.Length) Grow();
            int tail = (_head + _count) % _items.Length;
            _items[tail] = item;
            _count++;
           
        }

        /// <summary>Kuyrugun basindakini alir. Bossa false doner. O(1).</summary>
        public bool TryDequeue(out T item)
        {
            if (_count == 0)
            {
                item = default;
                return false;


            }
            item = _items[_head];
            _items[_head] = default;
            _head = (_head + 1) % _items.Length;
            _count--;
            return true;

         }
        /// <summary>Basindakine bakar ama cikarmaz. O(1).</summary>
        public bool TryPeek(out T item)
        {
            if (_count == 0)
            {
                item = default;
                return false;
            }
            item = _items[_head];
            return true;
        }

        /// <summary>
        /// Diziyi 2 katina cikarir. O(n).
        /// DIKKAT: Elemanlar dizinin ortasindan baslayip basa sarmis olabilir.
        /// Bu yuzden duz kopyalamiyoruz; _head'den baslayarak SIRAYLA yeni dizinin basina diziyoruz.
        /// </summary>
        private void Grow()
        {
            T[] bigger = new T[_items.Length * 2];
            for (int i = 0; i < _count; i++)
                bigger[i] = _items[(_head + i) % _items.Length];
            _items = bigger;
            _head = 0;
        }
    }
}
