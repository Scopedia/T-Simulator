
namespace TSim.Collections
{
    /// <summary>Sabit kapasiteli halka tampon: dolunca en eski kaydın üstüne yazar. Geri sarma için.</summary>
    public sealed class RingBuffer<T>
    {
        private readonly T[] _items;   // kayıtlar; boyutu hiç değişmez (readonly: dizi yeniden atanamaz)
        private int _head;             // en ESKİ kaydın yeri
        private int _count;            // şu an kaç kayıt var (0..Capacity)

        public int Count => _count;
        public int Capacity => _items.Length;

        public RingBuffer(int capacity)
        {
            if (capacity < 1) capacity = 1;   // 0 kapasite olmaz, % 0 hata verir
            _items = new T[capacity];
        }

        /// <summary>Yeni kayıt ekler. Doluysa en eskisini ezer. O(1), bellek ayırmaz.</summary>
        public void Push(T item)
        {
            int tail = (_head + _count) % _items.Length;   // en yeninin bir sonrası = boş yer (doluysa: en eski)
            _items[tail] = item;
            if (_count < _items.Length) _count++;          // yer vardı: sayı arttı
            else _head = (_head + 1) % _items.Length;      // doluydu: en eskiyi ezdik, en eski bir ileri kaydı
        }

        /// <summary>En YENİ kaydı alır ve çıkarır (geri sarma). Boşsa false. O(1).</summary>
        public bool TryPopNewest(out T item)
        {
            if (_count == 0)
            {
                item = default;
                return false;
            }
            int newest = (_head + _count - 1) % _items.Length;   // en eski + (sayı - 1) = en yeni
            item = _items[newest];
            _items[newest] = default;   // referansı bırak (çöp toplayıcı için temiz)
            _count--;
            return true;
        }

        /// <summary>Hepsini siler. O(n).</summary>
        public void Clear()
        {
            for (int i = 0; i < _items.Length; i++) _items[i] = default;
            _head = 0;
            _count = 0;
        }
    }
}