using TSim.Collections;

namespace TSim.Simulation
{
    /// <summary>
    /// Trenin vagon dizisi (sunumdaki TrainChain). Saf C#: Unity'ye bagli degil, EditMode'da test edilir.
    /// Dizi bizim DoublyLinkedList'imiz: lokomotif basta, vagonlar arkada.
    ///
    ///   Attach        : bekleyen vagonlardan bir grup kur, trenin sonuna ekle      -> Concat   O(m)
    ///   DetachLast    : en arkadaki vagonu ayir                                    -> SplitAfter O(1)
    ///   DetachAll     : butun vagonlari ayir                                       -> SplitAfter O(n)
    ///   ReverseWagons : doner platform; vagon sirasi ters                          -> SplitAfter + Reverse + Concat O(n)
    ///   DeliverJob    : bir işin vagonlarını trenin neresinde olurlarsa olsunlar çıkar -> Remove O(1) / vagon
    ///   AutoArrange   : vagonları SortKey'e göre diz (bağlı listede Merge Sort)       -> O(n log n)
    ///   Layout        : her vagonun iz uzerindeki yeri (lokomotiften geriye)       -> O(n), bellek ayirmaz
    ///   AttachTender  : buharlının kömür vagonu, lokomotifin HEMEN arkasına          -> InsertAfter O(1)
    ///                   Tender trenin parçası sayılır: bırakma, çevirme, dizme onun ARKASINDAN yapılır.
    ///
    /// Bos vagonlar her tur icin bir yigin (ArrayStack) havuzunda bekler: baglaninca havuzdan cikar,
    /// birakilinca geri doner. Boylece oyun sirasinda yeni vagon olusturulmaz.
    /// </summary>
    public sealed class TrainChain
    {
        public sealed class Car
        {
            public readonly int Id;        // gorunum (model) numarasi; -1 lokomotif
            public readonly int Kind;      // vagon turu; -1 lokomotif
            public readonly float Length;  // m
            public int JobId = -1;         // hangi işin yükü; -1: işsiz (serbest bağlanan vagon)
            public float SortKey;          // otomatik dizmede sıralama anahtarı (örneğin varışa kalan km)
            public Car(int id, int kind, float length) { Id = id; Kind = kind; Length = length; }
        }

        private readonly DoublyLinkedList<Car> _chain = new DoublyLinkedList<Car>();
        private readonly DoublyLinkedList<Car> _cut = new DoublyLinkedList<Car>();   // tekrar kullanilan grup
        private readonly ArrayStack<Car>[] _yard;                                      // tur basina bos vagonlar
        private readonly float _gap;
        private DoublyLinkedList<Car>.Node _tender;    // buharlıda lokomotifin arkasındaki tender; yoksa null

        public const int TenderKind = -2;
        public int MaxWagons { get; set; }   // kapasite geliştirmesi artırır
        public bool HasTender => _tender != null;
        /// <summary>Yük vagonu sayısı (lokomotif ve tender hariç).</summary>
        public int WagonCount => _chain.Count - 1 - (_tender != null ? 1 : 0);
        // Vagonlar bu düğümden sonra başlar: tender varsa tender, yoksa lokomotif.
        private DoublyLinkedList<Car>.Node Head => _tender ?? _chain.First;
        public float LocoLength => _chain.First.Value.Length;

        public TrainChain(float locoLength, float couplerGap, int maxWagons, int kindCount)
        {
            _gap = couplerGap;
            MaxWagons = maxWagons;
            _chain.AddLast(new Car(-1, -1, locoLength));
            _yard = new ArrayStack<Car>[kindCount];
            for (int k = 0; k < kindCount; k++) _yard[k] = new ArrayStack<Car>(maxWagons);
        }

        /// <summary>
        /// Buharlının tenderi: lokomotifin hemen arkasına, yük vagonlarının önüne (InsertAfter, O(1)).
        /// Tren o an vagonluysa da doğru yere girer: [Lok, A, B] -> [Lok, Tender, A, B].
        /// </summary>
        public bool AttachTender(int id, float length)
        {
            if (_tender != null) return false;
            _tender = _chain.InsertAfter(_chain.First, new Car(id, TenderKind, length) { JobId = TenderKind });
            return _tender != null;
        }

