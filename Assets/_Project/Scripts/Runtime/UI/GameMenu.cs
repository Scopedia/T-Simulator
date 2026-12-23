using TSim.Runtime.Core;
using TSim.Runtime.Train;
using TSim.Runtime.World;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace TSim.Runtime.UI
{
    /// <summary>
    /// World sahnesindeki bütün menüler, solda tek bir panelde:
    ///   Ana menü (Boot'tan gelince): Yeni oyun · Ayarlar · Çıkış. Arkada kamera istasyondaki trene güzel bir açıdan bakar.
    ///   Yeni oyun: başlangıç istasyonu. Ayarlar: dil. Duraklatma (Esc): Devam · Ayarlar · Ana menü · Çıkış.
    /// Ekranlar UIScreenStack ile açılır, Geri / Esc bir öncekine döner. Menü açıkken oyun durur
    /// (Time.timeScale = 0), oyun tuşları kapalıdır (GameSession.MenuOpen) ve HUD gizlenir.
    /// Oyun başlayınca iş panosu açılır; ilk iş alınınca tren rotasına göre kendisi döner (TrainController).
    /// </summary>
    public sealed class GameMenu : MonoBehaviour
    {
        [SerializeField] private TrainController train;
        [SerializeField] private GameObject[] backdropTrees;   // ana menü arka planı için ağaç modelleri (WorldBuilder'dakiler)

        private const float MenuHour = 17.4f;       // ana menüde gün batımı
        private const int BackdropTreeCount = 140;

        private const float PanelWidth = 640f;

        private readonly UIScreenStack _screens = new UIScreenStack();
        private GameObject _panel, _main, _newGame, _settings, _pause;
        private Text _station, _lang, _display, _res, _quality, _vsync, _volume;
        private readonly Text[] _labels = new Text[32];
        private readonly Txt[] _keys = new Txt[32];
        private int _labelCount;

        private Canvas _own;
        private Canvas[] _others;                   // HUD, harita, iş panosu: menüdeyken gizli
        private FollowCamera _follow;
        private Transform _cam;
        private MarketController _market;
        private bool _started, _mainMode;
        private DayNightCycle _clock;
        private float _savedHour = -1f;
        private bool _decorated;
        private int _shownDepth = -1;

        private int[] _stationIds;
        private string[] _stationNames;
        private int _stationIdx;

        private void Start()
        {
            GameSettings.ApplySaved();                       // editörde World'den Play: kayıtlı ayarlar
            if (train == null) train = FindAnyObjectByType<TrainController>();
            _market = train != null ? train.GetComponent<MarketController>() : null;
            if (Camera.main != null)
            {
                _cam = Camera.main.transform;
                _follow = _cam.GetComponent<FollowCamera>();
            }
            _clock = FindAnyObjectByType<DayNightCycle>();
            UiKit.EnsureEventSystem();
            Build();
            Loc.Changed += Relabel;
            Relabel();
        }

        private void OnDestroy()
        {
            Loc.Changed -= Relabel;
            Time.timeScale = 1f;
            GameSession.MenuOpen = false;
        }

        private void Update()
        {
            // Tren kurulunca bir kez: ana menü ya da (yeni oyun) ilk iş.
            if (!_started && train != null && train.Follower != null)
            {
                _started = true;
                _others = GetComponentsInChildren<Canvas>(true);   // HUD / harita / iş panosu (hepsinin Start'ı bitti)
                ReadStations();
                if (GameSession.ShowMainMenu) OpenMain();
                else if (GameSession.FromMenu) FirstJob();
            }

            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame)
            {
                if (_screens.Depth == 0) OpenPause();
                else if (_screens.Depth > 1) Back();
                else if (!_mainMode) Back();             // duraklatmadan oyuna dön; ana menünün altı yok
            }

            if (_started && _screens.Depth != _shownDepth) ApplyMenuState();
        }

        // Ana menüde kamera sabit, güzel bir açıda: trenin önünde, yan tarafında, alçaktan (3/4 önden görünüş).
        // Tren ekranın sağ yarısında, sol panelin dışında kalsın diye bakış noktası biraz sola kaydırılır.
        private void LateUpdate()
        {
            if (!_mainMode || _screens.Depth == 0 || _cam == null || train == null) return;
            var t = train.transform;
            Vector3 focus = t.position + Vector3.up * 2.5f;
            _cam.position = focus + t.forward * 18f + t.right * 10f + Vector3.up * 0.8f;   // peronun karşı tarafı, alçaktan
            _cam.LookAt(focus);
            _cam.LookAt(focus - _cam.right * 7f);
            DecorateBackdrop();                       // kamera yerleştikten sonra, gördüğü alana (bir kez)
        }

        // Menü açıldı / kapandı: zamanı, tuşları, HUD'u ve takip kamerasını ayarla (sadece değişince).
        private void ApplyMenuState()
        {
            _shownDepth = _screens.Depth;
            bool open = _shownDepth > 0;
            if (!open && _mainMode && _clock != null && _savedHour >= 0f)   // ana menüden oyuna: eski saat
            {
                _clock.SetHour(_savedHour);
                _savedHour = -1f;
            }
            if (!open) _mainMode = false;
            Time.timeScale = open ? 0f : 1f;
            GameSession.MenuOpen = open;
            _panel.SetActive(open);
            for (int i = 0; i < _others.Length; i++)
                if (_others[i] != _own) _others[i].enabled = !open;   // menü açıkken HUD / harita gizli (üst üste binmesin)
            if (_follow != null) _follow.enabled = !(open && _mainMode);
        }

        // ------------------------------------------------------------ kurulum
        private void ReadStations()
        {
            int n = 0;
            for (int i = 0; i < train.NodeCount; i++) if (!train.IsJunction(i)) n++;
            _stationIds = new int[n];
            _stationNames = new string[n];
            for (int i = 0, k = 0; i < train.NodeCount; i++)
            {
                if (train.IsJunction(i)) continue;
                if (i == train.StartStation) _stationIdx = k;
                _stationIds[k] = i;
                _stationNames[k++] = train.NodeName(i);
            }
            ShowStation();
        }

        private void Build()
        {
            var canvas = UiKit.Canvas(transform, "OyunMenusu", 50);
            _own = canvas.GetComponent<Canvas>();

            // Sol panel: tam boy, koyu, yarı saydam
            _panel = UiKit.Panel(canvas, "SolPanel", Vector2.zero, new Color(0.03f, 0.04f, 0.07f, 0.86f));
            var prt = (RectTransform)_panel.transform;
            prt.anchorMin = new Vector2(0f, 0f);
            prt.anchorMax = new Vector2(0f, 1f);
            prt.pivot = new Vector2(0f, 0.5f);
            prt.sizeDelta = new Vector2(PanelWidth, 0f);
            var accent = UiKit.Panel(_panel.transform, "Cizgi", Vector2.zero, UiKit.Accent);   // sağ kenarda ince turuncu çizgi
            var art = (RectTransform)accent.transform;
            art.anchorMin = new Vector2(1f, 0f);
            art.anchorMax = new Vector2(1f, 1f);
            art.pivot = new Vector2(1f, 0.5f);
            art.sizeDelta = new Vector2(4f, 0f);

            var p = _panel.transform;
            var title = UiKit.TopLeftLabel(p, 72, new Vector2(60f, -90f), new Vector2(560f, 100f), UiKit.Accent);
            title.resizeTextForBestFit = true;                         // panele sığacak kadar küçülsün
            title.resizeTextMaxSize = 72;
            title.resizeTextMinSize = 40;
            Keep(title, Txt.Title);
            Keep(UiKit.TopLeftLabel(p, 26, new Vector2(64f, -190f), new Vector2(560f, 40f), new Color(1f, 1f, 1f, 0.65f)), Txt.Tagline);
            var controls = UiKit.TopLeftLabel(p, 20, new Vector2(60f, -980f), new Vector2(560f, 60f), new Color(1f, 1f, 1f, 0.5f));
            controls.alignment = TextAnchor.UpperLeft;
            Keep(controls, Txt.Controls);

            _main = Screen(p, "Ana");
            Item(_main, 0, Txt.NewGame, () => Open(_newGame));
            Item(_main, 1, Txt.Settings, () => Open(_settings));
            Item(_main, 2, Txt.Quit, Quit);

            _newGame = Screen(p, "YeniOyun");
            _station = Chooser(_newGame, 0, Txt.StartStation, () => StepStation(-1), () => StepStation(1));
            Item(_newGame, 2, Txt.Play, Play);
            Item(_newGame, 3, Txt.Back, Back);

            _settings = Screen(p, "Ayarlar");
            _lang = Row(_settings, 0, Txt.Language, Loc.Toggle, Loc.Toggle);
            _display = Row(_settings, 1, Txt.Display, () => Set(GameSettings.ToggleFullscreen), () => Set(GameSettings.ToggleFullscreen));
            _res = Row(_settings, 2, Txt.Resolution, () => Set(() => GameSettings.StepResolution(-1)), () => Set(() => GameSettings.StepResolution(1)));
            _quality = Row(_settings, 3, Txt.Graphics, () => Set(() => GameSettings.StepQuality(-1)), () => Set(() => GameSettings.StepQuality(1)));
            _vsync = Row(_settings, 4, Txt.VSync, () => Set(GameSettings.ToggleVSync), () => Set(GameSettings.ToggleVSync));
            _volume = Row(_settings, 5, Txt.Volume, () => Set(() => GameSettings.StepVolume(-1)), () => Set(() => GameSettings.StepVolume(1)));
            UiKit.MenuButton(_settings.transform, new Vector2(40f, -6f * RowH - 20f), new Vector2(520f, 76f), Back, out Text back);
            Keep(back, Txt.Back);

            _pause = Screen(p, "Duraklat");
            Keep(UiKit.TopLeftLabel(_pause.transform, 30, new Vector2(64f, 0f), new Vector2(500f, 50f), Color.white), Txt.Paused);
            Item(_pause, 1, Txt.Resume, Back);
            Item(_pause, 2, Txt.Settings, () => Open(_settings));
            Item(_pause, 3, Txt.MainMenu, ToMainMenu);
            Item(_pause, 4, Txt.Quit, Quit);

            _panel.SetActive(false);
        }

        // Panelin içinde, başlığın altından başlayan boş ekran (butonlar buna eklenir).
        private static GameObject Screen(Transform panel, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(panel, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(0f, -300f);
            rt.sizeDelta = new Vector2(PanelWidth, 600f);
            go.SetActive(false);
            return go;
        }

        private static float RowY(int row) => -row * 92f;

        private void Item(GameObject screen, int row, Txt key, UnityEngine.Events.UnityAction action)
        {
            UiKit.MenuButton(screen.transform, new Vector2(40f, RowY(row)), new Vector2(520f, 76f), action, out Text label);
            Keep(label, key);
        }

        // Başlık satırı + altında "<  değer  >" (iki satır kaplar).
        private Text Chooser(GameObject screen, int row, Txt key, UnityEngine.Events.UnityAction prev, UnityEngine.Events.UnityAction next)
        {
            var s = screen.transform;
            Keep(UiKit.TopLeftLabel(s, 24, new Vector2(64f, RowY(row) - 4f), new Vector2(500f, 34f), new Color(1f, 1f, 1f, 0.6f)), key);
            float y = RowY(row) - 44f;
            UiKit.MenuButton(s, new Vector2(40f, y), new Vector2(76f, 76f), prev, out Text l);
            l.text = "<";
            l.alignment = TextAnchor.MiddleCenter;
            UiKit.MenuButton(s, new Vector2(484f, y), new Vector2(76f, 76f), next, out Text r);
            r.text = ">";
            r.alignment = TextAnchor.MiddleCenter;
            var value = UiKit.TopLeftLabel(s, 34, new Vector2(120f, y), new Vector2(360f, 76f), UiKit.Accent);
            value.alignment = TextAnchor.MiddleCenter;
            return value;
        }

        // Ayarlar satırı (tek satır): "Başlık    <  değer  >"
        private const float RowH = 74f;
        private Text Row(GameObject screen, int row, Txt key, UnityEngine.Events.UnityAction prev, UnityEngine.Events.UnityAction next)
        {
            var s = screen.transform;
            float y = -row * RowH;
            Keep(UiKit.TopLeftLabel(s, 26, new Vector2(64f, y), new Vector2(200f, 64f), new Color(1f, 1f, 1f, 0.7f)), key);
            UiKit.MenuButton(s, new Vector2(260f, y), new Vector2(60f, 64f), prev, out Text l);
            l.text = "<";
            l.alignment = TextAnchor.MiddleCenter;
            UiKit.MenuButton(s, new Vector2(520f, y), new Vector2(60f, 64f), next, out Text r);
            r.text = ">";
            r.alignment = TextAnchor.MiddleCenter;
            var value = UiKit.TopLeftLabel(s, 26, new Vector2(320f, y), new Vector2(200f, 64f), UiKit.Accent);
            value.alignment = TextAnchor.MiddleCenter;
            return value;
        }

        private void Set(System.Action change)
        {
            change();
            ShowSettings();
        }

        // Ayar değerlerini yaz (menü açılınca, dil değişince ve her değişiklikten sonra; her karede değil).
        private void ShowSettings()
        {
            if (_display == null) return;
            _display.text = Loc.T(GameSettings.Fullscreen ? Txt.Fullscreen : Txt.Windowed);
            _res.text = GameSettings.ResolutionName(GameSettings.ResolutionIndex);
            _quality.text = GameSettings.QualityName;
            _vsync.text = Loc.T(GameSettings.VSync ? Txt.On : Txt.Off);
            _volume.text = (GameSettings.Volume * 10) + "%";
        }

        private void Keep(Text label, Txt key)
        {
            _labels[_labelCount] = label;
            _keys[_labelCount++] = key;
        }

        private void Relabel()
        {
            for (int i = 0; i < _labelCount; i++) _labels[i].text = Loc.T(_keys[i]);
            _lang.text = Loc.T(Txt.LanguageName);
            ShowStation();
            ShowSettings();
        }

        private void ShowStation()
        {
            if (_station == null) return;
            _station.text = _stationNames == null || _stationNames.Length == 0 ? "-" : _stationNames[_stationIdx];
        }

        // ------------------------------------------------------------ ekranlar
        private void OpenMain()
        {
            _mainMode = true;
            if (_clock != null && _savedHour < 0f)
            {
                _savedHour = _clock.Hour;
                _clock.SetHour(MenuHour);
            }
            Open(_main);
        }

        // Ana menü arka planı: kameranın GÖRDÜĞÜ alana (görüş açısının içine), raylardan uzak ağaçlar. Bir kez.
        private void DecorateBackdrop()
        {
            if (_decorated || train == null) return;
            _decorated = true;
            var world = train.World;
            if (backdropTrees == null || backdropTrees.Length == 0)              // bağlı değilse haritanın ağaçları
                backdropTrees = new[] { world.TreePrefab(0), world.TreePrefab(1) };
            var terrain = Terrain.activeTerrain;
            var holder = new GameObject("MenuAgaclari").transform;
            Vector3 view = _cam.forward;
            view.y = 0f;
            view.Normalize();
            float halfFov = Camera.main != null ? Camera.main.fieldOfView * Camera.main.aspect * 0.5f : 50f;
            var rng = new System.Random(7);
            int placed = 0;
            for (int attempt = 0; attempt < BackdropTreeCount * 12 && placed < BackdropTreeCount; attempt++)
            {
                float ang = ((float)rng.NextDouble() * 2f - 1f) * halfFov;          // ekranın içinde kalsın
                float dist = 35f + (float)rng.NextDouble() * 260f;
                Vector3 p = _cam.position + Quaternion.Euler(0f, ang, 0f) * view * dist;
                if (NearRail(world, p.x, p.z, 14f)) continue;
                if ((p - train.transform.position).sqrMagnitude < 30f * 30f) continue;   // trenin dibine değil
                p.y = terrain != null ? terrain.SampleHeight(p) + terrain.transform.position.y - 0.1f : 0f;
                var prefab = backdropTrees[rng.Next(backdropTrees.Length)];
                if (prefab == null) continue;
                var go = Instantiate(prefab, p, Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f), holder);
                go.transform.localScale = Vector3.one * world.ModelScale * (1f + (float)rng.NextDouble() * 0.8f);
                placed++;
            }
        }

        // Nokta herhangi bir raya 'r' metreden yakın mı? (sadece menüde bir kez, hız önemli değil)
        private static bool NearRail(WorldBuilder world, float x, float z, float r)
        {
            float r2 = r * r;
            for (int e = 0; e < world.LineCount; e++)
            {
                var line = world.Line(e);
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

        private void OpenPause()
        {
            _mainMode = false;
            Open(_pause);
        }

        private void Open(GameObject screen)
        {
            _screens.Push(screen);
            Select(screen);
        }

        private void Back()
        {
            _screens.Pop();
            if (_screens.Top != null) Select(_screens.Top);
            else if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        }

        // Klavyeyle (ok + Enter) gezilebilsin diye ekranın ilk butonunu seç.
        private static void Select(GameObject screen)
        {
            var b = screen.GetComponentInChildren<Button>();
            if (b != null && EventSystem.current != null) EventSystem.current.SetSelectedGameObject(b.gameObject);
        }

        // Oyun başladı: iş panosunu aç, ipucu ver. İlk iş alınınca tren yönünü kendisi seçer.
        private void FirstJob()
        {
            if (_market == null) return;
            _market.OpenBoard();
            var consist = train.GetComponent<TrainConsist>();
            if (consist != null) consist.Tell(Loc.T(Txt.FirstJob));
        }

        // ------------------------------------------------------------ butonlar
        private void StepStation(int d)
        {
            if (_stationNames == null || _stationNames.Length == 0) return;
            _stationIdx = (_stationIdx + d + _stationNames.Length) % _stationNames.Length;
            ShowStation();
        }

        private void Play()
        {
            int station = _stationIds.Length == 0 ? -1 : _stationIds[_stationIdx];
            GameSession.ShowMainMenu = false;
            GameSession.FromMenu = true;
            if (station == train.StartStation)          // tren zaten orada: sahneyi yeniden yüklemeye gerek yok
            {
                _screens.Clear();
                ApplyMenuState();
                FirstJob();
                return;
            }
            GameSession.StartStation = station;         // başka istasyon: World'ü orada yeniden kur
            SceneManager.LoadScene(GameSession.WorldScene);
        }

        private static void ToMainMenu()
        {
            GameSession.ShowMainMenu = true;
            SceneManager.LoadScene(GameSession.WorldScene);
        }

        private static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
