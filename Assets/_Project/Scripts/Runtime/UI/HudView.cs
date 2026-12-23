using TSim.Runtime.Train;
using TSim.Runtime.World;
using UnityEngine;
using UnityEngine.UI;

namespace TSim.Runtime.UI
{
    /// <summary>
    /// Ekran gostergesi (ETS2 gibi sag altta hiz). Kural "Zero-GC": her karede string uretmez.
    /// Butun yazilar Awake'te bir kez hazirlanir (onbellek); Update'te sadece deger degisince
    /// hazir string atanir.
    /// </summary>
    public sealed class HudView : MonoBehaviour
    {
        [SerializeField] private TrainController train;
        [SerializeField] private DayNightCycle clock;

        private const int MaxKmh = 300;
        private string[] _speedTexts;      // "0 km/s" ... "300 km/s"
        private string[] _clockTexts;      // "00:00" ... "23:59"
        private string[] _nextTexts;       // "Siradaki: Merkez" ...
        private string[] _destTexts;       // "Hedef: Liman  (G)" ...
        private string[] _pickTexts;       // "Yükleme: Liman  (G)" (iş alındı, yük henüz alınmadı)
        private string[] _kmTexts;         // "0.0 km" ... "99.9 km"
        // Dile bağlı yazılar: Loc'tan, dil değişince Rebuild ile bir kez yeniden kurulur.
        private string _noDestText, _noRouteText, _turnBackText, _turnForwardText;
        private const string FarText = "100+ km";
        private readonly string[] _switchTexts = new string[3];
        private readonly string[] _gearTexts = new string[2];

        private Text _speed, _gear, _next, _switch, _time, _dest, _km, _wagons, _status, _curve, _log, _rock;
        private string[] _rockTexts;       // "Rayda kaya: önünde dur! 320 m" (10 m adım), dil değişince kurulur
        private const int RockSteps = 60;  // 0..600 m
        private int _lastRock = -2;
        private string[] _breakTexts;      // "Kayayı kırmak için F: 2/5" (vuruş * 11 + gereken)
        private RailEvents _rail;
        private string[] _curveTexts;      // "Keskin makas: en fazla 47 km/s" (0..MaxKmh), dil değişince kurulur
        private int _lastSafe = -2;
        private bool _lastOver;
        private TelegraphFeed _feed;
        private readonly string[] _logLines = new string[4];
        private float _logUntil;                  // telsiz mesajları bu saate kadar görünür
        private const float LogSeconds = 8f;
        private static readonly Color CurveWarn = new Color(1f, 0.8f, 0.2f), CurveDanger = new Color(1f, 0.25f, 0.2f);
        private const float CurveLookAhead = 300f;   // m: makasa bu kadar kala uyar
        private TrainConsist _consist;
        private string[] _wagonTexts;      // "Vagon: 3/12  (E bagla, Q birak)" ...
        private int _lastWagons = -1;
        private string _lastStatus;
        private int _lastKmh = -1, _lastMinute = -1, _lastNode = -1, _lastChoice = 2, _lastGear = -1;
        private int _lastDest = -2, _lastTenths = -2;

        private void Awake()
        {
            _speedTexts = new string[MaxKmh + 1];
            for (int i = 0; i <= MaxKmh; i++) _speedTexts[i] = i + " km/s";
            _clockTexts = new string[24 * 60];
            for (int i = 0; i < _clockTexts.Length; i++) _clockTexts[i] = (i / 60).ToString("00") + ":" + (i % 60).ToString("00");

            var canvasGo = new GameObject("HUD");
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);

            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _speed = Label(canvasGo.transform, font, new Vector2(1f, 0f), new Vector2(-40f, 70f), 54, TextAnchor.LowerRight);
            _gear = Label(canvasGo.transform, font, new Vector2(1f, 0f), new Vector2(-40f, 40f), 24, TextAnchor.LowerRight);
            _next = Label(canvasGo.transform, font, new Vector2(0f, 1f), new Vector2(30f, -30f), 26, TextAnchor.UpperLeft);
            _switch = Label(canvasGo.transform, font, new Vector2(0f, 1f), new Vector2(30f, -64f), 24, TextAnchor.UpperLeft);
            _time = Label(canvasGo.transform, font, new Vector2(1f, 1f), new Vector2(-30f, -30f), 30, TextAnchor.UpperRight);
            _dest = Label(canvasGo.transform, font, new Vector2(0f, 1f), new Vector2(30f, -110f), 26, TextAnchor.UpperLeft);
            _km = Label(canvasGo.transform, font, new Vector2(0f, 1f), new Vector2(30f, -144f), 24, TextAnchor.UpperLeft);
            _wagons = Label(canvasGo.transform, font, new Vector2(0f, 1f), new Vector2(30f, -190f), 24, TextAnchor.UpperLeft);
            _status = Label(canvasGo.transform, font, new Vector2(0.5f, 0f), new Vector2(0f, 120f), 30, TextAnchor.LowerCenter);
            _curve = Label(canvasGo.transform, font, new Vector2(0f, 1f), new Vector2(30f, -230f), 28, TextAnchor.UpperLeft);
            _rock = Label(canvasGo.transform, font, new Vector2(0f, 1f), new Vector2(30f, -270f), 30, TextAnchor.UpperLeft);
            _rock.color = CurveDanger;
            _log = Label(canvasGo.transform, font, new Vector2(0.5f, 1f), new Vector2(0f, -30f), 24, TextAnchor.UpperCenter);

