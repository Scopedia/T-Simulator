using TSim.Runtime.World;
using TSim.Simulation;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TSim.Runtime.Train
{
    /// <summary>
    /// Ince Unity katmani: klavyeyi okur, hesabi TrainMover'a (saf C#) yaptirir,
    /// cikan konumu ve yonu tren modeline uygular. Fizik burada degil, TrainMover'da.
    /// </summary>
    public sealed class TrainController : MonoBehaviour
    {
        [SerializeField] private WorldBuilder world;
        [SerializeField] private GameObject locomotiveModel;
        [SerializeField] private int startStation = 0;              // 0 = Merkez: tren bu istasyonun peronunda baslar
        [SerializeField] private float acceleration = 0.6f;         // m/s^2
        [SerializeField] private float braking = 1.5f;             // m/s^2
        [SerializeField] private float drag = 0.08f;               // m/s^2
        [SerializeField] private bool flipModel;                   // model ters duruyorsa isaretle

        private TrainMover _mover;
        private Transform _model;
        private Light _headlight;
        private RailGraph _graph;
        private int _edge;              // su an uzerinde gidilen hat
        private int _choice;            // sonraki makas: -1 sol, 0 duz, +1 sag
        private bool _noseFirst = true; // lokomotifin burnu onde mi gidiyor? (false: geri geri)

        // Kavsak virajlari: tren dugumun merkezinde 90 derece kirilmasin diye, dugume 35 m kala
        // eski hattan yeni hatta yumusak bir egri (gecici hat) cizip onun uzerinden gecer.
        private const float TurnDistance = 35f;
        private bool _onCurve;
        private int _nextEdge;
        private bool _nextFromStart;
        private float _curveOffset;
        private Polyline2D _path;               // trenin su an uzerinde oldugu cizgi (hat ya da viraj)
        private const float BogieHalf = 7f;     // lokomotif ortasindan on/arka boji arasi (m)

        public TrainMover Mover => _mover;

        // Start, butun OnEnable'lardan sonra calisir; dunya o sirada kurulmus olur.
        private void Start()
        {
            if (world == null || world.LineCount == 0)
            {
                Debug.LogError("TrainController: dunya kurulu degil.");
                enabled = false;
                return;
            }

            // Haritadan grafi kur: her hat iki dugum arasinda bir kenar.
            var map = world.Map;
            _graph = new RailGraph(map.Nodes.Length);
            for (int e = 0; e < map.Edges.Length; e++)
                _graph.AddEdge(e, map.Edges[e].A, map.Edges[e].B, world.Line(e).Length);

            // Baslangic: istasyonun peronu. Tren istasyondan disari, dugumden uzaklasan yone bakar.
            if (!world.StationSite(startStation, out _edge, out float s)) { _edge = 0; s = 0f; }
            _path = world.Line(_edge);
            _mover = new TrainMover(_path, MaxSpeed(_edge), acceleration, braking, drag);
            bool nodeAtA = map.Edges[_edge].A == startStation;
            _mover.EnterLine(_path, nodeAtA, MaxSpeed(_edge), nodeAtA ? s : _path.Length - s);
            _model = SpawnModel();
            _headlight = MakeHeadlight();
            ApplyPose(true);
        }

        private void Update()
        {
            // Araba gibi: W ileri, S geri. Gidis yonunun tersine basmak fren yapar;
            // tren durunca basmaya devam edersen yon kolu cevrilir ve o yone hizlanir.
            var kb = Keyboard.current;
            bool w = kb != null && kb.wKey.isPressed;
            bool sKey = kb != null && kb.sKey.isPressed;
            float throttle = 0f, brake = 0f;
            if (w || sKey)
            {
                bool wantNoseFirst = w;
                if (wantNoseFirst == _noseFirst) throttle = 1f;
                else if (_mover.Speed > 0.05f) brake = 1f;
                else if (!_onCurve && _mover.Reverse()) { _noseFirst = wantNoseFirst; throttle = 1f; }   // virajin ortasinda yon degismez
            }

            // A / D: sonraki makasta sola / saga sap. Ayni tusa tekrar basinca duz.
            if (kb != null && kb.aKey.wasPressedThisFrame) _choice = _choice == -1 ? 0 : -1;
            if (kb != null && kb.dKey.wasPressedThisFrame) _choice = _choice == 1 ? 0 : 1;

            _mover.Tick(throttle, brake, Time.deltaTime);
            if (_onCurve)
            {
                if (_mover.AtEnd) FinishCurve();
            }
            else
            {
                TryStartCurve();
                if (!_onCurve && _mover.AtEnd) ChangeLine();
            }
            ApplyPose(false);
            if (_headlight != null) _headlight.enabled = DayNightCycle.Daylight < 0.5f;   // gece far yanar
        }

        private float MaxSpeed(int edge) => world.Map.Edges[edge].Speed / 3.6f;   // km/h -> m/s

        // Onumuzdeki dugum: ileri gidiyorsak hattin B ucu, geri gidiyorsak A ucu.
        private int NodeAhead()
        {
            var edges = world.Map.Edges;
            if (_onCurve) return _nextFromStart ? edges[_nextEdge].B : edges[_nextEdge].A;
            return _mover.Forward ? edges[_edge].B : edges[_edge].A;
        }

        // Dugume 35 m kala: secilen hat keskin bir aciyla ayriliyorsa egriye gir.
        private void TryStartCurve()
        {
            var line = world.Line(_edge);
            float remaining = _mover.Forward ? line.Length - _mover.Distance : _mover.Distance;
            if (remaining > TurnDistance || remaining < 3f) return;

            int next = PickLink(NodeAhead(), out bool fromStart, out float angle);
            if (next < 0 || Mathf.Abs(angle) < 20f) return;      // neredeyse duz: normal gecis yeter

            // Egri: gercek bir CEMBER YAYI (kavsak modelindeki viraj gibi). Yay, eski hatta trenin
            // bulundugu noktada, yeni hatta dugumden ayni mesafede teget olur. Yaricap = T / tan(aci/2).
            _mover.GetPose(out float px, out float pz, out float hx, out float hz);
            var nl = world.Line(next);
            StartDirection(new RailLink(next, 0, fromStart, nl.Length), 1f, out float ox, out float oz);
            float turn = Mathf.Atan2(hx * oz - hz * ox, hx * ox + hz * oz);   // + sol, - sag (radyan)
            float radius = remaining / Mathf.Tan(Mathf.Abs(turn) * 0.5f);
            float side = Mathf.Sign(turn);
            float cx = px - hz * radius * side, cz = pz + hx * radius * side;   // yayin merkezi (trenin solunda/saginda)
            const int n = 24;
            var pts = new float[(n + 1) * 2];
            for (int i = 0; i <= n; i++)
            {
                float a = turn * i / n;
                float rx = px - cx, rz = pz - cz;
                float cos = Mathf.Cos(a), sin = Mathf.Sin(a);
                pts[2 * i] = cx + rx * cos - rz * sin;
                pts[2 * i + 1] = cz + rx * sin + rz * cos;
            }

            _nextEdge = next;
            _nextFromStart = fromStart;
            _curveOffset = remaining;
            _onCurve = true;
            _path = new Polyline2D(pts);
            _mover.EnterLine(_path, true, Mathf.Min(MaxSpeed(_edge), MaxSpeed(next)));
        }

        // Egrinin sonu: yeni hatta, dugumden _curveOffset kadar iceriden devam et.
        private void FinishCurve()
        {
            _onCurve = false;
            _edge = _nextEdge;
            _path = world.Line(_edge);
            _mover.EnterLine(_path, _nextFromStart, MaxSpeed(_edge), _curveOffset);
            _choice = 0;
        }

        // Hattin sonuna geldik: dugumdeki diger hatlardan birine gec, yoksa dur.
        private void ChangeLine()
        {
            int next = PickLink(NodeAhead(), out bool fromStart, out _);
            if (next < 0)
            {
                _mover.Stop();                       // cikmaz: gidecek hat yok
                return;
            }
            _edge = next;
            _path = world.Line(next);
            _mover.EnterLine(_path, fromStart, MaxSpeed(next));
            _choice = 0;                             // makas gecildi, secim sifirlanir
        }

        // Dugumdeki baglantilardan, trenin gidis yonune gore sol / duz / sag olani sec.
        // Geri donus (U donusu) ve eski (onarilmamis) hatlar secilmez.
        private int PickLink(int node, out bool fromStart, out float bestAngle)
        {
            bestAngle = 0f;
            _mover.GetPose(out _, out _, out float hx, out float hz);
            int best = -1;
            float bestScore = float.MaxValue;
            fromStart = true;
            var log = new System.Text.StringBuilder($"[Makas] {world.Map.Nodes[node].Name}, secim {_choice}: ");
            foreach (var link in _graph.Links(node))
            {
                if (link.Edge == _edge || world.Map.Edges[link.Edge].Kind == "eski") continue;
                StartDirection(link, 20f, out float dx, out float dz);
                float angle = Mathf.Atan2(hx * dz - hz * dx, hx * dx + hz * dz) * Mathf.Rad2Deg;  // + sol, - sag
                // Ayni koldan cikip sonra ayrilan iki hat icin: 200 m ilerideki yon de hesaba katilir.
                StartDirection(link, 200f, out float fx, out float fz);
                float far = Mathf.Atan2(hx * fz - hz * fx, hx * fx + hz * fz) * Mathf.Rad2Deg;
                log.Append($"{world.Map.Nodes[link.To].Name} {angle:0}/{far:0} derece; ");
                if (Mathf.Abs(angle) > 100f) continue;                                           // geri donus yok
                float score = _choice == 0 ? Mathf.Abs(angle) + 0.1f * Mathf.Abs(far)           // duz: en az sapan
                                           : (angle + 0.1f * far) * _choice;                      // sol: en buyuk aci, sag: en kucuk
                if (score < bestScore) { bestScore = score; best = link.Edge; fromStart = link.FromStart; bestAngle = angle; }
            }
            if (best != _lastLogged) { Debug.Log(log.Append(best < 0 ? "-> yok" : "-> hat " + best)); _lastLogged = best; }
            return best;
        }
        private int _lastLogged = -2;

        // Bir hatta girdikten 'along' metre sonraki gidis yonu.
        private void StartDirection(RailLink link, float along, out float dx, out float dz)
        {
            var line = world.Line(link.Edge);
            float d = Mathf.Min(along, line.Length * 0.5f);
            line.Sample(link.FromStart ? d : line.Length - d, out _, out _, out dx, out dz);
            if (!link.FromStart) { dx = -dx; dz = -dz; }
        }

        // Basit gosterge: hiz, hat, sonraki makas secimi. HUD gelince oraya tasinacak.
        private void OnGUI()
        {
            if (_mover == null) return;
            var map = world.Map;
            string ahead = map.Nodes[NodeAhead()].Name;
            string sw = _choice < 0 ? "SOL" : _choice > 0 ? "SAG" : "DUZ";
            GUI.Label(new Rect(12, 34, 520, 24), $"{_mover.SpeedKmh:0} km/s  -  Siradaki: {ahead}  -  Makas: {sw}  (A / D)  -  {(_noseFirst ? "ILERI" : "GERI")}");
        }

        // Lokomotifi tek noktaya degil, iki bojisine gore yerlestiriyoruz: on ve arka boji rayin
        // uzerinde, govde ikisinin ortasinda ve aralarindaki dogruya bakiyor. Gercek trenler de
        // virajda boyle durur; uzun govde virajda raydan tasmaz.
        private void ApplyPose(bool snap)
        {
            float sign = _mover.Forward ? 1f : -1f;
            PathPoint(_mover.Distance + sign * BogieHalf, out float fx, out float fz);
            PathPoint(_mover.Distance - sign * BogieHalf, out float rx, out float rz);
            transform.position = new Vector3((fx + rx) * 0.5f, 0f, (fz + rz) * 0.5f);   // ray ustu y = 0
            float nose = _noseFirst ? 1f : -1f;      // geri geri giderken burun gidis yonunun tersine bakar
            var dir = new Vector3((fx - rx) * nose, 0f, (fz - rz) * nose);
            if (dir.sqrMagnitude < 1e-4f) return;
            var target = Quaternion.LookRotation(dir);
            transform.rotation = snap ? target : Quaternion.Slerp(transform.rotation, target, 20f * Time.deltaTime);
        }

        // Cizginin disina tasan noktalar (hattin ucundan ileri/geri) dogrusal olarak uzatilir.
        private void PathPoint(float d, out float x, out float z)
        {
            float len = _path.Length;
            float c = Mathf.Clamp(d, 0f, len);
            _path.Sample(c, out x, out z, out float dx, out float dz);
            float extra = d - c;
            x += dx * extra;
            z += dz * extra;
        }

        private Light MakeHeadlight()
        {
            var go = new GameObject("Far");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, 3f, 9f);
            go.transform.localRotation = Quaternion.Euler(6f, 0f, 0f);
            var l = go.AddComponent<Light>();
            l.type = LightType.Spot;
            l.range = 180f;
            l.spotAngle = 40f;
            l.intensity = 40f;
            l.color = new Color(1f, 0.95f, 0.8f);
            l.enabled = false;
            return l;
        }

        // Modeli, uzun ekseni ileri bakacak ve tabani raya oturacak sekilde yerlestir.
        private Transform SpawnModel()
        {
            if (locomotiveModel == null) return null;
            var go = Instantiate(locomotiveModel, transform);
            var t = go.transform;
            t.localPosition = Vector3.zero;
            t.localRotation = Quaternion.identity;
            t.localScale = Vector3.one * world.ModelScale;

            Bounds b = LocalBounds(go);
            float yaw = b.size.x > b.size.z ? 90f : 0f;
            if (flipModel) yaw += 180f;
            t.localRotation = Quaternion.Euler(0f, yaw, 0f);
            b = LocalBounds(go);
            t.localPosition = new Vector3(-b.center.x, -b.min.y, -b.center.z);
            return t;
        }

        private Bounds LocalBounds(GameObject go)
        {
            var renderers = go.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return new Bounds();
            Bounds world = renderers[0].bounds;
            foreach (var r in renderers) world.Encapsulate(r.bounds);
            Vector3 c = transform.InverseTransformPoint(world.center);
            Vector3 s = transform.InverseTransformVector(world.size);
            return new Bounds(c, new Vector3(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z)));
        }
    }
}
