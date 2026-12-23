using TSim.Runtime.Train;
using TSim.Simulation;
using UnityEngine;
using UnityEngine.UI;

namespace TSim.Runtime.UI
{
    /// <summary>
    /// İş panosunun ekranı (E). Sekmeler ve satırlar fareyle de seçilir. Sadece çizer; bütün işi MarketController ve saf C# MarketBoard yapar.
    /// Zero GC: yazılar sadece pano değişince (MarketController.Version artınca) yenilenir; her karede
    /// string üretilmez. Satırların yazıları da o anda bir kez kurulur.
    /// </summary>
    public sealed class MarketView : MonoBehaviour
    {
        [SerializeField] private MarketController market;

        private const int Rows = 12;
        private static readonly string[] Headers = { "1 Cargo", "2 From", "3 To", "4 Wagons", "5 km", "6 Pay" };
        private static readonly float[] ColumnX = { 0f, 330f, 560f, 790f, 920f, 1040f };   // ilk sütun geniş: "[license]" sığsın
        private static readonly string[] TabNames = { "Jobs", "Locomotives", "Upgrades", "Tracks", "Top 5", "Deliveries" };
        private const float PanelW = 1300f, PanelH = 780f;
        private static readonly string[] StateNames = { "", "  [taken]", "  [loaded]", "  [done]" };

        private GameObject _panel;
        private Text _footer, _money;
        private Text[] _tabLabels;
        private Image[] _tabImages;
        private int _first;                 // Jobs listesi kaydırılınca ilk satırın numarası (fare tıklaması için)
        private int _shownRank = -1;
        private Text[] _headers;
        private Text[,] _cells;
        private RectTransform _highlight;
        private int _shownVersion = -1;
        private int _shownMoney = -1;

        private void Start()
        {
            if (market == null) market = FindAnyObjectByType<MarketController>();
            UiKit.EnsureEventSystem();      // fareyle seçim için
            Build();
        }

        private void Update()
        {
            if (market == null || !market.Ready) return;
            if (market.Money != _shownMoney || market.PlayerRank != _shownRank)
            {
                _shownMoney = market.Money;
                _shownRank = market.PlayerRank;
                _money.text = "Money: " + _shownMoney + "    Rank " + _shownRank + " / " + market.Scores.Count;   // sadece değişince
            }
            if (market.Version == _shownVersion) return;
            _shownVersion = market.Version;
            _panel.SetActive(market.Open);
            if (market.Open) Fill();
        }

        // ------------------------------------------------------------ içerik (pano değişince)
        private void Fill()
        {
            for (int i = 0; i < _tabImages.Length; i++)
            {
                bool on = i == (int)market.CurrentTab;
                _tabImages[i].color = on ? UiKit.Accent : new Color(0.16f, 0.2f, 0.28f, 1f);
            }
            _first = 0;
            switch (market.CurrentTab)
            {
                case MarketController.Tab.Jobs: FillJobs(); break;
                case MarketController.Tab.Top5: FillTop(); break;
                case MarketController.Tab.Deliveries: FillDeliveries(); break;
                case MarketController.Tab.Locos: FillLocos(); break;
                case MarketController.Tab.Tracks: FillTracks(); break;
                default: FillUpgrades(); break;
            }
        }

        private void FillJobs()
        {
            var board = market.Board;
            for (int c = 0; c < Headers.Length; c++)
                _headers[c].text = c == (int)board.SortedBy ? Headers[c] + " v" : Headers[c];
            int first = Mathf.Clamp(market.Selected - Rows / 2, 0, Mathf.Max(0, board.Count - Rows));
            _first = first;
            for (int r = 0; r < Rows; r++)
            {
                int i = first + r;
                if (i >= board.Count) { ClearRow(r); continue; }
                var job = board[i];
                string state = job.State == JobState.Open && !market.Licensed(job.Cargo) ? "  [license]" : StateNames[(int)job.State];
                SetRow(r, market.CargoName(job.Cargo) + state, market.StationName(job.From),
                       market.StationName(job.To), job.Wagons.ToString(), job.Km.ToString("0.0"), job.Pay.ToString());
            }
            int sel = market.Selected - first;
            _highlight.gameObject.SetActive(sel >= 0 && sel < Rows && board.Count > 0);
            _highlight.anchoredPosition = new Vector2(0f, RowY(sel) + 6f);
            _footer.text = "Up/Down select · Enter take · 1-6 sort (Merge Sort, stable) · L auto-load · O auto-arrange · E close";
        }

        private void FillTop()
        {
            SetHeaders("Cargo", "From", "To", "Wagons", "km", "Pay");
            for (int r = 0; r < Rows; r++)
            {
                if (r >= market.TopCount) { ClearRow(r); continue; }
                var job = market.Top(r);
                SetRow(r, market.CargoName(job.Cargo), market.StationName(job.From), market.StationName(job.To),
                       job.Wagons.ToString(), job.Km.ToString("0.0"), job.Pay.ToString());
            }
            _highlight.gameObject.SetActive(false);
            _footer.text = "Top 5 open jobs by pay: MinHeap partial sort, O(n log k)";
        }

