# T-Simulator — GDD (Oyun Tasarım Dokümanı)

Boran · 2 Aralık 2026

## 1. High Concept

T-Simulator, ETS2 tarzı 3D bir tren kariyer oyunudur: yük ve yolcu taşıyıp para kazanırsın, kömürlü trenden dizele ve elektrikliye geçerek demiryolu şirketini büyütürsün.

## 2. Core Loop (Temel Oyun Döngüsü)

İş seç → treni kur → sür → teslim et → para kazan → yükselt.

```
İş seç ──► Treni kur ──► Sür ──► Teslim et ──► Yükselt
  ▲                                               │
  └──────── kazanılan para daha kârlı işleri açar ┘
```

## 3. MVP

**Kontroller:** W/S gaz-fren · Fare kamera · E vagon bağla/bırak · M harita · Tab iş panosu · R geri sar · Esc menü

**Temel mekanikler:**

- Raylarda sürüş; her hattın hız limiti var, virajda limiti aşınca raydan çıkılır.
- Vagon ekleme, bırakma ve döner platformda treni çevirme.
- Yük ve yolcu işleri; zamanında teslim para kazandırır.
- Parayla yeni lokomotif ve vagon alma, eski hatları onarma.
- GPS en hızlı rotayı gösterir.

## 4. Win / Lose

- **Kazanma:** ₺2.000.000 şirket değerine ulaşmak ve elektrikli lokomotif sahibi olmak.
- **Kaybetme:** İflas etmek (para biter, borç kapatılamaz).
- **Cezalar:** Geç teslimde ücret kesilir; raydan çıkınca tamir parası ödenir.

## 5. Görsel ve İşitsel Stil

- **Görsel:** Low-poly 3D modeller, dağlar, nehirler, viyadükler ve deniz; ETS2 benzeri arayüz (sağ altta mini harita, hız, yakıt).
- **İşitsel:** Lokomotif motor sesleri, ray tıkırtısı, korna, istasyon anonsları; menüde sakin müzik.

## 6. Out of Box (Kapsam Dışı)

Çok oyunculu mod, kabin içi kamera, haritada başka trenler, yürüyen yolcular, gece-gündüz ve hava durumu, hikâye modu, mobil sürüm.