            _kmTexts = new string[1000];
            for (int i = 0; i < _kmTexts.Length; i++) _kmTexts[i] = (i / 10) + "." + (i % 10) + " km";
        }

        private void Start()
        {
            // Istasyon adlari dunya kurulduktan sonra belli olur; bir kez hazirlanir.
            if (train == null) return;
            _consist = train.GetComponent<TrainConsist>();
            _feed = train.GetComponent<TelegraphFeed>();
            _rail = train.GetComponent<RailEvents>();
            if (_feed != null) _feed.Posted += OnPosted;     // telsiz mesajları (C# olayı)
            Rebuild();
            Loc.Changed += Rebuild;
        }

        private void OnDestroy()
        {
            Loc.Changed -= Rebuild;
            if (_feed != null) _feed.Posted -= OnPosted;
        }

        // Yeni telsiz mesajı: son mesajları alt alta yaz (sadece mesaj gelince, her karede değil).
        private void OnPosted(string _)
        {
            int n = _feed.CopyTo(_logLines);
            string text = "";
            for (int i = 0; i < n; i++) text += (i == 0 ? "" : "\n") + _logLines[i];
            _log.text = text;
            _logUntil = Time.time + LogSeconds;
        }

        // Bütün hazır yazılar, seçili dilde. Başta ve dil değişince bir kez (Update'te değil).
        private void Rebuild()
        {
            _noDestText = Loc.T(Txt.NoDestination);
            _noRouteText = Loc.T(Txt.NoRoute);
            _turnBackText = Loc.T(Txt.TurnBack);
            _turnForwardText = Loc.T(Txt.TurnForward);
            _switchTexts[0] = Loc.T(Txt.SwitchLeft);
            _switchTexts[1] = Loc.T(Txt.SwitchStraight);
            _switchTexts[2] = Loc.T(Txt.SwitchRight);
            _gearTexts[0] = Loc.T(Txt.GearReverse);
            _gearTexts[1] = Loc.T(Txt.GearForward);
            if (_consist != null)
            {
                _wagonTexts = new string[_consist.MaxWagons + 1];
                for (int i = 0; i < _wagonTexts.Length; i++)
                    _wagonTexts[i] = Loc.T(Txt.Wagons) + i + "/" + _consist.MaxWagons;
            }
            _nextTexts = new string[train.NodeCount];
            _destTexts = new string[train.NodeCount];
            _pickTexts = new string[train.NodeCount];
            for (int i = 0; i < _nextTexts.Length; i++)
            {
                _nextTexts[i] = Loc.T(Txt.Next) + train.NodeName(i);
                _destTexts[i] = Loc.T(Txt.Destination) + train.NodeName(i) + "  (G)";
                _pickTexts[i] = Loc.T(Txt.Pickup) + train.NodeName(i) + "  (G)";
            }
            _curveTexts = new string[MaxKmh + 1];
            for (int i = 0; i <= MaxKmh; i++) _curveTexts[i] = Loc.T(Txt.CurveAhead) + i + " km/h";
            _rockTexts = new string[RockSteps + 1];
            for (int i = 0; i <= RockSteps; i++) _rockTexts[i] = Loc.T(Txt.RockAhead) + (i * 10) + " m";
            _breakTexts = new string[11 * 11];
            for (int b = 0; b <= 10; b++)
                for (int n = 1; n <= 10; n++) _breakTexts[b * 11 + n] = Loc.T(Txt.RockBreak) + b + "/" + n;
            _lastRock = -2;
            _lastSafe = -2;
            // Ekrandakiler yeni dilde yeniden yazılsın
            _lastWagons = -1; _lastNode = -1; _lastChoice = 2; _lastGear = -1; _lastDest = -2; _lastTenths = -2;
        }

