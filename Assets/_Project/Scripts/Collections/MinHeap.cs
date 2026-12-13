namespace TSim.Collections
{
    // Min-yigin (binary min-heap): en kucuk oncelikli eleman hep en ustte (0. yerde).
    // Dizi uzerinde agac: i'nin ebeveyni (i - 1) / 2, cocuklari 2i + 1 ve 2i + 2.
    // Elemanlar 0..maxItems-1 arasi sayilar (istasyon no, olay no).
    //
    // .NET'in PriorityQueue'sundan farki (sunum s.18 bunlari istiyor):
    //  - esit oncelikte once eklenen once cikar (_order)
    //  - TryUpdatePriority ile oncelik dusurulebilir (decrease-key, Dijkstra icin)
    //
    // Push O(log n) | TryPop O(log n) | TryPeek O(1) | TryUpdatePriority O(log n) | Contains O(1)
    public sealed class MinHeap
    {
        private readonly int[] _items;      // yigin: dizideki sirayla elemanlar
        private readonly float[] _priority; // elemanin onceligi (eleman numarasina gore)
        private readonly long[] _order;     // elemanin gelis sirasi
        private readonly int[] _pos;        // elemanin yigindaki yeri, yoksa -1
        private int _count;
        private long _nextOrder;

        public int Count => _count;

        public MinHeap(int maxItems)
        {
            _items = new int[maxItems];
            _priority = new float[maxItems];
            _order = new long[maxItems];
            _pos = new int[maxItems];
            for (int i = 0; i < maxItems; i++) _pos[i] = -1;
        }

        public bool Contains(int item) => _pos[item] >= 0;

        // Sona koy, yukari kaydir. O(log n)
        public void Push(int item, float priority)
        {
            if (Contains(item)) { TryUpdatePriority(item, priority); return; }
            _items[_count] = item;
            _priority[item] = priority;
            _order[item] = _nextOrder++;
            _pos[item] = _count;
            _count++;
            SiftUp(_count - 1);
        }

        // En ustekine bakar, cikarmaz. O(1)
        public bool TryPeek(out int item, out float priority)
        {
            if (_count == 0) { item = -1; priority = 0f; return false; }
            item = _items[0];
            priority = _priority[item];
            return true;
        }

        
        public bool TryPop(out int item, out float priority)
        {
            if(_count == 0)
            {
                item = -1;
            priority = 0f;
                return false;
            }
            item = _items[0];
            priority = _priority[item];
            _pos[item] = -1;
            _count--;
            if(_count > 0)
            {
                int son = _items[_count];
                _items[0] = son;
                _pos[son] = 0;
                SiftDown(0);
            }
            return true;
        }

        // Decrease-key: oncelik sadece dusurulebilir. O(log n)
        public bool TryUpdatePriority(int item, float newPriority)
        {
            if (!Contains(item) || newPriority >= _priority[item]) return false;
            _priority[item] = newPriority;
            SiftUp(_pos[item]);
            return true;
        }

        public void Clear()
        {
            for (int i = 0; i < _count; i++) _pos[_items[i]] = -1;
            _count = 0;
        }

        // a yerindeki eleman b yerindekinden once mi cikmali? Once oncelik, esitse gelis sirasi.
        private bool Less(int a, int b)
        {
            int x = _items[a], y = _items[b];
            if (_priority[x] != _priority[y]) return _priority[x] < _priority[y];
            return _order[x] < _order[y];
        }

        // Iki yeri degistir, _pos'u da guncelle.
        private void Swap(int a, int b)
        {
            int t = _items[a];
            _items[a] = _items[b];
            _items[b] = t;
            _pos[_items[a]] = a;
            _pos[_items[b]] = b;
        }

        // Yukari kaydir: ebeveyninden kucuk oldukca yer degistir. O(log n)
        private void SiftUp(int i)
        {
            while(i > 0)
            {
                int ebeveyn = (i - 1) / 2;
                if ( !Less(i,ebeveyn)) break;
                Swap( i,ebeveyn );
                i = ebeveyn;

            }
        }


        // Asagi kaydir: kucuk cocuguyla yer degistir. O(log n)
        private void SiftDown(int i)
        {
            while (true)
            {
                int sol = 2 * i + 1;
                int sag = 2 * i + 2;
                int enkucuk = i;
                if (sol < _count && Less(sol, enkucuk)) enkucuk = sol;
                if (sag < _count && Less(sag, enkucuk)) enkucuk = sag;
                if (enkucuk == i) break;
                Swap(i, enkucuk);
                i = enkucuk;
            }
        }
    }
}
