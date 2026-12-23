using System;

namespace TSim.Simulation
{
    /// <summary>
    /// Trenin ag uzerindeki yolculugu: surus (W/S), makas secimi (sol/duz/sag), hattan hatta gecis,
    /// kavsak virajlari ve govdenin iki bojiye gore konumu. Hepsi saf C#; TrainController sadece
    /// tuslari okuyup sonucu modele uygular. Update'te hic bellek ayirmaz (sifir GC).
    /// </summary>
    public sealed class RouteFollower
    {
        public const float TurnDistance = 35f;   // dugume bu kadar kala viraja girilir (m)
        public const float BogieHalf = 7f;       // govde ortasindan on/arka bojiye (m)
        private const float StraightAngle = 20f; // bundan kucuk sapma: viraj gerekmez (derece)
        public const float MaxTurnAngle = 115f;  // bundan buyuk: geri donus, secilmez (derece); GPS de bunu kullanir.
                                                 // Keskin makaslar (100-115°) girilebilir ama güvenli hızları düşük.
        public const float LateralAccel = 3f;    // virajda devrilmeden dayanılan yanal ivme (m/s²): v = √(a·r)
        private const int CurvePoints = 25;

        private readonly RailNetwork _net;
        private readonly TrainMover _mover;
        private readonly float _locoMaxSpeed;    // lokomotifin kendi siniri (m/s)

        private int _edge;
        private int _choice;                     // -1 sol, 0 duz, +1 sag
        private bool _noseFirst = true;

        // Kavsak virajinin durumu. Viraj cizgisi bir kez ayrilir ve hep yeniden kullanilir.
        private readonly float[] _curveBuffer = new float[CurvePoints * 2];
        private readonly Polyline2D _curve;
        private bool _onCurve;
        private int _nextEdge;
        private bool _nextFromStart;
        private float _curveOffset;
        private bool _curveFromForward;          // virajdan önce eski hatta hangi yöne gidiyorduk
        private Polyline2D _path;                // su an uzerinde gidilen cizgi (hat ya da viraj)

        public int Edge => _edge;
        public int Choice => _choice;
        public bool NoseFirst => _noseFirst;
        /// <summary>Hattın A ucundan uzaklık (m); virajdayken anlamsız (OnCurve'e bak).</summary>
        public float DistanceFromA => _mover.Distance;
        /// <summary>Burun B ucuna mı bakıyor (gidiş yönünden bağımsız).</summary>
        public bool NoseTowardB => _noseFirst ? _mover.Forward : !_mover.Forward;
        public bool OnCurve => _onCurve;
        public float Speed => _mover.Speed;

        /// <summary>Şu anki kavşak virajının güvenli hızı (m/s); virajda değilse sonsuz.</summary>
        public float CurveSafeSpeed => _onCurve ? _curveSafe : float.PositiveInfinity;
        private float _curveSafe;

        /// <summary>Yarıçapı r olan virajın güvenli hızı: v = √(a·r). Bunun üstünde tren raydan çıkar.</summary>
        public static float SafeSpeed(float radius) => MathF.Sqrt(LateralAccel * MathF.Max(radius, 1f));

        /// <summary>
        /// Öndeki makasta seçili hatta geçerken girilecek virajın güvenli hızı (HUD uyarısı için).
        /// Viraj yoksa ya da makas uzaksa (&gt; 'lookAhead' m) sonsuz döner. Bellek ayırmaz.
        /// </summary>
        public float UpcomingSafeSpeed(float lookAhead, out float distance)
        {
            distance = RemainingOnPath - TurnDistance;
            if (_onCurve || distance > lookAhead) return float.PositiveInfinity;
            int next = PickLink(NodeAhead, out _, out float angle);
            if (next < 0 || MathF.Abs(angle) < StraightAngle) return float.PositiveInfinity;
            return SafeSpeed(TurnDistance / MathF.Tan(MathF.Abs(angle) * 0.5f * (MathF.PI / 180f)));
        }
        public float SpeedKmh => _mover.SpeedKmh;

