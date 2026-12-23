using TSim.Runtime.Train;

namespace TSim.Runtime.Core
{
    /// <summary>
    /// Ana menüde (Boot sahnesi) yapılan seçimler, World sahnesine geçerken burada taşınır.
    /// Sahneler arası tek bağ budur; World doğrudan açılırsa (editörde Play) FromMenu false kalır
    /// ve sahnedeki varsayılanlar kullanılır.
    /// </summary>
    public static class GameSession
    {
        // Kural "public alan yok": hepsi özellik (property).
        public static bool FromMenu { get; set; }                         // oyun ana menüden mi başladı
        public static int StartStation { get; set; } = -1;                // başlangıç istasyonu (düğüm no), -1: varsayılan
        public static LocomotiveDefinition Locomotive { get; set; }       // seçilen lokomotif, null: varsayılan
        public static LocomotiveDefinition[] Shop { get; set; }          // markette satılan lokomotifler
        public static bool ShowMainMenu { get; set; }                     // World açılınca ana menü gösterilsin mi
        /// <summary>Bir menü açık: oyun tuşları (sürüş, iş panosu, vagon) çalışmaz.</summary>
        public static bool MenuOpen { get; set; }
        /// <summary>Trenin durduğu istasyon, yoksa -1 (StationLoader yazar, Station sahnesi okur).</summary>
        public static int CurrentStation { get; set; } = -1;

        public const string BootScene = "Boot";
        public const string WorldScene = "World";
        public const string StationScene = "Station";   // World'ün üstüne açılır (additive)
    }
}
