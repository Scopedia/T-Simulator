using TSim.Collections;
using TSim.Runtime.Core;
using TSim.Simulation;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TSim.Runtime.Train
{
    /// <summary>
    /// R: son 10 saniyeyi geri sar (README: "Son 10 saniyeyi geri sarma - Ring buffer - RingBuffer").
    /// Her 0,1 saniyede trenin durumu RingBuffer'a yazılır (100 kayıt = 10 s; dolunca en eski ezilir).
    /// R basılıyken en yeni kayıt alınır ve tren oraya konur (TryPopNewest): kare başına bir kayıt,
    /// yani 10 saniye ~1,7 saniyede geri sarılır. Bırakınca tren durmuş olarak kalır.
    /// Push / Pop O(1); kayıt struct, Update'te bellek ayrılmaz.
    /// </summary>
    [RequireComponent(typeof(TrainController), typeof(TrainConsist))]
    public sealed class TimeCompass : MonoBehaviour
    {
        [SerializeField, Min(1f)] private float seconds = 10f;
        [SerializeField, Min(0.02f)] private float interval = 0.1f;

        private const string MsgRewind = "<< Rewind";
        private const string MsgEmpty = "Nothing left to rewind";

        private TrainController _train;
        private TrainConsist _consist;
        private RingBuffer<TrainSnapshot> _history;
        private float _timer;
        private bool _rewinding;

        public int Recorded => _history == null ? 0 : _history.Count;

        /// <summary>Geçmişi sil (raydan çıkınca: R ile geri alınmasın).</summary>
        public void Clear() => _history?.Clear();

        private void Awake()
        {
            _train = GetComponent<TrainController>();
            _consist = GetComponent<TrainConsist>();
            _history = new RingBuffer<TrainSnapshot>(Mathf.CeilToInt(seconds / interval));
        }

        private void Update()
        {
            var f = _train.Follower;
            if (f == null || !_consist.Ready || GameSession.MenuOpen || _train.IsDerailed) return;   // raydan çıkınca kayıt yok
            var kb = Keyboard.current;
            bool held = kb != null && kb.rKey.isPressed;

            if (held)
            {
                if (_history.TryPopNewest(out TrainSnapshot s))
                {
                    _train.RewindTo(s.Edge, s.DistanceFromA, s.NoseTowardB);
                    _consist.RewindTo(s.Odometer);
                    if (!_rewinding) _consist.Tell(MsgRewind);
                }
                else if (!_rewinding || kb.rKey.wasPressedThisFrame) _consist.Tell(MsgEmpty);
                _rewinding = true;
                _timer = 0f;
                return;
            }
            _rewinding = false;

            // Kayıt: 0,1 saniyede bir, kavşak virajında değilken.
            _timer += Time.deltaTime;
            if (_timer < interval || f.OnCurve) return;
            _timer = 0f;
            _history.Push(new TrainSnapshot
            {
                Edge = f.Edge,
                DistanceFromA = f.DistanceFromA,
                NoseTowardB = f.NoseTowardB,
                Odometer = _consist.Odometer,
            });
        }
    }
}
