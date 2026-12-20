using UnityEngine;

namespace TSim.Runtime.Train
{
    /// <summary>
    /// Yük tanımı (kural: "Wagon, cargo, station ... definitions are ScriptableObjects").
    /// Hangi vagonla taşındığı, vagon başına kaç ton olduğu, km başına ücreti ve hangi istasyon
    /// türlerinde yüklenip nereye teslim edildiği burada durur. Kod açmadan ayarlanır.
    /// </summary>
    [CreateAssetMenu(menuName = "T-Sim/Cargo")]
    public sealed class CargoDefinition : ScriptableObject
    {
        [SerializeField] private string displayName = "Coal";
        [SerializeField] private WagonDefinition wagon;
        [SerializeField, Min(1f)] private float tonsPerWagon = 60f;
        [SerializeField, Min(0f)] private float payPerKm = 4f;          // vagon başına, km başına
        [SerializeField] private string[] producedAt = { "maden" };     // harita.json düğüm türleri
        [SerializeField] private string[] acceptedAt = { "liman" };
        [SerializeField, Min(0)] private int licensePrice;               // 0: baştan açık; değilse ruhsat satın alınır

        public string DisplayName => displayName;
        public WagonDefinition Wagon => wagon;
        public float TonsPerWagon => tonsPerWagon;
        public float PayPerKm => payPerKm;
        public string[] ProducedAt => producedAt;
        public string[] AcceptedAt => acceptedAt;
        public int LicensePrice => licensePrice;
    }
}