        private void Update()
        {
            if (_logUntil > 0f && Time.time > _logUntil) { _log.text = ""; _logUntil = 0f; }   // eski mesajlar silinsin
            var f = train != null ? train.Follower : null;
            if (f != null)
            {
                int kmh = Mathf.Clamp(Mathf.RoundToInt(f.SpeedKmh), 0, MaxKmh);
                if (kmh != _lastKmh) { _lastKmh = kmh; _speed.text = _speedTexts[kmh]; }

                int gear = f.NoseFirst ? 1 : 0;
                if (gear != _lastGear) { _lastGear = gear; _gear.text = _gearTexts[gear]; }

                int node = f.NodeAhead;
                if (node != _lastNode && _nextTexts != null && node < _nextTexts.Length) { _lastNode = node; _next.text = _nextTexts[node]; }

                if (f.Choice != _lastChoice) { _lastChoice = f.Choice; _switch.text = _switchTexts[f.Choice + 1]; }

                // Keskin makas uyarısı: öndeki (ya da içinde olduğumuz) virajın güvenli hızı. Hızlıysan kırmızı.
                float safe = f.OnCurve ? f.CurveSafeSpeed : f.UpcomingSafeSpeed(CurveLookAhead, out _);
                int safeK = float.IsInfinity(safe) ? -1 : Mathf.Clamp(Mathf.RoundToInt(safe * 3.6f), 0, MaxKmh);
                if (safeK >= 0 && f.SpeedKmh < safeK * 0.7f) safeK = -1;          // yavaşsan uyarmaya gerek yok
                bool over = safeK >= 0 && f.SpeedKmh > safeK;
                if (safeK != _lastSafe || over != _lastOver)
                {
                    _lastSafe = safeK;
                    _lastOver = over;
                    _curve.text = safeK < 0 ? "" : _curveTexts[safeK];
                    _curve.color = over ? CurveDanger : CurveWarn;
                }

                // Hattaki kaya: ne kadar ileride (10 m adımla; metin önceden hazır, bellek ayrılmaz)
                int rock = -1;
                if (_rail != null && _rail.TryRockBreak(out int blows, out int need)) rock = 1000 + Mathf.Min(blows, 10) * 11 + need;
                else if (_rail != null && _rail.TryObstacleAhead(out float rockM)) rock = Mathf.Clamp(Mathf.RoundToInt(rockM / 10f), 0, RockSteps);
                if (rock != _lastRock && _rockTexts != null)
                {
                    _lastRock = rock;
                    _rock.text = rock < 0 ? "" : rock >= 1000 ? _breakTexts[rock - 1000] : _rockTexts[rock];
                }

                // GPS: hedef ve kalan mesafe (0.1 km adimla; sadece degisince yazilir)
                int dest = train.Destination;
                int destKey = dest < 0 ? -1 : train.DestinationIsPickup ? dest + 10000 : dest;
                if (destKey != _lastDest && _destTexts != null)
                {
                    _lastDest = destKey;
                    _dest.text = dest < 0 ? _noDestText : train.DestinationIsPickup ? _pickTexts[dest] : _destTexts[dest];
                }
                int tenths = dest < 0 ? -1 : !train.HasRoute ? -3 : train.ShouldTurnBack ? (train.Reversing ? -5 : -4) : Mathf.Min(1000, Mathf.RoundToInt(train.RemainingToDestination / 100f));
                if (tenths != _lastTenths)
                {
                    _lastTenths = tenths;
                    _km.text = tenths == -1 ? "" : tenths == -3 ? _noRouteText : tenths == -4 ? _turnBackText : tenths == -5 ? _turnForwardText : tenths >= 1000 ? FarText : _kmTexts[tenths];
                }
            }

            // Vagon sayisi ve son islemin mesaji (hazir stringler; sadece degisince atanir)
            if (_consist != null && _wagonTexts != null)
            {
                int w = Mathf.Clamp(_consist.WagonCount, 0, _wagonTexts.Length - 1);
                if (w != _lastWagons) { _lastWagons = w; _wagons.text = _wagonTexts[w]; }
                if (_consist.MaxWagons != _wagonTexts.Length - 1) Rebuild();      // kapasite geliştirildi (nadiren)
                string st = _consist.StatusVisible ? _consist.Status : "";
                if (!ReferenceEquals(st, _lastStatus)) { _lastStatus = st; _status.text = st; }
            }

            if (clock != null)
            {
                int minute = Mathf.Clamp((int)(clock.Hour * 60f), 0, _clockTexts.Length - 1);
                if (minute != _lastMinute) { _lastMinute = minute; _time.text = _clockTexts[minute]; }
            }
        }

        private static Text Label(Transform parent, Font font, Vector2 anchor, Vector2 pos, int size, TextAnchor align)
        {
            var go = new GameObject("Yazi");
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(900f, size + 12f);
            var text = go.AddComponent<Text>();
            text.font = font;
            text.fontSize = size;
            text.alignment = align;
            text.color = Color.white;
            go.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.7f);
            return text;
        }
    }
}
