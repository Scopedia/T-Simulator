using TSim.Runtime.Core;
using TSim.Simulation;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TSim.Runtime.Train
{
    /// <summary>
    /// Vagonlarin Unity katmani (kural: "Thin MonoBehaviours"). Butun mantik saf C#'ta:
    /// TrainChain (vagon dizisi), TrainTrail (lokomotifin izi), StationIndex (en yakin istasyon).
    /// Bu bilesen sadece tuslari okur, sonucu modellere uygular.
    ///   V: doner platformda ters cevir. Vagonlar sadece işle gelir: MarketController durunca bağlar / teslim eder.
    ///   İş panosu varsa E önce o istasyonda alınmış işin vagonlarını bağlar, Q önce teslimat yapar.
    /// Update / LateUpdate'te bellek ayirmaz; vagon modelleri basta bir kez olusturulur.
    /// Vagonlar LateUpdate'te cizilir (sunum sayfa 9): lokomotif Update'te ilerledikten sonra.
    /// </summary>
    [RequireComponent(typeof(TrainController))]
    public sealed class TrainConsist : MonoBehaviour
    {
        [SerializeField] private WagonDefinition[] wagonTypes;
        [SerializeField, Min(1)] private int maxWagons = 12;
        [SerializeField, Min(0)] private int maxExtraWagons = 6;   // kapasite geliştirmesiyle en fazla bu kadar daha
        [SerializeField, Min(1)] private int cutSize = 3;          // E ile bir seferde baglanan vagon
        [SerializeField, Min(0f)] private float couplerGap = 0.4f; // iki vagon arasi bosluk (m)
        [SerializeField, Min(10f)] private float stationRadius = 170f;

        private const float StopSpeed = 0.3f;                     // m/s; bundan yavassa "durdun"
        private const float MessageSeconds = 4f;

        private TrainController _train;
        private MarketController _market;      // iş panosu (varsa): E/Q önce işlere bakar
        private TrainChain _chain;
        private TrainTrail _trail;
        private TrailExtender _extender;
        private StationIndex _stations;
        private bool _ready;
        private float _odo, _lastX, _lastZ;

        // Gorunumler: vagon numarasi -> model. Yerlesim icin hazir diziler (her karede yeniden kullanilir).
        private Transform[] _views;
        private Transform _holder;
        private bool[] _shown, _inChain;
        private int[] _ids;
        private float[] _centers, _lengths;
        private string[] _attachTexts;

        public int WagonCount => _chain == null ? 0 : _chain.WagonCount;
        public int MaxWagons => _capacity > 0 ? _capacity : maxWagons;
        private int _capacity;
        private int PoolSize => maxWagons + maxExtraWagons;     // her türden kaç model (geliştirmenin üst sınırı)

        /// <summary>Kapasite geliştirmesi: tren en fazla kaç vagon çekebilir (havuzun üst sınırına kadar).</summary>
        public void SetCapacity(int wagons)
        {
            _capacity = Mathf.Clamp(wagons, 1, PoolSize);
            if (_chain != null) _chain.MaxWagons = _capacity;
        }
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

        private void Awake()   // GetComponent bir kez, Awake'te
        {
            _train = GetComponent<TrainController>();
            _market = GetComponent<MarketController>();
        }

        // ------------------------------------------------------------ iş panosu için (MarketController)
        public bool Ready => _ready;
        public int FreeSlots => _chain == null ? 0 : MaxWagons - _chain.WagonCount;
        public bool IsStopped => _train.Follower != null && _train.Follower.Speed <= StopSpeed;
        public int StationHere() => _ready ? NearestStation() : -1;
        public int KindOf(WagonDefinition def)
        {
            for (int t = 0; t < wagonTypes.Length; t++) if (wagonTypes[t] == def) return t;
            return -1;
        }
        public int AttachJob(int kind, int count, int jobId) => _chain.Attach(kind, count, jobId);
        public int DeliverJob(int jobId) => _chain.DeliverJob(jobId);
        public int CountJob(int jobId) => _chain.CountJob(jobId);
        public TrainChain Chain => _chain;
        public void Tell(string text) => Say(text);

        private void Update()
        {
            if (!_ready || GameSession.MenuOpen) return;
            var kb = Keyboard.current;
            if (kb == null) return;
            // E / Q ile elle bağlama-bırakma kaldırıldı: vagonlar sadece işle gelir (MarketController).
            if (kb.vKey.wasPressedThisFrame) ReverseWagons();   // V: vagon sırasını çevir (R geri sarma)
        }

        private void LateUpdate()
        {
            if (!_ready)
            {
                if (_train.Follower == null) return;   // TrainController.Start henuz calismadi
                Init();
            }
            Record();
            Place();
        }

        public float Odometer => _odo;

        /// <summary>
        /// Geri sarma: iz sayacını kaydedilmiş değere al. İz, sayaç geri gidince öndeki noktaları siler
        /// (TrainTrail.PushFront), vagonlar da kendiliğinden geri gelir.
        /// </summary>
        public void RewindTo(float odometer)
        {
            if (!_ready) return;
            _train.Follower.GetBodyPose(out _lastX, out _lastZ, out _, out _);
            _odo = odometer;
            _trail.PushFront(_odo, _lastX, _lastZ);
            Place();
        }

        /// <summary>Lokomotif değişti: boyunu güncelle, tenderi tak ya da çıkar.</summary>
        public void LocomotiveChanged()
        {
            if (!_ready) return;
            _chain.SetLocoLength(_train.LocoLength);
            var loco = _train.Locomotive;
            int tid = _views.Length - 1;
            if (loco.TenderPrefab != null && !_chain.HasTender)
            {
                if (_views[tid] != null) Destroy(_views[tid].gameObject);
                _views[tid] = MakeView(loco.TenderPrefab, "Tender", _holder,
                                       _train.World.ModelScale, out float tlen);
                _shown[tid] = false;
                _chain.AttachTender(tid, tlen);
            }
            else if (loco.TenderPrefab == null && _chain.HasTender) _chain.DetachTender();
            Place();
        }

        /// <summary>Tren başlangıçta çevrildi (kalkış ekranı): izi yeni yöne göre baştan kur.</summary>
        public void RestartTrail()
        {
            if (!_ready) return;    // Init henüz çalışmadı: ilk LateUpdate'te zaten yeni yönle kurulur
            _train.Follower.GetBodyPose(out _lastX, out _lastZ, out _, out _);
            _odo = 0f;
            _trail.Reset(0f, _lastX, _lastZ);
            _extender = new TrailExtender(_train.Network, _train.StartEdge, _train.StartDistance, !_train.StartTowardB);
            Extend(-400f);
            _train.SeedHistory(_extender);  // vagonlu geri manevrada lok vagonların hattına girsin
            Place();
        }

        // ------------------------------------------------------------ kurulum (bir kez)
        private void Init()
        {
            _ready = true;
            var world = _train.World;
            var map = world.Map;
            int types = wagonTypes == null ? 0 : wagonTypes.Length;

            _chain = new TrainChain(_train.LocoLength, couplerGap, MaxWagons, types);

            // Iz: 8 km'lik halka tampon; basta trenin arkasi agdan geriye dogru doldurulur.
            _train.Follower.GetBodyPose(out _lastX, out _lastZ, out _, out _);
            _trail = new TrainTrail(8192, 1f);
            _trail.Reset(0f, _lastX, _lastZ);
            _extender = new TrailExtender(_train.Network, _train.StartEdge, _train.StartDistance, !_train.StartTowardB);
            Extend(-400f);
            _train.SeedHistory(_extender);  // vagonlu geri manevrada lok vagonların hattına girsin

            // Istasyon peronlari
            int n = 0;
            for (int i = 0; i < map.Nodes.Length; i++) if (map.Nodes[i].Type != "makas") n++;
            _stations = new StationIndex(n);
            for (int i = 0, k = 0; i < map.Nodes.Length; i++)
            {
                if (map.Nodes[i].Type == "makas") continue;
                float x = map.Nodes[i].X, z = map.Nodes[i].Z;
                if (world.StationSite(i, out int e, out float d)) world.Line(e).Sample(d, out x, out z, out _, out _);
                _stations.Set(k++, i, x, z);
            }

            // Vagon modelleri: her turden maxWagons tane, basta bir kez; hepsi havuzda (TrainChain'de).
            _views = new Transform[types * PoolSize + 1];   // +1: buharlının tenderi (en sondaki numara)
            _shown = new bool[_views.Length];
            _inChain = new bool[_views.Length];
            _ids = new int[PoolSize + 1];                   // +1: tender de dizilir
            _centers = new float[PoolSize + 1];
            _lengths = new float[PoolSize + 1];
            _attachTexts = new string[types];
            var holder = new GameObject("Vagonlar").transform;
            _holder = holder;
            for (int t = 0; t < types; t++)
            {
                if (wagonTypes[t] == null || wagonTypes[t].Prefab == null) continue;
                _attachTexts[t] = wagonTypes[t].DisplayName + " vagonlari baglandi";
                for (int i = 0; i < PoolSize; i++)
                {
                    int id = t * PoolSize + i;
                    _views[id] = MakeView(wagonTypes[t].Prefab, wagonTypes[t].DisplayName, holder, world.ModelScale, out float length);
                    _chain.AddToYard(id, t, length);
                }
            }

            // Buharlı: tender lokomotifin hemen arkasına (TrainChain.AttachTender -> InsertAfter)
            var loco = _train.Locomotive;
            if (loco != null && loco.TenderPrefab != null)
            {
                int tid = _views.Length - 1;
                _views[tid] = MakeView(loco.TenderPrefab, "Tender", holder, world.ModelScale, out float tlen);
                _chain.AttachTender(tid, tlen);
            }

            // Baslangic istasyonunun yukuyle bir grup vagon
            int start = NearestStation();
            int kind = start < 0 ? -1 : KindFor(map.Nodes[start].Type);
            if (kind >= 0 && _market == null) _chain.Attach(kind, cutSize);   // iş panosu varsa tren boş başlar
            Place();
        }

        // Modeli olustur, uzun eksenini ileri cevir, tabanini raya oturt; boyunu olc.
        private static Transform MakeView(GameObject prefab, string name, Transform holder, float scale, out float length)
        {
            var root = new GameObject(name).transform;
            root.SetParent(holder, false);
            root.rotation = Quaternion.identity;   // ölçüm düz duruşta: dönük ölçülünce boy uzun çıkar, araya boşluk girer
            var model = Instantiate(prefab, root).transform;
            model.localPosition = Vector3.zero;
            model.localRotation = Quaternion.identity;
            model.localScale = Vector3.one * scale;
            Bounds b = LocalBounds(root);
            if (b.size.x > b.size.z) model.localRotation = Quaternion.Euler(0f, 90f, 0f);
            b = LocalBounds(root);
            model.localPosition = new Vector3(-b.center.x, -b.min.y, -b.center.z);
            root.gameObject.SetActive(false);
            length = Mathf.Max(4f, b.size.z);
            return root;
        }

        private static Bounds LocalBounds(Transform root)
        {
            var rs = root.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return new Bounds(Vector3.zero, new Vector3(3f, 4f, 14f));
            Bounds all = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++) all.Encapsulate(rs[i].bounds);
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

        private void ReverseWagons()
        {
            if (!Stopped()) return;
            if (_chain.WagonCount < 2) { Say(MsgEmpty); return; }
            int s = NearestStation();
            if (s < 0 || _train.World.Map.Nodes[s].Type != "doner") { Say(MsgNeedTurntable); return; }
            Say(_chain.ReverseWagons() ? MsgReversed : MsgTodo);
        }

        private void Say(string text)
        {
            Status = text;
            _statusUntil = Time.time + MessageSeconds;
        }

        private int NearestStation()
        {
            _train.Follower.GetBodyPose(out float x, out float z, out _, out _);
            return _stations.Nearest(x, z, stationRadius);
        }

        // Istasyon turune gore yuklenecek vagon turu (asset'teki loadsAt listesinden).
        private int KindFor(string nodeType)
        {
            for (int t = 0; t < wagonTypes.Length; t++)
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

        private void Place()
        {
            Extend(_odo - _chain.Length() - 30f);
            int count = _chain.Layout(_odo, _ids, _centers, _lengths);

            for (int i = 0; i < _inChain.Length; i++) _inChain[i] = false;
            for (int i = 0; i < count; i++)
            {
                int id = _ids[i];
                _inChain[id] = true;
                float half = _lengths[i] * 0.36f;                   // bojiler govde ortasindan bu kadar
                _trail.Sample(_centers[i] + half, out float fx, out float fz);
                _trail.Sample(_centers[i] - half, out float rx, out float rz);
                var dir = new Vector3(fx - rx, 0f, fz - rz);
                var pos = new Vector3((fx + rx) * 0.5f, 0f, (fz + rz) * 0.5f);
                var view = _views[id];
                if (dir.sqrMagnitude > 1e-6f) view.SetPositionAndRotation(pos, Quaternion.LookRotation(dir));
                else view.position = pos;
            }

            // Trene girenleri goster, cikanlari gizle (sadece degisince SetActive).
            for (int i = 0; i < _views.Length; i++)
            {
                if (_views[i] == null || _shown[i] == _inChain[i]) continue;
                _shown[i] = _inChain[i];
                _views[i].gameObject.SetActive(_inChain[i]);
            }
        }
    }
}
