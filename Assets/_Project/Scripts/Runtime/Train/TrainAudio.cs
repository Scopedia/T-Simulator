using TSim.Runtime.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TSim.Runtime.Train
{
    /// <summary>
    /// Tren sesleri. Ses dosyası yok: bütün sesler oyun açılırken kodla bir kez üretilir (AudioClip.Create,
    /// sinüs + gürültü), sonra sadece çalınır. Update'te bellek ayrılmaz (PlayOneShot ve ses seviyesi ayarı).
    ///   Buharlı: hıza göre sıklaşan "çuf" sesleri.  Dizel: hızla incelen motor uğultusu.  Elektrikli: vınlama.
    ///   Ray ekleri: her 25 m'de "tak-tak".  Fren (S): gıcırtı.  H: düdük / korna.  Raydan çıkma: çarpma sesi.
    /// </summary>
    [RequireComponent(typeof(TrainController))]
    public sealed class TrainAudio : MonoBehaviour
    {
        [SerializeField, Range(0f, 1f)] private float engineVolume = 0.35f;
        [SerializeField, Range(0f, 1f)] private float railVolume = 0.2f;
        [SerializeField, Range(0f, 1f)] private float brakeVolume = 0.08f;
        [SerializeField, Range(0f, 1f)] private float hornVolume = 0.4f;

        [Header("Gerçek ses dosyaları (Audio klasörü; boş olan kodla üretilir)")]
        [SerializeField] private AudioClip steamClip;      // buharlı döngü (çuf çuf), hıza göre hızlanır
        [SerializeField] private AudioClip dieselClip;     // dizel motor döngüsü
        [SerializeField] private AudioClip electricClip;   // elektrikli; yoksa dizel sesi ince perdeden
        [SerializeField] private AudioClip whistleClip;    // buharlı düdük (H)
        [SerializeField] private AudioClip hornClip;       // dizel / elektrik korna (H)
        [SerializeField] private AudioClip brakeClip;      // fren gıcırtısı döngüsü
        [SerializeField] private AudioClip clackClip;      // ray eki "tak"
        [SerializeField] private AudioClip rollingClip;    // tekerlek / ray uğultusu döngüsü (varsa "tak" yerine çalar)

        private const int Rate = 22050;
        private const float RailJoint = 25f;      // ray eki aralığı (m)
        private const float WheelTurn = 5.6f;     // buharlı tekerleğin bir turu (m): turda 4 çuf

        private TrainController _train;
        private AudioSource _engine, _brake, _shots, _roll;
        private AudioClip _diesel, _electric, _hiss, _squeal, _chuff, _clack, _whistle, _horn, _crash;
        private float _chuffDist, _railDist;
        private bool _clackSecond;
        private bool _realSteam, _electricFromDiesel;
        private float _clackDelay;

        private void Awake()
        {
            _train = GetComponent<TrainController>();
            _diesel = Loop("Dizel", 1f, t => 0.55f * Sin(48f, t) + 0.25f * Sin(96f, t) + 0.08f * Sin(144f, t) + 0.25f * Rumble(0.03f));
            _electric = Loop("Elektrik", 1f, t => 0.25f * Sin(220f, t) + 0.1f * Sin(440f, t) + 0.2f * Rumble(0.03f));
            _hiss = Loop("Buhar", 1f, t => 0.35f * Rumble(0.06f));
            _squeal = Loop("Fren", 1f, t => (0.4f * Sin(1400f, t) + 0.2f * Sin(2100f, t)) * (0.5f + 0.5f * Sin(3f, t)));
            _chuff = Shot("Cuf", 0.22f, (t, d) => (1.6f * Rumble(0.12f) + 0.3f * Sin(70f, t)) * Mathf.Clamp01(t / 0.015f) * Mathf.Exp(-t * 16f));
            _clack = Shot("Tak", 0.08f, (t, d) => (Rumble(0.25f) * 0.5f + Sin(140f, t) * 0.8f) * Mathf.Exp(-t * 60f));
            _whistle = Shot("Duduk", 1.4f, (t, d) => (Sin(440f, t + 0.003f * Sin(6f, t)) + Sin(554f, t) + Sin(659f, t)) * 0.25f * Envelope(t, d));
            _horn = Shot("Korna", 1.2f, (t, d) => (Square(311f, t) + Square(370f, t)) * 0.18f * Envelope(t, d));
            _crash = Shot("Carpma", 1.2f, (t, d) => (Rumble(0.08f) * 1.5f + Sin(45f, t) * 0.6f) * Mathf.Exp(-t * 3f));

            // Gerçek dosya bağlıysa onu kullan
            if (steamClip != null) { _hiss = steamClip; _realSteam = true; }
            if (dieselClip != null) _diesel = dieselClip;
            if (electricClip != null) _electric = electricClip;
            else if (dieselClip != null) { _electric = dieselClip; _electricFromDiesel = true; }
            if (whistleClip != null) _whistle = whistleClip;
            if (hornClip != null) _horn = hornClip;
            if (brakeClip != null) _squeal = brakeClip;
            if (clackClip != null) _clack = clackClip;

            _engine = Source(true);
            _brake = Source(true);
            _brake.clip = _squeal;
            _brake.volume = 0f;
            _brake.Play();
            _shots = Source(false);
            if (rollingClip != null)
            {
                _roll = Source(true);
                _roll.clip = rollingClip;
                _roll.volume = 0f;
                _roll.Play();
            }
            _train.Derailed += OnDerailed;
        }

        private void Start() => PickEngine();

        private void OnDestroy()
        {
            if (_train != null) _train.Derailed -= OnDerailed;
        }

        /// <summary>Lokomotif değişince (markette) motor sesi de değişsin.</summary>
        public void PickEngine()
        {
            var loco = _train.Locomotive;
            AudioClip clip = loco == null || loco.TenderPrefab != null ? _hiss
                           : loco.DisplayName.Contains("Elektrik") ? _electric : _diesel;
            if (_engine.clip == clip) return;
            _engine.clip = clip;
            _engine.Play();
        }

        private bool Steam => _engine.clip == _hiss;
        private bool Electric => _train.Locomotive != null && _train.Locomotive.DisplayName.Contains("Elektrik");

        private void Update()
        {
            var f = _train.Follower;
            bool silent = GameSession.MenuOpen || f == null || _train.IsDerailed;
            if (silent)
            {
                _engine.volume = 0f;
                _brake.volume = 0f;
                if (_roll != null) _roll.volume = 0f;
                return;
            }
            PickEngine();

            float speed = f.Speed;
            float maxSpeed = _train.Locomotive != null ? _train.Locomotive.MaxSpeed : 30f;
            float k = Mathf.Clamp01(speed / Mathf.Max(1f, maxSpeed));
            float dist = speed * Time.deltaTime;

            // Motor
            if (Steam && _realSteam)
            {
                // Gerçek buhar döngüsü: hızlandıkça çuflar sıklaşsın (pitch), dururken kısık
                _engine.volume = engineVolume * (speed < 0.3f ? 0.15f : 0.5f + 0.5f * k) * (_train.ThrottleOn ? 1f : 0.7f);
                _engine.pitch = 0.6f + 1.1f * k;
            }
            else if (Steam)
            {
                _engine.volume = engineVolume * (0.15f + (_train.ThrottleOn ? 0.15f : 0f));
                _engine.pitch = 1f;
                if (speed > 0.3f)
                {
                    _chuffDist += dist;
                    float step = WheelTurn / 4f;
                    if (_chuffDist >= step)
                    {
                        _chuffDist -= step;
                        _shots.PlayOneShot(_chuff, engineVolume * (_train.ThrottleOn ? 1f : 0.35f));
                    }
                }
            }
            else
            {
                _engine.volume = engineVolume * (0.35f + 0.4f * k + (_train.ThrottleOn ? 0.15f : 0f));
                _engine.pitch = (Electric && _electricFromDiesel ? 1.4f : 0.7f) + 0.9f * k;
            }

            // Tekerlek uğultusu (gerçek dosya): hızla yükselir, dururken susar
            if (_roll != null)
            {
                _roll.volume = railVolume * 2.5f * Mathf.Clamp01(speed / 8f) * (0.5f + 0.5f * k);
                _roll.pitch = 0.75f + 0.5f * k;
            }

            // Ray ekleri: önce ön boji, kısa süre sonra arka boji (tak ... tak). Uğultu dosyası varsa onun içinde zaten var.
            if (_roll == null) _railDist += dist;
            if (_railDist >= RailJoint)
            {
                _railDist -= RailJoint;
                _shots.PlayOneShot(_clack, railVolume * (0.4f + 0.6f * k));
                _clackSecond = true;
                _clackDelay = Mathf.Min(0.4f, 2.6f / Mathf.Max(1f, speed));
            }
            if (_clackSecond)
            {
                _clackDelay -= Time.deltaTime;
                if (_clackDelay <= 0f)
                {
                    _clackSecond = false;
                    _shots.PlayOneShot(_clack, railVolume * (0.3f + 0.5f * k));
                }
            }

            // Fren gıcırtısı: S basılı ve tren gidiyorken
            float target = _train.BrakeOn && speed > 2f ? brakeVolume * Mathf.Clamp01(speed / 15f) : 0f;
            _brake.volume = Mathf.MoveTowards(_brake.volume, target, Time.deltaTime * 2f);

            // H: düdük (buharlı) / korna
            var kb = Keyboard.current;
            if (kb != null && kb.hKey.wasPressedThisFrame) _shots.PlayOneShot(Steam ? _whistle : _horn, hornVolume);
        }

        /// <summary>Kayaya bir vuruş (F): kısa, boğuk bir gümleme.</summary>
        public void PlayHit() => _shots.PlayOneShot(_crash, 0.35f);

        private void OnDerailed(int speedKmh, int safeKmh)
        {
            _shots.PlayOneShot(_crash, 0.9f);
            _brake.volume = 0f;
        }

        // ------------------------------------------------------------ ses üretimi (bir kez, Awake'te)
        private static System.Random _rng = new System.Random(3);
        private static float Noise() => (float)_rng.NextDouble() * 2f - 1f;
        private static float _lp;
        // Süzülmüş (alçak geçiren) gürültü: cızırtı değil, boğuk "fışş / gümbürtü". a küçüldükçe daha boğuk.
        private static float Rumble(float a) { _lp += a * (Noise() - _lp); return _lp * 3f; }
        private static float Sin(float hz, float t) => Mathf.Sin(2f * Mathf.PI * hz * t);
        private static float Square(float hz, float t) => Sin(hz, t) >= 0f ? 1f : -1f;
        private static float Envelope(float t, float d) => Mathf.Clamp01(t / 0.05f) * Mathf.Clamp01((d - t) / 0.25f);

        // Döngü sesi: süre tam saniye ve frekanslar tam sayı olduğu için başı ve sonu birleşir (tık yok).
        private static AudioClip Loop(string name, float seconds, System.Func<float, float> wave)
        {
            int n = Mathf.RoundToInt(Rate * seconds);
            var data = new float[n];
            for (int i = 0; i < n; i++) data[i] = wave(i / (float)Rate);
            var clip = AudioClip.Create(name, n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip Shot(string name, float seconds, System.Func<float, float, float> wave)
        {
            int n = Mathf.RoundToInt(Rate * seconds);
            var data = new float[n];
            for (int i = 0; i < n; i++) data[i] = Mathf.Clamp(wave(i / (float)Rate, seconds), -1f, 1f);
            var clip = AudioClip.Create(name, n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private AudioSource Source(bool loop)
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.loop = loop;
            s.playOnAwake = false;
            s.spatialBlend = 0f;          // 2D: kamera trenin arkasında, mesafe önemli değil
            return s;
        }
    }
}
