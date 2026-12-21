using TSim.Collections;
using TSim.Runtime.Core;
using UnityEngine;

namespace TSim.Runtime.Train
{
    public enum RailEventKind { Respawn }

    /// <summary>Zamanlanmış demiryolu olayı: ne olacak ve hangi düğümde (istasyon / makas).</summary>
    public struct RailEvent
    {
        public RailEventKind Kind;
        public int Node;
    }

    /// <summary>
    /// Demiryolu olayları. Olaylar EventScheduler'a (MinHeap) zamanıyla girer; her karede sadece en erkeni
    /// "zamanı geldi mi?" diye sorulur (O(1) bakış, çıkarma O(log n)).
    ///
    /// Raydan çıkma: tren kavşak virajına güvenli hızın üstünde girerse TrainController.Derailed olayı gelir:
    /// ceza kesilir, yüklü işler iptal olur, geri sarma geçmişi silinir (R ile kaçılmasın) ve 3 saniye sonra
    /// en yakın istasyona dönüş olayı planlanır.
    /// </summary>
    [RequireComponent(typeof(TrainController), typeof(TelegraphFeed))]
    public sealed class RailEvents : MonoBehaviour
    {
        [SerializeField, Min(0)] private int derailPenalty = 200;
        [SerializeField, Min(0.5f)] private float respawnDelay = 3f;

        private TrainController _train;
        private TelegraphFeed _feed;
        private MarketController _market;
        private TimeRewind _rewind;
        private readonly EventScheduler<RailEvent> _events = new EventScheduler<RailEvent>(32);

        private void Awake()
        {
            _train = GetComponent<TrainController>();
            _feed = GetComponent<TelegraphFeed>();
            _market = GetComponent<MarketController>();
            _rewind = GetComponent<TimeRewind>();
            _train.Derailed += OnDerailed;
        }

        private void OnDestroy()
        {
            if (_train != null) _train.Derailed -= OnDerailed;
        }

        private void Update()
        {
            if (GameSession.MenuOpen) return;
            while (_events.TryPopDue(Time.time, out RailEvent e)) Handle(e);
        }

        private void Handle(RailEvent e)
        {
            switch (e.Kind)
            {
                case RailEventKind.Respawn:
                    _train.Respawn(e.Node);
                    if (_rewind != null) _rewind.Clear();        // istasyondan önceki yere geri sarılmasın
                    _feed.Post("Back at " + _train.NodeName(e.Node) + ". Slow down before sharp switches!");
                    break;
            }
        }

        // Olay geldiğinde bir kez çalışır (her karede değil): mesaj, ceza, iptal, dönüş planı.
        private void OnDerailed(int speedKmh, int safeKmh)
        {
            _feed.Post("DERAILED! " + speedKmh + " km/h in a " + safeKmh + " km/h curve");
            if (_market != null)
            {
                int lost = _market.FailJobsOnTrain(derailPenalty);
                _feed.Post("Fine " + derailPenalty + (lost > 0 ? ", " + lost + " job(s) lost" : ""));
            }
            if (_rewind != null) _rewind.Clear();
            int station = _train.NearestStation();
            _events.Schedule(new RailEvent { Kind = RailEventKind.Respawn, Node = station }, Time.time + respawnDelay);
        }
    }
}