        private void FillDeliveries()
        {
            SetHeaders("Cargo", "From", "To", "", "km", "Pay");
            var log = market.Log;
            for (int r = 0; r < Rows; r++)
            {
                if (r >= log.Count) { ClearRow(r); continue; }
                var e = log[r];
                SetRow(r, market.CargoName(e.Cargo), market.StationName(e.From), market.StationName(e.To), "",
                       e.Km.ToString("0.0"), e.Pay.ToString());
            }
            _highlight.gameObject.SetActive(false);
            _footer.text = "Delivery log, kept sorted by Insertion Sort (O(n) on nearly sorted data) · total " + log.Total;
        }

        private void FillLocos()
        {
            SetHeaders("Locomotive", "Max speed", "Price", "", "", "");
            for (int r = 0; r < Rows; r++)
            {
                if (r >= market.LocoCount) { ClearRow(r); continue; }
                var l = market.Loco(r);
                string state = market.LocoInUse(r) ? "in use" : market.LocoOwned(r) ? "owned" : "";
                SetRow(r, l.DisplayName, Mathf.RoundToInt(l.MaxSpeed * 3.6f) + " km/h", l.Price.ToString(), state, "", "");
            }
            int sel = market.Selected;
            _highlight.gameObject.SetActive(market.LocoCount > 0);
            _highlight.anchoredPosition = new Vector2(0f, RowY(sel) + 6f);
            _footer.text = "Up/Down select · Enter buy, then Enter again at a station to switch · steam has a tender (InsertAfter)";
        }

        private void FillTracks()
        {
            SetHeaders("Old line", "Length", "Repair price", "State", "", "");
            for (int r = 0; r < Rows; r++)
            {
                if (r >= market.TrackCount) { ClearRow(r); continue; }
                bool done = market.TrackRepaired(r);
                SetRow(r, market.TrackName(r), market.TrackKm(r).ToString("0.0") + " km", done ? "" : market.TrackPrice(r).ToString(),
                       done ? "repaired" : "rusty, closed", "", "");
            }
            _highlight.gameObject.SetActive(market.TrackCount > 0);
            _highlight.anchoredPosition = new Vector2(0f, RowY(market.Selected) + 6f);
            _footer.text = "Enter repair (opens a shortcut for GPS) · Ctrl+Z undo, Ctrl+Y redo (Stack + Command) · undo " + market.UndoCount + " / redo " + market.RedoCount;
        }

        private void FillUpgrades()
        {
            SetHeaders("Upgrade", "Level", "Next price", "Effect", "", "");
            for (int r = 0; r < Rows; r++)
            {
                if (r < market.UpgradeCount)
                {
                    var u = market.Upgrade(r);
                    int lv = market.UpgradeLevel(r);
                    SetRow(r, u.DisplayName, lv + " / " + u.Levels, lv >= u.Levels ? "max" : u.PriceFor(lv).ToString(), EffectText(u, lv), "", "");
                }
                else if (r < market.ShopRows)
                {
                    int row = r - market.UpgradeCount;
                    int cargo = market.LicenseCargo(row);
                    bool have = market.Licensed(cargo);
                    SetRow(r, "License: " + market.CargoName(cargo), have ? "owned" : "", have ? "" : market.LicensePrice(row).ToString(),
                           have ? "jobs open" : "unlocks jobs", "", "");
                }
                else ClearRow(r);
            }
            _highlight.gameObject.SetActive(market.ShopRows > 0);
            _highlight.anchoredPosition = new Vector2(0f, RowY(market.Selected) + 6f);
            _footer.text = "Up/Down select · Enter buy · upgrades are fitted at a station (stop first), licenses anywhere";
        }

        private static string EffectText(UpgradeDefinition u, int level)
        {
            float v = u.PerLevel * level;
            switch (u.Kind)
            {
                case UpgradeKind.Engine: return "acceleration +" + Mathf.RoundToInt(v * 100f) + "%";
                case UpgradeKind.Brakes: return "braking +" + Mathf.RoundToInt(v * 100f) + "%";
                case UpgradeKind.Capacity: return "+" + Mathf.RoundToInt(v) + " wagons";
                default: return "+" + Mathf.RoundToInt(v) + " km/h";
            }
        }

        private void SetHeaders(string a, string b, string c, string d, string e, string f)
        {
            _headers[0].text = a; _headers[1].text = b; _headers[2].text = c;
            _headers[3].text = d; _headers[4].text = e; _headers[5].text = f;
        }

        private void SetRow(int r, string a, string b, string c, string d, string e, string f)
        {
            _cells[r, 0].text = a; _cells[r, 1].text = b; _cells[r, 2].text = c;
            _cells[r, 3].text = d; _cells[r, 4].text = e; _cells[r, 5].text = f;
        }

