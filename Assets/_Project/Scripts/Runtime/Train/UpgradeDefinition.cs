using UnityEngine;

namespace TSim.Runtime.Train
{
    public enum UpgradeKind { Engine, Brakes, Capacity, TopSpeed }

    /// <summary>
    /// Tren geliştirmesi (kural: "Data lives in assets"): adı, türü, seviye başına etkisi ve her seviyenin
    /// fiyatı bu asset'te. Engine/Brakes: seviye başına oran (0.2 = +%20), Capacity: +vagon, TopSpeed: +km/s.
    /// </summary>
    [CreateAssetMenu(menuName = "T-Sim/Upgrade")]
    public sealed class UpgradeDefinition : ScriptableObject
    {
        [SerializeField] private string displayName = "Engine";
        [SerializeField] private UpgradeKind kind;
        [SerializeField] private float perLevel = 0.2f;
        [SerializeField] private int[] prices = { 400, 800, 1500 };   // seviye sayısı = fiyat sayısı

        public string DisplayName => displayName;
        public UpgradeKind Kind => kind;
        public float PerLevel => perLevel;
        public int Levels => prices.Length;
        public int PriceFor(int level) => prices[level];               // level: 0'dan (alınacak seviye)
    }
}
