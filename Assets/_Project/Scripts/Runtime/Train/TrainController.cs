using System;
using TSim.Runtime.Core;
using TSim.Runtime.World;
using TSim.Simulation;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TSim.Runtime.Train
{
    /// <summary>
    /// Ince Unity katmani (kural: "Thin MonoBehaviours"): tuslari okur, butun hesabi saf C#'taki
    /// RouteFollower'a yaptirir, cikan konumu lokomotif modeline uygular.
    /// Update'te bellek ayirmaz.
    /// </summary>
    public sealed class TrainController : MonoBehaviour
    {
        [SerializeField] private WorldBuilder world;
        [SerializeField] private LocomotiveDefinition locomotive;
        [SerializeField] private int startStation = 0;      // 0 = Merkez: tren bu istasyonun peronunda baslar

        private RouteFollower _follower;
        private RailNetwork _net;
        private Light _headlight;
        private GameObject _model;

        // GPS
        private RoutePlanner _planner;
        private int[] _route;                 // hedefe giden hatlar, onumuzdeki dugumden itibaren
        private int[] _arcs;                  // GPS'in yönlü rotası (yaylar)
        private int _plannedArc = -1;
        private const float ReversePenalty = 800f;   // GPS: geri manevranın bedeli (m); gerekmedikçe önermesin
        private const float ShuntLength = 300f;      // GPS: makası geçip geri gelmek için yol (m), sadece vagonsuz
        private float _routePenalty;
        private int _plannedWagons = -1;

        // Geldiğimiz hatlar (yığın): vagonlu geri giderken tren geldiği hattan döner, vagonlar ayrılmaz.
        private readonly TSim.Collections.ArrayStack<int> _history = new TSim.Collections.ArrayStack<int>(64);
        private int _lastEdge = -1;
        private TrainConsist _consist;
        private int _routeCount = -1;         // -1: rota yok
        private float _routeLength;           // onumuzdeki dugumden hedefe (m)
        private int[] _destinations;          // secilebilir hedefler (makaslar haric)
        private int _destIndex = -1;          // -1: hedef yok
        private int _plannedFrom = -1;

        public RouteFollower Follower => _follower;
        public LocomotiveDefinition Locomotive => locomotive;
        public string NodeName(int node) => world.Map.Nodes[node].Name;
        public int NodeCount => world.Map.Nodes.Length;
        /// <summary>Hedef, yükün alınacağı istasyon mu (HUD "Yükleme:" yazar) yoksa teslim yeri mi.</summary>
        public bool DestinationIsPickup { get; private set; }
        /// <summary>Tren şu an geri geri mi gidiyor (HUD "geri dön" yazısını buna göre seçer).</summary>
        public bool Reversing => !_follower.NoseFirst;
        public int Destination => _destIndex < 0 ? -1 : _destinations[_destIndex];
        public bool HasRoute => Destination >= 0 && _routeCount >= 0;
        /// <summary>Hedefe kalan mesafe (m): bu hattin kalani + onumuzdeki dugumden hedefe.</summary>
        public float RemainingToDestination => _follower.DistanceToNodeAhead + _routeLength;
        /// <summary>Hedefe geri dönerek gitmek belirgin şekilde kısa: HUD "geri dön (S)" der.</summary>
        public bool ShouldTurnBack { get; private set; }

        // Harita icin rota: her yeniden hesapta RouteVersion artar; harita sadece o zaman yeniden cizer.
        public int RouteVersion { get; private set; }
        public int RouteCount => _routeCount;
        public int RouteEdge(int i) => _route[i];
        public int CurrentEdge => _follower.PathEdge;   // harita için: virajdaysa girilen hat
        public WorldBuilder World => world;
        public RoutePlanner Planner => _planner;
        public int StartStation => startStation;
        public bool IsJunction(int node) => world.Map.Nodes[node].Type == "makas";

        // Otomatik yön: tren henüz kıpırdamadıysa ve ilk hedefin rotası "geri dön" diyorsa, peronda çevrilir.
        private bool _atStart = true;
        private int _facedFor = -1;

        /// <summary>GPS hedefini bir istasyona ayarla (iş alınınca). -1: hedefi kaldır.</summary>
        /// <summary>Ağ değişti (hat onarıldı / kapandı): GPS rotayı yeniden hesaplasın.</summary>
        public void Replan() => _plannedFrom = -1;

        public void SetDestination(int node, bool pickup = false)
        {
            DestinationIsPickup = node >= 0 && pickup;
            _destIndex = -1;
            for (int i = 0; i < _destinations.Length; i++) if (_destinations[i] == node) _destIndex = i;
            _plannedFrom = -1;                                // yeniden hesapla
        }

        // Vagonlar (TrainConsist) icin: ag, baslangic yeri ve lokomotif boyu.
        public RailNetwork Network => _net;
        public int StartEdge { get; private set; }
        public float StartDistance { get; private set; }
        public bool StartTowardB { get; private set; }
        public float LocoLength { get; private set; } = 18f;

        // Start, butun OnEnable'lardan sonra calisir; dunya o sirada kurulmus olur.
        private void Awake()
        {
            if (GetComponent<TimeCompass>() == null) gameObject.AddComponent<TimeCompass>();   // R: geri sarma
            if (GetComponent<TelegraphFeed>() == null) gameObject.AddComponent<TelegraphFeed>();
            if (GetComponent<RailEvents>() == null) gameObject.AddComponent<RailEvents>();
            if (GetComponent<TrainAudio>() == null) gameObject.AddComponent<TrainAudio>();
            if (GetComponent<StationLoader>() == null) gameObject.AddComponent<StationLoader>();   // Station sahnesi
        }

        // ------------------------------------------------------------ raydan çıkma
        /// <summary>Tren raydan çıktı: (hız km/s, virajın güvenli hızı km/s). RailEvents dinler.</summary>
        public event Action<int, int> Derailed;
        public bool IsDerailed { get; private set; }
        /// <summary>Bu karede gaz (W) / fren (S) basılı mı (sesler için).</summary>
        public bool ThrottleOn { get; private set; }
        public bool BrakeOn { get; private set; }
        private const float DerailTilt = 28f;            // devrilme görüntüsü (derece)
        private const float DerailFactor = 1.5f;         // güvenli hızın %50 üstü: raydan çıkar (HUD üstünde kırmızı uyarır)

        private void Derail()
        {
            IsDerailed = true;
            int speed = Mathf.RoundToInt(_follower.SpeedKmh);
            int safe = Mathf.RoundToInt(_follower.CurveSafeSpeed * 3.6f);
            if (_model != null) _model.transform.localRotation *= Quaternion.Euler(0f, 0f, DerailTilt);
            Derailed?.Invoke(speed, safe);
        }

        /// <summary>Hattaki engele hızlı çarptı (RailEvents çağırır): raydan çıkma gibi, güvenli hız yerine -1 gelir.</summary>
        public void Crash()
        {
            if (IsDerailed) return;
            IsDerailed = true;
            int speed = Mathf.RoundToInt(_follower.SpeedKmh);
            _follower.EmergencyStop();
            if (_model != null) _model.transform.localRotation *= Quaternion.Euler(0f, 0f, DerailTilt);
            Derailed?.Invoke(speed, -1);
        }

        /// <summary>Raydan çıktıktan sonra: treni istasyonun peronuna koy (RailEvents çağırır).</summary>
        public void Respawn(int station)
        {
            if (!world.StationSite(station, out int edge, out float s)) return;
            StartEdge = edge;
            StartDistance = s;
            StartTowardB = world.Map.Edges[edge].A == station;
            _follower = MakeFollower(edge, s, StartTowardB);
            while (_history.TryPop(out _)) { }
            _lastEdge = -1;
            _plannedFrom = -1;
            if (_model != null) _model.transform.localRotation *= Quaternion.Euler(0f, 0f, -DerailTilt);
            IsDerailed = false;
            ApplyPose(true);
            if (_consist != null) _consist.RestartTrail();
        }

        /// <summary>
        /// Başlangıçta vagonların arkadaki izi (TrailExtender) hangi hatlardan geçiyorsa "geldiğimiz hatlar"
        /// yığınına onları koy: vagonluyken geri giden lokomotif vagonların durduğu hatlara girsin, ayrılmasınlar.
        /// En uzaktaki önce Push edilir, en yakındaki en üstte kalır.
        /// </summary>
        public void SeedHistory(TrailExtender trail)
        {
            while (_history.TryPop(out _)) { }
            for (int i = trail.PassedCount - 1; i >= 0; i--) _history.Push(trail.Passed(i));
            _lastEdge = _follower.Edge;
        }

        /// <summary>Trene en yakın istasyon (makas değil). O(düğüm sayısı).</summary>
        public int NearestStation()
        {
            var nodes = world.Map.Nodes;
            Vector3 p = transform.position;
            int best = startStation;
            float bestD = float.MaxValue;
            for (int i = 0; i < _destinations.Length; i++)
            {
                var n = nodes[_destinations[i]];
                float dx = n.X - p.x, dz = n.Z - p.z;
                float d = dx * dx + dz * dz;
                if (d < bestD) { bestD = d; best = _destinations[i]; }
            }
            return best;
        }

        private void Start()
        {
            if (GameSession.FromMenu)                         // ana menüdeki seçimler sahnedekileri ezer
            {
                if (GameSession.StartStation >= 0) startStation = GameSession.StartStation;
                if (GameSession.Locomotive != null) locomotive = GameSession.Locomotive;
            }
            if (world == null || world.LineCount == 0 || locomotive == null)
            {
                Debug.LogError("TrainController: dunya ya da lokomotif tanimi eksik.");
                enabled = false;
                return;
            }

            var map = world.Map;
            var net = new RailNetwork(map.Nodes.Length, map.Edges.Length);
            _net = net;
            var usable = new bool[map.Edges.Length];
            for (int e = 0; e < map.Edges.Length; e++)
            {
                var edge = map.Edges[e];
                usable[e] = edge.Kind != "eski";
                net.SetEdge(e, edge.A, edge.B, world.Line(e), edge.Speed / 3.6f, usable[e]);
            }
            _planner = new RoutePlanner(net.Graph, usable);
            net.BuildTurns(RouteFollower.MaxTurnAngle);     // GPS için: her makasta hangi hatlara girilebilir
            _route = new int[net.ArcCount * 2];
            _arcs = new int[net.ArcCount * 2];           // makas manevraları rotayı uzatabilir
            _consist = GetComponent<TrainConsist>();

            int stations = 0;
            for (int i = 0; i < map.Nodes.Length; i++) if (map.Nodes[i].Type != "makas") stations++;
            _destinations = new int[stations];
            for (int i = 0, k = 0; i < map.Nodes.Length; i++) if (map.Nodes[i].Type != "makas") _destinations[k++] = i;

            // Baslangic: istasyonun peronu; tren istasyondan disari bakar.
            if (!world.StationSite(startStation, out int startEdge, out float s)) { startEdge = 0; s = 0f; }
            bool towardB = map.Edges[startEdge].A == startStation;
            StartEdge = startEdge;
            StartDistance = s;
            StartTowardB = towardB;
            _follower = MakeFollower(startEdge, s, towardB);

            SpawnModel();
            _headlight = MakeHeadlight();
            ApplyPose(true);
        }

        /// <summary>
        /// Kalkış ekranı: treni peronda ters yöne çevir (sadece başlangıçta, tren dururken).
        /// Model ve vagon izi de yeni yöne göre baştan kurulur.
        /// </summary>
        public void FlipStart()
        {
            StartTowardB = !StartTowardB;
            _follower = MakeFollower(StartEdge, StartDistance, StartTowardB);
            while (_history.TryPop(out _)) { }
            _lastEdge = -1;
            _plannedFrom = -1;                                // GPS yeniden hesaplasın
            ApplyPose(true);
            if (_consist != null) _consist.RestartTrail();
        }

        /// <summary>
        /// Markette alınan lokomotife geç: tren dururken ve virajda değilken. Model, hız / ivme değerleri ve
        /// vagonlardaki tender (buharlıda var, diğerlerinde yok) değişir; tren aynı yerde, aynı yöne bakar.
        /// </summary>
        public bool SwapLocomotive(LocomotiveDefinition def)
        {
            if (def == null || def == locomotive || !CanRefit) return false;
            locomotive = def;
            if (_model != null) Destroy(_model);
            SpawnModel();                                             // ölçümü düz duruşta yapar
            Refit();
            if (_consist != null) _consist.LocomotiveChanged();
            return true;
        }

        // ------------------------------------------------------------ geliştirmeler (market)
        private float _accelMul = 1f, _brakeMul = 1f, _speedBonusKmh;

        /// <summary>Tren duruyor ve kavşak virajında değil: lokomotif / geliştirme takılabilir.</summary>
        public bool CanRefit => _follower != null && !_follower.OnCurve && _follower.Speed <= 0.05f;

        /// <summary>Motor (ivme çarpanı), fren (fren çarpanı), azami hız (+km/s). Tren dururken uygulanır.</summary>
        public bool SetUpgrades(float accelMul, float brakeMul, float speedBonusKmh)
        {
            if (!CanRefit) return false;
            _accelMul = accelMul;
            _brakeMul = brakeMul;
            _speedBonusKmh = speedBonusKmh;
            Refit();
            return true;
        }

        /// <summary>Geri sarma (TimeCompass): treni kaydedilmiş yere koy; tren durmuş olur.</summary>
        public void RewindTo(int edge, float distanceFromA, bool noseTowardB)
        {
            _follower = MakeFollower(edge, distanceFromA, noseTowardB);
            _atStart = false;
            _plannedFrom = -1;                                // GPS yeniden hesaplasın
            ApplyPose(true);
        }

        // Yeni değerlerle sürüş modelini aynı yerde, aynı yöne bakarak yeniden kur.
        private void Refit()
        {
            _follower = MakeFollower(_follower.Edge, _follower.DistanceFromA, _follower.NoseTowardB);
            _plannedFrom = -1;
            ApplyPose(true);
        }

        private RouteFollower MakeFollower(int edge, float distanceFromA, bool towardB) =>
            new RouteFollower(_net, edge, distanceFromA, towardB, locomotive.MaxSpeed + _speedBonusKmh / 3.6f,
                              locomotive.Acceleration * _accelMul, locomotive.Braking * _brakeMul, locomotive.Drag);

        private void Update()
        {
            if (GameSession.MenuOpen || IsDerailed) return; // menü açık ya da raydan çıktı: sürüş yok
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.aKey.wasPressedThisFrame) _follower.ToggleChoice(-1);
                if (kb.dKey.wasPressedThisFrame) _follower.ToggleChoice(1);
                if (kb.gKey.wasPressedThisFrame) NextDestination();
            }
            if (_atStart && _follower.Speed > 0.1f) _atStart = false;
            TrackHistory();
            ThrottleOn = kb != null && kb.wKey.isPressed;
            BrakeOn = kb != null && kb.sKey.isPressed;
            _follower.Drive(ThrottleOn, BrakeOn, Time.deltaTime);
            if (_follower.OnCurve && _follower.Speed > _follower.CurveSafeSpeed * DerailFactor) { Derail(); return; }
            UpdateRoute();
            ApplyPose(false);
            _headlight.enabled = DayNightCycle.Daylight < 0.5f;   // gece far yanar
        }

        // G: siradaki hedef istasyon (sonuncudan sonra hedefsiz).
        private void NextDestination()
        {
            _destIndex++;
            DestinationIsPickup = false;                      // elle seçilen hedef
            if (_destIndex >= _destinations.Length) _destIndex = -1;
            _plannedFrom = -1;                                // yeniden hesapla
        }

        // Tren yeni bir hatta ya da yeni bir dugume yoneldiyse rotayi yeniden hesapla (Dijkstra).
        // Hesap, onumuzdeki dugumden hedefe; uzerinde gidilen hat haric (geri donmesin).
        private void UpdateRoute()
        {
            int arc = RailNetwork.Arc(_follower.PathEdge, _follower.PathTowardB);
            int wagons = _consist != null ? _consist.WagonCount : 0;
            if (arc == _plannedArc && wagons == _plannedWagons && _plannedFrom >= 0) return;
            _plannedArc = arc;
            _plannedWagons = wagons;
            _plannedFrom = 0;
            RouteVersion++;
            ShouldTurnBack = false;
            _follower.PreferredEdge = -1;

            float toEnd = _follower.DistanceToNodeAhead;
            // Vagonlar lokomotifin izinden gider: vagonluyken geri manevra sadece geldiğimiz yoldan olur,
            // makası geçip geri gelme (shunt) yapılamaz. O yüzden vagonluyken shunt kapalı, geri manevra pahalı.
            bool light = _consist == null || _consist.WagonCount == 0;
            float penalty = light ? ReversePenalty : ReversePenalty * 4f;
            float shunt = light ? ShuntLength : 1e7f;
            _routePenalty = penalty;
            if (Destination < 0 || !_planner.ShortestArcPath(_net, arc, toEnd, Destination, _arcs, out int n, out float len, penalty, shunt))
            {
                _routeCount = -1;
                _routeLength = 0f;
                return;
            }
            _routeCount = n;
            int reversals = 0;
            for (int i = 0; i < n; i++)
            {
                _route[i] = RailNetwork.ArcEdge(_arcs[i]);                             // harita için hatlar
                int prev = i == 0 ? arc : _arcs[i - 1];
                if (_arcs[i] == RailNetwork.Reverse(prev)) reversals++;
            }
            _routeLength = len - toEnd - reversals * _routePenalty;                  // ekranda bedel görünmesin
            if (n == 0) return;
            if (_arcs[0] == RailNetwork.Reverse(arc)) ShouldTurnBack = true;         // önce dur, geri git
            else _follower.PreferredEdge = RailNetwork.ArcEdge(_arcs[0]);
            if (_atStart && ShouldTurnBack && Destination != _facedFor)              // ilk iş: treni rotaya çevir
            {
                _facedFor = Destination;
                FlipStart();
            }
        }

        // Geri manevra: vagon varken tren geldiği hattan geri döner (vagonlar lokomotifin izinde durur).
        // Geldiğimiz hatlar bir yığında: ileri giderken yeni hatta geçince eskisi Push, geri giderken Pop.
        private void TrackHistory()
        {
            int e = _follower.Edge;
            if (e != _lastEdge)
            {
                if (_lastEdge >= 0)
                {
                    if (_follower.NoseFirst) _history.Push(_lastEdge);
                    else if (_history.TryPop(out int top) && top != e)
                        while (_history.TryPop(out _)) { }                  // başka yola saptık: geçmiş geçersiz
                }
                _lastEdge = e;
            }
            int forced = -1;
            if (!_follower.NoseFirst && _consist != null && _consist.WagonCount > 0 && _history.TryPop(out int back))
            {
                forced = back;
                _history.Push(back);                                        // sadece baktık, geri koy
            }
            _follower.ForcedEdge = forced;
        }

        private void ApplyPose(bool snap)
        {
            _follower.GetBodyPose(out float x, out float z, out float dx, out float dz);
            transform.position = new Vector3(x, 0f, z);              // ray ustu y = 0
            if (dx * dx + dz * dz < 1e-6f) return;
            var target = Quaternion.LookRotation(new Vector3(dx, 0f, dz));
            transform.rotation = snap ? target : Quaternion.Slerp(transform.rotation, target, 20f * Time.deltaTime);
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

        // Prefab'i, uzun ekseni ileri bakacak ve tabani raya oturacak sekilde yerlestir.
        private void SpawnModel()
        {
            if (locomotive.Prefab == null) return;
            // Ölçüm düz duruşta yapılmalı: tren dönükken modelin dünya kutusu (AABB) boyundan uzun çıkar,
            // o zaman vagonlar / tender fazla geride durur.
            var savedRot = transform.rotation;
            transform.rotation = Quaternion.identity;
            var go = Instantiate(locomotive.Prefab, transform);
            _model = go;
            var t = go.transform;
            t.localPosition = Vector3.zero;
            t.localRotation = Quaternion.identity;
            t.localScale = Vector3.one * world.ModelScale;

            Bounds b = LocalBounds(go);
            float yaw = b.size.x > b.size.z ? 90f : 0f;
            if (locomotive.FlipModel) yaw += 180f;
            t.localRotation = Quaternion.Euler(0f, yaw, 0f);
            b = LocalBounds(go);
            t.localPosition = new Vector3(-b.center.x, -b.min.y, -b.center.z);
            LocoLength = Mathf.Max(6f, b.size.z - locomotive.LengthTrim);
            transform.rotation = savedRot;
        }

        private Bounds LocalBounds(GameObject go)
        {
            var renderers = go.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return new Bounds();
            Bounds all = renderers[0].bounds;
            foreach (var r in renderers) all.Encapsulate(r.bounds);
            Vector3 c = transform.InverseTransformPoint(all.center);
            Vector3 s = transform.InverseTransformVector(all.size);
            return new Bounds(c, new Vector3(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z)));
        }
    }
}