        private void ClearRow(int r)
        {
            for (int c = 0; c < Headers.Length; c++) _cells[r, c].text = "";
        }

        // ------------------------------------------------------------ kurulum (bir kez)
        private static float RowY(int r) => -150f - r * 46f;

        private void Build()
        {
            var canvasGo = new GameObject("Market UI");
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            canvasGo.AddComponent<GraphicRaycaster>();       // fare tıklamaları
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            _money = Label(canvasGo.transform, font, new Vector2(1f, 1f), new Vector2(-30f, -70f), 28, TextAnchor.UpperRight, 600f);

            _panel = new GameObject("Panel");
            _panel.transform.SetParent(canvasGo.transform, false);
            var prt = _panel.AddComponent<RectTransform>();
            prt.anchorMin = prt.anchorMax = prt.pivot = new Vector2(0.5f, 0.5f);
            prt.sizeDelta = new Vector2(PanelW, PanelH);
            _panel.AddComponent<Image>().color = new Color(0.05f, 0.06f, 0.08f, 0.9f);

            // Sekmeler: tıklanabilir butonlar (Tab tuşu da çalışır)
            _tabLabels = new Text[TabNames.Length];
            _tabImages = new Image[TabNames.Length];
            for (int i = 0; i < TabNames.Length; i++)
            {
                int tab = i;
                var b = UiKit.Button(_panel.transform, Vector2.zero, new Vector2(200f, 56f), () => market.ClickTab(tab), out Text l);
                var brt = (RectTransform)b.transform;
                brt.anchorMin = brt.anchorMax = brt.pivot = new Vector2(0f, 1f);
                brt.anchoredPosition = new Vector2(20f + i * 210f, -20f);
                l.text = TabNames[i];
                l.fontSize = 26;
                _tabLabels[i] = l;
                _tabImages[i] = b.GetComponent<Image>();
            }

            // Satırlar: görünmez butonlar. Tıkla: seç; seçiliye tekrar tıkla: al / satın al.
            for (int r = 0; r < Rows; r++)
            {
                int row = r;
                var go = new GameObject("Satir");
                go.transform.SetParent(_panel.transform, false);
                var rrt = go.AddComponent<RectTransform>();
                rrt.anchorMin = rrt.anchorMax = rrt.pivot = new Vector2(0.5f, 1f);
                rrt.sizeDelta = new Vector2(PanelW - 40f, 44f);
                rrt.anchoredPosition = new Vector2(0f, RowY(r) + 6f);
                go.AddComponent<Image>().color = new Color(1f, 1f, 1f, 0f);
                var rb = go.AddComponent<Button>();
                var cb = rb.colors;
                cb.highlightedColor = new Color(1f, 1f, 1f, 0.08f);      // üstüne gelince hafif aydınlanır
                cb.normalColor = Color.white;
                rb.colors = cb;
                rb.onClick.AddListener(() => market.ClickRow(_first + row));
            }

            var hl = new GameObject("Selected");
            hl.transform.SetParent(_panel.transform, false);
            _highlight = hl.AddComponent<RectTransform>();
            _highlight.anchorMin = _highlight.anchorMax = _highlight.pivot = new Vector2(0.5f, 1f);
            _highlight.sizeDelta = new Vector2(PanelW - 40f, 44f);
            var hli = hl.AddComponent<Image>();
            hli.color = new Color(0.25f, 0.45f, 0.8f, 0.45f);
            hli.raycastTarget = false;

            _headers = new Text[Headers.Length];
            _cells = new Text[Rows, Headers.Length];
            for (int c = 0; c < Headers.Length; c++)
            {
                _headers[c] = Label(_panel.transform, font, new Vector2(0f, 1f), new Vector2(24f + ColumnX[c], -100f), 24, TextAnchor.UpperLeft, 260f);
                _headers[c].color = new Color(0.7f, 0.8f, 1f);
                for (int r = 0; r < Rows; r++)
                    _cells[r, c] = Label(_panel.transform, font, new Vector2(0f, 1f), new Vector2(24f + ColumnX[c], RowY(r)), 26, TextAnchor.UpperLeft, 260f);
            }
            _footer = Label(_panel.transform, font, new Vector2(0f, 0f), new Vector2(24f, 18f), 21, TextAnchor.LowerLeft, PanelW - 48f);
            _panel.SetActive(false);
        }

        private static Text Label(Transform parent, Font font, Vector2 anchor, Vector2 pos, int size, TextAnchor align, float width)
        {
            var go = new GameObject("Text");
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(width, size + 12f);
            var text = go.AddComponent<Text>();
            text.raycastTarget = false;     // yazı fare tıklamasını satıra bıraksın
            text.font = font;
            text.fontSize = size;
            text.alignment = align;
            text.color = Color.white;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            return text;
        }
    }
}
