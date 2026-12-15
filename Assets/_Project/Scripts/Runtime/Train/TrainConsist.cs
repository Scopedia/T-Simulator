using TSim.Collections;
using TSim.Runtime.World;
using TSim.Simulation;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TSim.Runtime.Train
{
    /// <summary>
    /// Trenin vagon dizisi (TrainChain). Dizi bizim DoublyLinkedList'imiz: lokomotif basta, vagonlar
    /// arkada.
    ///   E        : istasyonda o istasyonun yukunden bir grup vagon bagla   -> Concat
    ///   Q        : en arkadaki vagonu birak (teslim)                      -> SplitAfter(sondan bir onceki)
    ///   Shift+Q  : butun vagonlari birak                                  -> SplitAfter(lokomotif)
    ///   R        : doner platformda vagon sirasini ters cevir             -> SplitAfter + Reverse + Concat
    ///
    /// Vagonlar lokomotifin izinde (TrainTrail) durur: lokomotif nereden gectiyse onlar da oradan gecer.
    /// Vagon modelleri basta bir kez olusturulur ve havuzda (ArrayStack) bekler; Update/LateUpdate'te
    /// Instantiate yok. Sadece tusa basildigi anda kucuk bir liste ayrilir.
    /// </summary>
    [RequireComponent(typeof(TrainController))]
    public sealed class TrainConsist : MonoBehaviour
    {
        [SerializeField] private WagonDefinition[] wagonTypes;
        [SerializeField, Min(1)] private int maxWagons = 12;
        [SerializeField, Min(1)] private int cutSize = 3;          // E ile bir seferde baglanan vagon
        [SerializeField, Min(0f)] private float couplerGap = 1.2f; // iki vagon arasi bosluk (m)

        private const float StationRadius = 170f;                 // bu kadar yakindaysa "istasyondasin"
        private const float StopSpeed = 0.3f;                     // m/s; bundan yavassa "durdun"
        private const float MessageSeconds = 4f;

        public sealed class Car
        {
            public int Kind = -1;          // wagonTypes indeksi; -1 lokomotif
            public Transform View;
            public float Length;
        }

        private TrainController _train;
        private DoublyLinkedList<Car> _chain;
        private ArrayStack<Car>[] _pool;
        private TrainTrail _trail;
        private TrailExtender _extender;
        private bool _ready;
        private float _odo, _lastX, _lastZ;

        private int[] _stationNode;
        private float[] _stationX, _stationZ;
        private string[] _attachTexts;

        // HUD icin: hepsi hazir (sabit) string; her karede yeni string uretilmez.
        public int WagonCount => _chain == null ? 0 : _chain.Count - 1;
        public int MaxWagons => maxWagons;
        public string Status { get; private set; } = "";
        public bool StatusVisible => Time.time < _statusUntil;
        private float _statusUntil;

        private const string MsgMoving = "Once dur (S ile fren)";
        private const string MsgNoStation = "Yakinda istasyon yok";
        private const string MsgNoCargo = "Bu istasyonda yuklenecek vagon yok";
        private const string MsgFull = "Tren dolu";
        private const string MsgEmpty = "Bagli vagon yok";
        private const string MsgDetachOne = "Son vagon birakildi (teslim edildi)";
        private const string MsgDetachAll = "Butun vagonlar birakildi";
        private const string MsgReversed = "Vagon sirasi ters cevrildi";
        private const string MsgNeedTurntable = "Sirayi cevirmek icin doner platforma git";
        private const string MsgTodo = "SplitAfter / Concat henuz yazilmadi";

        private void LateUpdate()
        {
            if (!_ready)
            {
                if (_train == null) _train = GetComponent<TrainController>();
                if (_train.Follower == null) return;       // TrainController.Start henuz calismadi
                Init();
            }
            Record();
            Place();
        }

        private void Update()
        {
            if (!_ready) return;
            var kb = Keyboard.current;
            if (kb == null) return;
            if (kb.eKey.wasPressedThisFrame) Attach();
            if (kb.qKey.wasPressedThisFrame) Detach(kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed);
            if (kb.rKey.wasPressedThisFrame) ReverseWagons();
        }

        // ------------------------------------------------------------ kurulum
        private void Init()
        {
            _ready = true;
            var world = _train.World;
            var map = world.Map;

            _chain = new DoublyLinkedList<Car>();
            _chain.AddLast(new Car { Length = _train.LocoLength });

            // Iz: 8 km'lik halka tampon. Basta trenin arkasi agdan geriye dogru doldurulur.
            _train.Follower.GetBodyPose(out _lastX, out _lastZ, out _, out _);
            _trail = new TrainTrail(8192, 1f);
            _trail.Reset(0f, _lastX, _lastZ);
            _extender = new TrailExtender(_train.Network, _train.StartEdge, _train.StartDistance, !_train.StartTowardB);
            Extend(-400f);

            // Istasyonlarin peron konumlari
            int n = 0;
            for (int i = 0; i < map.Nodes.Length; i++) if (map.Nodes[i].Type != "makas") n++;
            _stationNode = new int[n];
            _stationX = new float[n];
            _stationZ = new float[n];
            for (int i = 0, k = 0; i < map.Nodes.Length; i++)
            {
                if (map.Nodes[i].Type == "makas") continue;
                _stationNode[k] = i;
                if (world.StationSite(i, out int e, out float d)) world.Line(e).Sample(d, out _stationX[k], out _stationZ[k], out _, out _);
                else { _stationX[k] = map.Nodes[i].X; _stationZ[k] = map.Nodes[i].Z; }
                k++;
            }

            // Vagon havuzu: her tur icin maxWagons model, basta bir kez.
            int types = wagonTypes == null ? 0 : wagonTypes.Length;
            _pool = new ArrayStack<Car>[types];
            _attachTexts = new string[types];
            var holder = new GameObject("Vagonlar").transform;
            for (int t = 0; t < types; t++)
            {
                _pool[t] = new ArrayStack<Car>(maxWagons);
                _attachTexts[t] = wagonTypes[t] == null ? "" : wagonTypes[t].DisplayName + " vagonlari baglandi";
                if (wagonTypes[t] == null || wagonTypes[t].Prefab == null) continue;
                for (int i = 0; i < maxWagons; i++) _pool[t].Push(MakeCar(t, holder, world.ModelScale));
            }

            // Baslangic istasyonunun yukuyle bir grup vagon
            int start = NearestStation();
            int kind = start < 0 ? -1 : KindFor(map.Nodes[start].Type);
            if (kind >= 0) AttachCut(kind, cutSize);
            Place();
        }

        private Car MakeCar(int kind, Transform holder, float scale)
        {
            var root = new GameObject(wagonTypes[kind].DisplayName).transform;
            root.SetParent(holder, false);
            var model = Instantiate(wagonTypes[kind].Prefab, root).transform;
            model.localPosition = Vector3.zero;
            model.localRotation = Quaternion.identity;
            model.localScale = Vector3.one * scale;
            Bounds b = LocalBounds(root);
            if (b.size.x > b.size.z) model.localRotation = Quaternion.Euler(0f, 90f, 0f);   // uzun eksen ileri
            b = LocalBounds(root);
            model.localPosition = new Vector3(-b.center.x, -b.min.y, -b.center.z);
            root.gameObject.SetActive(false);
            return new Car { Kind = kind, View = root, Length = Mathf.Max(4f, b.size.z) };
        }

        private static Bounds LocalBounds(Transform root)
        {
            var rs = root.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return new Bounds(Vector3.zero, new Vector3(3f, 4f, 14f));
            Bounds all = rs[0].bounds;
            foreach (var r in rs) all.Encapsulate(r.bounds);
            Vector3 c = root.InverseTransformPoint(all.center);
            Vector3 s = root.InverseTransformVector(all.size);
            return new Bounds(c, new Vector3(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z)));
        }

        // ------------------------------------------------------------ tuslar
        private bool Stopped()
        {
            if (_train.Follower.Speed <= StopSpeed) return true;
            Say(MsgMoving);
            return false;
        }

        private void Attach()
        {
            if (!Stopped()) return;
            int s = NearestStation();
            if (s < 0) { Say(MsgNoStation); return; }
            int kind = KindFor(_train.World.Map.Nodes[s].Type);
            if (kind < 0) { Say(MsgNoCargo); return; }
            if (WagonCount >= maxWagons) { Say(MsgFull); return; }
            int before = WagonCount;
            AttachCut(kind, Mathf.Min(cutSize, maxWagons - WagonCount));
            Say(WagonCount > before ? _attachTexts[kind] : MsgTodo);
        }

        // Havuzdan 'count' vagonluk bir grup kur ve trenin sonuna ekle (Concat).
        private void AttachCut(int kind, int count)
        {
            var cut = new DoublyLinkedList<Car>();
            for (int i = 0; i < count && _pool[kind].TryPop(out Car car); i++)
            {
                car.View.gameObject.SetActive(true);
                cut.AddLast(car);
            }
            _chain.Concat(cut);
            // Concat henuz yazilmadiysa vagonlar grupta kalir: havuza geri koy.
            for (var n = cut.First; n != null; n = n.Next) Release(n.Value);
        }

        private void Detach(bool all)
        {
            if (!Stopped()) return;
            if (WagonCount == 0) { Say(MsgEmpty); return; }
            if (NearestStation() < 0) { Say(MsgNoStation); return; }
            var from = all ? _chain.First : _chain.Last.Prev;
            var dropped = _chain.SplitAfter(from);
            if (dropped == null) { Say(MsgTodo); return; }
            for (var n = dropped.First; n != null; n = n.Next) Release(n.Value);
            Say(all ? MsgDetachAll : MsgDetachOne);
        }

        // Doner platform: vagonlari lokomotiften ayir, ters cevir, geri bagla.
        private void ReverseWagons()
        {
            if (!Stopped()) return;
            if (WagonCount < 2) { Say(MsgEmpty); return; }
            int s = NearestStation();
            if (s < 0 || _train.World.Map.Nodes[s].Type != "doner") { Say(MsgNeedTurntable); return; }
            var wagons = _chain.SplitAfter(_chain.First);
            if (wagons == null) { Say(MsgTodo); return; }
            wagons.Reverse();
            _chain.Concat(wagons);
            if (wagons.Count > 0)                                    // Concat henuz yazilmadiysa
            {
                for (var n = wagons.First; n != null; n = n.Next) Release(n.Value);
                Say(MsgTodo);
                return;
            }
            Say(MsgReversed);
        }

        private void Release(Car car)
        {
            car.View.gameObject.SetActive(false);
            _pool[car.Kind].Push(car);
        }

        private void Say(string text)
        {
            Status = text;
            _statusUntil = Time.time + MessageSeconds;
        }

        private int NearestStation()
        {
            _train.Follower.GetBodyPose(out float x, out float z, out _, out _);
            int best = -1;
            float bestD = StationRadius * StationRadius;
            for (int i = 0; i < _stationNode.Length; i++)
            {
                float dx = _stationX[i] - x, dz = _stationZ[i] - z;
                float d = dx * dx + dz * dz;
                if (d < bestD) { bestD = d; best = _stationNode[i]; }
            }
            return best;
        }

        private int KindFor(string nodeType)
        {
            for (int t = 0; t < _pool.Length; t++)
                if (wagonTypes[t] != null && wagonTypes[t].Prefab != null && wagonTypes[t].LoadsAt(nodeType)) return t;
            return -1;
        }

        // ------------------------------------------------------------ iz ve yerlestirme
        // Lokomotifin kat ettigi yol kadar sayac ilerler (burun yonunde +, geri giderken -).
        private void Record()
        {
            var f = _train.Follower;
            f.GetBodyPose(out float x, out float z, out _, out _);
            float dx = x - _lastX, dz = z - _lastZ;
            float d = Mathf.Sqrt(dx * dx + dz * dz);
            if (d < 1e-4f) return;
            _odo += f.NoseFirst ? d : -d;
            _lastX = x; _lastZ = z;
            _trail.PushFront(_odo, x, z);
        }

        // Izin arkasi trenin boyundan kisaysa agdan geriye dogru uzat (en fazla 300 m / kare).
        private void Extend(float needOdo)
        {
            for (int guard = 0; guard < 300 && _trail.MinOdo > needOdo && !_trail.Wrapped; guard++)
            {
                _extender.Step(_trail.Spacing, out float x, out float z);
                if (!_trail.PushBack(x, z)) break;
            }
        }

        private float TrainLength()
        {
            float len = 0f;
            for (var n = _chain.First; n != null; n = n.Next) len += n.Value.Length + couplerGap;
            return len;
        }

        private void Place()
        {
            Extend(_odo - TrainLength() - 30f);
            var loco = _chain.First;
            if (loco == null) return;
            float cursor = _odo - loco.Value.Length * 0.5f;
            for (var n = loco.Next; n != null; n = n.Next)
            {
                var car = n.Value;
                cursor -= couplerGap;
                float center = cursor - car.Length * 0.5f;
                cursor -= car.Length;
                float half = car.Length * 0.36f;                     // bojiler govde ortasindan bu kadar
                _trail.Sample(center + half, out float fx, out float fz);
                _trail.Sample(center - half, out float rx, out float rz);
                var dir = new Vector3(fx - rx, 0f, fz - rz);
                var pos = new Vector3((fx + rx) * 0.5f, 0f, (fz + rz) * 0.5f);
                if (dir.sqrMagnitude > 1e-6f) car.View.SetPositionAndRotation(pos, Quaternion.LookRotation(dir));
                else car.View.position = pos;
            }
        }
    }
}
