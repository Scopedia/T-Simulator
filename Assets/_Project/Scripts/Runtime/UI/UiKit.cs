using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace TSim.Runtime.UI
{
    /// <summary>Menüleri koddan kurmak için küçük yardımcılar (MarketView / HudView ile aynı tarz).</summary>
    public static class UiKit
    {
        private static Font _font;
        public static Font Font => _font != null ? _font : (_font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));

        public static Color PanelColor => new Color(0.06f, 0.08f, 0.12f, 0.92f);
        public static Color ButtonColor => new Color(0.18f, 0.24f, 0.34f, 1f);
        public static Color Accent => new Color(1f, 0.62f, 0.15f, 1f);

        /// <summary>Ekran kaplayan canvas (1920x1080 referans).</summary>
        public static Transform Canvas(Transform parent, string name, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = order;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            go.AddComponent<GraphicRaycaster>();
            return go.transform;
        }

        /// <summary>Ortada duran renkli kutu. size = 0: tüm ekran.</summary>
        public static GameObject Panel(Transform parent, string name, Vector2 size, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            if (size == Vector2.zero) { rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.sizeDelta = Vector2.zero; }
            else { rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f); rt.sizeDelta = size; }
            go.AddComponent<Image>().color = color;
            return go;
        }

        public static Text Label(Transform parent, string text, int size, Vector2 pos, Vector2 box, TextAnchor align, Color color)
        {
            var go = new GameObject("Yazi");
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = box;
            var t = go.AddComponent<Text>();
            t.font = Font;
            t.fontSize = size;
            t.alignment = align;
            t.color = color;
            t.text = text;
            return t;
        }

        public static Button Button(Transform parent, Vector2 pos, Vector2 size, UnityAction onClick, out Text label)
        {
            var go = new GameObject("Buton");
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var img = go.AddComponent<Image>();
            img.color = ButtonColor;
            var b = go.AddComponent<Button>();
            var colors = b.colors;
            colors.highlightedColor = new Color(1.35f, 1.25f, 1.1f, 1f);
            colors.selectedColor = colors.highlightedColor;
            b.colors = colors;
            b.onClick.AddListener(onClick);
            label = Label(go.transform, "", 30, Vector2.zero, size, TextAnchor.MiddleCenter, Color.white);
            return b;
        }

        /// <summary>Sol üst köşeye göre konumlanan yazı (sol menü paneli için).</summary>
        public static Text TopLeftLabel(Transform parent, int size, Vector2 pos, Vector2 box, Color color)
        {
            var t = Label(parent, "", size, Vector2.zero, box, TextAnchor.MiddleLeft, color);
            var rt = t.rectTransform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = pos;
            return t;
        }

        /// <summary>
        /// Sol menü butonu: şeffaf zemin, yazı sola dayalı; üstüne gelince / seçilince turuncu.
        /// </summary>
        public static Button MenuButton(Transform parent, Vector2 pos, Vector2 size, UnityAction onClick, out Text label)
        {
            var b = Button(parent, pos, size, onClick, out label);
            var rt = (RectTransform)b.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = pos;
            b.GetComponent<Image>().color = Color.white;
            var c = b.colors;
            c.normalColor = new Color(1f, 1f, 1f, 0.05f);
            c.highlightedColor = new Color(1f, 0.62f, 0.15f, 0.9f);
            c.selectedColor = c.normalColor;         // tıklanan düğme turuncu kalmasın (sadece fare üstündeyken)
            c.pressedColor = new Color(1f, 0.75f, 0.35f, 1f);
            c.fadeDuration = 0.08f;
            b.colors = c;
            label.alignment = TextAnchor.MiddleLeft;
            label.fontSize = 34;
            var lt = label.rectTransform;
            lt.sizeDelta = new Vector2(size.x - 48f, size.y);
            lt.anchoredPosition = Vector2.zero;           // iki yanda 24 px boşluk
            return b;
        }

        /// <summary>Butonların fare / klavye ile çalışması için EventSystem (yeni Input System modülüyle).</summary>
        public static void EnsureEventSystem()
        {
            if (Object.FindAnyObjectByType<EventSystem>() != null) return;
            var go = new GameObject("EventSystem");
            go.AddComponent<EventSystem>();
            go.AddComponent<InputSystemUIInputModule>();
        }
    }
}
