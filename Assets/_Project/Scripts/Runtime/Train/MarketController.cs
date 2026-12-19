using TSim.Simulation;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TSim.Runtime.Train
{
    /// <summary>
    /// İş panosunun Unity katmanı (ince). Bütün hesap saf C#'ta: JobBoard (işler, sıralama, en iyi 5,
    /// otomatik yükleme), DeliveryLog (Insertion Sort), Leaderboard (Quick Sort), TrainChain (vagonlar).
    ///   J        : panoyu aç / kapat          Tab : sekme (İşler, En iyi 5, Teslimatlar, Skor tablosu)
    ///   1-6      : sütuna göre sırala          ↑ ↓ : satır seç          Enter : işi al
    ///   E        : alınan işin vagonlarını bu istasyonda bağla (TrainConsist üzerinden)
    ///   Q        : bu istasyona gelen işin vagonlarını teslim et (TrainConsist üzerinden)
    ///   L        : otomatik yükleme (açgözlü)  O   : vagonları otomatik diz (bağlı listede Merge Sort)
    /// </summary>
    [RequireComponent(typeof(TrainConsist))]
    public sealed class MarketController : MonoBehaviour
    {
        public enum Tab { Jobs, Top5, Deliveries, Leaderboard }

        [SerializeField] private CargoDefinition[] cargos;
        [SerializeField, Min(1)] private int jobsPerStation = 4;
        [SerializeField, Min(100)] private int leaderboardSize = 10000;
        [SerializeField] private string playerName = "You";

        private TrainController _train;
        private TrainConsist _consist;
        private JobBoard _board;
        private DeliveryLog _log;
        private Leaderboard _leaderboard;
        private CargoInfo[] _info;
        private readonly Job[] _top = new Job[5];
        private Job[] _picked;
        private int[] _route;
        private bool _ready;

        public bool Ready => _ready;
        public bool Open { get; private set; }
        public Tab CurrentTab { get; private set; }
        public int Selected { get; private set; }
        public int Money { get; private set; }
        public int PlayerRank { get; private set; }
        /// <summary>Panodaki içerik değişince artar: görünüm sadece o zaman yazıları yeniler.</summary>
        public int Version { get; private set; }

        public JobBoard Board => _board;
        public DeliveryLog Log => _log;
        public Leaderboard Scores => _leaderboard;
        public int TopCount { get; private set; }
        public Job Top(int i) => _top[i];
        public string CargoName(int c) => _info[c].Name;
        public string StationName(int node) => _train.NodeName(node);
        public string PlayerName => playerName;

        private void Awake()
        {
            _train = GetComponent<TrainController>();
            _consist = GetComponent<TrainConsist>();
        }

        private void Update()
        {
            if (!_ready)
            {
                if (!_consist.Ready) return;          // vagonlar ve dünya hazır olunca bir kez kur
                Init();
            }
            var kb = Keyboard.current;
            if (kb == null) return;

            if (kb.jKey.wasPressedThisFrame) { Open = !Open; Changed(); }
            if (kb.lKey.wasPressedThisFrame) AutoLoad();
            if (kb.oKey.wasPressedThisFrame) AutoArrange();
            if (!Open) return;

            if (kb.tabKey.wasPressedThisFrame) { CurrentTab = (Tab)(((int)CurrentTab + 1) % 4); Selected = 0; Changed(); }
            if (CurrentTab != Tab.Jobs) return;
            if (kb.digit1Key.wasPressedThisFrame) Sort(JobBoard.Column.Cargo);
            if (kb.digit2Key.wasPressedThisFrame) Sort(JobBoard.Column.From);
            if (kb.digit3Key.wasPressedThisFrame) Sort(JobBoard.Column.To);
            if (kb.digit4Key.wasPressedThisFrame) Sort(JobBoard.Column.Wagons);
            if (kb.digit5Key.wasPressedThisFrame) Sort(JobBoard.Column.Km);
            if (kb.digit6Key.wasPressedThisFrame) Sort(JobBoard.Column.Pay);
            if (kb.downArrowKey.wasPressedThisFrame && Selected < _board.Count - 1) { Selected++; Changed(); }
            if (kb.upArrowKey.wasPressedThisFrame && Selected > 0) { Selected--; Changed(); }
            if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame) TakeSelected();
        }

        // ------------------------------------------------------------ kurulum (bir kez)
        private void Init()
        {
            _ready = true;
            var map = _train.World.Map;
            int nodes = map.Nodes.Length;
            var types = new string[nodes];
            var names = new string[nodes];
            for (int i = 0; i < nodes; i++) { types[i] = map.Nodes[i].Type; names[i] = map.Nodes[i].Name; }

            // SO'lardan saf C# yük bilgisi (Simulation Unity'yi tanımaz).
            int n = cargos == null ? 0 : cargos.Length;
            _info = new CargoInfo[n];
            for (int c = 0; c < n; c++)
            {
                var d = cargos[c];
                _info[c] = new CargoInfo
                {
                    Name = d.DisplayName, WagonKind = _consist.KindOf(d.Wagon), TonsPerWagon = d.TonsPerWagon,
                    PayPerKm = d.PayPerKm, ProducedAt = d.ProducedAt, AcceptedAt = d.AcceptedAt,
                };
            }

            _board = new JobBoard(nodes * jobsPerStation);
            _board.Generate(new System.Random(42), types, names, _info, _train.Planner, jobsPerStation, _consist.MaxWagons);
            _log = new DeliveryLog(64);
            _leaderboard = new Leaderboard(leaderboardSize, 7);
            PlayerRank = _leaderboard.Update(0);
            TopCount = _board.TopByPay(_top.Length, _top);
            _picked = new Job[_board.Count];
            _route = new int[nodes];
            Changed();
        }

        private void Changed() => Version++;

        private void Sort(JobBoard.Column column)
        {
            _board.SortBy(column);
            Selected = 0;
            Changed();
        }

        // ------------------------------------------------------------ işler
        // Enter: seçili işi al; GPS yükün çıktığı istasyonu gösterir.
        private void TakeSelected()
        {
            if (_board.Count == 0) return;
            var job = _board[Selected];
            if (job.State != JobState.Open) { _consist.Tell("This job is already taken"); return; }
            int taken = 0;
            for (int i = 0; i < _board.Count; i++)
                if (_board[i].State == JobState.Taken || _board[i].State == JobState.Loaded) taken += _board[i].Wagons;
            if (taken + job.Wagons > _consist.MaxWagons) { _consist.Tell("Not enough room on the train"); return; }
            job.State = JobState.Taken;
            _train.SetDestination(job.From);
            _consist.Tell("Job taken: go to " + StationName(job.From) + " and press E");
            Refresh();
        }

        /// <summary>E'ye basıldı ve tren 'node' istasyonunda: buradan yüklenecek alınmış işler varsa bağla.</summary>
        public bool TryLoadJobs(int node)
        {
            if (!_ready) return false;
            int loaded = 0, lastTo = -1;
            for (int i = 0; i < _board.Count; i++)
            {
                var job = _board[i];
                if (job.State != JobState.Taken || job.From != node) continue;
                int kind = _info[job.Cargo].WagonKind;
                if (kind < 0) continue;
                int n = _consist.AttachJob(kind, job.Wagons, job.Id);
                if (n <= 0) continue;
                job.State = JobState.Loaded;
                loaded += n;
                lastTo = job.To;
            }
            if (loaded == 0) return false;
            _train.SetDestination(lastTo);
            _consist.Tell(loaded + " wagons loaded: deliver to " + StationName(lastTo));
            Refresh();
            return true;
        }

        /// <summary>Alınmış ama henüz yüklenmemiş bir iş var mı? Varsa yükleneceği istasyonun adı.</summary>
        public bool PendingLoad(out string station)
        {
            station = null;
            if (!_ready) return false;
            for (int i = 0; i < _board.Count; i++)
            {
                if (_board[i].State != JobState.Taken) continue;
                station = CargoName(_board[i].Cargo) + " loads at " + StationName(_board[i].From);
                return true;
            }
            return false;
        }

        /// <summary>Q'ya basıldı ve tren 'node' istasyonunda: buraya gelen yüklü işleri teslim et, parayı al.</summary>
        public bool TryDeliver(int node)
        {
            if (!_ready) return false;
            int pay = 0, wagons = 0;
            for (int i = 0; i < _board.Count; i++)
            {
                var job = _board[i];
                if (job.State != JobState.Loaded || job.To != node) continue;
                int n = _consist.DeliverJob(job.Id);
                if (n <= 0) continue;
                job.State = JobState.Done;
                pay += job.Pay;
                wagons += n;
                _log.Add(new DeliveryLog.Entry { Cargo = job.Cargo, From = job.From, To = job.To, Pay = job.Pay, Km = job.Km });
            }
            if (wagons == 0) return false;
            Money += pay;
            PlayerRank = _leaderboard.Update(_log.Total);
            _train.SetDestination(-1);
            _consist.Tell("Delivered " + wagons + " wagons: +" + pay);
            Refresh();
            return true;
        }

        // L: bu istasyondaki işlerden, trende kalan yere en kârlı (ton başına) olanları seç, al ve yükle.
        private void AutoLoad()
        {
            if (!_ready) return;
            if (!_consist.IsStopped) { _consist.Tell("Stop first (S to brake)"); return; }
            int node = _consist.StationHere();
            if (node < 0) { _consist.Tell("No station nearby"); return; }
            int n = _board.AutoLoad(node, _consist.FreeSlots, _picked);
            if (n == 0) { _consist.Tell("No jobs that fit here"); return; }
            for (int i = 0; i < n; i++) _picked[i].State = JobState.Taken;
            TryLoadJobs(node);
        }

        // O: her vagona varışına kalan km'yi yaz, sonra en uzak önde, en yakın arkada olacak şekilde diz.
        private void AutoArrange()
        {
            if (!_ready) return;
            if (!_consist.IsStopped) { _consist.Tell("Stop first (S to brake)"); return; }
            int from = _train.Follower.NodeAhead;
            for (var node = _consist.Chain.FirstWagon; node != null; node = node.Next)
            {
                var job = _board.ById(node.Value.JobId);
                node.Value.SortKey = job != null && _train.Planner.ShortestPath(from, job.To, _route, out _, out float m) ? m : 0f;
            }
            _consist.Tell(_consist.Chain.AutoArrange() ? "Wagons arranged: nearest destination at the back" : "Nothing to arrange");
        }

        private void Refresh()
        {
            TopCount = _board.TopByPay(_top.Length, _top);
            Changed();
        }
    }
}
