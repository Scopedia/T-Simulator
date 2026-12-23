using System;
using System.Diagnostics;
using TSim.Collections;

namespace TSim.Simulation
{
    /// <summary>Bir yük türü (Kargo SO'sundan doldurulur): hangi vagonla taşınır, nerede çıkar, nereye gider.</summary>
    public sealed class CargoInfo
    {
        public string Name;
        public int WagonKind;          // TrainChain'deki vagon türü
        public float TonsPerWagon;
        public float PayPerKm;         // vagon başına, km başına ücret
        public string[] ProducedAt;    // harita.json düğüm türleri: bu yük burada yüklenir
        public string[] AcceptedAt;    // bu yük buraya teslim edilir

        public bool Produces(string type) => Contains(ProducedAt, type);
        public bool Accepts(string type) => Contains(AcceptedAt, type);

        private static bool Contains(string[] list, string type)
        {
            for (int i = 0; i < list.Length; i++) if (list[i] == type) return true;
            return false;
        }
    }

    /// <summary>İş panosundaki bir iş: şuradan şuraya, şu kadar vagon şu yük.</summary>
    public sealed class Job
    {
        public int Id;
        public int Cargo;              // CargoInfo dizisindeki yeri
        public int From, To;           // düğüm numaraları
        public int Wagons;
        public float Km;
        public int Pay;
        public float Tons;
        public JobState State;
        /// <summary>Değer / ağırlık: otomatik yüklemede açgözlü seçimin ölçüsü.</summary>
        public float PayPerTon => Tons > 0f ? Pay / Tons : Pay;
    }

    public enum JobState { Open, Taken, Loaded, Done }

    /// <summary>
    /// İş panosu (sunumdaki MarketBoard). Saf C#. Sıralamalar kendi algoritmalarımızla:
    ///   SortBy      : Merge Sort (kararlı): bir sütuna göre sıralayınca eşitler önceki sütunun sırasını korur,
    ///                 böylece art arda iki sütuna tıklamak çok sütunlu sıralama verir. O(n log n)
    ///   TopByPay    : en kârlı k iş; MinHeap'te en fazla k eleman tutulur. O(n log k), hepsini sıralamaya gerek yok.
    ///   AutoLoad    : istasyondaki işler değer/ağırlığa göre AZALAN sıralanır (Quick Sort), sonra açgözlü
    ///                 seçim: kapasite dolana kadar en iyisinden al. O(n log n). En iyi sonucu garanti etmez,
    ///                 ama "yeterince iyi" ve hızlı (sunum: "good enough").
    /// Diziler bir kez ayrılır; sıralama ve seçim sırasında bellek ayrılmaz.
    /// </summary>
    public sealed class MarketBoard
    {
        public enum Column { Cargo, From, To, Wagons, Km, Pay }

        private readonly Job[] _jobs;      // üretilen işler (Id sırasıyla)
        private readonly Job[] _view;      // panoda görünen sıra
        private readonly Job[] _buffer;    // Merge Sort'un yardımcı dizisi
        private readonly Job[] _candidates;
        private readonly MinHeap _heap;
        private int _count;

        private readonly Comparison<Job>[] _byColumn;
        private static readonly Comparison<Job> ByPayPerTonDesc = (a, b) => b.PayPerTon.CompareTo(a.PayPerTon);
        private string[] _cargoNames = new string[0];
        private string[] _nodeNames = new string[0];

        public int Count => _count;
        public Job this[int i] => _view[i];
        public Job ById(int id) => id >= 0 && id < _count ? _jobs[id] : null;
        public Column SortedBy { get; private set; } = Column.Pay;

        public MarketBoard(int capacity)
        {
            _jobs = new Job[capacity];
            _view = new Job[capacity];
            _buffer = new Job[capacity];
            _candidates = new Job[capacity];
            _heap = new MinHeap(capacity);
            for (int i = 0; i < capacity; i++) _jobs[i] = new Job { Id = i };
            _byColumn = new Comparison<Job>[]
            {
                (a, b) => string.CompareOrdinal(_cargoNames[a.Cargo], _cargoNames[b.Cargo]),
                (a, b) => string.CompareOrdinal(_nodeNames[a.From], _nodeNames[b.From]),
                (a, b) => string.CompareOrdinal(_nodeNames[a.To], _nodeNames[b.To]),
                (a, b) => b.Wagons.CompareTo(a.Wagons),      // çok vagonlu önce
                (a, b) => a.Km.CompareTo(b.Km),              // kısa önce
                (a, b) => b.Pay.CompareTo(a.Pay),            // kârlı önce
            };
        }

