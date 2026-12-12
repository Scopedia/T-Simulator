namespace TSim.Simulation
{
    
    public sealed class TrainMover
    {
        private Polyline2D _line;              // hat degisince bu da degisir, o yuzden readonly degil
        private float _maxSpeed;               // m/s  (ornek: 33 m/s = 120 km/h) - her hattin kendi siniri var
        private readonly float _acceleration;  // m/s^2, tam gazda hizlanma
        private readonly float _braking;       // m/s^2, tam frende yavaslama
        private readonly float _drag;          // m/s^2, gaz yokken kendiliginden yavaslama

        private float _distance;
        private float _speed;
        private bool _forward = true;   // true: hatta A'dan B'ye (mesafe artar), false: B'den A'ya (mesafe azalir)
        private float _overshoot;       // hattin ucunu ne kadar gectik; sonraki hatta tasinir

        public float Distance => _distance;
        public float Speed => _speed;
        public float SpeedKmh => _speed * 3.6f;
        public bool Forward => _forward;
        public bool AtEnd => _forward ? _distance >= _line.Length : _distance <= 0f;

        public TrainMover(Polyline2D line, float maxSpeed, float acceleration, float braking, float drag)
        {
            _line = line;
            _maxSpeed = maxSpeed;
            _acceleration = acceleration;
            _braking = braking;
            _drag = drag;
        }

        // Treni baska bir hatta gecir (makastan sonra). fromStart: yeni hatta A ucundan mi giriyoruz?
        // Onceki hattin sonunu gectigimiz kadar (_overshoot) yeni hatta ilerlemis olarak baslariz,
        // boylece tren hat degistirirken takilmaz.
        // offset: yeni hatta ucundan kac metre iceriden baslanacak (kavsak virajindan cikinca kullanilir).
        public void EnterLine(Polyline2D line, bool fromStart, float maxSpeed, float offset = 0f)
        {
            _line = line;
            _maxSpeed = maxSpeed;
            _forward = fromStart;
            _distance = fromStart ? offset + _overshoot : line.Length - offset - _overshoot;
            _overshoot = 0f;
        }

        // Cikmaz hat: gidecek yer yoksa tren durur.
        public void Stop()
        {
            _speed = 0f;
            _overshoot = 0f;
        }

        // Yon kolu: sadece tren dururken cevrilebilir.
        // Cevrildiyse true, tren hareket halindeyse false dondurur.
        public bool Reverse()
        {
            if (_speed > 0f) return false;   // hareket ederken yon degismez
            _forward = !_forward;            // ileri ise geri, geri ise ileri
            return true;
        }

        // fren once: ikisine birden basilirsa freni uygular çünkü fren ilk gelen doğru
        public void Tick(float throttle, float brake, float dt)
        {
            if (brake > 0)
            {
                _speed -= _braking * brake * dt;
                
            }
            else if (throttle > 0)
           {
                _speed += _acceleration * throttle * dt;
            }
            else
            {
                _speed -= _drag * dt;
            }
            // hiz 0 ile azami hiz arasinda kalsin, tren geri kaymasin diye bu kod
            if (_speed < 0) _speed = 0;
            if (_speed > _maxSpeed) _speed = _maxSpeed;

            
            if (_forward)
            {
                _distance += _speed * dt;
            }
            else
            {
                _distance -= _speed * dt;
            }
            if(_forward && _distance > _line.Length)
            {
                _overshoot = _distance - _line.Length;
                _distance = _line.Length;
            }
            else if(!_forward && _distance < 0)
            {
                _overshoot = -_distance;
                _distance = 0;
            }
        }

        // Trenin su anki konumu (x, z) ve gidis yonu (dirX, dirZ).
        public void GetPose(out float x, out float z, out float dirX, out float dirZ)
        {
            _line.Sample(_distance, out x, out z, out dirX, out dirZ);
            if (!_forward) { dirX = -dirX; dirZ = -dirZ; }   // geri gidiyorsak yon ters
        }
    }
}
