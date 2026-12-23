using TSim.Collections;
using TSim.Simulation;
using UnityEngine;
using UnityEngine.Rendering;

namespace TSim.Runtime.World
{
    /// <summary>
    /// harita.json'u okuyup dunyayi kurar: arazi (dag, nehir vadisi, deniz), raylar,
    /// viyadukler, istasyonlar, katener ve agaclar. Editorde de onizleme olarak calisir;
    /// uretilen nesneler sahneye kaydedilmez, her acilista veriden yeniden kurulur.
    /// </summary>
    [ExecuteAlways]
    public sealed class WorldBuilder : MonoBehaviour
    {
        [Header("Veri")]
        [SerializeField] private TextAsset mapJson;

        [Header("Modeller")]
        [SerializeField] private GameObject rail;
        [SerializeField] private GameObject katener;
        [SerializeField] private GameObject sinyal;
        [SerializeField] private GameObject makasSag;
        [SerializeField] private GameObject makasSol;
        [SerializeField] private GameObject kavsak;
        [SerializeField] private GameObject istasyonKucuk;
        [SerializeField] private GameObject garBuyuk;
        [SerializeField] private GameObject peron;
        [SerializeField] private GameObject limanVinci;
        [SerializeField] private GameObject madenKulesi;
        [SerializeField] private GameObject donerCukur;
        [SerializeField] private GameObject donerKopru;
        [SerializeField] private GameObject viyadukTabliye;
        [SerializeField] private GameObject viyadukAyak;
        [SerializeField] private GameObject agacCam;
        [SerializeField] private GameObject agacYaprakli;
        [SerializeField] private GameObject kaya;
        [SerializeField] private GameObject binaApartman;
        [SerializeField] private GameObject binaOfis;
        [SerializeField] private GameObject binaDukkan;
        [SerializeField] private GameObject ev;

        [Header("Zemin dokulari (0 cimen, 1 tarla, 2 kaya, 3 kum, 4 kar, 5 cakil)")]
        [SerializeField] private Material terrainMaterial;   // URP Terrain/Lit: asset olarak bağlı ki build'de shader silinmesin (yoksa arazi pembe)
        [SerializeField] private Texture2D[] zeminDokulari = new Texture2D[6];
        [SerializeField] private Texture2D[] zeminNormalleri = new Texture2D[6];

        [Header("Ayarlar")]
        [SerializeField] private bool previewInEditor = true;
        [SerializeField, Min(0)] private int forestTrees = 70000;   // agaclar tek mesh'te birlesir, sayi rahat
        [SerializeField] private int seed = 7;
        [SerializeField] private bool hideOverlaps = true;   // ust uste binen onemsiz hatlari gizle

        // Dunya olcusu (metre). 1 harita birimi = 10 m; harita yaklasik 10 x 7 km.
        private const float MinX = -4600f, MaxX = 5600f, MinZ = -3800f, MaxZ = 3800f;
        private const int Res = 513;                 // arazi yukseklik cozunurlugu
        private const float TerrainBase = -60f, TerrainHeight = 260f;
        private const float GroundY = -0.6f;         // ray ustu y = 0, zemin biraz altinda
        private const float WaterY = -2f;
        private const float RailPiece = 10f;
        private const string RootName = "_Dunya (otomatik)";

        private readonly DynamicArray<Object> _created = new DynamicArray<Object>();
        private Transform _root;
        private MapData _map;
        private Polyline2D[] _edgeLines;
        private Polyline2D[] _riverLines;
        private float[,] _railDist, _riverDist, _hWorld;
        private float _cellX, _cellZ;
        private Quaternion _fixRot = Quaternion.identity;
        private float _fixScale = 1f;
        private Terrain _terrain;

        public MapData Map => _map;
        // Tren gibi diger sistemler hatlari buradan okur (hat numarasi = harita.json'daki edge id).
        public int LineCount => _edgeLines != null ? _edgeLines.Length : 0;
        public Polyline2D Line(int edge) => _edgeLines[edge];
        public float ModelScale => _fixScale;
        /// <summary>Ağaç modelleri (0: çam, 1: yapraklı); ana menü arka planı da bunları kullanır.</summary>
        public GameObject TreePrefab(int i) => i == 0 ? agacCam : agacYaprakli;

        // Harita (mini harita / M) icin: dunyanin sinirlari, arazi yuksekligi ve su seviyesi.
        public static Rect Bounds => Rect.MinMaxRect(MinX, MinZ, MaxX, MaxZ);
        public static float WaterLevel => WaterY;
        public float HeightAt(float x, float z) => _hWorld != null ? Lookup(_hWorld, x, z) : 0f;

        private void OnEnable()
        {
            if (Application.isPlaying || previewInEditor) Build();
        }

        private void OnDisable() => Clear();

        [ContextMenu("Yeniden Kur")]
        public void Rebuild()
        {
            Clear();
            Build();
        }

        public void Build()
        {
            if (mapJson == null || rail == null) return;
            Clear();
            RemoveLeftovers();

            _map = MapData.FromJson(mapJson.text);
            var rootGo = Own(new GameObject(RootName));
            _root = rootGo.transform;
            _root.SetParent(transform, false);
            _root.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

            Calibrate();
            PrepareRailMaterials();
            if (makasSag != null) { _sagSide = MeasureDivergeSide(makasSag); _makasBackward = MeasureBackward(makasSag); }
            _gaps = new DynamicArray<Vector2>[_map.Edges.Length];
            BuildLines();
            BuildDistanceFields();
            PlanTowns();
            BuildTerrain();
            BuildWater();
            BuildJunctions();
            BuildStations();
            BuildRails();
            BuildViaducts();
            BuildCatenary();
            BuildTowns();
            BuildTrees();

            if (!Application.isPlaying)
                foreach (var t in _root.GetComponentsInChildren<Transform>(true))
                    t.gameObject.hideFlags = HideFlags.DontSave;
        }

        public void Clear()
        {
            for (int i = _created.Count - 1; i >= 0; i--)
            {
                var o = _created[i];
                if (o == null) continue;
                if (Application.isPlaying) Destroy(o); else DestroyImmediate(o);
            }
            _created.Clear();
            _root = null;
            _terrain = null;
        }

        // Onceki bir oturumdan kalmis otomatik dunya varsa sil.
        private void RemoveLeftovers()
        {
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                var c = transform.GetChild(i);
                if (c.name != RootName) continue;
                if (Application.isPlaying) Destroy(c.gameObject); else DestroyImmediate(c.gameObject);
            }
        }

        private T Own<T>(T obj) where T : Object
        {
            _created.Add(obj);
            if (!Application.isPlaying) obj.hideFlags = HideFlags.DontSave;
            return obj;
        }

        // ------------------------------------------------------------ kalibrasyon
        // FBX'in eksen ve olcek ayari ne olursa olsun: 10 m'lik ray parcasini olcup duzeltiyoruz.
        private void Calibrate()
        {
            var mf = rail.GetComponentInChildren<MeshFilter>();
            Matrix4x4 m = rail.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix;
            Vector3 s = TransformedBounds(mf.sharedMesh.bounds, m).size;
            float along = Mathf.Max(s.x, s.z);
            _fixRot = s.x > s.z ? Quaternion.Euler(0f, 90f, 0f) : Quaternion.identity;
            _fixScale = along > 0.001f ? RailPiece / along : 1f;
            if (s.y > along) Debug.LogWarning("WorldBuilder: Ray modeli dik duruyor gibi; FBX yukari ekseni kontrol edilmeli.");
        }

        private static Bounds TransformedBounds(Bounds b, Matrix4x4 m)
        {
            var r = new Bounds(m.MultiplyPoint3x4(b.min), Vector3.zero);
            for (int i = 0; i < 8; i++)
            {
                var c = new Vector3(
                    (i & 1) == 0 ? b.min.x : b.max.x,
                    (i & 2) == 0 ? b.min.y : b.max.y,
                    (i & 4) == 0 ? b.min.z : b.max.z);
                r.Encapsulate(m.MultiplyPoint3x4(c));
            }
            return r;
        }

        private static Quaternion Yaw(float dirX, float dirZ) =>
            Quaternion.LookRotation(new Vector3(dirX, 0f, dirZ), Vector3.up);

        private GameObject Place(GameObject prefab, Vector3 pos, Quaternion yaw, float extraScale = 1f)
        {
            if (prefab == null) return null;
            var go = Instantiate(prefab, _root);
            go.transform.SetPositionAndRotation(pos, yaw * _fixRot);
            go.transform.localScale = Vector3.one * (_fixScale * extraScale);
            return go;
        }

        // ------------------------------------------------------------ cizgiler
        private void BuildLines()
        {
            var edges = _map.Edges;

            // 1) Kucuk kirilmalari yumusat (Chaikin: her koseyi iki noktayla kes).
            var pts = new float[edges.Length][];
            for (int i = 0; i < edges.Length; i++) pts[i] = Chaikin(Chaikin(edges[i].Points));

            // 2) Her dugum icin bir "istasyon ekseni" bul; butun hatlar dugume bu eksen boyunca girsin.
            //    Gercek demiryolunda hat bir noktada keskin donemez; boylece kavsaklar egriyle birlesir.
            int nodeCount = _map.Nodes.Length;
            var axisX = new float[nodeCount];
            var axisZ = new float[nodeCount];
            for (int n = 0; n < nodeCount; n++) NodeAxis(n, pts, out axisX[n], out axisZ[n]);

            // 3) 4+ hattin bulustugu yerlerde dortlu kavsak modeli: hatlar kavsagin dik kollarina baglanir.
            _junctions.Clear();
            var armA = new Vector2[edges.Length];   // A ucunda hattin baglanacagi kol yonu (0 = yok)
            var armB = new Vector2[edges.Length];
            if (kavsak != null)
                for (int n = 0; n < nodeCount; n++) PlanJunction(n, pts, armA, armB);

            for (int i = 0; i < edges.Length; i++)
            {
                Vector2 a = armA[i] != Vector2.zero ? armA[i] : new Vector2(axisX[edges[i].A], axisZ[edges[i].A]);
                Vector2 b = armB[i] != Vector2.zero ? armB[i] : new Vector2(axisX[edges[i].B], axisZ[edges[i].B]);
                pts[i] = BlendEnd(pts[i], a.x, a.y);
                pts[i] = Reverse(BlendEnd(Reverse(pts[i]), b.x, b.y));
                if (armA[i] != Vector2.zero) AddGap(i, 0f, JunctionArm);
            }
            for (int i = 0; i < edges.Length; i++)
                if (armB[i] != Vector2.zero)
                {
                    float len = new Polyline2D(pts[i]).Length;
                    AddGap(i, len - JunctionArm, len);
                }

            _edgeLines = new Polyline2D[edges.Length];
            for (int i = 0; i < edges.Length; i++) _edgeLines[i] = new Polyline2D(pts[i]);
            if (hideOverlaps) ResolveOverlaps();

            var rivers = _map.Rivers;
            _riverLines = new Polyline2D[rivers.Length];
            for (int i = 0; i < rivers.Length; i++) _riverLines[i] = new Polyline2D(Chaikin(rivers[i].Points));
        }

        // ---- dortlu kavsak
        private const float JunctionArm = 50f;          // Kavsak_Dortyol modelinin kol uzunlugu
        private struct Junction { public int Node; public float Angle; }
        private readonly DynamicArray<Junction> _junctions = new DynamicArray<Junction>();

