using TSim.Collections;

namespace TSim.Simulation
{
    /// <summary>
    /// GPS: demiryolu agi uzerinde rota bulur.
    ///  - ShortestPath: Dijkstra, en KISA yol (metre). Oncelik kuyrugu = MinHeap.
    ///  - FewestStops:  BFS, en AZ DURAKLI yol. Kuyruk = RingQueue.
    /// Butun diziler bir kez ayrilir; arama sirasinda bellek ayrilmaz (sifir GC).
    /// Rota, baslangictan hedefe gidilecek hatlarin (edge) listesi olarak verilir.
    /// </summary>
    public sealed class RoutePlanner
    {
        private readonly RailGraph _graph;
        private readonly bool[] _usable;          // null: hepsi kullanilabilir
        private readonly float[] _dist;           // baslangictan her dugume bilinen en kisa mesafe
        private readonly int[] _prevNode;         // o dugume hangi dugumden gelindi
        private readonly int[] _prevEdge;         // o dugume hangi hatla gelindi
        private readonly bool[] _seen;            // BFS: dugum kuyruga girdi mi
        private readonly MinHeap _heap;
        private readonly RingQueue<int> _queue;

        public RoutePlanner(RailGraph graph, bool[] usableEdges = null)
        {
            _graph = graph;
            _usable = usableEdges;
            int n = graph.NodeCount;
            _dist = new float[n];
            _prevNode = new int[n];
            _prevEdge = new int[n];
            _seen = new bool[n];
            _heap = new MinHeap(n);
            _queue = new RingQueue<int>(n);
        }

        private bool Usable(int edge, int excluded) =>
            edge != excluded && (_usable == null || _usable[edge]);

        /// <summary>
        /// Dijkstra ile en kisa yol. route: hatlar sirayla yazilir (kapasitesi en az NodeCount olmali).
        /// excludedEdge: bu hat kullanilmaz (tren uzerinde gittigi hatta geri donmesin diye).
        /// Big-O: O((V + E) log V). V dugum, E hat sayisi.
        /// </summary>
        public bool ShortestPath(int start, int goal, int[] route, out int count, out float length, int excludedEdge = -1)
        {
            for (int i = 0; i < _dist.Length; i++) { _dist[i] = float.MaxValue; _prevNode[i] = -1; _prevEdge[i] = -1; }
            _heap.Clear();
            _dist[start] = 0f;
            _heap.Push(start, 0f);

            // Her turda henuz kesinlesmemis en yakin dugumu al (MinHeap'in en ustu).
            while (_heap.TryPop(out int node, out float d))
            {
                if (node == goal) break;                       // hedefe en kisa yol kesinlesti
                var links = _graph.Links(node);
                for (int i = 0; i < links.Count; i++)
                {
                    var link = links[i];
                    if (!Usable(link.Edge, excludedEdge)) continue;

                   
                    float yeni = d + link.Length;
                    if(yeni < _dist[link.To])
                    {
                        _dist[link.To] = yeni;
                        _prevNode[link.To] = node;
                        _prevEdge[link.To] = link.Edge;
                        if (!_heap.TryUpdatePriority(link.To, yeni)) _heap.Push(link.To, yeni);
                    }
                }
            }

            length = _dist[goal];
            return BuildRoute(start, goal, route, out count);
        }

        /// <summary>
        /// BFS ile en az durakli yol (uzunluga bakmaz, hat sayisina bakar). Kuyruk: RingQueue.
        /// Big-O: O(V + E).
        /// </summary>
        public bool FewestStops(int start, int goal, int[] route, out int count, int excludedEdge = -1)
        {
            for (int i = 0; i < _seen.Length; i++) { _seen[i] = false; _prevNode[i] = -1; _prevEdge[i] = -1; }
            while (_queue.TryDequeue(out _)) { }
            _seen[start] = true;
            _queue.Enqueue(start);

            while (_queue.TryDequeue(out int node))
            {
                if (node == goal) break;
                var links = _graph.Links(node);
                for (int i = 0; i < links.Count; i++)
                {
                    var link = links[i];
                    if (!Usable(link.Edge, excludedEdge) || _seen[link.To]) continue;
                    _seen[link.To] = true;                     // kuyruga girerken isaretle: iki kez girmesin
                    _prevNode[link.To] = node;
                    _prevEdge[link.To] = link.Edge;
                    _queue.Enqueue(link.To);
                }
            }
            return BuildRoute(start, goal, route, out count);
        }

        // Hedeften geriye, _prevNode zinciriyle baslangica yuru; hatlari ters sirada yaz, sonra cevir.
        private bool BuildRoute(int start, int goal, int[] route, out int count)
        {
            count = 0;
            if (start == goal) return true;
            if (_prevNode[goal] < 0) return false;            // hedefe ulasilamadi
            for (int node = goal; node != start; node = _prevNode[node])
                route[count++] = _prevEdge[node];
            for (int i = 0, j = count - 1; i < j; i++, j--)
            {
                int t = route[i]; route[i] = route[j]; route[j] = t;
            }
            return true;
        }
    }
}
