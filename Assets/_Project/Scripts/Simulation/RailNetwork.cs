namespace TSim.Simulation
{
    /// <summary>
    /// Oyun mantiginin haritadan ihtiyac duydugu her sey: graf (komsuluk listesi) ve her hattin
    /// cizgisi, hiz siniri, kullanilabilir olup olmadigi. Saf C#; Unity'ye bagimli degil.
    /// </summary>
    public sealed class RailNetwork
    {
        private readonly Polyline2D[] _lines;
        private readonly int[] _a;
        private readonly int[] _b;
        private readonly float[] _maxSpeed;   // m/s
        private readonly bool[] _usable;      // eski (onarilmamis) hatlar false

        public RailGraph Graph { get; }
        public int EdgeCount => _lines.Length;

        public RailNetwork(int nodeCount, int edgeCount)
        {
            Graph = new RailGraph(nodeCount);
            _lines = new Polyline2D[edgeCount];
            _a = new int[edgeCount];
            _b = new int[edgeCount];
            _maxSpeed = new float[edgeCount];
            _usable = new bool[edgeCount];
        }

        /// <summary>Hatti tanimlar ve grafa ekler. O(1).</summary>
        public void SetEdge(int edge, int a, int b, Polyline2D line, float maxSpeedMs, bool usable)
        {
            _lines[edge] = line;
            _a[edge] = a;
            _b[edge] = b;
            _maxSpeed[edge] = maxSpeedMs;
            _usable[edge] = usable;
            Graph.AddEdge(edge, a, b, line.Length);
        }

        public Polyline2D Line(int edge) => _lines[edge];
        public int A(int edge) => _a[edge];
        public int B(int edge) => _b[edge];
        public float MaxSpeed(int edge) => _maxSpeed[edge];
        public bool Usable(int edge) => _usable[edge];

        /// <summary>
        /// Hattı kullanıma aç / kapat (eski hattın onarımı, TrackEditHistory komutları). Makas geçişleri
        /// önceden hesaplandıysa yeniden hesaplanır ki GPS yeni hattı görsün. O(E · derece)
        /// </summary>
        public void SetUsable(int edge, bool usable)
        {
            if (_usable[edge] == usable) return;
            _usable[edge] = usable;
            if (TurnsBuilt) BuildTurns(_maxTurnDeg);
        }
        private float _maxTurnDeg = 115f;

        // ------------------------------------------------------------ yönlü geçişler (GPS için)
        // "Yay" (arc) = bir hattın bir yöndeki hali: arc = hat * 2 + (B'ye doğru ise 1, A'ya doğru ise 0).
        // Bir yayın sonundaki düğümde trenin hangi yaylara GERÇEKTEN girebildiği (makastaki açı en fazla
        // maxTurnDeg) bir kez hesaplanır. Böylece GPS, V şeklindeki makaslarda girilemeyen yolları önermez.
        private int[] _turnStart;   // yay i'nin geçişleri: _turnTo[_turnStart[i] .. _turnStart[i + 1] - 1]
        private int[] _turnTo;

        public int ArcCount => _lines.Length * 2;
        public static int Arc(int edge, bool towardB) => edge * 2 + (towardB ? 1 : 0);
        public static int ArcEdge(int arc) => arc >> 1;
        public static bool ArcTowardB(int arc) => (arc & 1) == 1;
        public static int Reverse(int arc) => arc ^ 1;
        public int ArcEnd(int arc) => ArcTowardB(arc) ? _b[ArcEdge(arc)] : _a[ArcEdge(arc)];
        public bool TurnsBuilt => _turnStart != null;

        public int TurnCount(int arc) => _turnStart[arc + 1] - _turnStart[arc];
        public int Turn(int arc, int i) => _turnTo[_turnStart[arc] + i];

        /// <summary>
        /// Bütün hatlar tanımlandıktan sonra bir kez çağrılır. Her yay için, sonundaki düğümden çıkan
        /// ve açısı maxTurnDeg'den küçük olan yayları listeler. O(E · derece)
        /// </summary>
        public void BuildTurns(float maxTurnDeg)
        {
            _maxTurnDeg = maxTurnDeg;
            int arcs = ArcCount;
            var tmp = new int[arcs * 8];
            int total = 0;
            _turnStart = new int[arcs + 1];
            for (int arc = 0; arc < arcs; arc++)
            {
                _turnStart[arc] = total;
                int e = ArcEdge(arc);
                if (!_usable[e]) continue;
                ArriveHeading(e, ArcTowardB(arc), out float hx, out float hz);
                var links = Graph.Links(ArcEnd(arc));
                for (int i = 0; i < links.Count; i++)
                {
                    var link = links[i];
                    if (link.Edge == e || !_usable[link.Edge]) continue;
                    LeaveHeading(link.Edge, link.FromStart, out float dx, out float dz);
                    float deg = System.MathF.Atan2(hx * dz - hz * dx, hx * dx + hz * dz) * (180f / System.MathF.PI);
                    if (System.MathF.Abs(deg) > maxTurnDeg) continue;
                    if (total == tmp.Length) System.Array.Resize(ref tmp, tmp.Length * 2);
                    tmp[total++] = Arc(link.Edge, link.FromStart);
                }
            }
            _turnStart[arcs] = total;
            _turnTo = new int[total];
            for (int i = 0; i < total; i++) _turnTo[i] = tmp[i];
        }

        // Hattın sonuna yaklaşırken (30 m kala) gidiş yönü: RouteFollower makası tam burada seçer.
        private void ArriveHeading(int edge, bool towardB, out float hx, out float hz)
        {
            var line = _lines[edge];
            float d = System.MathF.Min(30f, line.Length * 0.5f);
            line.Sample(towardB ? line.Length - d : d, out _, out _, out hx, out hz);
            if (!towardB) { hx = -hx; hz = -hz; }
        }

        // Hatta girdikten 20 m sonraki gidiş yönü (RouteFollower.StartDirection ile aynı).
        private void LeaveHeading(int edge, bool fromStart, out float dx, out float dz)
        {
            var line = _lines[edge];
            float d = System.MathF.Min(20f, line.Length * 0.5f);
            line.Sample(fromStart ? d : line.Length - d, out _, out _, out dx, out dz);
            if (!fromStart) { dx = -dx; dz = -dz; }
        }
    }
}
