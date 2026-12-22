using TSim.Collections;

namespace TSim.Simulation
{
    /// <summary>
    /// İstasyon peronlarındaki yük sırası: her istasyonun kendi kuyruğu var (FIFO).
    /// Perona önce gelen yük trene önce biner. İçeride kendi RingQueue'muz kullanılır.
    /// </summary>
    public sealed class PlatformQueue
    {
        private readonly RingQueue<int>[] _waiting;

        public PlatformQueue(int stationCount)
        {
            _waiting = new RingQueue<int>[stationCount];
            for (int i = 0; i < stationCount; i++)
                _waiting[i] = new RingQueue<int>(4);
        }

        /// <summary>Yük perona geldi, sıranın sonuna girer. O(1) amortize.</summary>
        public void Arrive(int station, int jobId)
        {
            _waiting[station].Enqueue(jobId);
        }

        /// <summary>Sıranın başındaki yük trene biner. Sıra boşsa false. O(1).</summary>
        public bool TryBoard(int station, out int jobId)
        {
            return _waiting[station].TryDequeue(out jobId);
        }

        /// <summary>Sıradaki yüke bakar ama çıkarmaz. O(1).</summary>
        public bool TryPeekNext(int station, out int jobId)
        {
            return _waiting[station].TryPeek(out jobId);
        }

        /// <summary>Bu istasyonda kaç yük bekliyor. O(1).</summary>
        public int Waiting(int station) => _waiting[station].Count;
    }
}