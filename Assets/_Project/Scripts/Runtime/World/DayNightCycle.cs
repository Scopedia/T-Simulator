using UnityEngine;
using UnityEngine.InputSystem;

namespace TSim.Runtime.World
{
    /// <summary>
    /// Gece-gunduz: gunes isigini saate gore dondurur; isik rengi, ortam isigi ve sis rengi
    /// gunun saatine gore degisir. Gece ay isigi devreye girer.
    /// T tusu zamani 30 kat hizlandirir (denemek icin).
    /// </summary>
    [RequireComponent(typeof(Light))]
    public sealed class DayNightCycle : MonoBehaviour
    {
        [SerializeField, Range(0f, 24f)] private float hour = 9f;
        [SerializeField, Min(1f)] private float dayLengthMinutes = 20f;   // oyunda bir gun kac gercek dakika
        [SerializeField] private float sunYaw = 30f;

        // Renkler sabit (sahnede kayitli eski degerler araya girmesin diye Inspector'da degil).
        private static readonly Color noonLight = new Color(1f, 0.96f, 0.88f);
        private static readonly Color sunsetLight = new Color(1f, 0.55f, 0.28f);
        private static readonly Color daySky = new Color(0.62f, 0.72f, 0.85f);
        private static readonly Color nightSky = new Color(0.07f, 0.075f, 0.09f);
        private static readonly Color dayFog = new Color(0.74f, 0.80f, 0.86f);
        private static readonly Color nightFog = new Color(0.05f, 0.055f, 0.065f);

        private Light _sun;
        private Light _moon;

        /// <summary>0 = karanlik gece, 1 = tam gunduz. Diger sistemler (tren fari gibi) bunu okur.</summary>
        public static float Daylight { get; private set; } = 1f;
        public float Hour => hour;

        private void Awake()
        {
            _sun = GetComponent<Light>();
            _sun.type = LightType.Directional;
            RenderSettings.sun = _sun;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;

            var moonGo = new GameObject("Ay");
            moonGo.transform.SetParent(transform.parent, false);
            _moon = moonGo.AddComponent<Light>();
            _moon.type = LightType.Directional;
            _moon.color = new Color(0.75f, 0.8f, 0.9f);
            _moon.shadows = LightShadows.None;
            Apply();
        }

        private void Update()
        {
            float speed = Keyboard.current != null && Keyboard.current.tKey.isPressed ? 30f : 1f;
            hour += Time.deltaTime * speed * 24f / (dayLengthMinutes * 60f);
            if (hour >= 24f) hour -= 24f;
            Apply();
        }

        private void Apply()
        {
            // Saat 6'da gunes dogar (0 derece), 12'de tepede (90), 18'de batar (180).
            float angle = (hour - 6f) / 24f * 360f;
            transform.rotation = Quaternion.Euler(angle, sunYaw, 0f);

            float height = Mathf.Sin(angle * Mathf.Deg2Rad);          // -1 gece yarisi, +1 oglen
            float day = Mathf.Clamp01((height + 0.1f) / 0.35f);         // ufkun biraz altindan baslayarak acilir
            Daylight = day;

            _sun.intensity = Mathf.Lerp(0f, 1.3f, day);
            _sun.color = Color.Lerp(sunsetLight, noonLight, Mathf.Clamp01(height * 2.5f));
            _sun.shadows = day > 0.05f ? LightShadows.Soft : LightShadows.None;

            _moon.transform.rotation = Quaternion.Euler(angle + 180f, sunYaw, 0f);
            // ay sadece gunes iyice batinca, yavasca devreye girer (alacakaranlikta mavi patlama olmasin)
            _moon.intensity = Mathf.Lerp(0.15f, 0f, Mathf.Clamp01(day * 3f));

            Color sky = Color.Lerp(nightSky, daySky, day);
            if (height > -0.1f && height < 0.25f)                       // gun dogumu / batimi kizilligi
                sky = Color.Lerp(sky, sunsetLight * 0.8f, 0.35f * (1f - Mathf.Abs(height - 0.07f) / 0.18f));
            RenderSettings.ambientSkyColor = sky;
            RenderSettings.ambientEquatorColor = sky * 0.8f;
            RenderSettings.ambientGroundColor = sky * 0.4f;
            RenderSettings.fogColor = Color.Lerp(nightFog, dayFog, day);
        }

        // Gecici: sol ustte saat. HUD gelince oraya tasinacak.
        private void OnGUI()
        {
            int h = (int)hour, m = (int)((hour - h) * 60f);
            GUI.Label(new Rect(12, 10, 260, 24), $"Saat {h:00}:{m:00}   (T: zamani hizlandir)");
        }
    }
}
