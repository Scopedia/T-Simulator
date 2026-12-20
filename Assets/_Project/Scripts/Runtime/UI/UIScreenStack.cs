using TSim.Collections;
using UnityEngine;

namespace TSim.Runtime.UI
{
    /// <summary>
    /// Menü ekranları yığını (README: "menü geri" = Stack). Yeni ekran açılınca üstteki gizlenip yığına
    /// girer; Geri / Esc en üsttekini kapatır ve bir öncekini geri getirir. Kendi ArrayStack'imiz.
    /// Push / Pop: O(1) amortized.
    /// </summary>
    public sealed class UIScreenStack
    {
        private readonly ArrayStack<GameObject> _below = new ArrayStack<GameObject>(8);  // alttaki (gizli) ekranlar
        private GameObject _top;                                                          // görünen ekran

        public GameObject Top => _top;
        public int Depth => _top == null ? 0 : _below.Count + 1;

        /// <summary>Yeni ekranı aç; görüneni gizle ve yığına koy.</summary>
        public void Push(GameObject screen)
        {
            if (_top != null)
            {
                _top.SetActive(false);
                _below.Push(_top);
            }
            _top = screen;
            _top.SetActive(true);
        }

        /// <summary>Görüneni kapat, bir öncekini göster. Ekran yoksa false.</summary>
        public bool Pop()
        {
            if (_top == null) return false;
            _top.SetActive(false);
            if (_below.TryPop(out _top)) _top.SetActive(true);
            else _top = null;
            return true;
        }

        /// <summary>Bütün ekranları kapat.</summary>
        public void Clear()
        {
            while (Pop()) { }
        }
    }
}
