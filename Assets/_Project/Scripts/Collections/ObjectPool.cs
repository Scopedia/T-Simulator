using System;

namespace TSim.Collections
{
    /// <summary>
    /// Yığın tabanlı nesne havuzu: kullanılmayan nesneler ArrayStack'te bekler.
    /// Get: yığından al (boşsa yeni yarat). Release: yığına geri koy. İkisi de O(1).
    /// </summary>
    public sealed class ObjectPool<T>
    {
        private readonly ArrayStack<T> _free;     // boşta bekleyen nesneler
        private readonly Func<T> _create;         // yığın boşsa yeni nesne nasıl yaratılır
        private readonly Action<T> _onGet;        // alınırken (Unity'de: SetActive(true)); null olabilir
        private readonly Action<T> _onRelease;    // geri konurken (SetActive(false)); null olabilir

        public int FreeCount => _free.Count;      // şu an boşta kaç tane var
        public int CreatedCount { get; private set; }   // toplam kaç tane yaratıldı (Profiler'da bakmak için)

        public ObjectPool(Func<T> create, Action<T> onGet = null, Action<T> onRelease = null, int capacity = 16)
        {
            _create = create ?? throw new ArgumentNullException(nameof(create));   // yaratıcı şart
            _onGet = onGet;
            _onRelease = onRelease;
            _free = new ArrayStack<T>(capacity);
        }

        /// <summary>Başta 'count' tane yaratıp yığına koy (oyun sırasında yaratma olmasın).</summary>
        public void Prewarm(int count)
        {
            for (int i = 0; i < count; i++)
            {
                T item = _create();
                CreatedCount++;
                _onRelease?.Invoke(item);   // boşta bekleyen nesne kapalı dursun
                _free.Push(item);
            }
        }

        /// <summary>Bir nesne al: yığında varsa onu (O(1)), yoksa yeni yarat.</summary>
        public T Get()
        {
            if (!_free.TryPop(out T item))   // yığın boş: mecburen yeni
            {
                item = _create();
                CreatedCount++;
            }
            _onGet?.Invoke(item);
            return item;
        }

        /// <summary>İşi biten nesneyi geri koy. O(1) amortized.</summary>
        public void Release(T item)
        {
            _onRelease?.Invoke(item);
            _free.Push(item);
        }
    }
}