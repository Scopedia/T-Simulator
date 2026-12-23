using TSim.Runtime.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TSim.Runtime.Train
{
    /// <summary>
    /// Station sahnesini World'ün üstüne açar / kapatır (additive): tren bir istasyonda durunca yüklenir,
    /// kalkınca kaldırılır. World hiç kapanmaz, tren ve vagonlar yerinde kalır.
    /// Boot -> World (tek sahne)  ->  World + Station (istasyondayken).
    /// </summary>
    [RequireComponent(typeof(TrainConsist))]
    public sealed class StationLoader : MonoBehaviour
    {
        private const float CheckInterval = 0.25f;     // her karede değil, saniyede 4 kez bakmak yeter

        private TrainController _train;
        private TrainConsist _consist;
        private AsyncOperation _op;                    // süren yükleme / kaldırma: bitmeden yenisi başlamaz
        private float _nextCheck;

        private void Awake()
        {
            _train = GetComponent<TrainController>();
            _consist = GetComponent<TrainConsist>();
        }

        private void Update()
        {
            if (GameSession.MenuOpen || Time.time < _nextCheck) return;
            _nextCheck = Time.time + CheckInterval;
            if (_op != null && !_op.isDone) return;

            int node = _consist.IsStopped && !_train.IsDerailed ? _consist.StationHere() : -1;
            GameSession.CurrentStation = node;
            bool loaded = SceneManager.GetSceneByName(GameSession.StationScene).isLoaded;
            if (node >= 0 && !loaded) _op = SceneManager.LoadSceneAsync(GameSession.StationScene, LoadSceneMode.Additive);
            else if (node < 0 && loaded) _op = SceneManager.UnloadSceneAsync(GameSession.StationScene);
        }

        private void OnDestroy() => GameSession.CurrentStation = -1;
    }
}
