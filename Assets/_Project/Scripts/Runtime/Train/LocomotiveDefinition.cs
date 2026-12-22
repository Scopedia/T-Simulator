using UnityEngine;

namespace TSim.Runtime.Train
{
    /// <summary>
    /// Lokomotif tanimi (kural: "Data lives in assets"). Degerler kodda degil bu asset'te durur;
    /// tasarimci kodu acmadan degistirir. Calisma anindaki durum (hiz, konum) burada DEGIL,
    /// TrainMover / RouteFollower'da tutulur: Play Mode'da SO'ya yazilan degerler kalici olur.
    /// </summary>
    [CreateAssetMenu(menuName = "T-Sim/Lokomotif")]
    public sealed class LocomotiveDefinition : ScriptableObject
    {
        [SerializeField] private string displayName = "Dizel";
        [SerializeField, Min(10f)] private float maxSpeedKmh = 120f;
        [SerializeField, Min(0.05f)] private float acceleration = 0.6f;   // m/s^2, tam gazda
        [SerializeField, Min(0.05f)] private float braking = 1.5f;        // m/s^2, tam frende
        [SerializeField, Min(0f)] private float drag = 0.08f;             // m/s^2, gaz yokken
        [SerializeField, Min(0)] private int price = 0;
        [SerializeField] private GameObject prefab;
        [SerializeField] private bool flipModel;                          // model ters duruyorsa
        [SerializeField] private GameObject tenderPrefab;                 // buharlı: lokomotifin arkasındaki kömür vagonu
        [SerializeField, Min(0f)] private float lengthTrim;              // modelin çıkıntıları (basamak, tampon) boydan düşülür (m)

        public string DisplayName => displayName;
        public float MaxSpeed => maxSpeedKmh / 3.6f;                      // m/s
        public float Acceleration => acceleration;
        public float Braking => braking;
        public float Drag => drag;
        public int Price => price;
        public GameObject Prefab => prefab;
        public bool FlipModel => flipModel;
        public GameObject TenderPrefab => tenderPrefab;
        public float LengthTrim => lengthTrim;
    }
}