        // Dugumdeki hatlari kavsagin 4 koluna (90 derece arayla) dagit; en az sapmayi veren aciyi sec.
        private void PlanJunction(int node, float[][] pts, Vector2[] armA, Vector2[] armB)
        {
            if (_map.Nodes[node].Type == "doner") return;
            var ends = new DynamicArray<int>();        // kenar*2 + (0 = A ucu, 1 = B ucu)
            var angles = new DynamicArray<float>();
            for (int e = 0; e < _map.Edges.Length; e++)
            {
                if (_map.Edges[e].Kind == "eski") continue;
                if (_map.Edges[e].A == node) { DirAway(pts[e], true, out float x, out float z); ends.Add(e * 2); angles.Add(Mathf.Atan2(x, z)); }
                if (_map.Edges[e].B == node) { DirAway(pts[e], false, out float x, out float z); ends.Add(e * 2 + 1); angles.Add(Mathf.Atan2(x, z)); }
            }
            if (ends.Count < 4) return;

            float bestCost = float.MaxValue, bestTheta = 0f;
            foreach (float theta in angles)
            {
                float cost = 0f;
                var used = new bool[4];
                foreach (float a in angles)
                {
                    int k = ArmIndex(a, theta);
                    used[k] = true;
                    cost += Mathf.Abs(Mathf.DeltaAngle(a * Mathf.Rad2Deg, (theta * Mathf.Rad2Deg) + k * 90f));
                }
                int occupied = (used[0] ? 1 : 0) + (used[1] ? 1 : 0) + (used[2] ? 1 : 0) + (used[3] ? 1 : 0);
                if (occupied < 3) continue;                 // hepsi ayni yandan geliyorsa kavsak degil
                if (cost < bestCost) { bestCost = cost; bestTheta = theta; }
            }
            if (bestCost == float.MaxValue) return;

            for (int i = 0; i < ends.Count; i++)
            {
                int k = ArmIndex(angles[i], bestTheta);
                float ang = bestTheta + k * Mathf.PI * 0.5f;
                var dir = new Vector2(Mathf.Sin(ang), Mathf.Cos(ang));
                int e = ends[i] / 2;
                if (ends[i] % 2 == 0) armA[e] = dir; else armB[e] = dir;
            }
            _junctions.Add(new Junction { Node = node, Angle = bestTheta });
        }

        private static int ArmIndex(float angle, float theta)
        {
            float d = Mathf.DeltaAngle(theta * Mathf.Rad2Deg, angle * Mathf.Rad2Deg);   // -180..180
            int k = Mathf.RoundToInt(d / 90f);
            return ((k % 4) + 4) % 4;
        }

        private void BuildJunctions()
        {
            foreach (var j in _junctions)
            {
                var n = _map.Nodes[j.Node];
                Place(kavsak, new Vector3(n.X, 0f, n.Z), Yaw(Mathf.Sin(j.Angle), Mathf.Cos(j.Angle)));
            }
        }

        private static float[] Chaikin(float[] p)
        {
            int n = p.Length / 2;
            if (n < 3) return p;
            var r = new DynamicArray<float>(n * 4);
            r.Add(p[0]); r.Add(p[1]);
            for (int i = 0; i < n - 1; i++)
            {
                float ax = p[2 * i], az = p[2 * i + 1], bx = p[2 * i + 2], bz = p[2 * i + 3];
                r.Add(0.75f * ax + 0.25f * bx); r.Add(0.75f * az + 0.25f * bz);
                r.Add(0.25f * ax + 0.75f * bx); r.Add(0.25f * az + 0.75f * bz);
            }
            r.Add(p[2 * n - 2]); r.Add(p[2 * n - 1]);
            return r.ToArray();
        }

        private static float[] Reverse(float[] p)
        {
            int n = p.Length / 2;
            var r = new float[p.Length];
            for (int i = 0; i < n; i++) { r[2 * i] = p[2 * (n - 1 - i)]; r[2 * i + 1] = p[2 * (n - 1 - i) + 1]; }
            return r;
        }

        // Dugumden disari dogru, hattin ilk ~40 m'lik yonu.
        private static void DirAway(float[] p, bool atStart, out float dx, out float dz)
        {
            var line = new Polyline2D(atStart ? p : Reverse(p));
            line.Sample(0f, out float x0, out float z0, out _, out _);
            line.Sample(Mathf.Min(40f, line.Length), out float x1, out float z1, out _, out _);
            float l = Mathf.Sqrt((x1 - x0) * (x1 - x0) + (z1 - z0) * (z1 - z0));
            dx = l > 0f ? (x1 - x0) / l : 0f;
            dz = l > 0f ? (z1 - z0) / l : 1f;
        }

        // Eksen: birbirine en zit iki hattin ortak dogrultusu (ana hat gibi).
        private void NodeAxis(int node, float[][] pts, out float ax, out float az)
        {
            var dirs = new DynamicArray<Vector2>();
            for (int e = 0; e < _map.Edges.Length; e++)
            {
                if (_map.Edges[e].Kind == "eski") continue;   // eski hatlar ekseni belirlemesin
                if (_map.Edges[e].A == node) { DirAway(pts[e], true, out float x, out float z); dirs.Add(new Vector2(x, z)); }
                if (_map.Edges[e].B == node) { DirAway(pts[e], false, out float x, out float z); dirs.Add(new Vector2(x, z)); }
            }
            ax = 0f; az = 1f;
            if (dirs.Count == 0) return;
            if (dirs.Count == 1) { ax = dirs[0].x; az = dirs[0].y; return; }
            float best = float.MaxValue;
            Vector2 axis = dirs[0];
            for (int i = 0; i < dirs.Count; i++)
                for (int j = i + 1; j < dirs.Count; j++)
                {
                    float d = Vector2.Dot(dirs[i], dirs[j]);
                    if (d < best) { best = d; axis = (dirs[i] - dirs[j]).normalized; }
                }
            ax = axis.x; az = axis.y;
        }

        // Hattin dugumdeki ucunu, dugume eksen boyunca giren yumusak bir egriyle (Hermite) degistir.
        // Istasyonlar duz hat uzerinde olur: dugumden itibaren eksen boyunca duz bir bolum,
        // sonra orijinal guzergaha yumusak bir egri (Hermite).
        private const float StationStraight = 260f;

        private static float[] BlendEnd(float[] p, float axisX, float axisZ)
        {
            var line = new Polyline2D(p);
            float straight = Mathf.Min(StationStraight, line.Length * 0.3f);
            float blend = Mathf.Min(straight + 200f, line.Length * 0.45f);
            if (blend - straight < 30f) { straight = 0f; blend = Mathf.Min(220f, line.Length * 0.35f); }
            if (blend < 20f) return p;

            DirAway(p, true, out float dx, out float dz);
            float sign = dx * axisX + dz * axisZ >= 0f ? 1f : -1f;
            float ax = axisX * sign, az = axisZ * sign;

            line.Sample(0f, out float p0x, out float p0z, out _, out _);
            var r = new DynamicArray<float>(p.Length + 60);
            // 1) duz istasyon bolumu
            for (float d = 0f; d < straight; d += 10f) { r.Add(p0x + ax * d); r.Add(p0z + az * d); }
            float sx0 = p0x + ax * straight, sz0 = p0z + az * straight;

            // 2) egri: duz bolumun ucundan orijinal hattaki 'blend' noktasina
            float span = blend - straight;
            line.Sample(blend, out float p1x, out float p1z, out float d1x, out float d1z);
            float t0x = ax * span * 0.6f, t0z = az * span * 0.6f;
            float t1x = d1x * span * 0.6f, t1z = d1z * span * 0.6f;
            const int steps = 16;
            for (int k = 0; k <= steps; k++)
            {
                float t = (float)k / steps, t2 = t * t, t3 = t2 * t;
                float h00 = 2 * t3 - 3 * t2 + 1, h10 = t3 - 2 * t2 + t, h01 = -2 * t3 + 3 * t2, h11 = t3 - t2;
                r.Add(h00 * sx0 + h10 * t0x + h01 * p1x + h11 * t1x);
                r.Add(h00 * sz0 + h10 * t0z + h01 * p1z + h11 * t1z);
            }
            // 3) orijinal hattin geri kalani
            float cum = 0f;
            for (int i = 1; i < p.Length / 2; i++)
            {
                float ex = p[2 * i] - p[2 * i - 2], ez = p[2 * i + 1] - p[2 * i - 1];
                cum += Mathf.Sqrt(ex * ex + ez * ez);
                if (cum > blend + 1f) { r.Add(p[2 * i]); r.Add(p[2 * i + 1]); }
            }
            return r.ToArray();
        }

        // Her arazi hucresi icin "en yakin raya / nehre uzaklik". Cizgi boyunca nokta damgalayarak.
        private void BuildDistanceFields()
        {
            _cellX = (MaxX - MinX) / (Res - 1);
            _cellZ = (MaxZ - MinZ) / (Res - 1);
            _railDist = NewField();
            _riverDist = NewField();
            foreach (var l in _edgeLines) Stamp(l, _railDist, 140f);
            foreach (var l in _riverLines) Stamp(l, _riverDist, 90f);
        }

        private static float[,] NewField()
        {
            var f = new float[Res, Res];
            for (int j = 0; j < Res; j++)
                for (int i = 0; i < Res; i++)
                    f[j, i] = 1e6f;
            return f;
        }

        private void Stamp(Polyline2D line, float[,] field, float radius)
        {
            int rx = Mathf.CeilToInt(radius / _cellX), rz = Mathf.CeilToInt(radius / _cellZ);
            for (float s = 0f; s <= line.Length; s += 5f)
            {
                line.Sample(s, out float px, out float pz, out _, out _);
                int ci = Mathf.RoundToInt((px - MinX) / _cellX);
                int cj = Mathf.RoundToInt((pz - MinZ) / _cellZ);
                for (int j = cj - rz; j <= cj + rz; j++)
                {
                    if (j < 0 || j >= Res) continue;
                    float wz = MinZ + j * _cellZ - pz;
                    for (int i = ci - rx; i <= ci + rx; i++)
                    {
                        if (i < 0 || i >= Res) continue;
                        float wx = MinX + i * _cellX - px;
                        float d = Mathf.Sqrt(wx * wx + wz * wz);
                        if (d < field[j, i]) field[j, i] = d;
                    }
                }
            }
        }

        private float Lookup(float[,] f, float x, float z)
        {
            int i = Mathf.Clamp(Mathf.RoundToInt((x - MinX) / _cellX), 0, Res - 1);
            int j = Mathf.Clamp(Mathf.RoundToInt((z - MinZ) / _cellZ), 0, Res - 1);
            return f[j, i];
        }

        private static float Smooth01(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }

