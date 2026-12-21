using TSim.Runtime.Train;
using TSim.Runtime.World;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace TSim.Runtime.UI
{
    /// <summary>
    /// Mini harita (sol alt) ve buyuk harita (M tusu).
    /// Harita resmi oyun basinda BIR KEZ ciziliyor: arazi (yukseklige gore renk), su, raylar, istasyonlar.
    /// GPS rotasi ayri, saydam bir resim; sadece rota degisince yeniden boyaniyor.
    /// Her karede sadece goruntulenen bolge (uvRect) ve isaretlerin yeri degisir: bellek ayrilmaz.
    /// </summary>
    public sealed class MapView : MonoBehaviour
    {
        [SerializeField] private TrainController train;
        [SerializeField, Min(500f)] private float miniRange = 3000f;   // mini haritada gorunen genislik (m)

        private const int TexWidth = 1024;
        private static readonly Color32 RouteColor = new Color32(255, 140, 20, 255);
        private static readonly Color32 Clear = new Color32(0, 0, 0, 0);

        private Rect _world;                    // dunyanin x/z sinirlari
        private int _texHeight;
        private Texture2D _baseTex, _routeTex;
        private Color32[] _routeBuf;            // bir kez ayrilir, her cizimde yeniden kullanilir
        private int _drawnVersion = -1;

        private RectTransform _mini, _full, _fullMap, _trainMarker, _destMarker, _miniArrow;
        private RawImage _miniBase, _miniRoute;
        private float _drawnAt;                 // rota çizilirken trenin hattaki yeri
        private int _drawnEdge = -1;
        private const float RedrawEvery = 150f; // m
        private Vector2 _fullSize;

        private void Start()
        {
            if (train == null || train.World == null) { enabled = false; return; }
            _world = WorldBuilder.Bounds;
            _texHeight = Mathf.RoundToInt(TexWidth * _world.height / _world.width);

            _baseTex = NewTexture();
            _routeTex = NewTexture();
            _routeBuf = new Color32[TexWidth * _texHeight];
            DrawBase();

            BuildUi();
        }

        private Texture2D NewTexture()
        {
            var t = new Texture2D(TexWidth, _texHeight, TextureFormat.RGBA32, false);
            t.wrapMode = TextureWrapMode.Clamp;
            t.filterMode = FilterMode.Bilinear;
            return t;
        }

        // ------------------------------------------------------------ cizim (bir kez)
        private void DrawBase()
        {
            var world = train.World;
            var map = world.Map;
            int w = TexWidth, h = _texHeight;
            var heights = new float[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    PixelToWorld(x, y, out float wx, out float wz);
                    heights[y * w + x] = world.HeightAt(wx, wz);
                }

            var px = new Color32[w * h];
            Color water = new Color(0.22f, 0.42f, 0.62f);
            Color low = new Color(0.40f, 0.55f, 0.30f), mid = new Color(0.58f, 0.53f, 0.36f), high = new Color(0.86f, 0.86f, 0.88f);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float hh = heights[y * w + x];
                    Color c;
                    if (hh < WorldBuilder.WaterLevel) c = water;
                    else
                    {
                        c = hh < 30f ? Color.Lerp(low, mid, hh / 30f) : Color.Lerp(mid, high, Mathf.Clamp01((hh - 30f) / 50f));
                        // tepe golgesi: bati-dogu egimine gore acik/koyu
                        float east = heights[y * w + Mathf.Min(x + 1, w - 1)] - heights[y * w + Mathf.Max(x - 1, 0)];
                        c *= Mathf.Clamp(1f - east * 0.05f, 0.75f, 1.15f);
                        c.a = 1f;
                    }
                    px[y * w + x] = c;
                }

            // raylar: ana koyu ve kalin, dal ince, eski soluk kahverengi
            for (int e = 0; e < map.Edges.Length; e++)
            {
                string kind = map.Edges[e].Kind;
                Color32 col = kind == "eski" ? new Color32(150, 110, 80, 255)
                            : kind == "ana" ? new Color32(40, 40, 46, 255) : new Color32(70, 70, 78, 255);
                PlotLine(px, world.Line(e), 0f, world.Line(e).Length, kind == "ana" ? 1.6f : 1.1f, col);
            }

            // istasyonlar: beyaz nokta, koyu cerceve; makaslar kucuk gri
            foreach (var n in map.Nodes)
            {
                WorldToPixel(n.X, n.Z, out float cx, out float cy);
                if (n.Type == "makas") { Disk(px, cx, cy, 2f, new Color32(90, 90, 90, 255)); continue; }
                Disk(px, cx, cy, 5f, new Color32(30, 30, 30, 255));
                Disk(px, cx, cy, 3.5f, new Color32(255, 255, 255, 255));
            }

            _baseTex.SetPixels32(px);
            _baseTex.Apply(false);
        }

        // Rota degistiyse turuncu rotayi yeniden boya. Bellek ayirmaz.
        private void DrawRoute()
        {
            for (int i = 0; i < _routeBuf.Length; i++) _routeBuf[i] = Clear;
            var f = train.Follower;
            if (train.Destination >= 0 && train.RouteCount >= 0 && f != null)
            {
                int cur = train.CurrentEdge;
                for (int i = 0; i < train.RouteCount; i++)
                {
                    int e = train.RouteEdge(i);
                    if (i == 0 && e == cur) continue;                  // "geri dön": aynı hat, aşağıda parça olarak
                    var l = train.World.Line(e);
                    PlotLine(_routeBuf, l, 0f, l.Length, 2.6f, RouteColor);
                }
                // Üstünde durduğumuz hat: sadece trenden rotanın gittiği uca kadar (tamamı değil).
                var line = train.World.Line(cur);
                if (f.OnCurve) PlotLine(_routeBuf, line, 0f, line.Length, 2.6f, RouteColor);
                else
                {
                    float d = f.DistanceFromA;
                    bool towardB = train.ShouldTurnBack ? !f.PathTowardB : f.PathTowardB;
                    if (towardB) PlotLine(_routeBuf, line, d, line.Length, 2.6f, RouteColor);
                    else PlotLine(_routeBuf, line, 0f, d, 2.6f, RouteColor);
                }
                _drawnAt = f.DistanceFromA;
                _drawnEdge = cur;
            }
            _routeTex.SetPixels32(_routeBuf);
            _routeTex.Apply(false);
        }

        // Çizginin [from, to] metre arası.
        private void PlotLine(Color32[] buf, TSim.Simulation.Polyline2D line, float from, float to, float radius, Color32 col)
        {
            float step = _world.width / TexWidth * 0.5f;          // yarim piksel adim: bosluk kalmasin
            for (float s = from; s <= to; s += step)
            {
                line.Sample(s, out float x, out float z, out _, out _);
                WorldToPixel(x, z, out float cx, out float cy);
                Disk(buf, cx, cy, radius, col);
            }
        }

        private void Disk(Color32[] buf, float cx, float cy, float r, Color32 col)
        {
            int x0 = Mathf.Max(0, Mathf.FloorToInt(cx - r)), x1 = Mathf.Min(TexWidth - 1, Mathf.CeilToInt(cx + r));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(cy - r)), y1 = Mathf.Min(_texHeight - 1, Mathf.CeilToInt(cy + r));
            float r2 = r * r;
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    float dx = x + 0.5f - cx, dy = y + 0.5f - cy;
                    if (dx * dx + dy * dy <= r2) buf[y * TexWidth + x] = col;
                }
        }

        private void PixelToWorld(int x, int y, out float wx, out float wz)
        {
            wx = _world.xMin + (x + 0.5f) / TexWidth * _world.width;
            wz = _world.yMin + (y + 0.5f) / _texHeight * _world.height;
        }

        private void WorldToPixel(float wx, float wz, out float x, out float y)
        {
            x = (wx - _world.xMin) / _world.width * TexWidth;
            y = (wz - _world.yMin) / _world.height * _texHeight;
        }

        // ------------------------------------------------------------ her kare
        private void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.mKey.wasPressedThisFrame)
            {
                bool open = !_full.gameObject.activeSelf;
                _full.gameObject.SetActive(open);
                _mini.gameObject.SetActive(!open);
            }

            // Rota değişince ya da tren üstündeki hatta 150 m ilerleyince (arkada kalan parça silinsin) yeniden çiz.
            var fol = train.Follower;
            bool moved = fol != null && !fol.OnCurve && train.CurrentEdge == _drawnEdge
                         && Mathf.Abs(fol.DistanceFromA - _drawnAt) > RedrawEvery;
            if (train.RouteVersion != _drawnVersion || moved)
            {
                _drawnVersion = train.RouteVersion;
                DrawRoute();
            }

            var t = train.transform;
            Vector3 p = t.position, f = t.forward;
            float u = (p.x - _world.xMin) / _world.width, v = (p.z - _world.yMin) / _world.height;
            float heading = -Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;   // kuzey yukarida; ok trenin yonune doner

            if (_mini.gameObject.activeSelf)
            {
                float uw = miniRange / _world.width, vh = miniRange / _world.height;
                var r = new Rect(u - uw * 0.5f, v - vh * 0.5f, uw, vh);
                _miniBase.uvRect = r;
                _miniRoute.uvRect = r;
                _miniArrow.localEulerAngles = new Vector3(0f, 0f, heading);
            }
            else
            {
                _trainMarker.anchoredPosition = new Vector2((u - 0.5f) * _fullSize.x, (v - 0.5f) * _fullSize.y);
                _trainMarker.localEulerAngles = new Vector3(0f, 0f, heading);
                int dest = train.Destination;
                _destMarker.gameObject.SetActive(dest >= 0);
                if (dest >= 0)
                {
                    var n = train.World.Map.Nodes[dest];
                    _destMarker.anchoredPosition = new Vector2(((n.X - _world.xMin) / _world.width - 0.5f) * _fullSize.x,
                                                               ((n.Z - _world.yMin) / _world.height - 0.5f) * _fullSize.y);
                }
            }
        }

        // ------------------------------------------------------------ arayuz (bir kez)
        private void BuildUi()
        {
            var canvasGo = new GameObject("Harita");
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 5;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 1f;
            var root = canvasGo.transform;

            var arrow = Sprite.Create(ArrowTexture(), new Rect(0, 0, 64, 64), new Vector2(0.5f, 0.5f));
            var circle = Sprite.Create(CircleTexture(), new Rect(0, 0, 64, 64), new Vector2(0.5f, 0.5f));

            // --- mini harita: sol alt, cerceveli kare, icinde kayan harita
            _mini = Box(root, "MiniHarita", new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(30f, 30f), new Vector2(320f, 320f));
            _mini.gameObject.AddComponent<Image>().color = new Color(0.08f, 0.08f, 0.1f, 0.9f);
            var view = Box(_mini, "Gorunum", Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
            view.anchorMin = Vector2.zero; view.anchorMax = Vector2.one;
            view.offsetMin = new Vector2(4f, 4f); view.offsetMax = new Vector2(-4f, -4f);
            view.gameObject.AddComponent<RectMask2D>();
            _miniBase = Stretch(view, "Arazi", _baseTex);
            _miniRoute = Stretch(view, "Rota", _routeTex);
            _miniArrow = Marker(view, "Tren", arrow, 30f, new Color(1f, 0.9f, 0.2f));
            var mHint = Label(_mini, "M: harita", 18, TextAnchor.LowerRight);
            mHint.rectTransform.anchorMin = mHint.rectTransform.anchorMax = mHint.rectTransform.pivot = new Vector2(1f, 1f);
            mHint.rectTransform.anchoredPosition = new Vector2(0f, 24f);

            // --- buyuk harita: ekrani kaplayan karartma, ortada en-boy oranini koruyan harita
            _full = Box(root, "BuyukHarita", Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
            _full.anchorMin = Vector2.zero; _full.anchorMax = Vector2.one;
            _full.offsetMin = _full.offsetMax = Vector2.zero;
            _full.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.8f);
            float hgt = 960f;
            _fullSize = new Vector2(hgt * _world.width / _world.height, hgt);
            _fullMap = Box(_full, "Harita", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, _fullSize);
            Stretch(_fullMap, "Arazi", _baseTex);
            Stretch(_fullMap, "Rota", _routeTex);

            var map = train.World.Map;
            foreach (var n in map.Nodes)
            {
                if (n.Type == "makas") continue;
                var label = Label(_fullMap, n.Name, 20, TextAnchor.MiddleLeft);
                var rt = label.rectTransform;
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.pivot = new Vector2(0f, 0.5f);
                rt.anchoredPosition = new Vector2(((n.X - _world.xMin) / _world.width - 0.5f) * _fullSize.x + 10f,
                                                  ((n.Z - _world.yMin) / _world.height - 0.5f) * _fullSize.y);
            }
            _destMarker = Marker(_fullMap, "Hedef", circle, 26f, new Color(1f, 0.55f, 0.1f));
            _trainMarker = Marker(_fullMap, "Tren", arrow, 30f, new Color(1f, 0.9f, 0.2f));
            var title = Label(_full, "HARITA   (M: kapat,  G: hedef sec)", 26, TextAnchor.UpperCenter);
            title.rectTransform.anchorMin = title.rectTransform.anchorMax = title.rectTransform.pivot = new Vector2(0.5f, 1f);
            title.rectTransform.anchoredPosition = new Vector2(0f, -20f);
            _full.gameObject.SetActive(false);
        }

        private static RectTransform Box(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        private static RawImage Stretch(Transform parent, string name, Texture tex)
        {
            var rt = Box(parent, name, Vector2.zero, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            var img = rt.gameObject.AddComponent<RawImage>();
            img.texture = tex;
            img.raycastTarget = false;
            return img;
        }

        private static RectTransform Marker(Transform parent, string name, Sprite sprite, float size, Color color)
        {
            var rt = Box(parent, name, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size, size));
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = false;
            return rt;
        }

        private static Text Label(Transform parent, string text, int size, TextAnchor align)
        {
            var rt = Box(parent, "Yazi", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(400f, size + 10f));
            var t = rt.gameObject.AddComponent<Text>();
            t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.fontSize = size;
            t.alignment = align;
            t.color = Color.white;
            t.text = text;
            t.raycastTarget = false;
            rt.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.8f);
            return t;
        }

        // Yukari bakan ok (koyu cerceveli).
        private static Texture2D ArrowTexture()
        {
            var t = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            for (int y = 0; y < 64; y++)
                for (int x = 0; x < 64; x++)
                {
                    float dx = Mathf.Abs(x + 0.5f - 32f);
                    bool inside = y >= 4 && y <= 60 && dx <= (60 - y) * 0.42f && !(y < 22 && dx < (22 - y) * 0.9f);
                    bool edge = inside && (dx > (60 - y) * 0.42f - 3f || y < 7);
                    t.SetPixel(x, y, !inside ? new Color(0, 0, 0, 0) : edge ? new Color(0.1f, 0.1f, 0.1f, 1f) : Color.white);
                }
            t.Apply();
            return t;
        }

        private static Texture2D CircleTexture()
        {
            var t = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            for (int y = 0; y < 64; y++)
                for (int x = 0; x < 64; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(32f, 32f));
                    t.SetPixel(x, y, d > 30f ? new Color(0, 0, 0, 0) : d > 24f ? new Color(0.1f, 0.1f, 0.1f, 1f) : Color.white);
                }
            t.Apply();
            return t;
        }
    }
}
