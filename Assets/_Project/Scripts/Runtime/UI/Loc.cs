using System;
using UnityEngine;

namespace TSim.Runtime.UI
{
    public enum Lang { English = 0, Turkish = 1 }

    /// <summary>Ekrandaki her yazının anahtarı. Yeni yazı: buraya ekle, iki tabloya da aynı sırayla yaz.</summary>
    public enum Txt
    {
        Title, Tagline, NewGame, Settings, Quit, Back, Play,
        Station, StartStation, Language, LanguageName, Controls,
        FirstJob, Paused, Resume, MainMenu,
        Next, Destination, NoDestination, NoRoute, TurnBack,
        SwitchLeft, SwitchStraight, SwitchRight, GearReverse, GearForward, Wagons, CurveAhead,
        Pickup, TurnForward,
        Display, Resolution, Graphics, VSync, Volume, Fullscreen, Windowed, On, Off,
        RockAhead, RockBreak,
        StationWaiting, StationNext, StationJobs, StationNone, StationHint,
        Count   // en sonda kalsın: tablo uzunluğu kontrolü için
    }

    /// <summary>
    /// TR/EN dil desteği. Yazılar iki dizide, anahtar (Txt) dizinin sırası: Loc.T(Txt.Play) O(1).
    /// Seçilen dil PlayerPrefs'te saklanır; varsayılan İngilizce. Dil değişince Changed olayı çalışır,
    /// ekranlar yazılarını bir kez yeniden kurar (Update'te string üretilmez).
    /// </summary>
    public static class Loc
    {
        private const string PrefKey = "tsim.lang";

        private static readonly string[] English =
        {
            "T-SIMULATOR", "Rail career  ·  steam to electric", "New game", "Settings", "Quit", "Back", "Start",
            "Station", "Start station", "Language", "English",
            "W/S drive   A/D switch   H horn   G GPS   E jobs   M map   R rewind   Esc menu",
            "Pick your first job: Up/Down + Enter. The train turns to face its route.",
            "PAUSED", "Resume", "Main menu",
            "Next: ", "Destination: ", "No destination  (G to choose)", "No route: you need to turn back",
            "Shorter route behind: stop and reverse (S)",
            "Switch: LEFT  (A / D)", "Switch: STRAIGHT  (A / D)", "Switch: RIGHT  (A / D)", "REVERSE", "FORWARD",
            "Wagons: ", "Sharp switch ahead: max ",
            "Pick up at: ", "Shorter route ahead: stop and go forward (W)",
            "Display", "Resolution", "Graphics", "VSync", "Volume", "Fullscreen", "Windowed", "On", "Off",
            "ROCK ON THE LINE: stop before it! ",
            "Press F to break the rock: ",
            "Waiting on the platform: ", "Next to load: ", "Jobs from here:", "none right now", "E jobs   L auto-load",
        };

        private static readonly string[] Turkish =
        {
            "T-SIMULATOR", "Demiryolu kariyeri  ·  buhardan elektriğe", "Yeni oyun", "Ayarlar", "Çıkış", "Geri", "Başla",
            "İstasyon", "Başlangıç istasyonu", "Dil", "Türkçe",
            "W/S sür   A/D makas   H düdük   G GPS   E işler   M harita   R geri sar   Esc menü",
            "İlk işini seç: Yukarı/Aşağı + Enter. Tren rotasına göre kendisi döner.",
            "DURAKLATILDI", "Devam et", "Ana menü",
            "Sıradaki: ", "Hedef: ", "Hedef yok  (G ile seç)", "Rota yok: geri dönmen gerek",
            "Kısa yol arkada: dur ve geri git (S)",
            "Makas: SOL  (A / D)", "Makas: DÜZ  (A / D)", "Makas: SAĞ  (A / D)", "GERİ", "İLERİ",
            "Vagon: ", "Keskin makas: en fazla ",
            "Yükleme: ", "Kısa yol önde: dur ve ileri git (W)",
            "Ekran", "Çözünürlük", "Grafik", "VSync", "Ses", "Tam ekran", "Pencere", "Açık", "Kapalı",
            "RAYDA KAYA: önünde dur! ",
            "Kayayı kırmak için F: ",
            "Peronda bekleyen iş: ", "Sıradaki yük: ", "Buradan çıkan işler:", "şu an yok", "E işler   L otomatik yükle",
        };

        private static bool _loaded;
        private static Lang _current;

        public static event Action Changed;

        public static Lang Current { get { Load(); return _current; } }

        public static string T(Txt key)
        {
            Load();
            return (_current == Lang.Turkish ? Turkish : English)[(int)key];
        }

        public static void Set(Lang lang)
        {
            Load();
            if (lang == _current) return;
            _current = lang;
            PlayerPrefs.SetInt(PrefKey, (int)lang);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        public static void Toggle() => Set(Current == Lang.English ? Lang.Turkish : Lang.English);

        private static void Load()
        {
            if (_loaded) return;
            _loaded = true;
            _current = (Lang)PlayerPrefs.GetInt(PrefKey, (int)Lang.English);
            if (English.Length != (int)Txt.Count || Turkish.Length != (int)Txt.Count)
                Debug.LogError("Loc: tablo uzunluğu Txt ile aynı değil (" + English.Length + "/" + Turkish.Length + "/" + (int)Txt.Count + ")");
        }
    }
}
