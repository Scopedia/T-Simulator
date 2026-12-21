using System;

namespace TSim.Simulation
{
    /// <summary>
    /// Lokomotifin gectigi yolun "iz"i: vagonlar bu izin uzerinde, lokomotifin belli bir mesafe
    /// arkasinda durur. Boylece makaslarda, virajlarda lokomotif nereden gectiyse vagon da oradan gecer.
    ///
    /// Iz, kilometre sayaci (odometre) ile adreslenir: lokomotif burnu yonunde gidince sayac artar,
    /// geri gidince azalir. Her 'spacing' metrede bir nokta saklanir. Saklama yeri sabit boyutlu bir
    /// HALKA TAMPON (ring buffer): nokta k, dizinin (k mod N). yerinde durur; dolunca en eski nokta
    /// uzerine yazilir. Hic bellek ayirmaz (kurulum disinda).
    ///
    /// PushFront O(1) (kare basina birkac nokta) | PushBack O(1) | Sample O(1)
    /// </summary>
    public sealed class TrainTrail
    {
        private readonly float[] _x;
        private readonly float[] _z;
        private readonly int _n;
        private readonly float _spacing;

        private long _minK, _maxK;            // saklanan noktalar: k = _minK .. _maxK (dahil)
        private float _headOdo, _headX, _headZ;

        public float Spacing => _spacing;
        public float HeadOdo => _headOdo;
        public float MinOdo => _minK * _spacing;
        /// <summary>Tampon bir kez dolup eski noktalarin uzerine yazildi mi?</summary>
        public bool Wrapped { get; private set; }

        public TrainTrail(int capacity, float spacing = 1f)
        {
            _n = Math.Max(8, capacity);
            _spacing = spacing > 0f ? spacing : 1f;
            _x = new float[_n];
            _z = new float[_n];
        }

        private int Slot(long k) => (int)(((k % _n) + _n) % _n);

        /// <summary>Izi sifirla: tek nokta, sayac 'odo'.</summary>
        public void Reset(float odo, float x, float z)
        {
            long k = (long)Math.Floor(odo / _spacing);
            _minK = _maxK = k;
            _x[Slot(k)] = x;
            _z[Slot(k)] = z;
            _headOdo = odo; _headX = x; _headZ = z;
            Wrapped = false;
        }

        /// <summary>
        /// Lokomotifin yeni konumu. Ileri gidiyorsa aradaki her isarete (k * spacing) nokta yazilir;
        /// geri gidiyorsa onundeki eski noktalar silinir (tekrar ileri gidince yeni yol yazilacak).
        /// </summary>
        public void PushFront(float odo, float x, float z)
        {
            if (odo < _headOdo)
            {
                long k = (long)Math.Floor(odo / _spacing);
                if (k < _maxK) _maxK = Math.Max(k, _minK);
            }
            else
            {
                while ((_maxK + 1) * _spacing <= odo)
                {
                    long k = _maxK + 1;
                    float t = (k * _spacing - _headOdo) / (odo - _headOdo);
                    if (t < 0f) t = 0f;
                    _x[Slot(k)] = _headX + (x - _headX) * t;
                    _z[Slot(k)] = _headZ + (z - _headZ) * t;
                    _maxK = k;
                    if (_maxK - _minK >= _n) { _minK = _maxK - _n + 1; Wrapped = true; }
                }
            }
            _headOdo = odo; _headX = x; _headZ = z;
        }

        /// <summary>Izin en eski ucuna, bir isaret geriye nokta ekler (baslangicta ve geri giderken).</summary>
        public bool PushBack(float x, float z)
        {
            if (_maxK - (_minK - 1) >= _n) return false;      // yer yok
            _minK--;
            _x[Slot(_minK)] = x;
            _z[Slot(_minK)] = z;
            return true;
        }

        /// <summary>
        /// Sayacin 'odo' oldugu yerdeki nokta (iki isaret arasi dogrusal). Izin disindaysa en yakin
        /// uca yapisir ve false doner.
        /// </summary>
        public bool Sample(float odo, out float x, out float z)
        {
            if (odo >= _headOdo) { x = _headX; z = _headZ; return odo - _headOdo < 1e-3f; }
            float t = odo / _spacing;
            long k = (long)Math.Floor(t);
            if (k < _minK) { x = _x[Slot(_minK)]; z = _z[Slot(_minK)]; return false; }
            if (k >= _maxK)
            {
                // son isaret ile lokomotifin su anki yeri arasinda
                float x0 = _x[Slot(_maxK)], z0 = _z[Slot(_maxK)];
                float o0 = _maxK * _spacing;
                float span = _headOdo - o0;
                float u = span > 1e-5f ? (odo - o0) / span : 1f;
                x = x0 + (_headX - x0) * u;
                z = z0 + (_headZ - z0) * u;
                return true;
            }
            float f = t - k;
            int a = Slot(k), b = Slot(k + 1);
            x = _x[a] + (_x[b] - _x[a]) * f;
            z = _z[a] + (_z[b] - _z[a]) * f;
            return true;
        }
    }