        /// <summary>Treni anında durdur (engelin önünde). Hız 0 olur, gaz verilirse yine hızlanır.</summary>
        public void EmergencyStop() => _mover.Stop();

        /// <summary>GPS'in onerdigi, siradaki dugumde girilecek hat (-1: yok). A/D secimi bunu ezer.</summary>
        public int PreferredEdge { get; set; } = -1;

        /// <summary>Bu hatta mutlaka girilsin (A/D'yi de ezer). Vagonlu geri manevrada geldiğimiz hat. -1: yok.</summary>
        public int ForcedEdge { get; set; } = -1;

        /// <summary>GPS için: üzerinde gidilen hat ve yönü (kavşak virajındaysa girilecek hat).</summary>
        /// Virajda geri gidiyorsak eski hattayız sayılır (ters yönde).
        public int PathEdge => _onCurve && _mover.Forward ? _nextEdge : _edge;
        public bool PathTowardB => _onCurve ? (_mover.Forward ? _nextFromStart : !_curveFromForward) : _mover.Forward;

        /// <summary>Önümüzdeki düğüme kalan mesafe (m). Virajdaysa viraj + hattın kalanı (yaklaşık).</summary>
        public float DistanceToNodeAhead =>
            !_onCurve ? RemainingOnPath
            : _mover.Forward ? RemainingOnPath + _net.Line(_nextEdge).Length - _curveOffset
                             : RemainingOnPath + _net.Line(_edge).Length - _curveOffset;

        /// <summary>Su anki cizginin (hat ya da viraj) sonuna kalan mesafe (m).</summary>
        public float RemainingOnPath => _mover.Forward ? _path.Length - _mover.Distance : _mover.Distance;

        /// <param name="distanceFromA">Baslangic hattinda A ucundan uzaklik (m).</param>
        /// <param name="towardB">true: tren B ucuna dogru bakar.</param>
        public RouteFollower(RailNetwork net, int edge, float distanceFromA, bool towardB,
                             float locoMaxSpeed, float acceleration, float braking, float drag)
        {
            _net = net;
            _edge = edge;
            _locoMaxSpeed = locoMaxSpeed;
            _curve = new Polyline2D(_curveBuffer);
            _path = net.Line(edge);
            _mover = new TrainMover(_path, LimitFor(edge), acceleration, braking, drag);
            _mover.EnterLine(_path, towardB, LimitFor(edge), towardB ? distanceFromA : _path.Length - distanceFromA);
        }

        /// <summary>Onumuzdeki dugum: ilerideki makas/istasyon.</summary>
        public int NodeAhead
        {
            get
            {
                if (_onCurve && _mover.Forward) return _nextFromStart ? _net.B(_nextEdge) : _net.A(_nextEdge);
                if (_onCurve) return !_curveFromForward ? _net.B(_edge) : _net.A(_edge);   // virajda geri
                return _mover.Forward ? _net.B(_edge) : _net.A(_edge);
            }
        }

        /// <summary>A: sol, D: sag. Ayni tarafa tekrar basmak duze alir.</summary>
        public void ToggleChoice(int side) => _choice = _choice == side ? 0 : side;

        /// <summary>
        /// Araba gibi surus: ileri tusu, geri tusu. Gidis yonunun tersine basmak fren yapar;
        /// tren durunca basmaya devam edilirse yon kolu cevrilir ve o yone hizlanir.
        /// </summary>
        public void Drive(bool forwardKey, bool backwardKey, float dt)
        {
            float throttle = 0f, brake = 0f;
            if (forwardKey || backwardKey)
            {
                bool wantNoseFirst = forwardKey;
                if (wantNoseFirst == _noseFirst) throttle = 1f;
                else if (_mover.Speed > 0.05f) brake = 1f;
                else if (_mover.Reverse()) { _noseFirst = wantNoseFirst; throttle = 1f; }   // virajda da olur
            }

            _mover.Tick(throttle, brake, dt);
            if (_onCurve)
            {
                if (_mover.AtEnd)
                {
                    if (_mover.Forward) FinishCurve();   // viraj bitti: yeni hatta
                    else LeaveCurveBackward();           // virajın başına geri geldik: eski hatta, ters yönde
                }
            }
            else
            {
                TryStartCurve();
                if (!_onCurve && _mover.AtEnd) ChangeLine();
            }
        }

