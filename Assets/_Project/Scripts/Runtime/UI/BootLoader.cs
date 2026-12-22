using TSim.Runtime.Core;
using TSim.Runtime.Train;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TSim.Runtime.UI
{
    /// <summary>
    /// Boot sahnesi: oyunun açılışı. Başlangıç ayarlarını GameSession'a yazar (buharlı lokomotif,
    /// ana menü açık) ve World'ü yükler. Ana menü World'ün üstünde açılır: arkada canlı sahne görünür.
    /// </summary>
    public sealed class BootLoader : MonoBehaviour
    {
        [SerializeField] private LocomotiveDefinition startLocomotive;   // oyun buharlıyla başlar
        [SerializeField] private LocomotiveDefinition[] shop;            // iş panosundaki Lokomotifler sekmesi

        private void Start()
        {
            GameSession.FromMenu = true;
            GameSession.ShowMainMenu = true;
            GameSession.StartStation = -1;
            GameSession.Locomotive = startLocomotive;
            GameSession.Shop = shop;
            _ = Loc.Current;                                              // kayıtlı dili oku
            GameSettings.ApplySaved();                                    // ekran, grafik, ses
            SceneManager.LoadScene(GameSession.WorldScene);
        }
    }
}