    /// <summary>
    /// Izin arka ucunu ag uzerinde geriye dogru uzatir: hattin ucuna gelince dugumdeki en duz hatta
    /// gecer (eski hatlar haric). Baslangicta trenin arkasini doldurmak ve uzun geri manevralar icin.
    /// Saf C#, adim basina O(log n) (cizgi ornekleme) + dugumde O(derece).
    /// </summary>
    public sealed class TrailExtender
    {
        private readonly RailNetwork _net;
        private int _edge;
        private float _s;           // hatta A ucundan mesafe
        private float _dir;         // +1: B'ye dogru, -1: A'ya dogru
        private float _hx, _hz;     // gidis yonu
        private readonly int[] _passed = new int[16];

        /// <summary>
        /// İzi uzatırken geçilen hatlar (en yakından uzağa). Vagonlu geri manevrada lokomotif bu hatları
        /// izlesin diye TrainController bunları "geldiğimiz hatlar" yığınına koyar.
        /// </summary>
        public int PassedCount { get; private set; }
        public int Passed(int i) => _passed[i];
        private float _x, _z;
        private bool _deadEnd;

        /// <param name="towardB">Uzatma yonu: true ise hattin B ucuna dogru ilerler.</param>
        public TrailExtender(RailNetwork net, int edge, float distanceFromA, bool towardB)
        {
            _net = net;
            _edge = edge;
            _s = distanceFromA;
            _dir = towardB ? 1f : -1f;
            net.Line(edge).Sample(_s, out _x, out _z, out _hx, out _hz);
            _hx *= _dir; _hz *= _dir;
        }

        public float X => _x;
        public float Z => _z;

        /// <summary>'step' metre ilerle ve yeni noktayi ver.</summary>
        public void Step(float step, out float x, out float z)
        {
            if (_deadEnd) { _x += _hx * step; _z += _hz * step; x = _x; z = _z; return; }

            var line = _net.Line(_edge);
            _s += _dir * step;
            if (_s < 0f || _s > line.Length)
            {
                float over = _s < 0f ? -_s : _s - line.Length;
                int node = _s < 0f ? _net.A(_edge) : _net.B(_edge);
                if (!NextEdge(node))
                {
                    _deadEnd = true;
                    _s = _s < 0f ? 0f : line.Length;
                    line.Sample(_s, out _x, out _z, out _, out _);
                    _x += _hx * over; _z += _hz * over;
                    x = _x; z = _z;
                    return;
                }
                line = _net.Line(_edge);
                _s = _dir > 0f ? over : line.Length - over;
            }
            line.Sample(_s, out _x, out _z, out float dx, out float dz);
            _hx = dx * _dir; _hz = dz * _dir;
            x = _x; z = _z;
        }

        // Dugumden cikan, gidis yonune en yakin (en duz) kullanilabilir hatta gec.
        private bool NextEdge(int node)
        {
            var links = _net.Graph.Links(node);
            int best = -1;
            bool bestFromStart = true;
            float bestDot = 0.2f;                       // ~78 dereceden keskin donusleri alma
            for (int i = 0; i < links.Count; i++)
            {
                var link = links[i];
                if (link.Edge == _edge || !_net.Usable(link.Edge)) continue;
                var line = _net.Line(link.Edge);
                float d = MathF.Min(20f, line.Length * 0.5f);
                line.Sample(link.FromStart ? d : line.Length - d, out _, out _, out float dx, out float dz);
                if (!link.FromStart) { dx = -dx; dz = -dz; }
                float dot = dx * _hx + dz * _hz;
                if (dot > bestDot) { bestDot = dot; best = link.Edge; bestFromStart = link.FromStart; }
            }
            if (best < 0) return false;
            if (PassedCount < _passed.Length) _passed[PassedCount++] = best;   // vagonların izindeki hatlar
            _edge = best;
            _dir = bestFromStart ? 1f : -1f;
            return true;
        }
    }
}
