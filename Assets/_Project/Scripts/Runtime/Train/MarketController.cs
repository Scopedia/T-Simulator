using TSim.Runtime.Core;
using TSim.Simulation;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TSim.Runtime.Train
{
    /// <summary>
    /// İş panosunun Unity katmanı (ince). Bütün hesap saf C#'ta: MarketBoard (işler, sıralama, en iyi 5,
    /// otomatik yükleme), DeliveryLog (Insertion Sort), Leaderboard (Quick Sort), TrainChain (vagonlar).
    ///   E        : panoyu aç / kapat          Tab : sekme (İşler, En iyi 5, Teslimatlar, Skor tablosu)
    ///   1-6      : sütuna göre sırala          ↑ ↓ : satır seç          Enter : işi al
    ///   Vagonlar sadece işle gelir: tren bir istasyonda DURUNCA, oradan alınmış işin vagonları kendiliğinden
    ///   bağlanır, oraya gelen işin vagonları kendiliğinden teslim edilir (elle bağlama / bırakma yok).
    ///   L        : otomatik yükleme (açgözlü)  O   : vagonları otomatik diz (bağlı listede Merge Sort)
    /// </summary>
    [RequireComponent(typeof(TrainConsist))]
    public sealed class MarketController : MonoBehaviour
    {
        // Skor tablosu (10 000 sürücü, Hybrid Quick Sort) ayrı sekme değil: sıralaman para yazısının yanında görünür.
        public enum Tab { Jobs, Locos, Upgrades, Tracks, Top5, Deliveries }
        private const int TabCount = 6;

        [SerializeField] private CargoDefinition[] cargos;
        [SerializeField, Min(1)] private int jobsPerStation = 4;
        [SerializeField, Min(100)] private int leaderboardSize = 10000;
        [SerializeField] private string playerName = "You";
        [SerializeField] private LocomotiveDefinition[] locomotives;   // menüden gelinmediyse (editörde World'den Play)
        [SerializeField] private UpgradeDefinition[] upgrades;         // Upgrades sekmesi
        [SerializeField, Min(0)] private int demoMoney = 1000;           // F9: sunumda hızlı göstermek için
        [SerializeField, Min(0)] private int repairPricePerKm = 120;    // Tracks sekmesi: eski hattı onarma

        private TrainController _train;
        private TrainConsist _consist;
        private MarketBoard _board;
        private DeliveryLog _log;
        private Leaderboard _leaderboard;
        private CargoInfo[] _info;
        private readonly Job[] _top = new Job[5];
        private Job[] _picked;
        private int[] _route;
        private bool _ready;
        private bool[] _owned;                 // lokomotif satın alındı mı
        private int _baseCapacity;
        private int[] _levels;                 // geliştirme seviyeleri (0 = alınmadı)
        private bool[] _licensed;              // yük ruhsatı var mı (yük türüne göre)
        private int[] _licenseRows;            // Upgrades sekmesinde ruhsat satırları: hangi yük
        private bool _wasStopped;
        private PlatformQueue _platform;       // istasyonlarda alınmış işlerin sırası (önce alınan önce bağlanır)
        private TrackEditHistory _edits;       // ray onarımları: Ctrl+Z geri al, Ctrl+Y yeniden yap (Stack + Command)
        private int[] _oldEdges;               // haritadaki eski (paslı) hatlar

        public bool Ready => _ready;
        public bool Open { get; private set; }
        public Tab CurrentTab { get; private set; }
        public int Selected { get; private set; }
        public int Money { get; private set; }
        public int PlayerRank { get; private set; }
        /// <summary>Panodaki içerik değişince artar: görünüm sadece o zaman yazıları yeniler.</summary>
        public int Version { get; private set; }

        public MarketBoard Board => _board;
        public DeliveryLog Log => _log;
        public Leaderboard Scores => _leaderboard;
        public int TopCount { get; private set; }
        public Job Top(int i) => _top[i];
        public string CargoName(int c) => _info[c].Name;
        public string StationName(int node) => _train.NodeName(node);
        public string PlayerName => playerName;

        // Lokomotifler sekmesi
        private LocomotiveDefinition[] Locos => GameSession.Shop != null && GameSession.Shop.Length > 0 ? GameSession.Shop : locomotives;
        public int LocoCount => Locos == null ? 0 : Locos.Length;
        public LocomotiveDefinition Loco(int i) => Locos[i];
        public bool LocoOwned(int i) => _owned != null && _owned[i];
        public bool LocoInUse(int i) => Locos[i] == _train.Locomotive;

        // Upgrades sekmesi: önce geliştirmeler, sonra ruhsatı alınabilen yükler
        public int UpgradeCount => upgrades == null ? 0 : upgrades.Length;
        public UpgradeDefinition Upgrade(int i) => upgrades[i];
        public int UpgradeLevel(int i) => _levels == null ? 0 : _levels[i];
        public int LicenseCount => _licenseRows == null ? 0 : _licenseRows.Length;
        public int LicenseCargo(int row) => _licenseRows[row];
        public int LicensePrice(int row) => cargos[_licenseRows[row]].LicensePrice;
        public bool Licensed(int cargo) => _licensed == null || _licensed[cargo];
        public int ShopRows => UpgradeCount + LicenseCount;

        private void Awake()
        {
            _train = GetComponent<TrainController>();
            _consist = GetComponent<TrainConsist>();
        }

        // F9: sunum / demo tuşu. 5 dakikalık sunumda market, onarım ve lokomotif alma hemen gösterilebilsin.
        private void DemoMoney()
        {
            Money += demoMoney;
            _consist.Tell("Demo: +" + demoMoney + " money");
            Changed();
        }

        private void Update()
        {
            if (!_ready)
            {
                if (!_consist.Ready) return;          // vagonlar ve dünya hazır olunca bir kez kur
                Init();
            }
            var kb = Keyboard.current;
            if (kb == null || GameSession.MenuOpen) return;

            // Tren bir istasyonda durdu: alınmış işlerin vagonlarını otomatik bağla / teslim et (durduğu an, bir kez).
            bool stopped = _consist.IsStopped;
            if (stopped && !_wasStopped) AutoService();
            _wasStopped = stopped;

            if (kb.eKey.wasPressedThisFrame) { Open = !Open; Changed(); }
            bool ctrl = kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed;
            if (ctrl && kb.zKey.wasPressedThisFrame) UndoRepair();
            if (ctrl && kb.yKey.wasPressedThisFrame) RedoRepair();
            if (kb.f9Key.wasPressedThisFrame) DemoMoney();
            if (kb.lKey.wasPressedThisFrame) AutoLoad();
            if (kb.oKey.wasPressedThisFrame) AutoArrange();
            if (!Open) return;

            if (kb.tabKey.wasPressedThisFrame) { CurrentTab = (Tab)(((int)CurrentTab + 1) % TabCount); Selected = 0; Changed(); }
            if (CurrentTab == Tab.Locos || CurrentTab == Tab.Upgrades || CurrentTab == Tab.Tracks)
            {
                int rows = CurrentTab == Tab.Locos ? LocoCount : CurrentTab == Tab.Tracks ? TrackCount : ShopRows;
                if (kb.downArrowKey.wasPressedThisFrame && Selected < rows - 1) { Selected++; Changed(); }
                if (kb.upArrowKey.wasPressedThisFrame && Selected > 0) { Selected--; Changed(); }
                if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)
                {
                    if (CurrentTab == Tab.Locos) BuyOrUse(Selected);
                    else if (CurrentTab == Tab.Tracks) RepairTrack(Selected);
                    else BuyUpgrade(Selected);
                }
                return;
            }
            if (CurrentTab != Tab.Jobs) return;
            if (kb.digit1Key.wasPressedThisFrame) Sort(MarketBoard.Column.Cargo);
            if (kb.digit2Key.wasPressedThisFrame) Sort(MarketBoard.Column.From);
            if (kb.digit3Key.wasPressedThisFrame) Sort(MarketBoard.Column.To);
            if (kb.digit4Key.wasPressedThisFrame) Sort(MarketBoard.Column.Wagons);
            if (kb.digit5Key.wasPressedThisFrame) Sort(MarketBoard.Column.Km);
            if (kb.digit6Key.wasPressedThisFrame) Sort(MarketBoard.Column.Pay);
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

            _board = new MarketBoard(nodes * jobsPerStation);
            _board.Generate(new System.Random(42), types, names, _info, _train.Planner, jobsPerStation, _consist.MaxWagons);
            _log = new DeliveryLog(64);
            _leaderboard = new Leaderboard(leaderboardSize, 7);
            PlayerRank = _leaderboard.Update(0);
            TopCount = _board.TopByPay(_top.Length, _top);
            _picked = new Job[_board.Count];
            _route = new int[nodes];
            _levels = new int[UpgradeCount];
            _licensed = new bool[n];
            int lic = 0;
            for (int c = 0; c < n; c++) { _licensed[c] = cargos[c].LicensePrice == 0; if (!_licensed[c]) lic++; }
            _licenseRows = new int[lic];
            for (int c = 0, k = 0; c < n; c++) if (!_licensed[c]) _licenseRows[k++] = c;
            _baseCapacity = _consist.MaxWagons;
            _owned = new bool[LocoCount];
            for (int i = 0; i < _owned.Length; i++) _owned[i] = LocoInUse(i);   // başta sadece kullandığımız (buharlı)
            _platform = new PlatformQueue(nodes);
            _edits = new TrackEditHistory();
            var net = _train.Network;
            int old = 0;
            for (int e = 0; e < net.EdgeCount; e++) if (!net.Usable(e)) old++;
            _oldEdges = new int[old];
            for (int e = 0, k = 0; e < net.EdgeCount; e++) if (!net.Usable(e)) _oldEdges[k++] = e;
            Changed();
        }

        // ------------------------------------------------------------ ray onarımı (Tracks sekmesi)
        public int TrackCount => _oldEdges == null ? 0 : _oldEdges.Length;
        public int TrackEdge(int row) => _oldEdges[row];
        public string TrackName(int row)
        {
            var net = _train.Network;
            int e = _oldEdges[row];
            return StationName(net.A(e)) + " - " + StationName(net.B(e));
        }
        public float TrackKm(int row) => _train.Network.Line(_oldEdges[row]).Length / 1000f;
        public int TrackPrice(int row) => Mathf.RoundToInt(TrackKm(row) * repairPricePerKm);
        public bool TrackRepaired(int row) => _train.Network.Usable(_oldEdges[row]);
        public int UndoCount => _edits == null ? 0 : _edits.UndoCount;
        public int RedoCount => _edits == null ? 0 : _edits.RedoCount;

        private void RepairTrack(int row)
        {
            if (row < 0 || row >= TrackCount) return;
            if (TrackRepaired(row)) { _consist.Tell("Already repaired (Ctrl+Z to undo)"); return; }
            int price = TrackPrice(row);
            if (Money < price) { _consist.Tell("Not enough money: repair costs " + price); return; }
            Money -= price;
            _edits.Execute(new RepairTrackCommand(_train.Network, _oldEdges[row], price));
            _train.Replan();
            _consist.Tell("Line " + TrackName(row) + " repaired (-" + price + ")  ·  Ctrl+Z undo");
            Changed();
        }

        // Ctrl+Z: son onarımı geri al, parası iade. Üzerinde durduğumuz hat kapatılamaz.
        private void UndoRepair()
        {
            if (!_edits.Undo(out ITrackCommand cmd)) { _consist.Tell("Nothing to undo"); return; }
            if (cmd is RepairTrackCommand rc && rc.Edge == _train.Follower.Edge)
            {
                _edits.Redo(out _);
                _consist.Tell("Can't close the line the train is on");
                return;
            }
            Money += cmd.Cost;
            _train.Replan();
            _consist.Tell("Repair undone (+" + cmd.Cost + ")  ·  Ctrl+Y redo");
            Changed();
        }

        // Ctrl+Y: geri alınan onarımı yeniden yap (para yetmezse olmaz).
        private void RedoRepair()
        {
            if (!_edits.Redo(out ITrackCommand cmd)) { _consist.Tell("Nothing to redo"); return; }
            if (Money < cmd.Cost)
            {
                _edits.Undo(out _);
                _consist.Tell("Not enough money to redo (" + cmd.Cost + ")");
                return;
            }
            Money -= cmd.Cost;
            _train.Replan();
            _consist.Tell("Repair redone (-" + cmd.Cost + ")");
            Changed();
        }

        private void Changed() => Version++;

        /// <summary>Panoyu aç (oyun başında ilk iş için).</summary>
        public void OpenBoard()
        {
            if (Open) return;
            Open = true;
            CurrentTab = Tab.Jobs;
            Changed();
        }

        private void Sort(MarketBoard.Column column)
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
            if (!Licensed(job.Cargo)) { _consist.Tell("You need a " + CargoName(job.Cargo) + " license (Upgrades tab)"); return; }
            int taken = 0;
            for (int i = 0; i < _board.Count; i++)
                if (_board[i].State == JobState.Taken || _board[i].State == JobState.Loaded) taken += _board[i].Wagons;
            if (taken + job.Wagons > _consist.MaxWagons) { _consist.Tell("Not enough room on the train"); return; }
            job.State = JobState.Taken;
            _platform.Arrive(job.From, job.Id);              // istasyonun sırasına gir
            _train.SetDestination(job.From, true);
            _consist.Tell("Job taken: stop at " + StationName(job.From) + ", the wagons couple automatically");
            Refresh();
            AutoService();                                   // zaten oradaysak hemen yükle
        }

        // Duran trenin istasyonunda: önce teslim et, sonra buradan yüklenecek işleri bağla.
        private void AutoService()
        {
            if (!_ready || !_consist.IsStopped) return;
            int node = _consist.StationHere();
            if (node < 0) return;
            TryDeliver(node);
            TryLoadJobs(node);
        }

        // Station sahnesi için: perondaki sıra
        public int WaitingAt(int node) => _platform.Waiting(node);
        public bool TryNextAt(int node, out Job job)
        {
            job = _platform.TryPeekNext(node, out int id) ? FindJob(id) : null;
            return job != null && job.State == JobState.Taken;
        }

        private Job FindJob(int id)
        {
            for (int i = 0; i < _board.Count; i++) if (_board[i].Id == id) return _board[i];
            return null;
        }

        /// <summary>Tren 'node' istasyonunda durdu: buradan yüklenecek alınmış işler varsa bağla.</summary>
        public bool TryLoadJobs(int node)
        {
            if (!_ready) return false;
            int loaded = 0, lastTo = -1;
            // Peron sırası (PlatformQueue, FIFO): bu istasyonda önce alınan iş önce bağlanır.
            // Sığmayan iş sıranın sonuna geri girer; iptal olmuş iş sıradan düşer.
            int waiting = _platform.Waiting(node);
            for (int w = 0; w < waiting; w++)
            {
                if (!_platform.TryBoard(node, out int id)) break;
                var job = FindJob(id);
                if (job == null || job.State != JobState.Taken || job.From != node) continue;
                int kind = _info[job.Cargo].WagonKind;
                if (kind < 0) continue;
                int n = _consist.AttachJob(kind, job.Wagons, job.Id);
                if (n <= 0) { _platform.Arrive(node, id); continue; }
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

        /// <summary>Tren 'node' istasyonunda durdu: buraya gelen yüklü işleri teslim et, parayı al.</summary>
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
            int n = _board.AutoLoad(node, _consist.FreeSlots, _picked, _licensed);
            if (n == 0) { _consist.Tell("No jobs that fit here"); return; }
            for (int i = 0; i < n; i++) { _picked[i].State = JobState.Taken; _platform.Arrive(_picked[i].From, _picked[i].Id); }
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

        // Lokomotifler sekmesinde Enter: alınmadıysa satın al; alındıysa (ve tren bir istasyonda duruyorsa) ona geç.
        private void BuyOrUse(int i)
        {
            if (i < 0 || i >= LocoCount) return;
            var def = Locos[i];
            if (LocoInUse(i)) { _consist.Tell(def.DisplayName + " is already in use"); return; }
            if (!_owned[i])
            {
                if (Money < def.Price) { _consist.Tell("Not enough money: " + def.DisplayName + " costs " + def.Price); return; }
                Money -= def.Price;
                _owned[i] = true;
            }
            if (!_consist.IsStopped || _consist.StationHere() < 0)
                _consist.Tell(def.DisplayName + " is yours: stop at a station and press Enter to switch");
            else if (_train.SwapLocomotive(def))
                _consist.Tell(def.DisplayName + " coupled");
            else
                _consist.Tell("Stop on a straight track first");
            Changed();
        }

        /// <summary>
        /// Raydan çıkma: ceza kes (para eksiye düşmez), trendeki (alınmış / yüklenmiş) işler iptal, vagonları gider.
        /// İptal olan işler panoya geri döner. Kaç iş kaybedildiğini döndürür.
        /// </summary>
        public int FailJobsOnTrain(int penalty)
        {
            Money = Mathf.Max(0, Money - penalty);
            int lost = 0;
            for (int i = 0; i < _board.Count; i++)
            {
                var job = _board[i];
                if (job.State != JobState.Taken && job.State != JobState.Loaded) continue;
                if (job.State == JobState.Loaded) _consist.DeliverJob(job.Id);   // vagonlar trenden ayrılır
                job.State = JobState.Open;
                lost++;
            }
            _train.SetDestination(-1);
            Changed();
            return lost;
        }

        // ------------------------------------------------------------ fare (MarketView'dan)
        /// <summary>Sekmeye tıklandı.</summary>
        public void ClickTab(int tab)
        {
            if (tab < 0 || tab >= TabCount || (int)CurrentTab == tab) return;
            CurrentTab = (Tab)tab;
            Selected = 0;
            Changed();
        }

        /// <summary>Satıra tıklandı: seçili değilse seç; zaten seçiliyse Enter gibi (al / satın al).</summary>
        public void ClickRow(int index)
        {
            int rows = CurrentTab == Tab.Jobs ? _board.Count : CurrentTab == Tab.Locos ? LocoCount
                     : CurrentTab == Tab.Upgrades ? ShopRows : CurrentTab == Tab.Tracks ? TrackCount : 0;
            if (index < 0 || index >= rows) return;
            if (index != Selected) { Selected = index; Changed(); return; }
            if (CurrentTab == Tab.Jobs) TakeSelected();
            else if (CurrentTab == Tab.Locos) BuyOrUse(index);
            else if (CurrentTab == Tab.Tracks) RepairTrack(index);
            else BuyUpgrade(index);
        }

        // Upgrades sekmesinde Enter: geliştirmenin sonraki seviyesini ya da yük ruhsatını al.
        // Geliştirme trene istasyonda takılır (tren dururken); ruhsat her yerde alınır.
        private void BuyUpgrade(int row)
        {
            if (row < UpgradeCount)
            {
                var u = upgrades[row];
                int level = _levels[row];
                if (level >= u.Levels) { _consist.Tell(u.DisplayName + " is at max level"); return; }
                if (!_consist.IsStopped || _consist.StationHere() < 0 || !_train.CanRefit)
                { _consist.Tell("Upgrades are fitted at a station: stop first"); return; }
                int price = u.PriceFor(level);
                if (Money < price) { _consist.Tell("Not enough money: " + u.DisplayName + " costs " + price); return; }
                Money -= price;
                _levels[row] = level + 1;
                ApplyUpgrades();
                _consist.Tell(u.DisplayName + " level " + (level + 1));
            }
            else
            {
                int cargo = _licenseRows[row - UpgradeCount];
                if (_licensed[cargo]) { _consist.Tell("You already have this license"); return; }
                int price = cargos[cargo].LicensePrice;
                if (Money < price) { _consist.Tell("Not enough money: license costs " + price); return; }
                Money -= price;
                _licensed[cargo] = true;
                _consist.Tell(CargoName(cargo) + " license bought: these jobs are open now");
            }
            Changed();
        }

        // Bütün seviyelerden toplam etki: ivme / fren çarpanı, +km/s, +vagon.
        private void ApplyUpgrades()
        {
            float accel = 1f, brake = 1f, speed = 0f;
            int extra = 0;
            for (int i = 0; i < UpgradeCount; i++)
            {
                float total = upgrades[i].PerLevel * _levels[i];
                switch (upgrades[i].Kind)
                {
                    case UpgradeKind.Engine: accel += total; break;
                    case UpgradeKind.Brakes: brake += total; break;
                    case UpgradeKind.TopSpeed: speed += total; break;
                    case UpgradeKind.Capacity: extra += Mathf.RoundToInt(total); break;
                }
            }
            _train.SetUpgrades(accel, brake, speed);
            _consist.SetCapacity(_baseCapacity + extra);
        }

        private void Refresh()
        {
            TopCount = _board.TopByPay(_top.Length, _top);
            Changed();
        }
    }
}