        // ------------------------------------------------------------ arazi
        private void BuildTerrain()
        {
            _hWorld = new float[Res, Res];
            float[] coastX = CoastPerRow();
            float[] peaks = _map.Peaks;
            float sigma = 230f, twoSig2 = 2f * sigma * sigma;   // dag kutlesinin genisligi

            for (int j = 0; j < Res; j++)
            {
                float z = MinZ + j * _cellZ;
                for (int i = 0; i < Res; i++)
                {
                    float x = MinX + i * _cellX;

                    // 1) Hafif tepeler
                    // Tepeler sadece YUKARI dalgalanir; boylece su seviyesinin altina dusup gol olmaz.
                    float hills = Mathf.PerlinNoise(x * 0.0011f + 37f, z * 0.0011f + 91f) * 16f
                                + Mathf.PerlinNoise(x * 0.004f + 5f, z * 0.004f + 3f) * 4f;
                    hills *= TownFlatten(x, z);   // sehir ve koylerin alti duz

                    // 2) Daglar: zirveler genis bir "dag kutlesi" maskesi verir; sekli sirt (ridged) gurultusu
                    //    belirler. Boylece yuvarlak kubbeler yerine sivri sirtlar, aralarinda vadiler olur.
                    float mass = 0f;
                    for (int p = 0; p + 2 < peaks.Length; p += 3)
                    {
                        float dx = x - peaks[p], dz = z - peaks[p + 1];
                        float d2 = dx * dx + dz * dz;
                        if (d2 > 9f * sigma * sigma) continue;
                        mass = Mathf.Max(mass, peaks[p + 2] * 8f * Mathf.Exp(-d2 / twoSig2));
                    }
                    float mtn = 0f;
                    if (mass > 0.5f)
                    {
                        float ridge = Ridged(x, z);                                   // 0..1, sirtlarda 1
                        float detail = Mathf.PerlinNoise(x * 0.02f + 3f, z * 0.02f + 9f) - 0.5f;
                        mtn = mass * (0.35f + 0.8f * ridge) + detail * 3f * Mathf.Clamp01(mass / 20f);
                    }

                    // 3) Rayin cevresi duz olsun (daglar ve tepeler ray koridorunda bastirilir)
                    float flat = Smooth01((_railDist[j, i] - 18f) / 90f);
                    float h = GroundY + (hills + mtn) * flat;

                    // 4) Nehir vadisi (raydan bagimsiz: ray vadinin ustunden viyadukle gecer)
                    float rv = _riverDist[j, i];
                    // Genis vadi: nehre yaklastikca dag/tepe yumusakca alcalir (dik duvar olmaz), sonra yatak.
                    if (rv < 260f) h = Mathf.Lerp(h, Mathf.Min(h, GroundY + 1f), Smooth01(1f - rv / 260f));
                    if (rv < 45f) h = Mathf.Min(h, GroundY - 8f * Smooth01(1f - rv / 45f));

                    // 5) Gol
                    foreach (var lake in _map.Lakes)
                    {
                        float ex = (x - lake.X) / lake.RadiusX, ez = (z - lake.Z) / lake.RadiusZ;
                        float e = ex * ex + ez * ez;
                        if (e < 1.4f) h = Mathf.Min(h, GroundY - 7f * Smooth01((1.4f - e) / 0.6f));
                    }

                    // 6) Deniz: kiyinin dogusu
                    float sea = x - coastX[j];
                    if (sea > -80f) h = Mathf.Lerp(h, -14f, Smooth01((sea + 80f) / 180f));

                    _hWorld[j, i] = h;
                }
            }

            var td = Own(new TerrainData());
            td.heightmapResolution = Res;
            td.size = new Vector3(MaxX - MinX, TerrainHeight, MaxZ - MinZ);
            var norm = new float[Res, Res];
            for (int j = 0; j < Res; j++)
                for (int i = 0; i < Res; i++)
                    norm[j, i] = Mathf.Clamp01((_hWorld[j, i] - TerrainBase) / TerrainHeight);
            td.SetHeights(0, 0, norm);

            td.terrainLayers = new[]
            {
                Layer(0, new Color(0.34f, 0.47f, 0.21f), 0.16f, 12f),   // 0 cimen
                Layer(1, new Color(0.52f, 0.52f, 0.27f), 0.18f, 16f),   // 1 kuru cimen / tarla
                Layer(2, new Color(0.47f, 0.44f, 0.40f), 0.20f, 20f),   // 2 kaya
                Layer(3, new Color(0.74f, 0.68f, 0.52f), 0.10f, 10f),   // 3 kum
                Layer(4, new Color(0.93f, 0.94f, 0.96f), 0.05f, 15f),   // 4 kar
                Layer(5, new Color(0.36f, 0.33f, 0.30f), 0.22f, 4f),    // 5 cakil (ray yatagi, istasyon sahasi)
            };
            td.alphamapResolution = Res - 1;
            int ar = Res - 1;
            var alpha = new float[ar, ar, 6];
            for (int j = 0; j < ar; j++)
                for (int i = 0; i < ar; i++)
                {
                    float x = MinX + i * _cellX, z = MinZ + j * _cellZ;
                    float h = _hWorld[j, i];
                    float slope = Mathf.Abs(_hWorld[j, i + 1] - h) / _cellX + Mathf.Abs(_hWorld[j + 1, i] - h) / _cellZ;
                    float rd = _railDist[j, i];

                    float snow = Smooth01((h - 95f) / 20f) * (1f - Smooth01((slope - 0.7f) / 0.3f));   // dik kayada kar tutmaz
                    float rock = Mathf.Max(Smooth01((h - 30f) / 25f) * 0.8f, Smooth01((slope - 0.3f) / 0.3f)) * (1f - snow);
                    float sand = Smooth01((GroundY - 0.4f - h) / 1.5f) * (1f - rock - snow);
                    float gravel = 0f;   // arazi dokusu 20 m'lik karelerden olustugu icin ince ray yatagini cizemiyor; ray modeli kendi yatagini tasiyor
                    gravel *= 1f - snow;
                    float rest = Mathf.Max(0f, 1f - rock - snow - sand - gravel);
                    float dry = Smooth01((Mathf.PerlinNoise(x * 0.0018f + 11f, z * 0.0018f + 7f) - 0.58f) / 0.18f) * 0.75f;   // kuru tarlalar seyrek
                    alpha[j, i, 0] = rest * (1f - dry);
                    alpha[j, i, 1] = rest * dry;
                    alpha[j, i, 2] = rock;
                    alpha[j, i, 3] = sand;
                    alpha[j, i, 4] = snow;
                    alpha[j, i, 5] = gravel;
                }
            td.SetAlphamaps(0, 0, alpha);

            var tGo = Terrain.CreateTerrainGameObject(td);
            Own(tGo);
            tGo.name = "Arazi";
            tGo.transform.SetParent(_root, false);
            tGo.transform.position = new Vector3(MinX, TerrainBase, MinZ);
            _terrain = tGo.GetComponent<Terrain>();
            _terrain.heightmapPixelError = 2f;
            if (terrainMaterial != null) _terrain.materialTemplate = Own(new Material(terrainMaterial));
            else
            {
                var sh = Shader.Find("Universal Render Pipeline/Terrain/Lit");   // editörde çalışır, build'de olmayabilir
                if (sh != null) _terrain.materialTemplate = Own(new Material(sh));
            }
        }

        // Kiyi cizgisi kuzeyden guneye siralidir; her arazi satiri (z) icin kiyinin x'ini bul.
        // Sirt gurultusu: |gurultu| tersine cevrilir, sivri sirtlar ve keskin vadiler verir. 0..1
        private static float Ridged(float x, float z)
        {
            float sum = 0f, amp = 1f, freq = 0.0022f, norm = 0f, weight = 1f;
            for (int o = 0; o < 5; o++)
            {
                float n = 1f - Mathf.Abs(Mathf.PerlinNoise(x * freq + 17.3f * o, z * freq + 41.7f * o) * 2f - 1f);
                n *= n * weight;
                weight = Mathf.Clamp01(n * 1.5f);
                sum += n * amp;
                norm += amp;
                amp *= 0.5f;
                freq *= 2.1f;
            }
            return sum / norm;
        }

        private float[] CoastPerRow()
        {
            float[] c = _map.Coast;
            int n = c.Length / 2;
            var res = new float[Res];
            for (int j = 0; j < Res; j++)
            {
                float z = MinZ + j * _cellZ;
                float x = c[0];
                if (z <= c[2 * (n - 1) + 1]) x = c[2 * (n - 1)];
                else
                    for (int k = 0; k < n - 1; k++)
                    {
                        float z0 = c[2 * k + 1], z1 = c[2 * k + 3];
                        if ((z <= z0 && z >= z1) || (z >= z0 && z <= z1))
                        {
                            float t = Mathf.Approximately(z0, z1) ? 0f : (z - z0) / (z1 - z0);
                            x = Mathf.Lerp(c[2 * k], c[2 * k + 2], t);
                            break;
                        }
                    }
                res[j] = x;
            }
            return res;
        }

