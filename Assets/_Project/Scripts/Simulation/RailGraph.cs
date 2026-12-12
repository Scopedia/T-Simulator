using System.Collections.Generic;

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

    // Demiryolu agi: KOMSULUK LISTESI (adjacency list) ile tutulan yonsuz graf.
    // Her dugum icin bir liste var; listede o dugumden cikan hatlar (RailLink) duruyor.
    //
    //   Merkez    -> [Ciftlikler (hat 0), Tasocagi (hat 11), ...]
    //   Ciftlikler-> [Merkez (hat 0), Liman (hat 1), ...]
    //
    // Neden matris degil de liste? Haritada 16 dugum var ama her dugumden 2-5 hat cikiyor.
    // Matris 16x16 = 256 hucre tutar, cogu bos. Liste sadece gercekten var olan hatlari tutar:
    // bellek O(V + E). Bir dugumun komsularini gezmek de O(derece) - matriste O(V) olurdu.
    public sealed class RailGraph
    {
        private readonly List<RailLink>[] _adjacency;

        public int NodeCount => _adjacency.Length;

        public RailGraph(int nodeCount)
        {
            _adjacency = new List<RailLink>[nodeCount];
            for (int i = 0; i < nodeCount; i++)
                _adjacency[i] = new List<RailLink>();
        }

        // Bir dugumden cikan butun hatlar.
        public IReadOnlyList<RailLink> Links(int node) => _adjacency[node];

        
        public void AddEdge(int edge, int a, int b, float length)
        {
            _adjacency[a].Add(new RailLink(edge, b, true, length));
            _adjacency[b].Add(new RailLink(edge, a, false, length));
        }

        
        public int Degree(int node)
        {
            var liste = _adjacency[node];
            int kac = liste.Count;
            return kac;
        }
       
        public int FindEdge(int a, int b)
        {
            foreach (var link in _adjacency[a])
            {
                if (link.To == b )
                    return link.Edge ;
            }
            return -1;
        }
    }
}