        /// <summary>
        /// Govdenin konumu ve burnunun baktigi yon. On ve arka boji cizginin uzerinde; govde
        /// ikisinin ortasinda, aralarindaki dogruya bakar. O(log n).
        /// </summary>
        public void GetBodyPose(out float x, out float z, out float dirX, out float dirZ)
        {
            float sign = _mover.Forward ? 1f : -1f;
            PathPoint(_mover.Distance + sign * BogieHalf, out float fx, out float fz);
            PathPoint(_mover.Distance - sign * BogieHalf, out float rx, out float rz);
            x = (fx + rx) * 0.5f;
            z = (fz + rz) * 0.5f;
            float nose = _noseFirst ? 1f : -1f;
            dirX = (fx - rx) * nose;
            dirZ = (fz - rz) * nose;
            float len = MathF.Sqrt(dirX * dirX + dirZ * dirZ);
            if (len > 1e-4f) { dirX /= len; dirZ /= len; }
        }

        private float LimitFor(int edge) => MathF.Min(_net.MaxSpeed(edge), _locoMaxSpeed);

        // Dugume TurnDistance kala: secilen hat keskin bir aciyla ayriliyorsa viraja gir.
        private void TryStartCurve()
        {
            var line = _net.Line(_edge);
            float remaining = _mover.Forward ? line.Length - _mover.Distance : _mover.Distance;
            if (remaining > TurnDistance || remaining < 3f) return;

            int next = PickLink(NodeAhead, out bool fromStart, out float angle);
            if (next < 0 || MathF.Abs(angle) < StraightAngle) return;

            // Cember yayi: eski hatta trenin yerinde, yeni hatta dugumden ayni mesafede teget.
            // Yaricap = T / tan(aci / 2). Kavsak modelindeki viraj da boyle.
            _mover.GetPose(out float px, out float pz, out float hx, out float hz);
            StartDirection(next, fromStart, 1f, out float ox, out float oz);
            float turn = MathF.Atan2(hx * oz - hz * ox, hx * ox + hz * oz);   // + sol, - sag (radyan)
            float radius = remaining / MathF.Tan(MathF.Abs(turn) * 0.5f);
            _curveSafe = SafeSpeed(radius);
            float side = MathF.Sign(turn);
            float cx = px - hz * radius * side, cz = pz + hx * radius * side;
            float rx = px - cx, rz = pz - cz;
            for (int i = 0; i < CurvePoints; i++)
            {
                float a = turn * i / (CurvePoints - 1);
                float cos = MathF.Cos(a), sin = MathF.Sin(a);
                _curveBuffer[2 * i] = cx + rx * cos - rz * sin;
                _curveBuffer[2 * i + 1] = cz + rx * sin + rz * cos;
            }
            _curve.SetPoints(_curveBuffer);

            _nextEdge = next;
            _nextFromStart = fromStart;
            _curveOffset = remaining;
            _curveFromForward = _mover.Forward;
            _onCurve = true;
            _path = _curve;
            _mover.EnterLine(_curve, true, MathF.Min(LimitFor(_edge), LimitFor(next)));
        }

        // Virajin sonu: yeni hatta, dugumden _curveOffset kadar iceriden devam.
        private void FinishCurve()
        {
            _onCurve = false;
            _edge = _nextEdge;
            _path = _net.Line(_edge);
            _mover.EnterLine(_path, _nextFromStart, LimitFor(_edge), _curveOffset);
            _choice = 0;
        }

