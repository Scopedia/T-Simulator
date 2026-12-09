namespace TSim.Simulation
{
    
    public sealed class TrainMover
    {
        private readonly Polyline2D _line;
        private readonly float _maxSpeed;      // m/s  (ornek: 33 m/s = 120 km/h)
        private readonly float _acceleration;  // m/s^2, tam gazda hizlanma
        private readonly float _braking;       // m/s^2, tam frende yavaslama
        private readonly float _drag;          // m/s^2, gaz yokken kendiliginden yavaslama

        private float _distance;
        private float _speed;

        public float Distance => _distance;
        public float Speed => _speed;
        public float SpeedKmh => _speed * 3.6f;
        public bool AtEnd => _distance >= _line.Length;

        public TrainMover(Polyline2D line, float maxSpeed, float acceleration, float braking, float drag)
        {
            _line = line;
            _maxSpeed = maxSpeed;
            _acceleration = acceleration;
            _braking = braking;
            _drag = drag;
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

            // rayin sonuna gelince orada durması için distance lengthe göre bakar
            _distance += _speed * dt;
            if (_distance > _line.Length)
            {
                
                _distance = _line.Length;
                _speed = 0;
            }
        }

        // Trenin su anki konumu (x, z) ve gidis yonu (dirX, dirZ).
        public void GetPose(out float x, out float z, out float dirX, out float dirZ)
        {
            _line.Sample(_distance, out x, out z, out dirX, out dirZ);
        }
    }
}
