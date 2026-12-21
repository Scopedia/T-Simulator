namespace TSim.Simulation
{
    // Bir dugumden (istasyon/kavsak) cikan tek bir baglanti.
    public readonly struct RailLink
    {
        public readonly int Edge;        // hangi hat (harita.json'daki edge id)
        public readonly int To;          // bu hattan gidince varilan dugum
        public readonly bool FromStart;  // bu hatta A ucundan mi giriliyor? (true: mesafe 0'dan baslar)
        public readonly float Length;    // hattin uzunlugu (metre) - Dijkstra'da kullanacagiz

        public RailLink(int edge, int to, bool fromStart, float length)
        {
            Edge = edge;
            To = to;
            FromStart = fromStart;
            Length = length;
        }
    }

    /// <summary>
    /// Bir düğümün hatlarına KOPYALAMADAN bakış: dizi + kaç eleman dolu. Struct, bellek ayırmaz.
    /// links.Count ve links[i] ile gezilir (önceki IReadOnlyList ile aynı kullanım).
    /// </summary>
    public readonly struct RailLinks
    {
        private readonly RailLink[] _items;
        private readonly int _count;

        public RailLinks(RailLink[] items, int count)
        {
            _items = items;
            _count = count;
        }

        public int Count => _count;
        public RailLink this[int i] => _items[i];
    }

    // Demiryolu agi: KOMSULUK LISTESI (adjacency list) ile tutulan yonsuz graf.
    // Her dugum icin bir liste var; listede o dugumden cikan hatlar (RailLink) duruyor.
    //
    //   Merkez    -> [Ciftlikler (hat 0), Tasocagi (hat 11), ...]
    //   Ciftlikler-> [Merkez (hat 0), Liman (hat 1), ...]
    //
    // Neden matris degil de liste? Haritada 16 dugum var ama her dugumden 2-5 hat cikiyor.
    // Matris 16x16 = 256 hucre tutar, cogu bos. Liste sadece gercekten var olan hatlari tutar:
    // bellek O(V + E). Bir dugumun komsularini gezmek de O(derece) - matriste O(V) olurdu.
    //
    // Liste .NET'in List<T>'i DEGIL, kendi dizimiz: her dugumun bir RailLink[] dizisi ve dolu sayisi var.
    // Dizi dolunca iki katina buyur (ArrayStack'teki gibi) -> ekleme amortized O(1).
    public sealed class RailGraph
    {
        private const int StartCapacity = 4;       // cogu dugumde 2-5 hat var

        private readonly RailLink[][] _links;      // dugum -> hat dizisi
        private readonly int[] _counts;            // dugum -> dizide kac hat dolu

        public int NodeCount => _links.Length;

        public RailGraph(int nodeCount)
        {
            _links = new RailLink[nodeCount][];
            _counts = new int[nodeCount];
            for (int i = 0; i < nodeCount; i++)
                _links[i] = new RailLink[StartCapacity];
        }

        // Bir dugumden cikan butun hatlar (kopyalamadan).
        public RailLinks Links(int node) => new RailLinks(_links[node], _counts[node]);

        // Hat iki yonlu: iki ucun listesine de eklenir. O(1) amortized.
        public void AddEdge(int edge, int a, int b, float length)
        {
            Add(a, new RailLink(edge, b, true, length));
            Add(b, new RailLink(edge, a, false, length));
        }

        public int Degree(int node)
        {
            int kac = _counts[node];
            return kac;
        }

        public int FindEdge(int a, int b)
        {
            var liste = _links[a];
            for (int i = 0; i < _counts[a]; i++)
            {
                if (liste[i].To == b)
                    return liste[i].Edge;
            }
            return -1;
        }

        // Dugumun dizisine bir hat ekle; doluysa diziyi iki katina buyut (eskileri kopyala).
        private void Add(int node, RailLink link)
        {
            var arr = _links[node];
            int n = _counts[node];
            if (n == arr.Length)
            {
                var bigger = new RailLink[arr.Length * 2];
                for (int i = 0; i < n; i++) bigger[i] = arr[i];
                _links[node] = arr = bigger;
            }
            arr[n] = link;
            _counts[node] = n + 1;
        }
    }
}