        // Virajda durup geri gidince: virajın başlangıcına gelindi. Eski hatta, düğümden _curveOffset
        // uzakta, ters yönde devam. (Önceden virajda geri gidilemiyordu, tren kavşakta kalıyordu.)
        private void LeaveCurveBackward()
        {
            _onCurve = false;
            _path = _net.Line(_edge);
            _mover.EnterLine(_path, !_curveFromForward, LimitFor(_edge), _curveOffset);
            _choice = 0;
        }

        // Hattin sonu: dugumdeki baska bir hatta gec; yoksa cikmaz, dur.
        private void ChangeLine()
        {
            int next = PickLink(NodeAhead, out bool fromStart, out _);
            if (next < 0) { _mover.Stop(); return; }
            _edge = next;
            _path = _net.Line(next);
            _mover.EnterLine(_path, fromStart, LimitFor(next));
            _choice = 0;
        }

        /// <summary>
        /// Dugumden cikan hatlardan secime (sol/duz/sag) en uygun olani. Geri donus ve kullanilamaz
        /// (eski) hatlar atlanir. Ayni koldan cikip sonra ayrilan hatlar icin 200 m ilerideki yon de
        /// hesaba katilir. O(derece).
        /// </summary>
        private int PickLink(int node, out bool fromStart, out float bestAngle)
        {
            bestAngle = 0f;
            fromStart = true;
            _mover.GetPose(out _, out _, out float hx, out float hz);
            int best = -1;
            float bestScore = float.MaxValue;
            var links = _net.Graph.Links(node);
            for (int i = 0; i < links.Count; i++)
            {
                var link = links[i];
                if (link.Edge == _edge || !_net.Usable(link.Edge)) continue;
                StartDirection(link.Edge, link.FromStart, 20f, out float dx, out float dz);
                float angle = Degrees(hx, hz, dx, dz);
                if (MathF.Abs(angle) > MaxTurnAngle) continue;
                if (link.Edge == ForcedEdge)                           // vagonlu geri manevra: geldiğimiz hat
                {
                    best = link.Edge; fromStart = link.FromStart; bestAngle = angle;
                    break;
                }
                if (_choice == 0 && link.Edge == PreferredEdge)       // GPS: oyuncu secmediyse rotadaki hat
                {
                    best = link.Edge; fromStart = link.FromStart; bestAngle = angle;
                    break;
                }
                StartDirection(link.Edge, link.FromStart, 200f, out float fx, out float fz);
                float far = Degrees(hx, hz, fx, fz);
                float score = _choice == 0 ? MathF.Abs(angle) + 0.1f * MathF.Abs(far)
                                           : (angle + 0.1f * far) * _choice;
                if (score < bestScore) { bestScore = score; best = link.Edge; fromStart = link.FromStart; bestAngle = angle; }
            }
            return best;
        }

        // Iki yon arasindaki isaretli aci: + sol, - sag (derece).
        private static float Degrees(float hx, float hz, float dx, float dz) =>
            MathF.Atan2(hx * dz - hz * dx, hx * dx + hz * dz) * (180f / MathF.PI);

        // Bir hatta girdikten 'along' metre sonraki gidis yonu.
        private void StartDirection(int edge, bool fromStart, float along, out float dx, out float dz)
        {
            var line = _net.Line(edge);
            float d = MathF.Min(along, line.Length * 0.5f);
            line.Sample(fromStart ? d : line.Length - d, out _, out _, out dx, out dz);
            if (!fromStart) { dx = -dx; dz = -dz; }
        }

        // Cizginin disina tasan noktalar (hattin ucundan ileri/geri) dogrusal uzatilir.
        private void PathPoint(float d, out float x, out float z)
        {
            float len = _path.Length;
            float c = d < 0f ? 0f : d > len ? len : d;
            _path.Sample(c, out x, out z, out float dx, out float dz);
            float extra = d - c;
            x += dx * extra;
            z += dz * extra;
        }
    }
}
