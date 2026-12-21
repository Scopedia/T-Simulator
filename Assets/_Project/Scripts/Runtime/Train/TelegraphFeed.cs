using System;
using TSim.Collections;
using UnityEngine;

namespace TSim.Runtime.Train
{
    /// <summary>
    /// Telsiz / telgraf akışı (slayt 12: "TelegraphFeed, C# events"). Oyunda olan önemli şeyler (raydan çıkma,
    /// ceza, engel uyarısı...) buraya Post edilir; dinleyen ekranlar Posted olayına abone olur.
    /// Son mesajlar RingQueue'da tutulur (dolunca en eskisi atılır). Post O(1); Update'te hiçbir şey yapmaz.
    /// </summary>
    public sealed class TelegraphFeed : MonoBehaviour
    {
        [SerializeField, Min(1)] private int keep = 4;

        private RingQueue<string> _log;

        /// <summary>Yeni mesaj geldi (HUD buna abone olur).</summary>
        public event Action<string> Posted;

        public int Count => _log == null ? 0 : _log.Count;

        private void Awake() => _log = new RingQueue<string>(keep);

        public void Post(string message)
        {
            if (_log == null) _log = new RingQueue<string>(keep);
            if (_log.Count >= keep) _log.TryDequeue(out _);     // en eski mesaj gitsin
            _log.Enqueue(message);
            Posted?.Invoke(message);
        }

        /// <summary>
        /// Mesajları eskiden yeniye 'into' dizisine kopyalar, kaç tane olduğunu döndürür. Kuyruk bozulmasın diye
        /// her mesaj çıkarılıp sona geri konur. O(n); sadece yeni mesaj gelince çağrılır.
        /// </summary>
        public int CopyTo(string[] into)
        {
            int n = _log == null ? 0 : _log.Count;
            for (int i = 0; i < n; i++)
            {
                _log.TryDequeue(out string m);
                if (i < into.Length) into[i] = m;
                _log.Enqueue(m);
            }
            return Math.Min(n, into.Length);
        }
    }
}
