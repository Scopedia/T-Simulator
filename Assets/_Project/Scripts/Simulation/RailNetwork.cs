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
    }
}
