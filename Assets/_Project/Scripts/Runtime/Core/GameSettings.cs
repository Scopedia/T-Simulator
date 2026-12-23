using UnityEngine;

namespace TSim.Runtime.Core
{
    /// <summary>
    /// Oyun ayarları: ekran modu, çözünürlük, grafik kalitesi, VSync, ses. PlayerPrefs'te saklanır,
    /// oyun açılırken (Boot) ve her değişiklikte uygulanır. Değerler sadece menüden değişir (Update'te iş yok).
    /// Not: Editör'de Screen.SetResolution etkisizdir; çözünürlük ve tam ekran build'de görünür.
    /// </summary>
    public static class GameSettings
    {
        private const string KeyFull = "tsim.fullscreen", KeyRes = "tsim.res", KeyQuality = "tsim.quality",
                             KeyVsync = "tsim.vsync", KeyVolume = "tsim.volume";
        public const int VolumeSteps = 10;

        private static bool _loaded;
        private static int[] _w, _h;          // farklı çözünürlükler (yenileme hızı tekrarları atılmış)
        private static int _resCount;

        public static bool Fullscreen { get; private set; } = true;
        public static int ResolutionIndex { get; private set; }
        public static int Quality { get; private set; }
        public static bool VSync { get; private set; } = true;
        public static int Volume { get; private set; } = 8;      // 0..10

        public static int ResolutionCount { get { Load(); return _resCount; } }
        public static string ResolutionName(int i) => _resCount == 0 ? "-" : _w[i] + " x " + _h[i];
        public static string QualityName => QualitySettings.names.Length == 0 ? "-" : QualitySettings.names[Quality];

        /// <summary>Kayıtlı ayarları oku ve uygula (oyun açılışında bir kez).</summary>
        public static void ApplySaved()
        {
            Load();
            Apply();
        }

        public static void ToggleFullscreen() { Load(); Fullscreen = !Fullscreen; Save(); }
        public static void StepResolution(int d) { Load(); if (_resCount > 0) ResolutionIndex = (ResolutionIndex + d + _resCount) % _resCount; Save(); }
        public static void StepQuality(int d) { Load(); int n = QualitySettings.names.Length; if (n > 0) Quality = (Quality + d + n) % n; Save(); }
        public static void ToggleVSync() { Load(); VSync = !VSync; Save(); }
        public static void StepVolume(int d) { Load(); Volume = Mathf.Clamp(Volume + d, 0, VolumeSteps); Save(); }

        private static void Load()
        {
            if (_loaded) return;
            _loaded = true;
            BuildResolutions();
            Fullscreen = PlayerPrefs.GetInt(KeyFull, 1) == 1;
            ResolutionIndex = Mathf.Clamp(PlayerPrefs.GetInt(KeyRes, _resCount - 1), 0, Mathf.Max(0, _resCount - 1));
            Quality = Mathf.Clamp(PlayerPrefs.GetInt(KeyQuality, QualitySettings.GetQualityLevel()), 0, Mathf.Max(0, QualitySettings.names.Length - 1));
            VSync = PlayerPrefs.GetInt(KeyVsync, 1) == 1;
            Volume = Mathf.Clamp(PlayerPrefs.GetInt(KeyVolume, 8), 0, VolumeSteps);
        }

        private static void Save()
        {
            PlayerPrefs.SetInt(KeyFull, Fullscreen ? 1 : 0);
            PlayerPrefs.SetInt(KeyRes, ResolutionIndex);
            PlayerPrefs.SetInt(KeyQuality, Quality);
            PlayerPrefs.SetInt(KeyVsync, VSync ? 1 : 0);
            PlayerPrefs.SetInt(KeyVolume, Volume);
            PlayerPrefs.Save();
            Apply();
        }

        private static void Apply()
        {
            if (QualitySettings.GetQualityLevel() != Quality) QualitySettings.SetQualityLevel(Quality, true);
            QualitySettings.vSyncCount = VSync ? 1 : 0;           // kalite seviyesi vSync'i ezebilir: ondan sonra
            AudioListener.volume = Volume / (float)VolumeSteps;
            var mode = Fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
            if (_resCount > 0) Screen.SetResolution(_w[ResolutionIndex], _h[ResolutionIndex], mode);
            else Screen.fullScreenMode = mode;
        }

        // Screen.resolutions her yenileme hızı için ayrı satır verir: aynı genişlik x yükseklik bir kez alınır.
        // Liste küçükten büyüğe sıralı gelir; varsayılan en büyük (ekranın kendi çözünürlüğü).
        private static void BuildResolutions()
        {
            var all = Screen.resolutions;
            _w = new int[Mathf.Max(1, all.Length)];
            _h = new int[_w.Length];
            _resCount = 0;
            for (int i = 0; i < all.Length; i++)
            {
                int w = all[i].width, h = all[i].height;
                if (_resCount > 0 && _w[_resCount - 1] == w && _h[_resCount - 1] == h) continue;
                _w[_resCount] = w; _h[_resCount] = h; _resCount++;
            }
        }
    }
}