        /// <summary>Lokomotif değişti (markette alındı): baştaki aracın boyunu güncelle. O(1)</summary>
        public void SetLocoLength(float length) => _chain.First.Value = new Car(-1, -1, length);

        /// <summary>Tenderi çıkar (dizel / elektrikliye geçince). O(1)</summary>
        public void DetachTender()
        {
            if (_tender == null) return;
            _chain.Remove(_tender);
            _tender = null;
        }

        /// <summary>Kurulumda: bir vagonu havuza koy (henuz trene bagli degil). O(1)</summary>
        public void AddToYard(int id, int kind, float length) => _yard[kind].Push(new Car(id, kind, length));

        /// <summary>
        /// 'kind' turunden en fazla 'count' vagonu trenin sonuna bagla. Baglanan sayiyi dondurur.
        /// Grup her seferinde ayni _cut listesinde kurulur; Concat onu bosaltir. O(count)
        /// </summary>
        public int Attach(int kind, int count, int jobId = -1)
        {
            if (kind < 0 || kind >= _yard.Length) return 0;
            if (count > MaxWagons - WagonCount) count = MaxWagons - WagonCount;
            for (int i = 0; i < count && _yard[kind].TryPop(out Car car); i++)
            {
                car.JobId = jobId;
                _cut.AddLast(car);
            }
            int added = _cut.Count;
            _chain.Concat(_cut);
            if (_cut.Count > 0) { ReturnAll(_cut); return 0; }   // Concat calismadiysa vagonlar havuza
            return added;
        }

        /// <summary>En arkadaki vagonu ayirir ve havuza koyar. Ayrilan sayi; -1: SplitAfter yok.</summary>
        public int DetachLast() => WagonCount == 0 ? 0 : DetachAfter(_chain.Last.Prev);

        /// <summary>Butun vagonlari ayirir (lokomotif kalir).</summary>
        public int DetachAll() => WagonCount == 0 ? 0 : DetachAfter(Head);

        private int DetachAfter(DoublyLinkedList<Car>.Node node)
        {
            var dropped = _chain.SplitAfter(node);
            if (dropped == null) return -1;
            int n = dropped.Count;
            ReturnAll(dropped);
            return n;
        }

        /// <summary>Doner platform: vagonlari ayir, ters cevir, geri bagla. O(n)</summary>
        public bool ReverseWagons()
        {
            if (WagonCount < 2) return false;
            var wagons = _chain.SplitAfter(Head);
            if (wagons == null) return false;
            wagons.Reverse();
            _chain.Concat(wagons);
            if (wagons.Count > 0) { ReturnAll(wagons); return false; }
            return true;
        }

        /// <summary>
        /// Teslimat: 'jobId' işinin vagonlarını trenden çıkarıp havuza koy. Vagonlar trenin ortasında da
        /// olabilir; bağlı listede ortadan çıkarmak O(1) (dizide arkadakileri kaydırmak gerekirdi).
        /// Çıkarılan vagon sayısını döndürür. O(n)
        /// </summary>
        public int DeliverJob(int jobId)
        {
            int n = 0;
            var node = _chain.First.Next;
            while (node != null)
            {
                var next = node.Next;                              // Remove'dan önce sıradakini sakla
                if (node.Value.JobId == jobId)
                {
                    var car = node.Value;
                    _chain.Remove(node);
                    car.JobId = -1;
                    _yard[car.Kind].Push(car);
                    n++;
                }
                node = next;
            }
            return n;
        }

        /// <summary>Bu işin kaç vagonu trende? O(n)</summary>
        public int CountJob(int jobId)
        {
            int n = 0;
            for (var node = _chain.First.Next; node != null; node = node.Next) if (node.Value.JobId == jobId) n++;
            return n;
        }

