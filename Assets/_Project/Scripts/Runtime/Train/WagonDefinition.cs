using UnityEngine;

namespace TSim.Runtime.Train
{
    /// <summary>
    /// Vagon tanimi (kural: "Data lives in assets"): adi, modeli ve hangi istasyon turlerinde
    /// yuklenebildigi. Ornek: komur vagonu maden istasyonunda (maden) baglanir.
    /// </summary>
    [CreateAssetMenu(menuName = "T-Sim/Vagon")]
    public sealed class WagonDefinition : ScriptableObject
    {
        [SerializeField] private string displayName = "Komur";
        [SerializeField] private GameObject prefab;
        [SerializeField] private string[] loadsAt = { "maden" };   // harita.json'daki dugum turleri
        [SerializeField, Min(0)] private int payPerKm = 40;          // is panosu icin (ileride)

        public string DisplayName => displayName;
        public GameObject Prefab => prefab;
        public int PayPerKm => payPerKm;

        public bool LoadsAt(string nodeType)
        {
            for (int i = 0; i < loadsAt.Length; i++) if (loadsAt[i] == nodeType) return true;
            return false;
        }
    }
}