        // Benekli doku: dusuk frekansli gurultu, uzaktan bakinca tek renk durmasin.
        private TerrainLayer Layer(int index, Color baseColor, float variation, float tile)
        {
            // Hazir doku atanmissa onu kullan; yoksa asagida benekli doku uret.
            if (zeminDokulari != null && index < zeminDokulari.Length && zeminDokulari[index] != null)
            {
                var hazir = Own(new TerrainLayer());
                hazir.diffuseTexture = zeminDokulari[index];
                if (zeminNormalleri != null && index < zeminNormalleri.Length)
                    hazir.normalMapTexture = zeminNormalleri[index];
                hazir.tileSize = new Vector2(tile, tile);
                return hazir;
            }
            const int size = 128;
            var tex = Own(new Texture2D(size, size, TextureFormat.RGBA32, true));
            var rng = new System.Random(seed + (int)(baseColor.r * 1000) + (int)(tile * 7));
            float ox = (float)rng.NextDouble() * 100f, oz = (float)rng.NextDouble() * 100f;
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    // Dikissiz (tile) gurultu: dort koseden harmanlanmis Perlin
                    float u = (float)x / size, w = (float)y / size;
                    float n = Mathf.Lerp(
                        Mathf.Lerp(Noise(x, y, ox, oz), Noise(x - size, y, ox, oz), u),
                        Mathf.Lerp(Noise(x, y - size, ox, oz), Noise(x - size, y - size, ox, oz), u), w);
                    float grain = ((float)rng.NextDouble() - 0.5f) * 0.35f;
                    float v = 1f + ((n - 0.5f) * 1.6f + grain) * variation;
                    px[y * size + x] = new Color(baseColor.r * v, baseColor.g * v, baseColor.b * v, 1f);
                }
            tex.SetPixels(px);
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.Apply();
            var l = Own(new TerrainLayer());
            l.diffuseTexture = tex;
            l.tileSize = new Vector2(tile, tile);
            return l;
        }

        private static float Noise(int x, int y, float ox, float oz) =>
            Mathf.PerlinNoise(x * 0.06f + ox, y * 0.06f + oz) * 0.7f + Mathf.PerlinNoise(x * 0.2f + oz, y * 0.2f + ox) * 0.3f;

        // ------------------------------------------------------------ su
        private void BuildWater()
        {
            var go = Own(new GameObject("Su"));
            go.transform.SetParent(_root, false);
            var mesh = Own(new Mesh());
            mesh.vertices = new[]
            {
                new Vector3(MinX, WaterY, MinZ), new Vector3(MinX, WaterY, MaxZ),
                new Vector3(MaxX, WaterY, MaxZ), new Vector3(MaxX, WaterY, MinZ),
            };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = Mat(new Color(0.13f, 0.34f, 0.46f), 0.85f);
        }

        private Material Mat(Color c, float smoothness)
        {
            var sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var m = Own(new Material(sh));
            m.SetColor("_BaseColor", c);
            m.SetColor("_Color", c);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Glossiness", smoothness);
            return m;
        }

        // ------------------------------------------------------------ raylar
        // Her hat icin 10 m'lik ray parcalarini yol boyunca dizip TEK bir mesh'te birlestiriyoruz
        // (binlerce GameObject yerine hat basina bir tane: hizli).
        private Matrix4x4 _railFix;
        private Material _rust;

        // Makas modellerinin kendi raylari var; o araliklarda ana hatti cizmiyoruz.
        // Hat numarası dizinin sırası: sözlük gerekmez, erişim O(1). null: o hatta boşluk yok.
        private DynamicArray<Vector2>[] _gaps;

        // Eski (paslı) hatlar istasyona girerken ana/dal hattin ustune biner ve titrer.
        // Eski hattin, baska bir hatta 1.8 m'den yakin oldugu kismini cizmiyoruz; boylece
        // eski hat ana hatta katiliyormus gibi gorunur. Ana ve dal hatlara hic dokunulmaz.
        private void ResolveOverlaps()
        {
            const float touch = 1.8f;   // ray genisligi kadar: eski hat ana hattin kenarina kadar gelsin
            var edges = _map.Edges;
            for (int e = 0; e < edges.Length; e++)
            {
                if (edges[e].Kind != "eski") continue;
                var line = _edgeLines[e];
                for (int end = 0; end < 2; end++)
                {
                    int node = end == 0 ? edges[e].A : edges[e].B;
                    float overlap = 0f;
                    for (int o = 0; o < edges.Length; o++)
                    {
                        if (o == e || edges[o].Kind == "eski") continue;
                        if (edges[o].A != node && edges[o].B != node) continue;
                        float s = 0f;
                        while (s < line.Length * 0.5f)
                        {
                            line.Sample(end == 0 ? s : line.Length - s, out float x, out float z, out _, out _);
                            if (DistanceToLine(_edgeLines[o], x, z) > touch) break;
                            s += 1f;
                        }
                        overlap = Mathf.Max(overlap, s);
                    }
                    if (overlap > 0f)
                        AddGap(e, end == 0 ? 0f : line.Length - overlap, end == 0 ? overlap : line.Length);
                }
            }
        }

        private static float DistanceToLine(Polyline2D line, float px, float pz)
        {
            float best = float.MaxValue;
            for (float s = 0f; s <= line.Length; s += 3f)
            {
                line.Sample(s, out float x, out float z, out _, out _);
                best = Mathf.Min(best, (x - px) * (x - px) + (z - pz) * (z - pz));
            }
            return Mathf.Sqrt(best);
        }

        private void AddGap(int edge, float from, float to)
        {
            if (_gaps[edge] == null) _gaps[edge] = new DynamicArray<Vector2>(4);
            _gaps[edge].Add(new Vector2(from, to));
        }

        private void PrepareRailMaterials()
        {
            var mf = rail.GetComponentInChildren<MeshFilter>();
            Matrix4x4 meshM = rail.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix;
            _railFix = Matrix4x4.TRS(Vector3.zero, _fixRot, Vector3.one * _fixScale) * meshM;
            if (_rust == null) _rust = Mat(new Color(0.45f, 0.27f, 0.16f), 0.1f);
        }

        private void BuildRails()
        {
            for (int e = 0; e < _map.Edges.Length; e++)
            {
                var edge = _map.Edges[e];
                var line = _edgeLines[e];
                string name = "Ray " + _map.Nodes[edge.A].Name + " - " + _map.Nodes[edge.B].Name;
                bool rusty = edge.Kind == "eski";

                // Bosluklari siraya koy (en fazla birkac tane: basit ekleme siralamasi)
                var gaps = _gaps[e] ?? new DynamicArray<Vector2>(1);
                for (int i = 1; i < gaps.Count; i++)
                    for (int j = i; j > 0 && gaps[j].x < gaps[j - 1].x; j--)
                    { var tmp = gaps[j]; gaps[j] = gaps[j - 1]; gaps[j - 1] = tmp; }

                float from = 0f;
                foreach (var gap in gaps)
                {
                    if (gap.x - from > 0.5f) BendRail(line, from, gap.x, null, name, rusty);
                    from = Mathf.Max(from, gap.y);
                }
                if (line.Length - from > 0.5f) BendRail(line, from, line.Length, null, name, rusty);
            }
        }

        // Ray parcalarini duz koymak yerine, her parcanin koselerini (vertex) egri boyunca BUKUYORUZ:
        // parcanin "ileri" koordinati hat uzerindeki mesafeye, "yan" koordinati hattin yan yonune gider.
        // Boylece virajlarda bosluk ya da ust uste binme olmaz.
        private void BendRail(Polyline2D line, float start, float end, System.Func<float, float> lateralAt, string name, bool rusty)
        {
            var mf = rail.GetComponentInChildren<MeshFilter>();
            var mr = mf.GetComponent<MeshRenderer>();
            Mesh src = mf.sharedMesh;
            Vector3[] sv = src.vertices;
            Vector3[] sn = src.normals;
            Vector2[] suv = src.uv;
            int nv = sv.Length;

            var lv = new Vector3[nv];
            var ln = new Vector3[nv];
            for (int i = 0; i < nv; i++)
            {
                lv[i] = _railFix.MultiplyPoint3x4(sv[i]);
                ln[i] = sn.Length == nv ? _railFix.MultiplyVector(sn[i]).normalized : Vector3.up;
            }

            float length = end - start;
            int count = Mathf.Max(1, Mathf.RoundToInt(length / RailPiece));
            float step = length / count, scale = step / RailPiece, half = RailPiece * 0.5f;

            var verts = new Vector3[count * nv];
            var norms = new Vector3[count * nv];
            var uvs = suv.Length == nv ? new Vector2[count * nv] : null;
            for (int k = 0; k < count; k++)
            {
                float s0 = start + k * step;
                for (int i = 0; i < nv; i++)
                {
                    Vector3 v = lv[i];
                    float sAlong = s0 + (v.z + half) * scale;
                    line.Sample(sAlong, out float x, out float z, out float dx, out float dz);
                    float lat = lateralAt != null ? lateralAt(sAlong) : 0f;   // yan hat icin yana kayma
                    float ox = v.x + lat;
                    int o = k * nv + i;
                    verts[o] = new Vector3(x + dz * ox, v.y, z - dx * ox);
                    Vector3 n = ln[i];
                    norms[o] = new Vector3(dz * n.x + dx * n.z, n.y, -dx * n.x + dz * n.z);
                    if (uvs != null) uvs[o] = suv[i];
                }
            }

            var mesh = Own(new Mesh { indexFormat = IndexFormat.UInt32, name = name });
            mesh.vertices = verts;
            mesh.normals = norms;
            if (uvs != null) mesh.uv = uvs;
            mesh.subMeshCount = src.subMeshCount;
            for (int sm = 0; sm < src.subMeshCount; sm++)
            {
                int[] st = src.GetTriangles(sm);
                var tris = new int[st.Length * count];
                for (int k = 0; k < count; k++)
                    for (int t = 0; t < st.Length; t++)
                        tris[k * st.Length + t] = st[t] + k * nv;
                mesh.SetTriangles(tris, sm);
            }
            mesh.RecalculateBounds();

            var go = Own(new GameObject(name));
            go.transform.SetParent(_root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            if (rusty)
            {
                var mats = new Material[src.subMeshCount];
                for (int k = 0; k < mats.Length; k++) mats[k] = _rust;
                r.sharedMaterials = mats;
            }
            else r.sharedMaterials = mr.sharedMaterials;
        }

        // ------------------------------------------------------------ viyadukler
        private void BuildViaducts()
        {
            for (int e = 0; e < _map.Edges.Length; e++)
            {
                float[] v = _map.Edges[e].Viaducts;
                if (v == null) continue;
                var line = _edgeLines[e];
                for (int k = 0; k + 1 < v.Length; k += 2)
                {
                    float s0 = NearestDistance(line, v[k], v[k + 1]);
                    for (int span = -1; span <= 1; span++)
                    {
                        line.Sample(s0 + span * 30f, out float x, out float z, out float dx, out float dz);
                        Place(viyadukTabliye, new Vector3(x, 0f, z), Yaw(dx, dz));
                    }
                    for (int p = -2; p <= 1; p++)
                    {
                        line.Sample(s0 + p * 30f + 15f, out float x, out float z, out float dx, out float dz);
                        Place(viyadukAyak, new Vector3(x, 0f, z), Yaw(dx, dz));
                    }
                }
            }
        }

        private static float NearestDistance(Polyline2D line, float px, float pz)
        {
            float best = 0f, bestD = float.MaxValue;
            for (float s = 0f; s <= line.Length; s += 2f)
            {
                line.Sample(s, out float x, out float z, out _, out _);
                float d = (x - px) * (x - px) + (z - pz) * (z - pz);
                if (d < bestD) { bestD = d; best = s; }
            }
            return best;
        }

        // ------------------------------------------------------------ istasyonlar
        // Kavsakta birden fazla hat birlesiyor; binayi rastgele bir hattin yanina koyarsak baska
        // raylarin ustune biner. Bu yuzden her istasyon icin bos bir yer ariyoruz:
        // her hattin ilk 40-140 metresinde, iki yanda dene; diger raylardan en uzak olani sec.
        private struct Site
        {
            public Vector3 Pos;      // ana hat uzerindeki nokta
            public float DirX, DirZ;
            public float Side;       // +1 sag, -1 sol
            public float Score;
            public int Edge;
            public float S;          // hat boyunca mesafe
            public bool FromStart;
        }

        // Peron ve binalar raydan bu kadar uzakta: tren (3 m genislik) peron sacagina degmesin.
        private const float PeronOffset = 5f;

        // Düğüm numarası dizinin sırası (O(1) erişim). _hasSite: o düğümde istasyon yeri bulundu mu.
        private Site[] _stationSites;
        private bool[] _hasSite;

        private bool TryGetSite(int node, out Site site)
        {
            bool ok = _hasSite != null && node >= 0 && node < _hasSite.Length && _hasSite[node];
            site = ok ? _stationSites[node] : default;
            return ok;
        }

        // Bir istasyonun peronunun hangi hatta ve hattin basindan kac metrede oldugu (tren baslangici icin).
        public bool StationSite(int node, out int edge, out float distance)
        {
            bool ok = TryGetSite(node, out var site);
            edge = ok ? site.Edge : -1;
            distance = ok ? site.S : 0f;
            return ok;
        }

        private void BuildStations()
        {
            _stationSites = new Site[_map.Nodes.Length];
            _hasSite = new bool[_map.Nodes.Length];
            foreach (var n in _map.Nodes)
            {
                float depth = n.Type == "sehir" ? 26f : n.Type == "liman" ? 40f : n.Type == "doner" ? 44f : 18f;
                if (n.Type == "makas")
                {
                    NodeDirection(n.Id, out float mdx, out float mdz);
                    Place(sinyal, new Vector3(n.X, 0f, n.Z), Yaw(mdx, mdz));
                    continue;
                }
                if (!FindSite(n.Id, depth, out Site site)) continue;
                _stationSites[n.Id] = site;
                _hasSite[n.Id] = true;

                var right = new Vector3(site.DirZ, 0f, -site.DirX) * site.Side;
                var yaw = Yaw(site.DirX, site.DirZ);
                var sideYaw = site.Side > 0f ? yaw : yaw * Quaternion.Euler(0f, 180f, 0f);
                var turned = sideYaw * Quaternion.Euler(0f, 90f, 0f);
                var p = site.Pos;
                var ground = new Vector3(0f, GroundY, 0f);

                switch (n.Type)
                {
                    case "sehir":
                        Place(peron, p + right * PeronOffset, sideYaw);
                        Place(garBuyuk, p + right * 18f + ground, turned);
                        Siding(site, 4.6f, 190f);
                        break;
                    case "istasyon":
                    case "depo":
                        Place(peron, p + right * PeronOffset, sideYaw);
                        Place(istasyonKucuk, p + right * 14f + ground, turned);
                        Siding(site, 4.6f, 170f);
                        break;
                    case "liman":
                        Place(peron, p + right * PeronOffset, sideYaw);
                        Place(istasyonKucuk, p + right * 14f + ground, turned);
                        Place(limanVinci, p + right * 34f + ground, Quaternion.identity);
                        Siding(site, 4.6f, 190f);
                        break;
                    case "maden":
                        Place(madenKulesi, p + right * 22f + ground, sideYaw);
                        Siding(site, 4.6f, 170f);
                        break;
                    case "doner":
                        Place(donerCukur, p + right * 26f, yaw);
                        Place(donerKopru, p + right * 26f, yaw * Quaternion.Euler(0f, 35f, 0f));
                        break;
                }
            }
        }

        private bool FindSite(int nodeId, float depth, out Site best)
        {
            best = default;
            best.Score = -1f;
            for (int e = 0; e < _map.Edges.Length; e++)
            {
                var edge = _map.Edges[e];
                if (edge.Kind == "eski" || (edge.A != nodeId && edge.B != nodeId)) continue;
                var line = _edgeLines[e];
                bool fromStart = edge.A == nodeId;
                for (float d = 110f; d <= 170f; d += 20f)
                {
                    if (d > line.Length * 0.45f) break;
                    float s = fromStart ? d : line.Length - d;
                    line.Sample(s, out float x, out float z, out float dx, out float dz);
                    for (int side = -1; side <= 1; side += 2)
                    {
                        float rx = dz * side, rz = -dx * side;
                        // binanin kapladigi alanda diger raylara en yakin mesafe (kendi rayimiz haric: 3 m'den uzak noktalar)
                        float clear = float.MaxValue;
                        for (float off = 8f; off <= depth + 8f; off += 6f)
                            for (float along = -30f; along <= 30f; along += 15f)
                            {
                                float qx = x + rx * off + dx * along, qz = z + rz * off + dz * along;
                                float rd = Lookup(_railDist, qx, qz);
                                if (rd < clear) clear = rd;
                            }
                        float score = clear - d * 0.02f;   // ayni bosluktaysa dugume yakin olani sec
                        if (TownSide(nodeId, x, z, rx, rz)) score += 15f;   // gar binasi sehre baksin
                        if (score > best.Score)
                        {
                            best = new Site
                            {
                                Pos = new Vector3(x, 0f, z), DirX = dx, DirZ = dz, Side = side,
                                Score = score, Edge = e, S = s, FromStart = fromStart
                            };
                        }
                    }
                }
            }
            return best.Score > 0f;
        }

        // Makas modeli (1:7, R = 190 m): 26,9 m sonunda ayrilan kol 1,91 m yanda ve 8,1 derece acida.
        private const float MakasLen = 26.87f, MakasLateral = 1.91f, MakasSlope = 0.1429f, SidingRamp = 40f;
        private float _sagSide;   // Makas_Sag modelinin hangi yana ayrildigi (+1 sag, -1 sol)
        private bool _makasBackward;   // model pivotundan geriye mi uzaniyor? (FBX yonu)

        // Istasyonda ana hattin karsi tarafina paralel yan hat: iki ucunda gercek makas modeli.
        private void Siding(Site site, float offset, float length)
        {
            if (makasSag == null || makasSol == null) return;
            var line = _edgeLines[site.Edge];
            float sa = Mathf.Max(site.S - length * 0.5f, JunctionArm + 10f);
            float sb = Mathf.Min(site.S + length * 0.5f, line.Length - JunctionArm - 10f);
            if (sb - sa < 2f * (MakasLen + SidingRamp) + 20f) return;

            float latSign = -site.Side;
            PlaceTurnout(line, sa, true, latSign);
            PlaceTurnout(line, sb, false, latSign);
            AddGap(site.Edge, sa, sa + MakasLen);
            AddGap(site.Edge, sb - MakasLen, sb);

            float a = sa + MakasLen, b = sb - MakasLen;
            BendRail(line, a, b, s => latSign * SidingLateral(Mathf.Min(s - a, b - s), offset), "Yan Hat", false);
        }

        // Makasin ayrilan kolundan (1,91 m, egim 1:7) yan hat mesafesine yumusak gecis.
        private static float SidingLateral(float d, float offset)
        {
            if (d >= SidingRamp) return offset;
            float t = Mathf.Max(0f, d) / SidingRamp, t2 = t * t, t3 = t2 * t;
            float h00 = 2 * t3 - 3 * t2 + 1, h10 = t3 - 2 * t2 + t, h01 = -2 * t3 + 3 * t2;
            return h00 * MakasLateral + h10 * MakasSlope * SidingRamp + h01 * offset;
        }

        private void PlaceTurnout(Polyline2D line, float s, bool forward, float latSign)
        {
            line.Sample(s, out float x, out float z, out float dx, out float dz);
            if (!forward) { dx = -dx; dz = -dz; }
            float side = forward ? latSign : -latSign;        // ters bakinca sag-sol yer degistirir
            // Model geriye dogru uzaniyorsa 180 derece cevir; o zaman sag-sol da yer degistirir.
            if (_makasBackward) { dx = -dx; dz = -dz; side = -side; }
            Place(side == _sagSide ? makasSag : makasSol, new Vector3(x, 0f, z), Yaw(dx, dz));
        }

        // Makas_Sag'in ayrilan kolunun yonunu modelden olc (FBX eksen ayarina bagli kalmamak icin).
        private float MeasureDivergeSide(GameObject model)
        {
            var mf = model.GetComponentInChildren<MeshFilter>();
            Matrix4x4 m = Matrix4x4.TRS(Vector3.zero, _fixRot, Vector3.one * _fixScale)
                        * model.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix;
            float sum = 0f; int n = 0;
            foreach (var v in mf.sharedMesh.vertices)
            {
                Vector3 p = m.MultiplyPoint3x4(v);
                if (Mathf.Abs(p.z) > 22f && p.y > -0.2f) { sum += p.x; n++; }
            }
            return n > 0 && sum < 0f ? -1f : 1f;
        }

        // Makas modeli pivotundan ileri mi geri mi uzaniyor? Koselerin "ileri" eksenindeki ortalamasina bak.
        private bool MeasureBackward(GameObject model)
        {
            var mf = model.GetComponentInChildren<MeshFilter>();
            Matrix4x4 m = Matrix4x4.TRS(Vector3.zero, _fixRot, Vector3.one * _fixScale)
                        * model.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix;
            float sum = 0f;
            var verts = mf.sharedMesh.vertices;
            foreach (var v in verts) sum += m.MultiplyPoint3x4(v).z;
            return verts.Length > 0 && sum / verts.Length < 0f;
        }

        private void NodeDirection(int nodeId, out float dx, out float dz)
        {
            for (int e = 0; e < _map.Edges.Length; e++)
            {
                var edge = _map.Edges[e];
                if (edge.Kind == "eski") continue;
                if (edge.A == nodeId) { _edgeLines[e].Sample(0f, out _, out _, out dx, out dz); return; }
                if (edge.B == nodeId) { _edgeLines[e].Sample(_edgeLines[e].Length, out _, out _, out dx, out dz); return; }
            }
            dx = 0f; dz = 1f;
        }

        // ------------------------------------------------------------ katener
        // (x, z) noktası 'self' dışındaki bir hatta r metreden yakın mı? (sadece harita kurulurken, bir kez)
        private bool NearOtherLine(int self, float x, float z, float r)
        {
            float r2 = r * r;
            for (int e = 0; e < _edgeLines.Length; e++)
            {
                if (e == self) continue;
                var line = _edgeLines[e];
                for (int i = 1; i < line.PointCount; i++)
                {
                    float ax = line.X(i - 1), az = line.Z(i - 1), bx = line.X(i), bz = line.Z(i);
                    float dx = bx - ax, dz = bz - az;
                    float len2 = dx * dx + dz * dz;
                    float u = len2 > 0f ? Mathf.Clamp01(((x - ax) * dx + (z - az) * dz) / len2) : 0f;
                    float px = ax + dx * u - x, pz = az + dz * u - z;
                    if (px * px + pz * pz < r2) return true;
                }
            }
            return false;
        }

        private void BuildCatenary()
        {
            Material wire = Mat(new Color(0.15f, 0.15f, 0.16f), 0.3f);
            for (int e = 0; e < _map.Edges.Length; e++)
            {
                if (!_map.Edges[e].Electric) continue;
                var line = _edgeLines[e];
                for (float s = 0f; s < line.Length; s += 60f)
                {
                    line.Sample(s, out float x, out float z, out float dx, out float dz);
                    if (NearOtherLine(e, x, z, 9f)) continue;      // makas / paralel hat: direk öbür rayın ortasına düşmesin
                    Place(katener, new Vector3(x, 0f, z), Yaw(dx, dz));
                }

                var go = Own(new GameObject("Katener Teli"));
                go.transform.SetParent(_root, false);
                var lr = go.AddComponent<LineRenderer>();
                int n = Mathf.Max(2, Mathf.CeilToInt(line.Length / 20f) + 1);
                lr.positionCount = n;
                for (int k = 0; k < n; k++)
                {
                    line.Sample(line.Length * k / (n - 1), out float x, out float z, out _, out _);
                    lr.SetPosition(k, new Vector3(x, 5.6f, z));
                }
                lr.widthMultiplier = 0.06f;
                lr.sharedMaterial = wire;
                lr.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        // ------------------------------------------------------------ agaclar
        // Ormanlar: dusuk frekansli gurultu "orman maskesi" olur; maske yuksekse agaclar sik,
        // dusukse ova (tek tuk agac). Binlerce agac, 800 m'lik karelerde tek mesh'te birlestirilir (hizli).
        private void BuildTrees()
        {
            if (_terrain == null || agacCam == null || agacYaprakli == null) return;
            _terrain.terrainData.treePrototypes = new TreePrototype[0];

            var rng = new System.Random(seed);
            var trees = new DynamicArray<TreeInstance>(forestTrees);
            for (int attempt = 0; attempt < forestTrees * 8 && trees.Count < forestTrees; attempt++)
            {
                float x = Mathf.Lerp(MinX + 200f, MaxX - 200f, (float)rng.NextDouble());
                float z = Mathf.Lerp(MinZ + 200f, MaxZ - 200f, (float)rng.NextDouble());

                // Orman maskesi: buyuk kumeler + kenarlarda girinti cikinti. Daglarin yamaclari da ormanlik.
                float forest = Mathf.PerlinNoise(x * 0.0011f + 300f, z * 0.0011f + 120f) * 0.75f
                             + Mathf.PerlinNoise(x * 0.006f + 50f, z * 0.006f + 80f) * 0.25f;
                float hh = Lookup(_hWorld, x, z);
                if (hh > 12f && hh < 85f) forest += 0.18f;
                float chance = forest > 0.5f ? 1f : forest > 0.45f ? 0.3f : 0.012f;      // orman, orman kenari, ova
                if (rng.NextDouble() > chance) continue;

                if (Lookup(_railDist, x, z) < 30f || Lookup(_riverDist, x, z) < 70f) continue;
                float h = Lookup(_hWorld, x, z);
                if (h < GroundY - 0.2f || h > 88f) continue;          // kar cizgisinin ustunde agac yok
                if (InTown(x, z, 1.15f) || InPort(x, z)) continue;

                int proto = h > 20f || rng.NextDouble() < 0.35 ? 0 : 1;   // yamaclarda cam, ovada yaprakli
                float scale = _fixScale * (1.0f + (float)rng.NextDouble() * 0.9f);
                trees.Add(new TreeInstance
                {
                    position = new Vector3((x - MinX) / (MaxX - MinX), 0f, (z - MinZ) / (MaxZ - MinZ)),
                    prototypeIndex = proto,
                    widthScale = scale,
                    heightScale = scale,
                    rotation = (float)rng.NextDouble() * Mathf.PI * 2f,
                    color = Color.white,
                    lightmapColor = Color.white,
                });
            }
            CombineTrees(trees);

            // Daglarda birkac kaya
            for (int i = 0; i < 120 && kaya != null; i++)
            {
                float x = Mathf.Lerp(MinX, MaxX, (float)rng.NextDouble());
                float z = Mathf.Lerp(MinZ, MaxZ, (float)rng.NextDouble());
                float h = Lookup(_hWorld, x, z);
                if (h < 15f || Lookup(_railDist, x, z) < 30f || InPort(x, z)) continue;
                float y = _terrain.SampleHeight(new Vector3(x, 0f, z)) + _terrain.transform.position.y;
                Place(kaya, new Vector3(x, y - 0.3f, z), Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f), 1f + (float)rng.NextDouble() * 1.5f);
            }
        }

        // Her 800 m'lik karedeki agaclari malzeme basina tek bir mesh'e birlestir.
        // 9000 ayri nesne yerine birkac yuz mesh cizilir; arazi agaci sisteminin isik sorunlari da olmaz.
        private void CombineTrees(DynamicArray<TreeInstance> trees)
        {
            var protos = new[] { agacCam, agacYaprakli };
            var parts = new DynamicArray<(Mesh mesh, int sub, Material mat, Matrix4x4 local)>[protos.Length];
            for (int p = 0; p < protos.Length; p++)
            {
                parts[p] = new DynamicArray<(Mesh, int, Material, Matrix4x4)>();
                Matrix4x4 rootInv = protos[p].transform.worldToLocalMatrix;
                foreach (var mf in protos[p].GetComponentsInChildren<MeshFilter>())
                {
                    var mr = mf.GetComponent<MeshRenderer>();
                    if (mr == null || mf.sharedMesh == null) continue;
                    Matrix4x4 local = rootInv * mf.transform.localToWorldMatrix;
                    var mats = mr.sharedMaterials;
                    for (int sub = 0; sub < mf.sharedMesh.subMeshCount; sub++)
                        parts[p].Add((mf.sharedMesh, sub, mats[Mathf.Min(sub, mats.Length - 1)], local));
                }
            }

            // Malzemeleri numarala (birkaç tane: doğrusal arama yeter)
            var materials = new DynamicArray<Material>(8);
            for (int p = 0; p < parts.Length; p++)
                foreach (var part in parts[p])
                    if (IndexOf(materials, part.mat) < 0) materials.Add(part.mat);

            // Grup tablosu: (kare sütunu, kare satırı, malzeme) -> tek sıra numarası. O(1) erişim.
            const float cell = 800f;
            int cx0 = Mathf.FloorToInt(MinX / cell), cz0 = Mathf.FloorToInt(MinZ / cell);
            int cols = Mathf.FloorToInt(MaxX / cell) - cx0 + 1, rows = Mathf.FloorToInt(MaxZ / cell) - cz0 + 1;
            var groups = new DynamicArray<CombineInstance>[cols * rows * materials.Count];
            foreach (var t in trees)
            {
                float x = MinX + t.position.x * (MaxX - MinX), z = MinZ + t.position.z * (MaxZ - MinZ);
                float y = _terrain.SampleHeight(new Vector3(x, 0f, z)) + _terrain.transform.position.y - 0.1f;
                var m = Matrix4x4.TRS(new Vector3(x, y, z),
                                      Quaternion.Euler(0f, t.rotation * Mathf.Rad2Deg, 0f) * _fixRot,
                                      Vector3.one * t.widthScale);
                int cx = Mathf.FloorToInt(x / cell) - cx0, cz = Mathf.FloorToInt(z / cell) - cz0;
                foreach (var part in parts[t.prototypeIndex])
                {
                    int key = (cz * cols + cx) * materials.Count + IndexOf(materials, part.mat);
                    if (groups[key] == null) groups[key] = new DynamicArray<CombineInstance>(64);
                    groups[key].Add(new CombineInstance { mesh = part.mesh, subMeshIndex = part.sub, transform = m * part.local });
                }
            }

            for (int g = 0; g < groups.Length; g++)
            {
                if (groups[g] == null) continue;                       // o karede ağaç yok
                var mesh = Own(new Mesh { indexFormat = IndexFormat.UInt32, name = "Agaclar" });
                mesh.CombineMeshes(groups[g].ToArray(), true, true);
                var go = Own(new GameObject("Agaclar"));
                go.transform.SetParent(_root, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = materials[g % materials.Count];
            }
        }

        private static int IndexOf(DynamicArray<Material> list, Material mat)
        {
            for (int i = 0; i < list.Count; i++) if (list[i] == mat) return i;
            return -1;
        }

        // ------------------------------------------------------------ sehirler ve koyler
        // Gercek kasabalar gibi: istasyon kasabanin KENARINDA, kasaba rayin bir yaninda (bos ve kuru olan yanda).
        // Sehirlerde sokak izgarasi ve gercek yollar; merkezde yuksek ofisler, disa dogru apartman,
        // dukkan ve bahceli evler; sinir duz bir daire degil, gurultuyle dalgali. Koyler bir ana yol boyunca dizilir.
        private struct Town
        {
            public float X, Z, R;        // merkez ve yaricap
            public float AxX, AxZ;       // sokak izgarasinin yonu (istasyon ekseni)
            public float NodeX, NodeZ;   // istasyonun yeri
            public bool City;
            public int Node;
        }

        private readonly DynamicArray<Town> _towns = new DynamicArray<Town>();
        private float[] _coastRows;

        private void PlanTowns()
        {
            _towns.Clear();
            _coastRows = CoastPerRow();
            foreach (var n in _map.Nodes)
            {
                bool city = n.Type == "sehir" || n.Type == "liman";
                bool village = n.Type == "istasyon" || n.Type == "maden" || n.Type == "depo";
                if (!city && !village) continue;
                float r = n.Type == "sehir" ? 470f : n.Type == "liman" ? 300f : 150f;
                NodeDirection(n.Id, out float ax, out float az);

                // Aday merkezler: rayin iki yaninda ve capraz yonlerde; en bos ve kuru olani sec.
                float bestScore = -1f, bx = n.X, bz = n.Z;
                for (int k = 0; k < 6; k++)
                {
                    float ang = (k < 2 ? 90f : k < 4 ? 60f : 120f) * (k % 2 == 0 ? 1f : -1f) * Mathf.Deg2Rad;
                    float dx = ax * Mathf.Cos(ang) - az * Mathf.Sin(ang), dz = ax * Mathf.Sin(ang) + az * Mathf.Cos(ang);
                    float dist = r * 0.62f + (city ? 70f : 45f);
                    float cx = n.X + dx * dist, cz = n.Z + dz * dist;
                    float score = TownClearance(cx, cz, r);
                    if (score > bestScore) { bestScore = score; bx = cx; bz = cz; }
                }
                _towns.Add(new Town { X = bx, Z = bz, R = r, AxX = ax, AxZ = az, NodeX = n.X, NodeZ = n.Z, City = city, Node = n.Id });
            }
        }

        // Kasaba alaninin ne kadari bos (ray yok, su yok, harita icinde)? 0..1
        private float TownClearance(float cx, float cz, float r)
        {
            int ok = 0, all = 0;
            for (int i = -4; i <= 4; i++)
                for (int j = -4; j <= 4; j++)
                {
                    float x = cx + i * r / 4f, z = cz + j * r / 4f;
                    if ((x - cx) * (x - cx) + (z - cz) * (z - cz) > r * r) continue;
                    all++;
                    if (x < MinX + 100f || x > MaxX - 100f || z < MinZ + 100f || z > MaxZ - 100f) continue;
                    if (Lookup(_railDist, x, z) < 35f || IsWet(x, z) || MountainMass(x, z) > 6f) continue;
                    ok++;
                }
            return all == 0 ? 0f : ok / (float)all;
        }

        // Zirvelerin o noktadaki etkisi (dag kutlesi yuksekligi, m). Kasabalar daga kurulmasin.
        private float MountainMass(float x, float z)
        {
            float[] peaks = _map.Peaks;
            float twoSig2 = 2f * 230f * 230f, mass = 0f;
            for (int p = 0; p + 2 < peaks.Length; p += 3)
            {
                float dx = x - peaks[p], dz = z - peaks[p + 1];
                mass = Mathf.Max(mass, peaks[p + 2] * 8f * Mathf.Exp(-(dx * dx + dz * dz) / twoSig2));
            }
            return mass;
        }

        private bool IsWet(float x, float z)
        {
            if (Lookup(_riverDist, x, z) < 75f) return true;
            foreach (var lake in _map.Lakes)
            {
                float ex = (x - lake.X) / lake.RadiusX, ez = (z - lake.Z) / lake.RadiusZ;
                if (ex * ex + ez * ez < 1.6f) return true;
            }
            int row = Mathf.Clamp(Mathf.RoundToInt((z - MinZ) / _cellZ), 0, Res - 1);
            return x > _coastRows[row] - 120f;
        }

        // Kasabanin dalgali siniri: yone gore %80-%105 arasi.
        private static float EdgeRadius(Town t, float x, float z)
        {
            float a = Mathf.Atan2(z - t.Z, x - t.X);
            float wob = Mathf.PerlinNoise(Mathf.Cos(a) * 1.3f + t.Node * 7.1f, Mathf.Sin(a) * 1.3f + t.Node * 3.3f);
            return t.R * (0.8f + 0.25f * wob);
        }

        private bool TownSide(int node, float x, float z, float rx, float rz)
        {
            foreach (var t in _towns)
                if (t.Node == node) return (t.X - x) * rx + (t.Z - z) * rz > 0f;
            return false;
        }

        private bool InTown(float x, float z, float scale)
        {
            foreach (var t in _towns)
            {
                float r = t.R * scale;
                if ((t.X - x) * (t.X - x) + (t.Z - z) * (t.Z - z) < r * r) return true;
            }
            return false;
        }

        // 1 = dogal arazi, 0 = tamamen duz (kasabanin ici)
        private float TownFlatten(float x, float z)
        {
            float f = 1f;
            foreach (var t in _towns)
            {
                float d = Mathf.Sqrt((t.X - x) * (t.X - x) + (t.Z - z) * (t.Z - z));
                f = Mathf.Min(f, Smooth01((d - t.R) / 250f));
            }
            return f;
        }

        private float GroundAt(float x, float z) =>
            _terrain != null ? _terrain.SampleHeight(new Vector3(x, 0f, z)) + _terrain.transform.position.y : GroundY;

        private bool Buildable(float x, float z, float railClear) =>
            Lookup(_railDist, x, z) > railClear && !IsWet(x, z) && Lookup(_hWorld, x, z) > GroundY - 0.3f;

        private void BuildTowns()
        {
            var rng = new System.Random(seed + 99);
            var roads = new DynamicArray<Vector3>();      // yol seritleri: her ikili (bas, son)
            var widths = new DynamicArray<float>();
            foreach (var t in _towns)
            {
                if (t.City) BuildCity(t, rng, roads, widths);
                else BuildVillage(t, rng, roads, widths);
            }
            BuildHighways(roads, widths);
            BuildPort(rng);
            BuildRoadMesh(roads, widths);
        }

        private void BuildCity(Town t, System.Random rng, DynamicArray<Vector3> roads, DynamicArray<float> widths)
        {
            const float block = 72f, street = 12f;
            var fwd = new Vector2(t.AxX, t.AxZ);
            var right = new Vector2(t.AxZ, -t.AxX);
            int steps = Mathf.CeilToInt(t.R / block) + 1;
            float yaw = Mathf.Atan2(t.AxX, t.AxZ) * Mathf.Rad2Deg;
            Vector2 c = new Vector2(t.X, t.Z);

            // Sokaklar: izgara cizgileri boyunca, kasabanin icinde kalan ve raydan/sudan gecmeyen parcalar.
            for (int i = -steps; i <= steps; i++)
                for (int j = -steps; j < steps; j++)
                {
                    StreetSegment(t, c + right * (i * block) + fwd * (j * block), c + right * (i * block) + fwd * ((j + 1) * block), roads, widths, 9f);
                    StreetSegment(t, c + fwd * (i * block) + right * (j * block), c + fwd * (i * block) + right * ((j + 1) * block), roads, widths, 9f);
                }
            // Istasyondan sehir merkezine ana cadde
            StreetSegment(t, new Vector2(t.NodeX, t.NodeZ) + (c - new Vector2(t.NodeX, t.NodeZ)).normalized * 40f, c, roads, widths, 12f, true);

            // Binalar: her blokta 2x2 arsa, cadde kenarina bakar.
            float lot = (block - street) * 0.5f;
            for (int i = -steps; i < steps; i++)
                for (int j = -steps; j < steps; j++)
                {
                    if (rng.NextDouble() < 0.07) continue;                      // park / bos arsa
                    for (int a = 0; a < 2; a++)
                        for (int b = 0; b < 2; b++)
                        {
                            Vector2 p = c + right * (i * block + street * 0.5f + lot * (a + 0.5f))
                                          + fwd * (j * block + street * 0.5f + lot * (b + 0.5f));
                            float d = Vector2.Distance(p, c);
                            float edge = EdgeRadius(t, p.x, p.y);
                            if (d > edge) continue;
                            float tt = d / edge;                                // 0 merkez, 1 kenar
                            if (rng.NextDouble() > 1.1 - tt * 0.3) continue;    // kenara dogru biraz seyrelir
                            if (!Buildable(p.x, p.y, 24f)) continue;

                            GameObject prefab;
                            float tall = 1f;
                            if (tt < 0.3f) { prefab = rng.NextDouble() < 0.65 ? binaOfis : binaApartman; tall = 1.2f + (float)rng.NextDouble() * 0.8f; }
                            else if (tt < 0.65f) { prefab = rng.NextDouble() < 0.75 ? binaApartman : binaDukkan; tall = 0.9f + (float)rng.NextDouble() * 0.4f; }
                            else prefab = rng.NextDouble() < 0.3 ? binaDukkan : ev;
                            if (prefab == null) continue;

                            // Cepheyi en yakin caddeye cevir (arsanin kenarina gore 4 yonden biri).
                            float face = yaw + (a == 0 ? -90f : 90f) + (rng.NextDouble() < 0.5 ? 0f : (b == 0 ? 180f : 0f));
                            var go = Place(prefab, new Vector3(p.x, GroundAt(p.x, p.y), p.y), Quaternion.Euler(0f, face, 0f),
                                           prefab == ev ? 0.9f + (float)rng.NextDouble() * 0.2f : 1f);
                            if (go != null && tall != 1f) StretchUp(go, tall);
                        }
                }
        }

        private void BuildVillage(Town t, System.Random rng, DynamicArray<Vector3> roads, DynamicArray<float> widths)
        {
            // Ana yol: istasyondan kasaba merkezinden gecip karsi tarafa; evler iki yanina dizilir.
            var node = new Vector2(t.NodeX, t.NodeZ);
            var c = new Vector2(t.X, t.Z);
            var dir = (c - node).normalized;
            var side = new Vector2(dir.y, -dir.x);
            float bend = ((float)rng.NextDouble() - 0.5f) * 0.6f;              // yol hafif kivrilsin
            Vector2 prev = node + dir * 35f;
            float len = Vector2.Distance(node, c) + t.R * 0.9f;
            for (float s = 35f; s < len; s += 22f)
            {
                float k = s / len;
                Vector2 p = node + dir * s + side * (Mathf.Sin(k * Mathf.PI) * bend * t.R * 0.5f);
                StreetSegment(t, prev, p, roads, widths, 6f, true);
                Vector2 tangent = (p - prev).normalized, n2 = new Vector2(tangent.y, -tangent.x);
                prev = p;
                if (s < 70f) continue;
                for (int sgn = -1; sgn <= 1; sgn += 2)
                {
                    if (rng.NextDouble() < 0.3) continue;
                    Vector2 h = p + n2 * sgn * (14f + (float)rng.NextDouble() * 6f) + tangent * ((float)rng.NextDouble() - 0.5f) * 8f;
                    if (!Buildable(h.x, h.y, 22f)) continue;
                    float face = Mathf.Atan2(-n2.x * sgn, -n2.y * sgn) * Mathf.Rad2Deg;   // yola bakar
                    Place(rng.NextDouble() < 0.85 ? ev : binaDukkan, new Vector3(h.x, GroundAt(h.x, h.y), h.y),
                          Quaternion.Euler(0f, face, 0f), 0.85f + (float)rng.NextDouble() * 0.3f);
                }
            }
        }

        // Iki nokta arasina yol koy: ikisi de kasabanin icinde, aradan ray ya da su gecmiyorsa.
        private void StreetSegment(Town t, Vector2 a, Vector2 b, DynamicArray<Vector3> roads, DynamicArray<float> widths, float width, bool force = false)
        {
            if (!force && (Vector2.Distance(a, new Vector2(t.X, t.Z)) > EdgeRadius(t, a.x, a.y) * 0.92f ||
                           Vector2.Distance(b, new Vector2(t.X, t.Z)) > EdgeRadius(t, b.x, b.y) * 0.92f)) return;
            for (int k = 0; k <= 4; k++)
            {
                var m = Vector2.Lerp(a, b, k / 4f);
                if (Lookup(_railDist, m.x, m.y) < (force ? 6f : 12f) || IsWet(m.x, m.y)) return;
            }
            roads.Add(new Vector3(a.x, GroundAt(a.x, a.y) + 0.3f, a.y));   // arazinin uzak mesafe basitlestirmesi yolu yutmasin
            roads.Add(new Vector3(b.x, GroundAt(b.x, b.y) + 0.3f, b.y));
            widths.Add(width);
        }

        // ------------------------------------------------------------ kara yollari
        // Kasabalar arasi yollar: once her kasabayi en az bir komsuya baglayan agac (Prim MST), sonra
        // sehirlerden en yakin ikinci kasabaya ek yol. Guzergah A* ile bulunur: maliyet egim, dag ve
        // su ile artar; yol boylece vadilerden kivrilarak gecer. A*'in oncelik kuyrugu bizim MinHeap'imiz.
        private void BuildHighways(DynamicArray<Vector3> roads, DynamicArray<float> widths)
        {
            int n = _towns.Count;
            if (n < 2) return;
            var pairs = new DynamicArray<Vector2Int>();
            var inTree = new bool[n];
            var best = new float[n];
            var from = new int[n];
            for (int i = 0; i < n; i++) { best[i] = float.MaxValue; from[i] = -1; }
            best[0] = 0f;
            for (int k = 0; k < n; k++)                      // Prim: O(n^2), n kucuk
            {
                int u = -1;
                for (int i = 0; i < n; i++) if (!inTree[i] && (u < 0 || best[i] < best[u])) u = i;
                inTree[u] = true;
                if (from[u] >= 0) pairs.Add(new Vector2Int(from[u], u));
                for (int v = 0; v < n; v++)
                {
                    if (inTree[v]) continue;
                    float d = TownDistance(u, v);
                    if (d < best[v]) { best[v] = d; from[v] = u; }
                }
            }
            for (int i = 0; i < n; i++)                      // sehirlere ek baglanti
            {
                if (!_towns[i].City) continue;
                int second = -1, first = -1;
                for (int j = 0; j < n; j++)
                {
                    if (j == i) continue;
                    if (first < 0 || TownDistance(i, j) < TownDistance(i, first)) { second = first; first = j; }
                    else if (second < 0 || TownDistance(i, j) < TownDistance(i, second)) second = j;
                }
                if (second >= 0 && !HasPair(pairs, i, second)) pairs.Add(new Vector2Int(i, second));
            }

            var heap = new MinHeap(Res * Res);
            var cost = new float[Res * Res];
            var prev = new int[Res * Res];
            var path = new DynamicArray<Vector2>();
            foreach (var pr in pairs)
            {
                var a = _towns[pr.x]; var b = _towns[pr.y];
                if (!RoadPath(new Vector2(a.X, a.Z), new Vector2(b.X, b.Z), heap, cost, prev, path)) continue;
                for (int i = 0; i + 1 < path.Count; i++)
                {
                    Vector2 p0 = path[i], p1 = path[i + 1];
                    roads.Add(new Vector3(p0.x, RoadY(p0), p0.y));
                    roads.Add(new Vector3(p1.x, RoadY(p1), p1.y));
                    widths.Add(8f);
                }
            }
        }

        private float TownDistance(int i, int j) =>
            Vector2.Distance(new Vector2(_towns[i].X, _towns[i].Z), new Vector2(_towns[j].X, _towns[j].Z));

        private static bool HasPair(DynamicArray<Vector2Int> pairs, int a, int b)
        {
            foreach (var p in pairs) if ((p.x == a && p.y == b) || (p.x == b && p.y == a)) return true;
            return false;
        }

        // Yol yuksekligi: arazi ustu; su ustunde kopru (su seviyesinin 3 m ustu).
        private float RoadY(Vector2 p)
        {
            float g = GroundAt(p.x, p.y);
            return g < WaterY + 0.5f ? WaterY + 3f : g + 0.3f;
        }

        // A*: arazi izgarasinda (513 x 513, ~20 m) en ucuz yol. Sonuc yumusatilmis noktalar.
        private bool RoadPath(Vector2 start, Vector2 goal, MinHeap heap, float[] cost, int[] prev, DynamicArray<Vector2> path)
        {
            path.Clear();
            int Cell(Vector2 p) => Mathf.Clamp(Mathf.RoundToInt((p.y - MinZ) / _cellZ), 1, Res - 2) * Res
                                 + Mathf.Clamp(Mathf.RoundToInt((p.x - MinX) / _cellX), 1, Res - 2);
            int s = Cell(start), g = Cell(goal);
            int gi = g % Res, gj = g / Res;
            for (int i = 0; i < cost.Length; i++) { cost[i] = float.MaxValue; prev[i] = -1; }
            heap.Clear();
            cost[s] = 0f;
            heap.Push(s, 0f);
            int[] di = { 1, -1, 0, 0, 1, 1, -1, -1 }, dj = { 0, 0, 1, -1, 1, -1, 1, -1 };
            bool found = false;
            while (heap.TryPop(out int c, out _))
            {
                if (c == g) { found = true; break; }
                int ci = c % Res, cj = c / Res;
                float ch = _hWorld[cj, ci];
                for (int k = 0; k < 8; k++)
                {
                    int ni = ci + di[k], nj = cj + dj[k];
                    if (ni < 1 || nj < 1 || ni >= Res - 1 || nj >= Res - 1) continue;
                    float x = MinX + ni * _cellX, z = MinZ + nj * _cellZ;
                    if (x > _coastRows[nj] - 60f) continue;                         // denize girme
                    float step = k < 4 ? _cellX : _cellX * 1.4142f;
                    float nh = _hWorld[nj, ni];
                    float slope = Mathf.Abs(nh - ch) / step;
                    float c2 = step * (1f + slope * 25f + slope * slope * 400f);  // dik yokus cok pahali
                    if (nh < WaterY + 0.5f) c2 *= 8f;                               // kopru pahali
                    if (_railDist[nj, ni] < 12f) c2 *= 3f;                          // ray gecidi az olsun
                    int nc = nj * Res + ni;
                    float total = cost[c] + c2;
                    if (total >= cost[nc]) continue;
                    cost[nc] = total;
                    prev[nc] = c;
                    float hx = (gi - ni) * _cellX, hz = (gj - nj) * _cellZ;
                    heap.Push(nc, total + 1.3f * Mathf.Sqrt(hx * hx + hz * hz));  // f = g + h (h biraz agir: daha hizli arama)
                }
            }
            if (!found) return false;

            var raw = new DynamicArray<Vector2>();
            for (int c = g; c >= 0; c = prev[c])
                raw.Add(new Vector2(MinX + (c % Res) * _cellX, MinZ + (c / Res) * _cellZ));
            raw.Reverse();
            // Seyrelt (her 3 hucreden biri) ve iki kez Chaikin ile yumusat.
            var pts = new DynamicArray<Vector2>();
            for (int i = 0; i < raw.Count; i += 3) pts.Add(raw[i]);
            if (pts[pts.Count - 1] != raw[raw.Count - 1]) pts.Add(raw[raw.Count - 1]);
            for (int it = 0; it < 2 && pts.Count > 2; it++)
            {
                var sm = new DynamicArray<Vector2>(pts.Count * 2 + 2);
                sm.Add(pts[0]);
                for (int i = 0; i + 1 < pts.Count; i++)
                {
                    sm.Add(Vector2.Lerp(pts[i], pts[i + 1], 0.25f));
                    sm.Add(Vector2.Lerp(pts[i], pts[i + 1], 0.75f));
                }
                sm.Add(pts[pts.Count - 1]);
                pts = sm;
            }
            path.AddRange(pts);
            return true;
        }

        // ------------------------------------------------------------ liman
        // Kiyiya beton saha, denize uzanan uc iskele, iskele kenarlarinda vinçler, sahada konteyner
        // yiginlari, arkada ambarlar ve iskelelere yanasmis gemiler.
        // Liman yerel koordinatlari: a = raya dik, denize dogru; b = raya paralel. Kokeni istasyondaki ray.
        private Vector3 _portO, _portA, _portB;
        private Quaternion _portRot;
        private float _portA0, _portA1, _portHalfB;
        private bool _hasPort;

        // Nokta liman sahasinin (iskeleler dahil) icinde mi? Agac ve bina koymamak icin.
        private bool InPort(float x, float z)
        {
            if (!_hasPort) return false;
            float dx = x - _portO.x, dz = z - _portO.z;
            float a = dx * _portA.x + dz * _portA.z, b = dx * _portB.x + dz * _portB.z;
            return a > _portA0 && a < _portA1 && b > -_portHalfB && b < _portHalfB;
        }

        private Vector3 PW(float a, float y, float b) => _portO + _portA * a + _portB * b + Vector3.up * y;

        private void BuildPort(System.Random rng)
        {
            MapNode port = null;
            foreach (var nd in _map.Nodes) if (nd.Type == "liman") port = nd;
            _hasPort = false;
            if (port == null || !TryGetSite(port.Id, out Site site)) return;

            // Saha, Liman istasyonundaki raya paralel kurulur: istasyonun yanindan kiyiya kadar uzanir,
            // iskeleler denize acilir. Tum parcalar bu yerel eksenlerde yerlestirilip dondurulur.
            var along = new Vector3(site.DirX, 0f, site.DirZ).normalized;
            var across = new Vector3(along.z, 0f, -along.x);                 // rayin sagi
            if (across.x < 0f) { across = -across; along = -along; }          // deniz dogu tarafta
            _portO = new Vector3(site.Pos.x, 0f, site.Pos.z);
            _portA = across;
            _portB = along;
            _portRot = Quaternion.LookRotation(along, Vector3.up);            // yerel x = across, z = along

            float coast = 600f;                                                // istasyondan kiyiya mesafe
            for (float d = 40f; d < 1500f; d += 5f)
            {
                var w = PW(d, 0f, 0f);
                if (Lookup(_hWorld, w.x, w.z) < WaterY) { coast = d; break; }
            }

            var concrete = Mat(new Color(0.62f, 0.61f, 0.58f), 0.1f);
            var dark = Mat(new Color(0.2f, 0.21f, 0.23f), 0.2f);
            var white = Mat(new Color(0.9f, 0.9f, 0.88f), 0.3f);
            var hullRed = Mat(new Color(0.45f, 0.12f, 0.1f), 0.3f);
            var roofBlue = Mat(new Color(0.25f, 0.35f, 0.5f), 0.2f);
            Color[] boxColors = { new Color(0.75f, 0.2f, 0.15f), new Color(0.15f, 0.35f, 0.65f), new Color(0.2f, 0.55f, 0.3f),
                                  new Color(0.85f, 0.6f, 0.15f), new Color(0.55f, 0.55f, 0.58f) };
            var boxMats = new Material[boxColors.Length];
            for (int i = 0; i < boxColors.Length; i++) boxMats[i] = Mat(boxColors[i], 0.25f);

            // 1) Beton saha: istasyon binasinin otesinden (45 m) kiyiya kadar, raya paralel 280 m
            float a0 = 45f, a1 = Mathf.Max(coast - 20f, a0 + 140f);
            float top = GroundY;                                               // cimen betondan cikmasin
            for (float a = a0 - 10f; a <= a1 + 10f; a += 5f)
                for (float b = -150f; b <= 150f; b += 5f)
                {
                    var w = PW(a, 0f, b);
                    top = Mathf.Max(top, GroundAt(w.x, w.z));
                }
            top = Mathf.Min(top + 0.3f, GroundY + 10f);                        // saha raydan uzak; havada da kalmasin
            _portA0 = a0 - 5f; _portA1 = a1 + 240f; _portHalfB = 150f; _hasPort = true;
            // Sahanin ustune dusen kasaba binalarini kaldir (ev ile ambar ic ice girmesin).
            for (int c = _root.childCount - 1; c >= 0; c--)
            {
                var t = _root.GetChild(c);
                if (InPort(t.position.x, t.position.z)) DestroyImmediate(t.gameObject);
            }
            PBox((a0 + a1) * 0.5f, top - 10f, 0f, new Vector3(a1 - a0, 20f, 280f), concrete);
            PBox(a1 + 30f, -1.4f, 0f, new Vector3(70f, 3.4f, 290f), concrete);  // rihtim

            // 2) Denize uzanan iki iskele + vinçler + bir gemi
            for (int k = 0; k <= 1; k++)
            {
                float pb = -60f + k * 120f;
                float pa0 = a1 + 60f, len = 150f;
                PBox(pa0 + len * 0.5f, -1.4f, pb, new Vector3(len, 3.4f, 34f), concrete);
                for (float a = pa0 + 40f; a < pa0 + len - 10f; a += 65f)
                    Place(limanVinci, PW(a, 0.3f, pb + 15f), _portRot * Quaternion.Euler(0f, 90f, 0f));
                if (k == 0)
                {
                    float sa = pa0 + 75f, sb = pb + 27f;
                    PBox(sa, -1f, sb, new Vector3(100f, 8f, 16f), hullRed);
                    PBox(sa, 3.1f, sb, new Vector3(97f, 0.4f, 14f), dark);               // guverte
                    PBox(sa - 40f, 7.5f, sb, new Vector3(10f, 9f, 13f), white);          // kopru ustu
                    for (int c = 0; c < 9; c++)
                        PBox(sa - 28f + c * 7f, 4.6f, sb, new Vector3(6.1f, 2.6f, 12f), boxMats[rng.Next(boxMats.Length)]);
                }
            }

            // 3) Konteyner yiginlari: ortada iki blok, aralarinda yol
            for (float a = a1 - 25f; a > a0 + 15f; a -= 8f)
                for (float b = -100f; b < 100f; b += 4.2f)
                {
                    if ((int)((b + 100f) / 30f) % 3 == 2) continue;
                    if (a < a0 + 150f && Mathf.Abs(b) > 90f) continue;              // ambarlarin yeri
                    var w = PW(a, 0f, b);
                    if (!PortFree(w.x, w.z)) continue;
                    int h = 1 + rng.Next(3);
                    for (int y = 0; y < h; y++)
                        PBox(a, top + 1.3f + y * 2.6f, b, new Vector3(6.1f, 2.6f, 2.45f), boxMats[rng.Next(boxMats.Length)]);
                }

            // 4) Ambarlar: sahanin iki yaninda, ikiser tane
            for (int side = -1; side <= 1; side += 2)
                for (int k = 0; k < 2; k++)
                {
                    float wa = a0 + 40f + k * 72f, wb = side * 112f;
                    if (wa + 32f > a1) continue;
                    PBox(wa, top + 5f, wb, new Vector3(60f, 10f, 34f), concrete);
                    PBox(wa, top + 10.4f, wb, new Vector3(62f, 0.8f, 36f), roofBlue);
                }
        }

        // Liman yerel koordinatlarinda kutu: (a, y, b) merkez, boyut yerel eksenlerde.
        private void PBox(float a, float y, float b, Vector3 size, Material mat)
        {
            Box(PW(a, y, b), size, mat);
            _root.GetChild(_root.childCount - 1).rotation = _portRot;
        }

        // Liman sahasinda konteyner konabilir mi: raydan uzak (saha zaten karada).
        private bool PortFree(float x, float z) => Lookup(_railDist, x, z) > 8f;

        private void Box(Vector3 center, Vector3 size, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(_root, false);
            go.transform.position = center;
            go.transform.localScale = size;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }

        // Butun yollar tek mesh: koyu asfalt seritleri.
        private void BuildRoadMesh(DynamicArray<Vector3> roads, DynamicArray<float> widths)
        {
            if (widths.Count == 0) return;
            var verts = new DynamicArray<Vector3>(widths.Count * 4);
            var tris = new DynamicArray<int>(widths.Count * 6);
            for (int i = 0; i < widths.Count; i++)
            {
                Vector3 a = roads[2 * i], b = roads[2 * i + 1];
                Vector3 d = b - a; d.y = 0f;
                if (d.sqrMagnitude < 0.01f) continue;
                Vector3 n = new Vector3(d.z, 0f, -d.x).normalized * (widths[i] * 0.5f);
                Vector3 ext = d.normalized * (widths[i] * 0.5f);         // kavsaklarda bosluk kalmasin
                int v = verts.Count;
                verts.Add(a - ext - n); verts.Add(a - ext + n); verts.Add(b + ext + n); verts.Add(b + ext - n);
                tris.Add(v); tris.Add(v + 2); tris.Add(v + 1); tris.Add(v); tris.Add(v + 3); tris.Add(v + 2);   // yukaridan bakinca saat yonu: on yuz
            }
            var mesh = Own(new Mesh { name = "Yollar", indexFormat = IndexFormat.UInt32 });
            mesh.vertices = verts.ToArray();
            mesh.triangles = tris.ToArray();
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            var go = Own(new GameObject("Yollar"));
            go.transform.SetParent(_root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var mat = Own(new Material(sh) { color = new Color(0.27f, 0.27f, 0.29f) });
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.15f);
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // Binayi sadece dunya yukari ekseninde uzat (model ekseni farkli olabilir).
        private void StretchUp(GameObject go, float factor)
        {
            Vector3 up = Quaternion.Inverse(go.transform.rotation) * Vector3.up;
            Vector3 s = go.transform.localScale;
            float ax = Mathf.Abs(up.x), ay = Mathf.Abs(up.y), az = Mathf.Abs(up.z);
            if (ax >= ay && ax >= az) s.x *= factor; else if (ay >= az) s.y *= factor; else s.z *= factor;
            go.transform.localScale = s;
        }

        private bool NearNode(float x, float z, float r)
        {
            foreach (var n in _map.Nodes)
                if ((n.X - x) * (n.X - x) + (n.Z - z) * (n.Z - z) < r * r) return true;
            return false;
        }
    }
}
