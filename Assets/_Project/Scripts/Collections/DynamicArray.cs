using System;

namespace TSim.Collections
{
    /// <summary>
    /// Büyüyen dizi (List yerine kendi yapımız). İçeride normal bir dizi ve dolu eleman sayısı var;
    /// dizi dolunca iki katı büyüklükte yenisi açılıp elemanlar kopyalanır.
    ///   Add: O(1) amortize (büyüme anı O(n))   [i]: O(1)   Clear / Reverse / ToArray: O(n)
    /// Harita kurulurken kaç nokta, yol ya da ağaç çıkacağı önceden bilinmediği için kullanılır.
    /// </summary>
    public sealed class DynamicArray<T>
    {
        private T[] _items;

        public int Count { get; private set; }

        public DynamicArray(int capacity = 8)
        {
            _items = new T[capacity < 1 ? 1 : capacity];
        }

        /// <summary>i. eleman. Dolu kısmın dışı hata verir (dizinin boş gözlerine erişilmesin). O(1).</summary>
        public T this[int i]
        {
            get
            {
                if (i < 0 || i >= Count) throw new ArgumentOutOfRangeException(nameof(i));
                return _items[i];
            }
            set
            {
                if (i < 0 || i >= Count) throw new ArgumentOutOfRangeException(nameof(i));
                _items[i] = value;
            }
        }

        /// <summary>Sona ekler. O(1) amortize.</summary>
        public void Add(T item)
        {
            if (Count == _items.Length) Grow();
            _items[Count++] = item;
        }

        /// <summary>Diğer dizinin bütün elemanlarını sona ekler. O(m).</summary>
        public void AddRange(DynamicArray<T> other)
        {
            int n = other.Count;                     // kendisi verilirse sonsuza gitmesin
            for (int i = 0; i < n; i++) Add(other[i]);
        }

        /// <summary>Boşaltır; ayrılmış dizi kalır. Eski referanslar silinir ki bellek serbest kalabilsin. O(n).</summary>
        public void Clear()
        {
            for (int i = 0; i < Count; i++) _items[i] = default;
            Count = 0;
        }

        /// <summary>Yerinde ters çevirir: baş ve sondan ortaya doğru takas. O(n).</summary>
        public void Reverse()
        {
            for (int a = 0, b = Count - 1; a < b; a++, b--)
            {
                T tmp = _items[a];
                _items[a] = _items[b];
                _items[b] = tmp;
            }
        }

        /// <summary>Tam Count uzunluğunda yeni bir dizi. O(n).</summary>
        public T[] ToArray()
        {
            var result = new T[Count];
            for (int i = 0; i < Count; i++) result[i] = _items[i];
            return result;
        }

        private void Grow()
        {
            var bigger = new T[_items.Length * 2];
            for (int i = 0; i < Count; i++) bigger[i] = _items[i];
            _items = bigger;
        }

        /// <summary>foreach için. struct olduğu için bellek ayırmaz.</summary>
        public Enumerator GetEnumerator() => new Enumerator(this);

        public struct Enumerator
        {
            private readonly DynamicArray<T> _array;
            private int _index;

            internal Enumerator(DynamicArray<T> array)
            {
                _array = array;
                _index = -1;
            }

            public T Current => _array[_index];
            public bool MoveNext() => ++_index < _array.Count;
        }
    }
}
