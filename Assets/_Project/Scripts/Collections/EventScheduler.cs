namespace TSim.Collections
{
    /// <summary>
    /// Zamanlı olaylar: her olay bir zamanla sıraya girer, en erken zamanlı olan önce çıkar.
    /// MinHeap: yuva numarası (öncelik = zaman). ArrayStack: boş yuvalar (yeniden kullanılır).
    /// Schedule O(log n) | TryPopDue O(log n) | bellek sadece kurulumda ayrılır.
    /// </summary>
    public sealed class EventScheduler<T>
    {
        private readonly MinHeap _heap;              // yuva numaraları, en erken zaman en üstte
        private readonly T[] _items;                 // yuva -> olay
        private readonly ArrayStack<int> _free;      // boş yuvalar

        public int Count => _heap.Count;             // bekleyen olay sayısı

        public EventScheduler(int capacity)
        {
            if (capacity < 1) capacity = 1;
            _heap = new MinHeap(capacity);
            _items = new T[capacity];
            _free = new ArrayStack<int>(capacity);
            for (int i = capacity - 1; i >= 0; i--) _free.Push(i);   // tersten koy: ilk alınan 0 olsun
        }

        /// <summary>'item' olayı 'time' anında olsun. Yer yoksa false. O(log n)</summary>
        public bool Schedule(T item, float time)
        {
            if (!_free.TryPop(out int slot)) return false;   // bütün yuvalar dolu
            _items[slot] = item;
            _heap.Push(slot, time);                          // öncelik = zaman: küçük olan önce
            return true;
        }

        /// <summary>Zamanı gelmiş (time <= now) en erken olayı verir ve çıkarır. Yoksa false. O(log n)</summary>
        public bool TryPopDue(float now, out T item)
        {
            if (_heap.TryPeek(out int slot, out float time) && time <= now)   // en üsttekine bak: zamanı geldi mi?
            {
                _heap.TryPop(out slot, out _);
                item = _items[slot];
                _items[slot] = default;                      // yuvayı temizle
                _free.Push(slot);                            // yuva tekrar kullanılabilir
                return true;
            }
            item = default;
            return false;
        }

        /// <summary>Sıradaki olayın zamanı (HUD: "ilk olay 12 sn sonra"). Olay yoksa false. O(1)</summary>
        public bool TryPeekTime(out float time)
        {
            bool any = _heap.TryPeek(out _, out time);
            return any;
        }
    }
}