        /// <summary>
        /// Her istasyondan 'perStation' iş üretir. Mesafe GPS'in (Dijkstra) en kısa yolu.
        /// Kurulumda ya da pano yenilenince bir kez çağrılır.
        /// </summary>
        public void Generate(Random rng, string[] nodeTypes, string[] nodeNames, CargoInfo[] cargos,
                             RoutePlanner planner, int perStation, int maxWagons)
        {
            _nodeNames = nodeNames;
            _cargoNames = new string[cargos.Length];
            for (int c = 0; c < cargos.Length; c++) _cargoNames[c] = cargos[c].Name;

            var route = new int[nodeTypes.Length];
            _count = 0;
            for (int from = 0; from < nodeTypes.Length && _count < _jobs.Length; from++)
            {
                for (int n = 0; n < perStation && _count < _jobs.Length; n++)
                {
                    int cargo = PickCargo(rng, cargos, nodeTypes[from]);
                    if (cargo < 0) break;
                    int to = PickDestination(rng, cargos[cargo], nodeTypes, from);
                    if (to < 0) continue;
                    if (!planner.ShortestPath(from, to, route, out _, out float meters)) continue;

                    var job = _jobs[_count];
                    job.Cargo = cargo;
                    job.From = from;
                    job.To = to;
                    job.Wagons = 1 + rng.Next(Math.Max(1, maxWagons / 3));
                    job.Km = meters / 1000f;
                    job.Tons = job.Wagons * cargos[cargo].TonsPerWagon;
                    float bonus = 0.8f + (float)rng.NextDouble() * 0.4f;     // ±%20
                    job.Pay = (int)(job.Km * cargos[cargo].PayPerKm * job.Wagons * bonus) + 50;
                    job.State = JobState.Open;
                    _view[_count] = job;
                    _count++;
                }
            }
            SortBy(Column.Pay);
        }

        private static int PickCargo(Random rng, CargoInfo[] cargos, string type)
        {
            int found = 0, pick = -1;
            for (int c = 0; c < cargos.Length; c++)
                if (cargos[c].Produces(type) && rng.Next(++found) == 0) pick = c;   // eşit olasılıkla birini seç
            return pick;
        }

        private static int PickDestination(Random rng, CargoInfo cargo, string[] types, int from)
        {
            int found = 0, pick = -1;
            for (int i = 0; i < types.Length; i++)
                if (i != from && cargo.Accepts(types[i]) && rng.Next(++found) == 0) pick = i;
            return pick;
        }

        /// <summary>Panoyu bir sütuna göre sırala (kararlı Merge Sort). O(n log n)</summary>
        public void SortBy(Column column)
        {
            SortedBy = column;
            Sorting.MergeSort(_view, _count, _buffer, _byColumn[(int)column]);
        }

        /// <summary>
        /// En kârlı 'k' açık iş, en kârlıdan başlayarak 'outJobs'a yazılır. Döndürdüğü: yazılan sayı.
        /// Fikir: MinHeap en küçüğü üstte tutar. k'dan fazla olunca en küçüğü atarız; sonunda heap'te
        /// en büyük k iş kalır. O(n log k)
        /// </summary>
        public int TopByPay(int k, Job[] outJobs)
        {
            _heap.Clear();
            for (int i = 0; i < _count; i++)
            {
                if (_jobs[i].State != JobState.Open) continue;
                _heap.Push(i, _jobs[i].Pay);
                if (_heap.Count > k) _heap.TryPop(out _, out _);
            }
            int n = _heap.Count;
            for (int i = n - 1; i >= 0; i--)                        // heap küçükten verir: sondan doldur
            {
                _heap.TryPop(out int id, out _);
                outJobs[i] = _jobs[id];
            }
            return n;
        }

