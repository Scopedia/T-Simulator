using System.Text;
using TSim.Runtime.Core;
using TSim.Runtime.Train;
using TSim.Simulation;
using UnityEngine;
using UnityEngine.UI;

namespace TSim.Runtime.UI
{
    /// <summary>
    /// Station sahnesinin tek nesnesi: istasyon tabelası. Peronda bekleyen iş sayısı ve sıradaki iş
    /// (PlatformQueue, FIFO), altında bu istasyondan alınabilecek işler. Yazılar sadece istasyon,
    /// pano içeriği (MarketController.Version) ya da dil değişince yeniden kurulur; Update bellek ayırmaz.
    /// </summary>
    public sealed class StationScreen : MonoBehaviour
    {
        private const int MaxLines = 5;

        private MarketController _market;
        private Canvas _canvas;
        private Text _title, _platform, _jobs, _hint;
        private int _shownNode = -2, _shownVersion = -1;
        private readonly StringBuilder _text = new StringBuilder(256);

        private void Start()
        {
            _market = FindAnyObjectByType<MarketController>();
            var root = UiKit.Canvas(transform, "Istasyon Tabelasi", 4);        // haritanın ve panonun altında kalsın
            _canvas = root.GetComponent<Canvas>();
            root.GetComponent<GraphicRaycaster>().enabled = false;             // sadece gösterir, fareyi tutmaz

            var panel = UiKit.Panel(root, "Panel", new Vector2(460f, 400f), UiKit.PanelColor);
            var rt = (RectTransform)panel.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1f, 0.5f);
            rt.anchoredPosition = new Vector2(-30f, 60f);

            _title = Line(panel.transform, 36, -16f, 50f, UiKit.Accent);
            _platform = Line(panel.transform, 24, -74f, 70f, Color.white);
            _jobs = Line(panel.transform, 22, -156f, 186f, new Color(1f, 1f, 1f, 0.85f));
            _hint = Line(panel.transform, 20, -352f, 34f, new Color(1f, 1f, 1f, 0.55f));
            _canvas.enabled = false;
            Loc.Changed += Invalidate;
        }

        private void OnDestroy() => Loc.Changed -= Invalidate;

        private void Invalidate() => _shownNode = -2;

        private static Text Line(Transform parent, int size, float y, float height, Color color)
        {
            var t = UiKit.TopLeftLabel(parent, size, new Vector2(24f, y), new Vector2(412f, height), color);
            t.alignment = TextAnchor.UpperLeft;
            return t;
        }

        private void Update()
        {
            int node = GameSession.CurrentStation;
            bool show = node >= 0 && _market != null && _market.Ready && !_market.Open && !GameSession.MenuOpen;
            if (_canvas.enabled != show) _canvas.enabled = show;
            if (!show || (node == _shownNode && _market.Version == _shownVersion)) return;
            _shownNode = node;
            _shownVersion = _market.Version;
            Fill(node);
        }

        private void Fill(int node)
        {
            _title.text = _market.StationName(node);

            _text.Clear();
            _text.Append(Loc.T(Txt.StationWaiting)).Append(_market.WaitingAt(node));
            if (_market.TryNextAt(node, out Job next))
            {
                _text.Append('\n').Append(Loc.T(Txt.StationNext));
                AppendJob(next);
            }
            _platform.text = _text.ToString();

            _text.Clear();
            _text.Append(Loc.T(Txt.StationJobs));
            var board = _market.Board;
            int lines = 0;
            for (int i = 0; i < board.Count && lines < MaxLines; i++)
            {
                var job = board[i];
                if (job.From != node || job.State != JobState.Open) continue;
                _text.Append("\n  ");
                AppendJob(job);
                _text.Append("  +").Append(job.Pay);
                lines++;
            }
            if (lines == 0) _text.Append("\n  ").Append(Loc.T(Txt.StationNone));
            _jobs.text = _text.ToString();
            _hint.text = Loc.T(Txt.StationHint);
        }

        private void AppendJob(Job job) =>
            _text.Append(_market.CargoName(job.Cargo)).Append(" > ").Append(_market.StationName(job.To))
                 .Append(" (").Append(job.Wagons).Append(')');
    }
}
