using TSim.Runtime.Train;
using TSim.Simulation;
using UnityEngine;
using UnityEngine.UI;

namespace TSim.Runtime.UI
{
    /// <summary>
    /// İş panosunun ekranı (J). Sadece çizer; bütün işi MarketController ve saf C# JobBoard yapar.
    /// Zero GC: yazılar sadece pano değişince (MarketController.Version artınca) yenilenir; her karede
    /// string üretilmez. Satırların yazıları da o anda bir kez kurulur.
    /// </summary>
    public sealed class MarketView : MonoBehaviour
    {
        [SerializeField] private MarketController market;

        private const int Rows = 12;
        private static readonly string[] Headers = { "1 Cargo", "2 From", "3 To", "4 Wagons", "5 km", "6 Pay" };
        private static readonly float[] ColumnX = { 0f, 170f, 380f, 590f, 700f, 800f };
        private static readonly string[] TabNames = { "Jobs", "Top 5", "Deliveries", "Leaderboard" };
        private static readonly string[] StateNames = { "", "  [taken]", "  [loaded]", "  [done]" };

        private GameObject _panel;
        private Text _title, _footer, _money;
        private Text[] _headers;
        private Text[,] _cells;
        private RectTransform _highlight;
        private int _shownVersion = -1;
        private int _shownMoney = -1;

        private void Start()
        {
            if (market == null) market = FindAnyObjectByType<MarketController>();
            Build();
        }

        private void Update()
        {
            if (market == null || !market.Ready) return;
            if (market.Money != _shownMoney)
            {
                _shownMoney = market.Money;
                _money.text = "Money: " + _shownMoney;      // sadece para değişince
            }
            if (market.Version == _shownVersion) return;
            _shownVersion = market.Version;
            _panel.SetActive(market.Open);
            if (market.Open) Fill();
        }

        // ------------------------------------------------------------ içerik (pano değişince)
        private void Fill()
        {
            _title.text = "MARKET  -  " + TabLine();
            switch (market.CurrentTab)
            {
                case MarketController.Tab.Jobs: FillJobs(); break;
                case MarketController.Tab.Top5: FillTop(); break;
                case MarketController.Tab.Deliveries: FillDeliveries(); break;
                default: FillLeaderboard(); break;
            }
        }

        private string TabLine()
        {
            string s = "";
            for (int i = 0; i < TabNames.Length; i++)
                s += i == (int)market.CurrentTab ? "[" + TabNames[i] + "]  " : TabNames[i] + "  ";
            return s + "(Tab)";
        }

        private void FillJobs()
        {
            var board = market.Board;
            for (int c = 0; c < Headers.Length; c++)
                _headers[c].text = c == (int)board.SortedBy ? Headers[c] + " v" : Headers[c];
            int first = Mathf.Clamp(market.Selected - Rows / 2, 0, Mathf.Max(0, board.Count - Rows));
            for (int r = 0; r < Rows; r++)
            {
                int i = first + r;
                if (i >= board.Count) { ClearRow(r); continue; }
                var job = board[i];
                SetRow(r, market.CargoName(job.Cargo) + StateNames[(int)job.State], market.StationName(job.From),
                       market.StationName(job.To), job.Wagons.ToString(), job.Km.ToString("0.0"), job.Pay.ToString());
            }
            int sel = market.Selected - first;
            _highlight.gameObject.SetActive(sel >= 0 && sel < Rows && board.Count > 0);
            _highlight.anchoredPosition = new Vector2(0f, RowY(sel) + 4f);
            _footer.text = "Up/Down select · Enter take · 1-6 sort (Merge Sort, stable) · L auto-load · O auto-arrange · J close";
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

        private void FillLeaderboard()
        {
            SetHeaders("Rank", "Driver", "", "", "", "Score");
            var lb = market.Scores;
            for (int r = 0; r < Rows - 1; r++)
            {
                var e = lb[r];
                SetRow(r, (r + 1).ToString(), lb.NameOf(e, market.PlayerName), "", "", "", e.Score.ToString());
            }
            var me = lb[market.PlayerRank - 1];
            SetRow(Rows - 1, market.PlayerRank.ToString(), lb.NameOf(me, market.PlayerName), "", "", "", me.Score.ToString());
            _highlight.gameObject.SetActive(true);
            _highlight.anchoredPosition = new Vector2(0f, RowY(Rows - 1) + 4f);
            _footer.text = lb.Count + " drivers sorted with Hybrid Quick Sort in " + lb.LastSortMs.ToString("0.00") + " ms";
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
        private static float RowY(int r) => -110f - r * 34f;

        private void Build()
        {
            var canvasGo = new GameObject("Market UI");
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            _money = Label(canvasGo.transform, font, new Vector2(1f, 1f), new Vector2(-30f, -70f), 26, TextAnchor.UpperRight, 400f);

            _panel = new GameObject("Panel");
            _panel.transform.SetParent(canvasGo.transform, false);
            var prt = _panel.AddComponent<RectTransform>();
            prt.anchorMin = prt.anchorMax = prt.pivot = new Vector2(0.5f, 0.5f);
            prt.sizeDelta = new Vector2(1000f, 600f);
            _panel.AddComponent<Image>().color = new Color(0.05f, 0.06f, 0.08f, 0.88f);

            var hl = new GameObject("Selected");
            hl.transform.SetParent(_panel.transform, false);
            _highlight = hl.AddComponent<RectTransform>();
            _highlight.anchorMin = _highlight.anchorMax = _highlight.pivot = new Vector2(0.5f, 1f);
            _highlight.sizeDelta = new Vector2(960f, 32f);
            hl.AddComponent<Image>().color = new Color(0.25f, 0.45f, 0.8f, 0.45f);

            _title = Label(_panel.transform, font, new Vector2(0f, 1f), new Vector2(20f, -20f), 26, TextAnchor.UpperLeft, 960f);
            _headers = new Text[Headers.Length];
            _cells = new Text[Rows, Headers.Length];
            for (int c = 0; c < Headers.Length; c++)
            {
                _headers[c] = Label(_panel.transform, font, new Vector2(0f, 1f), new Vector2(20f + ColumnX[c], -70f), 20, TextAnchor.UpperLeft, 200f);
                _headers[c].color = new Color(0.7f, 0.8f, 1f);
                for (int r = 0; r < Rows; r++)
                    _cells[r, c] = Label(_panel.transform, font, new Vector2(0f, 1f), new Vector2(20f + ColumnX[c], RowY(r)), 20, TextAnchor.UpperLeft, 200f);
            }
            _footer = Label(_panel.transform, font, new Vector2(0f, 0f), new Vector2(20f, 16f), 17, TextAnchor.LowerLeft, 960f);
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
            text.font = font;
            text.fontSize = size;
            text.alignment = align;
            text.color = Color.white;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            return text;
        }
    }
}