        /// <summary>
        /// Otomatik yükleme: 'node' istasyonundaki açık işlerden, toplam vagon 'freeSlots'u aşmadan,
        /// ton başına en çok kazandıranları seç (açgözlü). Seçilenler 'outJobs'a yazılır.
        /// </summary>
        public int AutoLoad(int node, int freeSlots, Job[] outJobs, bool[] cargoAllowed = null)
        {
            int n = 0;
            for (int i = 0; i < _count; i++)
                if (_jobs[i].From == node && _jobs[i].State == JobState.Open
                    && (cargoAllowed == null || cargoAllowed[_jobs[i].Cargo])) _candidates[n++] = _jobs[i];   // ruhsatsız yük atlanır
            Sorting.QuickSort(_candidates, n, ByPayPerTonDesc);     // değer/ağırlık, azalan

            int picked = 0;
            for (int i = 0; i < n && freeSlots > 0; i++)
            {
                if (_candidates[i].Wagons > freeSlots) continue;    // sığmıyor: sıradakine bak
                outJobs[picked++] = _candidates[i];
                freeSlots -= _candidates[i].Wagons;
            }
            return picked;
        }
    }

    /// <summary>
    /// Teslimat defteri: her teslimat tek tek eklenir ve defter hep ücrete göre (büyükten küçüğe) sıralı kalır.
    /// Yeni kayıt sona konup Insertion Sort çalıştırılır: liste zaten neredeyse sıralı olduğu için O(n).
    /// </summary>
    public sealed class DeliveryLog
    {
        public struct Entry
        {
            public int Cargo, From, To, Pay;
            public float Km;
        }

        private readonly Entry[] _items;
        private int _count;
        private static readonly Comparison<Entry> ByPayDesc = (a, b) => b.Pay.CompareTo(a.Pay);

        public int Count => _count;
        public Entry this[int i] => _items[i];
        public int Total { get; private set; }

        public DeliveryLog(int capacity) => _items = new Entry[capacity];

        public void Add(Entry e)
        {
            Total += e.Pay;
            if (_count == _items.Length) _count--;                  // dolu: en düşük ücretli kayıt düşer
            _items[_count++] = e;
            Sorting.InsertionSort(_items, _count, ByPayDesc);
        }
    }

    /// <summary>
    /// Skor tablosu: 10.000 makinist ve oyuncu. Hybrid Quick Sort ile sıralanır (yerinde, ortalama O(n log n)).
    /// Son sıralamanın süresi ölçülür ve gösterilir.
    /// </summary>
    public sealed class Leaderboard
    {
        public struct Entry
        {
            public int Name;     // isim tablosundaki yer; -1 = oyuncu
            public int Score;
        }

        private static readonly string[] First = { "Ahmet", "Ayse", "Mehmet", "Elif", "Can", "Zeynep", "Emre", "Deniz", "Burak", "Selin", "Kerem", "Ece", "Mert", "Derya", "Onur", "Asli" };
        private static readonly string[] Last = { "Yilmaz", "Kaya", "Demir", "Sahin", "Celik", "Ozturk", "Aydin", "Arslan", "Dogan", "Kilic", "Kurt", "Ozkan" };
        private static readonly Comparison<Entry> ByScoreDesc = (a, b) => b.Score.CompareTo(a.Score);

        private readonly Entry[] _items;
        private readonly string[] _names;

        public int Count => _items.Length;
        public Entry this[int i] => _items[i];
        public double LastSortMs { get; private set; }

        public Leaderboard(int count, int seed)
        {
            var rng = new Random(seed);
            _items = new Entry[count + 1];
            _names = new string[First.Length * Last.Length];
            for (int i = 0; i < First.Length; i++)
                for (int j = 0; j < Last.Length; j++) _names[i * Last.Length + j] = First[i] + " " + Last[j];
            for (int i = 0; i < count; i++)
                _items[i] = new Entry { Name = rng.Next(_names.Length), Score = (int)(Math.Pow(rng.NextDouble(), 3) * 50000) };
            _items[count] = new Entry { Name = -1, Score = 0 };
        }

        public string NameOf(Entry e, string player) => e.Name < 0 ? player : _names[e.Name];

        /// <summary>Oyuncunun skorunu güncelle ve tabloyu yeniden sırala. Oyuncunun sırasını (1'den) döndürür.</summary>
        public int Update(int playerScore)
        {
            for (int i = 0; i < _items.Length; i++)
                if (_items[i].Name < 0) { _items[i].Score = playerScore; break; }
            long t0 = Stopwatch.GetTimestamp();
            Sorting.QuickSort(_items, _items.Length, ByScoreDesc);
            LastSortMs = (Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency;
            for (int i = 0; i < _items.Length; i++) if (_items[i].Name < 0) return i + 1;
            return _items.Length;
        }
    }
}