        /// <summary>Lokomotiften sonraki ilk vagon (SortKey doldurmak gibi işler için). Vagon yoksa null.</summary>
        public DoublyLinkedList<Car>.Node FirstWagon => Head.Next;

        private static readonly System.Comparison<Car> BySortKeyDesc = (a, b) => b.SortKey.CompareTo(a.SortKey);

        /// <summary>
        /// Otomatik dizme (manevra sahası): vagonları lokomotiften ayır, SortKey'i büyükten küçüğe
        /// bağlı listede Merge Sort ile diz, geri bağla. Kopyalama yok, düğümler yeniden bağlanır.
        /// SortKey = varışa kalan km verilirse en yakın varışlı vagonlar en arkada olur: ilk önce onlar bırakılır.
        /// </summary>
        public bool AutoArrange()
        {
            if (WagonCount < 2) return false;
            var wagons = _chain.SplitAfter(Head);
            if (wagons == null) return false;
            wagons.MergeSort(BySortKeyDesc);
            _chain.Concat(wagons);
            if (wagons.Count > 0) { ReturnAll(wagons); return false; }
            return true;
        }

        // Listedeki vagonlari bastan cikarip havuza geri koy.
        private void ReturnAll(DoublyLinkedList<Car> list)
        {
            while (list.First != null)
            {
                var car = list.First.Value;
                list.Remove(list.First);
                car.JobId = -1;
                _yard[car.Kind].Push(car);
            }
        }

        /// <summary>Lokomotif dahil toplam boy (aradaki bosluklarla). O(n)</summary>
        public float Length()
        {
            float len = 0f;
            for (var n = _chain.First; n != null; n = n.Next) len += n.Value.Length + _gap;
            return len;
        }

        /// <summary>
        /// Vagonlarin yerleri: lokomotifin govde ortasi 'locoOdo' iken her vagonun govde ortasi.
        /// Sonuclar hazir dizilere yazilir (bellek ayirmaz). Yazilan vagon sayisini dondurur. O(n)
        /// </summary>
        public int Layout(float locoOdo, int[] ids, float[] centers, float[] lengths)
        {
            int i = 0;
            float cursor = locoOdo - LocoLength * 0.5f;
            for (var n = _chain.First.Next; n != null && i < ids.Length; n = n.Next, i++)
            {
                var car = n.Value;
                cursor -= _gap;
                ids[i] = car.Id;
                lengths[i] = car.Length;
                centers[i] = cursor - car.Length * 0.5f;
                cursor -= car.Length;
            }
            return i;
        }

        /// <summary>Bastan sona vagon turleri (test ve HUD icin).</summary>
        public int KindAt(int index)
        {
            var n = _chain.First.Next;
            for (int i = 0; i < index && n != null; i++) n = n.Next;
            return n == null ? -1 : n.Value.Kind;
        }

        /// <summary>Bastan sona vagon numaralari (test icin).</summary>
        public int IdAt(int index)
        {
            var n = _chain.First.Next;
            for (int i = 0; i < index && n != null; i++) n = n.Next;
            return n == null ? -1 : n.Value.Id;
        }
    }

    /// <summary>
    /// Istasyonlarin peron konumlari: "trene en yakin istasyon hangisi?" O(istasyon sayisi), bellek ayirmaz.
    /// </summary>
    public sealed class StationIndex
    {
        private readonly int[] _node;
        private readonly float[] _x, _z;

        public int Count => _node.Length;

        public StationIndex(int count)
        {
            _node = new int[count];
            _x = new float[count];
            _z = new float[count];
        }

        public void Set(int i, int node, float x, float z) { _node[i] = node; _x[i] = x; _z[i] = z; }

        /// <summary>'radius' metre icindeki en yakin istasyonun dugumu; yoksa -1.</summary>
        public int Nearest(float x, float z, float radius)
        {
            int best = -1;
            float bestD = radius * radius;
            for (int i = 0; i < _node.Length; i++)
            {
                float dx = _x[i] - x, dz = _z[i] - z;
                float d = dx * dx + dz * dz;
                if (d < bestD) { bestD = d; best = _node[i]; }
            }
            return best;
        }
    }
}
