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

        // GPS
        private RoutePlanner _planner;
        private int[] _route;                 // hedefe giden hatlar, onumuzdeki dugumden itibaren
        private int _routeCount = -1;         // -1: rota yok
        private float _routeLength;           // onumuzdeki dugumden hedefe (m)
        private int[] _destinations;          // secilebilir hedefler (makaslar haric)
        private int _destIndex = -1;          // -1: hedef yok
        private int _plannedFrom = -1, _plannedEdge = -1;

        public RouteFollower Follower => _follower;
        public LocomotiveDefinition Locomotive => locomotive;
        public string NodeName(int node) => world.Map.Nodes[node].Name;
        public int NodeCount => world.Map.Nodes.Length;
        public int Destination => _destIndex < 0 ? -1 : _destinations[_destIndex];
        public bool HasRoute => Destination >= 0 && _routeCount >= 0;
        /// <summary>Hedefe kalan mesafe (m): bu hattin kalani + onumuzdeki dugumden hedefe.</summary>
        public float RemainingToDestination => _follower.RemainingOnPath + _routeLength;

        // Harita icin rota: her yeniden hesapta RouteVersion artar; harita sadece o zaman yeniden cizer.
        public int RouteVersion { get; private set; }
        public int RouteCount => _routeCount;
        public int RouteEdge(int i) => _route[i];
        public int CurrentEdge => _follower.Edge;
        public WorldBuilder World => world;

        // Vagonlar (TrainConsist) icin: ag, baslangic yeri ve lokomotif boyu.
        public RailNetwork Network => _net;
        public int StartEdge { get; private set; }
        public float StartDistance { get; private set; }
        public bool StartTowardB { get; private set; }
        public float LocoLength { get; private set; } = 18f;

        // Start, butun OnEnable'lardan sonra calisir; dunya o sirada kurulmus olur.
        private void Start()
        {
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
            _route = new int[map.Nodes.Length];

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
            _follower = new RouteFollower(net, startEdge, s, towardB, locomotive.MaxSpeed,
                                          locomotive.Acceleration, locomotive.Braking, locomotive.Drag);

            SpawnModel();
            _headlight = MakeHeadlight();
            ApplyPose(true);
        }

        private void Update()
        {
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.aKey.wasPressedThisFrame) _follower.ToggleChoice(-1);
                if (kb.dKey.wasPressedThisFrame) _follower.ToggleChoice(1);
                if (kb.gKey.wasPressedThisFrame) NextDestination();
            }
            _follower.Drive(kb != null && kb.wKey.isPressed, kb != null && kb.sKey.isPressed, Time.deltaTime);
            UpdateRoute();
            ApplyPose(false);
            _headlight.enabled = DayNightCycle.Daylight < 0.5f;   // gece far yanar
        }

        // G: siradaki hedef istasyon (sonuncudan sonra hedefsiz).
        private void NextDestination()
        {
            _destIndex++;
            if (_destIndex >= _destinations.Length) _destIndex = -1;
            _plannedFrom = -1;                                // yeniden hesapla
        }

        // Tren yeni bir hatta ya da yeni bir dugume yoneldiyse rotayi yeniden hesapla (Dijkstra).
        // Hesap, onumuzdeki dugumden hedefe; uzerinde gidilen hat haric (geri donmesin).
        private void UpdateRoute()
        {
            int from = _follower.NodeAhead;
            int edge = _follower.Edge;
            if (from == _plannedFrom && edge == _plannedEdge) return;
            _plannedFrom = from;
            _plannedEdge = edge;
            RouteVersion++;

            if (Destination < 0 || !_planner.ShortestPath(from, Destination, _route, out _routeCount, out _routeLength, edge))
            {
                _routeCount = -1;
                _routeLength = 0f;
                _follower.PreferredEdge = -1;
                return;
            }
            _follower.PreferredEdge = _routeCount > 0 ? _route[0] : -1;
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
            var go = Instantiate(locomotive.Prefab, transform);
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
            LocoLength = Mathf.Max(6f, b.size.z);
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
