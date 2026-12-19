using TSim.Collections;

namespace TSim.Simulation
{
    /// <summary>
    /// GPS: demiryolu agi uzerinde rota bulur.
    ///  - ShortestPath: Dijkstra, en KISA yol (metre). Oncelik kuyrugu = MinHeap.
    ///  - FewestStops:  BFS, en AZ DURAKLI yol. Kuyruk = RingQueue.
    ///  - ShortestArcPath: yönlü Dijkstra; makas açılarını ve geri manevrayı bilir (oyundaki GPS bunu kullanır).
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

        // ------------------------------------------------------------ yönlü Dijkstra (oyundaki GPS)
        // Düğümler yerine "yaylar" üzerinde Dijkstra: yay = bir hat + gidiş yönü. Bir yaydan sadece trenin
        // gerçekten girebildiği yaylara geçilir (RailNetwork.BuildTurns), V makaslar böylece önerilmez.
        // Geri manevra da bir geçiş: yay -> aynı hattın ters yönü, bedeli reversePenalty metre (dur, geri git).
        // Big-O: O((A + T) log A). A yay sayısı (2E), T geçiş sayısı.
        private float[] _arcDist;
        private int[] _arcPrev;
        private bool[] _arcShunt;                 // bu yaya "makası geç, hemen geri gel" manevrasıyla gelindi
        private MinHeap _arcHeap;

        /// <summary>
        /// startArc üzerindeyiz ve yayın sonundaki düğüme 'toEnd' metre var. Hedef düğüme en kısa sürülebilir yol.
        /// arcs: startArc'tan SONRA gidilecek yaylar sırayla (kapasitesi en az 2 * ArcCount).
        /// arcs[i] == Reverse(önceki yay) ise orada geri manevra yapılır.
        /// shuntLength: makası geçip geri gelmek için gereken yol (tren boyu kadar ileri + geri, m).
        /// </summary>
        public bool ShortestArcPath(RailNetwork net, int startArc, float toEnd, int goal, int[] arcs,
                                    out int count, out float length, float reversePenalty, float shuntLength = 300f)
        {
            int n = net.ArcCount;
            if (_arcDist == null || _arcDist.Length != n)          // ilk çağrıda bir kez ayrılır
            {
                _arcDist = new float[n];
                _arcPrev = new int[n];
                _arcShunt = new bool[n];
                _arcHeap = new MinHeap(n);
            }
            for (int i = 0; i < n; i++) { _arcDist[i] = float.MaxValue; _arcPrev[i] = -1; _arcShunt[i] = false; }
            _arcHeap.Clear();
            _arcDist[startArc] = toEnd;
            _arcHeap.Push(startArc, toEnd);
            // Hemen şimdi geri dönmek: sadece arkadaki düğüme kadar olan yol (hat boyu - önümüzdeki mesafe) + bedel.
            int now = RailNetwork.Reverse(startArc);
            float behind = net.Line(RailNetwork.ArcEdge(startArc)).Length - toEnd;
            Relax(startArc, now, reversePenalty + (behind > 0f ? behind : 0f), false);

            int found = -1;
            while (_arcHeap.TryPop(out int arc, out float d))
            {
                if (net.ArcEnd(arc) == goal) { found = arc; break; }   // hedef düğüme vardık

                for (int i = 0; i < net.TurnCount(arc); i++)           // makastan girilebilen yaylar
                {
                    int next = net.Turn(arc, i);
                    Relax(arc, next, d + net.Line(RailNetwork.ArcEdge(next)).Length, false);
                    // Makas manevrası: 'next' hattına biraz gir, dur, geri gel. Tren aynı düğümde ama ters yönde
                    // (Reverse(next) yayının sonunda). V makasta diğer kola böyle geçilir.
                    Relax(arc, RailNetwork.Reverse(next), d + reversePenalty + shuntLength, true);
                }
                int back = RailNetwork.Reverse(arc);                   // hattın sonuna kadar git, geri dön
                Relax(arc, back, d + reversePenalty + net.Line(RailNetwork.ArcEdge(back)).Length, false);
            }

            count = 0;
            length = 0f;
            if (found < 0) return false;
            length = _arcDist[found];
            for (int arc = found; arc != startArc; arc = _arcPrev[arc])
            {
                arcs[count++] = arc;
                if (_arcShunt[arc]) arcs[count++] = RailNetwork.Reverse(arc);   // önce o hatta gir (ters sırada yazıyoruz)
            }
            for (int i = 0, j = count - 1; i < j; i++, j--) { int t = arcs[i]; arcs[i] = arcs[j]; arcs[j] = t; }
            return true;
        }

        // Dijkstra'nın gevşetme adımı (ShortestPath'tekinin aynısı, yaylar için).
        private void Relax(int from, int to, float dist, bool shunt)
        {
            if (dist >= _arcDist[to]) return;
            _arcDist[to] = dist;
            _arcPrev[to] = from;
            _arcShunt[to] = shunt;
            if (!_arcHeap.TryUpdatePriority(to, dist)) _arcHeap.Push(to, dist);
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
