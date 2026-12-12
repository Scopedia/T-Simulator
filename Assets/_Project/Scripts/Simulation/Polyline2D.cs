namespace TSim.Simulation
{
    /// <summary>
    /// Yatay duzlemde (x, z) kirik cizgi: ray guzergahlari ve nehirler.
    /// Kurulum O(n), Sample O(log n) (ikili arama).
    /// Unity'ye bagimli degil; sadece float ile calisir.
    /// </summary>
    public sealed class Polyline2D
    {
        private readonly float[] _x;
        private readonly float[] _z;
        private readonly float[] _cum;   // _cum[i] = basindan i. noktaya kadar olan yol uzunlugu

        public int PointCount => _x.Length;
        public float Length => _cum[_cum.Length - 1];
        public float X(int i) => _x[i];
        public float Z(int i) => _z[i];

        /// <param name="xz">x0, z0, x1, z1, ... seklinde duz dizi.</param>
        public Polyline2D(float[] xz)
        {
            int n = xz.Length / 2;
            _x = new float[n];
            _z = new float[n];
            _cum = new float[n];
            SetPoints(xz);
        }

        /// <summary>
        /// Ayni sayida noktayla cizgiyi yeniden kurar; yeni dizi ayirmaz (sifir GC).
        /// Kavsak virajlari her seferinde ayni nesneyi yeniden kullanir. O(n).
        /// </summary>
        public void SetPoints(float[] xz)
        {
            int n = _x.Length;
            if (xz.Length != n * 2) throw new System.ArgumentException("Nokta sayisi degisemez.");
            for (int i = 0; i < n; i++)
            {
                _x[i] = xz[2 * i];
                _z[i] = xz[2 * i + 1];
                if (i == 0) { _cum[0] = 0f; continue; }
                float dx = _x[i] - _x[i - 1];
                float dz = _z[i] - _z[i - 1];
                _cum[i] = _cum[i - 1] + (float)System.Math.Sqrt(dx * dx + dz * dz);
            }
        }

        /// <summary>
        /// Basindan 'distance' metre uzaktaki noktayi ve oradaki yonu (birim vektor) verir. O(log n).
        /// </summary>
        public void Sample(float distance, out float x, out float z, out float dirX, out float dirZ)
        {
            if (distance <= 0f) distance = 0f;
            if (distance >= Length) distance = Length;

            // Ikili arama: _cum[lo] <= distance <= _cum[lo + 1] olan parcayi bul.
            int lo = 0, hi = _cum.Length - 1;
            while (hi - lo > 1)
            {
                int mid = (lo + hi) / 2;
                if (_cum[mid] <= distance) lo = mid; else hi = mid;
            }

            float segLen = _cum[hi] - _cum[lo];
            float t = segLen > 0f ? (distance - _cum[lo]) / segLen : 0f;
            float sx = _x[hi] - _x[lo];
            float sz = _z[hi] - _z[lo];

            x = _x[lo] + sx * t;
            z = _z[lo] + sz * t;

            float len = (float)System.Math.Sqrt(sx * sx + sz * sz);
            dirX = len > 0f ? sx / len : 0f;
            dirZ = len > 0f ? sz / len : 1f;
        }
    }
}
