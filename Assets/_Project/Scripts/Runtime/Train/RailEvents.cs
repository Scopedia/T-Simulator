using TSim.Collections;
using TSim.Runtime.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TSim.Runtime.Train
{
    public enum RailEventKind { Respawn, Obstacle, ObstacleClear }

    /// <summary>Zamanlanmış demiryolu olayı: ne olacak, hangi düğümde, hangi olay tanımı / engel yuvası.</summary>
    public struct RailEvent
    {
        public RailEventKind Kind;
        public int Node;     // Respawn: dönülecek istasyon
        public int Def;      // Obstacle: events[] içindeki tanım
        public int Slot;     // ObstacleClear: kaldırılacak engelin yuvası
        public int Gen;      // ObstacleClear: yuvanın o anki kuşağı (yuva yeniden kullanıldıysa eski olay boşa düşer)
    }

    /// <summary>
    /// Demiryolu olayları. Olaylar EventScheduler'a (MinHeap) zamanıyla girer; her karede sadece en erkeni
    /// "zamanı geldi mi?" diye sorulur (O(1) bakış, çıkarma O(log n)).
    ///
    /// Raydan çıkma: tren kavşak virajına güvenli hızın üstünde girerse TrainController.Derailed olayı gelir:
    /// ceza kesilir, yüklü işler iptal olur, geri sarma geçmişi silinir (R ile kaçılmasın) ve 3 saniye sonra
    /// en yakın istasyona dönüş olayı planlanır.
    ///
    /// Hattaki engel (RailEventDefinition SO): ara ara trenin önündeki raya kaya düşer. Engeller ObjectPool'dan
    /// gelir (her seferinde Instantiate / Destroy yok). Tren her karede burnundan ileri Physics.RaycastNonAlloc
    /// atar (hazır RaycastHit dizisi, bellek ayırmaz). Yavaşsan durursun, hızlıysan çarpar ve raydan çıkarsın.
    /// Ekip engeli bir süre sonra kaldırır (ObstacleClear olayı) ve engel havuza geri döner.
    /// </summary>
    [RequireComponent(typeof(TrainController), typeof(TelegraphFeed))]
    public sealed class RailEvents : MonoBehaviour
    {
        [SerializeField, Min(0)] private int derailPenalty = 200;
        [SerializeField, Min(0.5f)] private float respawnDelay = 3f;
        [SerializeField] private RailEventDefinition[] events;

        private const int MaxObstacles = 4;
        private const float RetryDelay = 10f;          // uygun yer yoksa (virajda, duruyor) bu kadar sonra tekrar dene
        private const string StoppedText = "Stopped at the rock. Press F to break it, or wait for the crew.";
        private const string BrokeText = "You broke the rock, the line is clear!";
        private const string ClearText = "The line is clear again.";

        private TrainController _train;
        private TelegraphFeed _feed;
        private MarketController _market;
        private TimeCompass _rewind;
        private readonly EventScheduler<RailEvent> _events = new EventScheduler<RailEvent>(32);

        // Engeller: havuz + şu an rayda olanlar (yuva = dizideki yer)
        private ObjectPool<GameObject> _pool;
        private readonly GameObject[] _active = new GameObject[MaxObstacles];
        private readonly Collider[] _activeCollider = new Collider[MaxObstacles];
        private readonly int[] _activeDef = new int[MaxObstacles];
        private readonly bool[] _stoppedAt = new bool[MaxObstacles];
        private readonly int[] _gen = new int[MaxObstacles];
        private readonly int[] _blows = new int[MaxObstacles];        // F ile kaç kere vuruldu
        private int _atSlot = -1;                                     // bu karede önünde durduğumuz kaya
        private TrainAudio _audio;
        private readonly int[] _activeEdge = new int[MaxObstacles];   // engelin durduğu hat
        private readonly float[] _activeS = new float[MaxObstacles];  // hattın A ucundan uzaklığı (m)
        private readonly RaycastHit[] _hits = new RaycastHit[8];
        private Material _rockMaterial;
        private int _fine = -1;     // çarpmada olayın cezası; -1: viraj (derailPenalty)

        /// <summary>Şu an rayda kaç engel var.</summary>
        public int ActiveObstacles
        {
            get { int n = 0; for (int i = 0; i < MaxObstacles; i++) if (_active[i] != null) n++; return n; }
        }

        /// <summary>Havuz toplam kaç engel yarattı (Profiler / sunum için: tekrar tekrar yaratılmadığını gösterir).</summary>
        public int PoolCreated => _pool.CreatedCount;

        private void Awake()
        {
            _train = GetComponent<TrainController>();
            _feed = GetComponent<TelegraphFeed>();
            _market = GetComponent<MarketController>();
            _audio = GetComponent<TrainAudio>();
            _rewind = GetComponent<TimeCompass>();
            _train.Derailed += OnDerailed;

            _pool = new ObjectPool<GameObject>(CreateObstacle, g => g.SetActive(true), g => g.SetActive(false), MaxObstacles);
            _pool.Prewarm(2);                                   // ilk olayda takılma olmasın

            if (events == null) return;
            for (int i = 0; i < events.Length; i++)
                if (events[i] != null)
                    _events.Schedule(new RailEvent { Kind = RailEventKind.Obstacle, Def = i }, Time.time + events[i].FirstDelay);
        }

        private void OnDestroy()
        {
            if (_train != null) _train.Derailed -= OnDerailed;
        }

        private void Update()
        {
            if (GameSession.MenuOpen) return;
            while (_events.TryPopDue(Time.time, out RailEvent e)) Handle(e);
            CheckObstacleAhead();
            BreakRock();
        }

        // Kayanın önünde durduysak F ile kır: her basış bir vuruş, HitsToBreak vuruşta kaya kalkar.
        private void BreakRock()
        {
            if (_atSlot < 0) return;
            var kb = Keyboard.current;
            if (kb == null || !kb.fKey.wasPressedThisFrame) return;
            int slot = _atSlot;
            _blows[slot]++;
            if (_audio != null) _audio.PlayHit();
            if (_blows[slot] < events[_activeDef[slot]].HitsToBreak) return;
            ClearObstacle(slot, false);
            _feed.Post(BrokeText);
            _atSlot = -1;
        }

        /// <summary>Kayanın önünde mi duruyoruz; kaç vuruş yapıldı, kaç gerekiyor (HUD için).</summary>
        public bool TryRockBreak(out int blows, out int need)
        {
            blows = need = 0;
            if (_atSlot < 0 || _active[_atSlot] == null) return false;
            blows = _blows[_atSlot];
            need = events[_activeDef[_atSlot]].HitsToBreak;
            return true;
        }

        private void Handle(RailEvent e)
        {
            switch (e.Kind)
            {
                case RailEventKind.Respawn:
                    _train.Respawn(e.Node);
                    if (_rewind != null) _rewind.Clear();        // istasyondan önceki yere geri sarılmasın
                    _feed.Post("Back at " + _train.NodeName(e.Node) + ". Slow down before sharp switches!");
                    break;

                case RailEventKind.Obstacle:
                    if (!TrySpawnObstacle(e.Def))
                    {
                        _events.Schedule(e, Time.time + RetryDelay);   // şimdi olmadı, biraz sonra
                        break;
                    }
                    var def = events[e.Def];
                    _events.Schedule(e, Time.time + Random.Range(def.MinInterval, def.MaxInterval));   // sıradaki kaya
                    break;

                case RailEventKind.ObstacleClear:
                    if (_gen[e.Slot] == e.Gen) ClearObstacle(e.Slot, true);
                    break;
            }
        }

        // ------------------------------------------------------------ engel
        // Trenin üzerinde olduğu hatta, gidiş yönünde 'DistanceAhead' metre ileriye kaya koy.
        // Virajdaysak, geri gidiyorsak, duruyorsak ya da hat yeterince uzun değilse olmaz (false).
        private bool TrySpawnObstacle(int defIndex)
        {
            var f = _train.Follower;
            if (_train.IsDerailed || f.OnCurve || !f.NoseFirst || f.Speed < 3f) return false;
            int slot = FreeSlot();
            if (slot < 0) return false;

            var def = events[defIndex];
            var line = _train.Network.Line(f.Edge);
            float s = f.DistanceFromA + (f.PathTowardB ? def.DistanceAhead : -def.DistanceAhead);
            if (s < 20f || s > line.Length - 20f) return false;      // bu hatta yer yok

            line.Sample(s, out float x, out float z, out float dx, out float dz);
            var go = _pool.Get();
            go.transform.SetPositionAndRotation(new Vector3(x, 0.8f, z), Quaternion.LookRotation(new Vector3(dx, 0f, dz)));
            _active[slot] = go;
            _activeCollider[slot] = go.GetComponent<Collider>();
            _activeDef[slot] = defIndex;
            _stoppedAt[slot] = false;
            _gen[slot]++;
            _blows[slot] = 0;
            _activeEdge[slot] = f.Edge;
            _activeS[slot] = s;

            _feed.Post(def.Warning);
            return true;
        }

        private void ClearObstacle(int slot, bool announce)
        {
            if (_active[slot] == null) return;
            _pool.Release(_active[slot]);
            _active[slot] = null;
            _activeCollider[slot] = null;
            if (announce) _feed.Post(ClearText);
        }

        private int FreeSlot()
        {
            for (int i = 0; i < MaxObstacles; i++) if (_active[i] == null) return i;
            return -1;
        }

        // Her kare: burundan ileri ışın. Bellek ayırmaz (RaycastNonAlloc + hazır dizi).
        private void CheckObstacleAhead()
        {
            _atSlot = -1;
            if (_train.IsDerailed) return;
            var f = _train.Follower;
            bool any = false;
            for (int i = 0; i < MaxObstacles; i++)
            {
                if (_active[i] == null) continue;
                // Başka hatta geçtiysek (geri dönüp başka yoldan gittik) engel kalkar, sessizce havuza döner.
                if (!f.OnCurve && f.Edge != _activeEdge[i]) { ClearObstacle(i, false); continue; }
                any = true;
            }
            if (!any || !f.NoseFirst) return;

            Transform t = transform;
            Vector3 origin = t.position + Vector3.up * 1.2f;
            float reach = _train.LocoLength * 0.5f + 3f;               // burnun 3 m önü
            int n = Physics.RaycastNonAlloc(origin, t.forward, _hits, reach, ~0, QueryTriggerInteraction.Collide);
            for (int h = 0; h < n; h++)
            {
                int slot = SlotOf(_hits[h].collider);
                if (slot < 0) continue;
                var def = events[_activeDef[slot]];
                if (_train.Follower.SpeedKmh > def.SafeHitKmh)
                {
                    _fine = def.Penalty;
                    ClearObstacle(slot, false);
                    _train.Crash();                                   // OnDerailed'e (hız, -1) gelir
                }
                else
                {
                    _train.Follower.EmergencyStop();                 // yavaşsın: kayanın önünde dur
                    _atSlot = slot;
                    if (!_stoppedAt[slot])
                    {
                        // Engelin önünde durduk: ekip ClearTime saniyede yolu açar.
                        _stoppedAt[slot] = true;
                        _feed.Post(StoppedText);
                        _events.Schedule(new RailEvent { Kind = RailEventKind.ObstacleClear, Slot = slot, Gen = _gen[slot] }, Time.time + def.ClearTime);
                    }
                }
                return;
            }
        }

        /// <summary>
        /// Gittiğimiz yönde, bulunduğumuz hatta bir kaya var mı; varsa kaç metre ileride (HUD uyarısı için).
        /// </summary>
        public bool TryObstacleAhead(out float meters)
        {
            meters = 0f;
            var f = _train.Follower;
            if (f == null || f.OnCurve) return false;
            bool found = false;
            float best = float.MaxValue;
            for (int i = 0; i < MaxObstacles; i++)
            {
                if (_active[i] == null || _activeEdge[i] != f.Edge) continue;
                float d = f.PathTowardB ? _activeS[i] - f.DistanceFromA : f.DistanceFromA - _activeS[i];
                if (d > 0f && d < best) { best = d; found = true; }
            }
            if (found) meters = best;
            return found;
        }

        private int SlotOf(Collider c)
        {
            for (int i = 0; i < MaxObstacles; i++) if (_active[i] != null && _activeCollider[i] == c) return i;
            return -1;
        }

        // Havuzun "yeni yarat" fonksiyonu: sadece havuz boşsa çağrılır. Kaya yığını: büyük kutu + iki taş.
        private GameObject CreateObstacle()
        {
            if (_rockMaterial == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit");
                _rockMaterial = new Material(shader != null ? shader : Shader.Find("Standard")) { color = new Color(0.42f, 0.38f, 0.34f) };
            }
            var root = GameObject.CreatePrimitive(PrimitiveType.Cube);
            root.name = "Obstacle";
            root.transform.localScale = new Vector3(3.4f, 1.6f, 2.2f);
            root.GetComponent<Renderer>().sharedMaterial = _rockMaterial;
            AddRock(root.transform, new Vector3(0.35f, 0.55f, 0.1f), 0.7f);
            AddRock(root.transform, new Vector3(-0.3f, 0.45f, -0.2f), 0.55f);
            root.SetActive(false);
            return root;
        }

        private void AddRock(Transform parent, Vector3 localPos, float size)
        {
            var rock = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(rock.GetComponent<Collider>());
            rock.transform.SetParent(parent, false);
            rock.transform.localPosition = localPos;
            rock.transform.localScale = new Vector3(size * 0.6f, size * 1.2f, size * 0.9f);
            rock.GetComponent<Renderer>().sharedMaterial = _rockMaterial;
        }

        // ------------------------------------------------------------ raydan çıkma / çarpma
        // Olay geldiğinde bir kez çalışır (her karede değil): mesaj, ceza, iptal, dönüş planı.
        // safeKmh < 0: virajda değil, engele çarptı.
        private void OnDerailed(int speedKmh, int safeKmh)
        {
            int penalty = _fine >= 0 ? _fine : derailPenalty;
            _fine = -1;
            if (safeKmh < 0) _feed.Post("CRASHED into an obstacle at " + speedKmh + " km/h!");
            else _feed.Post("DERAILED! " + speedKmh + " km/h in a " + safeKmh + " km/h curve");
            if (_market != null)
            {
                int lost = _market.FailJobsOnTrain(penalty);
                _feed.Post("Fine " + penalty + (lost > 0 ? ", " + lost + " job(s) lost" : ""));
            }
            if (_rewind != null) _rewind.Clear();
            int station = _train.NearestStation();
            _events.Schedule(new RailEvent { Kind = RailEventKind.Respawn, Node = station }, Time.time + respawnDelay);
        }
    }
}
