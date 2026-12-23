using UnityEngine;

namespace TSim.Runtime.Train
{
    public enum RailEventType { Obstacle }

    /// <summary>
    /// Bir demiryolu olayının verisi (ScriptableObject): ne zaman, ne sıklıkla, ne kadar ileride, cezası ne.
    /// Kod sadece bu değerleri okur; yeni bir olay için Inspector'dan yeni asset yeterli.
    /// </summary>
    [CreateAssetMenu(menuName = "T-Sim/Rail Event", fileName = "RailEvent")]
    public sealed class RailEventDefinition : ScriptableObject
    {
        [SerializeField] private string displayName = "Rock slide";
        [SerializeField] private RailEventType type = RailEventType.Obstacle;
        [SerializeField, Min(5f)] private float firstDelay = 60f;       // oyun başından ilk olaya (s)
        [SerializeField, Min(5f)] private float minInterval = 90f;      // iki olay arası en az (s)
        [SerializeField, Min(5f)] private float maxInterval = 180f;     // iki olay arası en çok (s)
        [SerializeField, Min(50f)] private float distanceAhead = 700f;  // engel trenin ne kadar önüne düşer (m)
        [SerializeField, Min(5f)] private float clearTime = 25f;        // engelin önünde durunca ekip kaç saniyede kaldırır (F ile daha hızlı)
        [SerializeField, Min(1)] private int hitsToBreak = 5;           // F ile kaç vuruşta kırılır
        [SerializeField, Min(0)] private int penalty = 150;             // çarpınca ceza
        [SerializeField, Min(0f)] private float safeHitKmh = 15f;        // bunun altında değersen sadece durursun
        [SerializeField] private string warning = "Rock slide on the line ahead! Stop before it.";

        public string DisplayName => displayName;
        public RailEventType Type => type;
        public float FirstDelay => firstDelay;
        public float MinInterval => minInterval;
        public float MaxInterval => Mathf.Max(minInterval, maxInterval);
        public float DistanceAhead => distanceAhead;
        public float ClearTime => clearTime;
        public int HitsToBreak => Mathf.Clamp(hitsToBreak, 1, 10);
        public int Penalty => penalty;
        public float SafeHitKmh => safeHitKmh;
        public string Warning => warning;
    }
}
