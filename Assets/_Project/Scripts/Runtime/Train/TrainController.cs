using TSim.Runtime.World;
using TSim.Simulation;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TSim.Runtime.Train
{
    /// <summary>
    /// Ince Unity katmani: klavyeyi okur, hesabi TrainMover'a (saf C#) yaptirir,
    /// cikan konumu ve yonu tren modeline uygular. Fizik burada degil, TrainMover'da.
    /// </summary>
    public sealed class TrainController : MonoBehaviour
    {
        [SerializeField] private WorldBuilder world;
        [SerializeField] private GameObject locomotiveModel;
        [SerializeField] private int startLine = 0;                 // 0 = Merkez - Ciftlikler ana hatti
        [SerializeField] private float acceleration = 0.6f;         // m/s^2
        [SerializeField] private float braking = 1.5f;             // m/s^2
        [SerializeField] private float drag = 0.08f;               // m/s^2
        [SerializeField] private bool flipModel;                   // model ters duruyorsa isaretle

        private TrainMover _mover;
        private Transform _model;
        private Light _headlight;

        public TrainMover Mover => _mover;

        // Start, butun OnEnable'lardan sonra calisir; dunya o sirada kurulmus olur.
        private void Start()
        {
            if (world == null || world.LineCount == 0)
            {
                Debug.LogError("TrainController: dunya kurulu degil.");
                enabled = false;
                return;
            }

            var line = world.Line(startLine);
            float maxSpeed = world.Map.Edges[startLine].Speed / 3.6f;   // km/h -> m/s
            _mover = new TrainMover(line, maxSpeed, acceleration, braking, drag);
            _model = SpawnModel();
            _headlight = MakeHeadlight();
            ApplyPose(true);
        }

        private void Update()
        {
            var kb = Keyboard.current;
            float throttle = kb != null && kb.wKey.isPressed ? 1f : 0f;
            float brake = kb != null && kb.sKey.isPressed ? 1f : 0f;

            _mover.Tick(throttle, brake, Time.deltaTime);
            ApplyPose(false);
            if (_headlight != null) _headlight.enabled = DayNightCycle.Daylight < 0.5f;   // gece far yanar
        }

        private void ApplyPose(bool snap)
        {
            _mover.GetPose(out float x, out float z, out float dx, out float dz);
            transform.position = new Vector3(x, 0f, z);              // ray ustu y = 0
            var target = Quaternion.LookRotation(new Vector3(dx, 0f, dz));
            // Hat kisa parcalardan olusuyor; donusu yumusatmak icin hedefe dogru kaydir.
            transform.rotation = snap ? target : Quaternion.Slerp(transform.rotation, target, 8f * Time.deltaTime);
        }

        private Light MakeHeadlight()
        {
            var go = new GameObject("Far");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, 3f, 9f);
            go.transform.localRotation = Quaternion.Euler(6f, 0f, 0f);
            var l = go.AddComponent<Light>();
            l.type = LightType.Spot;
            l.range = 180f;
            l.spotAngle = 40f;
            l.intensity = 40f;
            l.color = new Color(1f, 0.95f, 0.8f);
            l.enabled = false;
            return l;
        }

        // Modeli, uzun ekseni ileri bakacak ve tabani raya oturacak sekilde yerlestir.
        private Transform SpawnModel()
        {
            if (locomotiveModel == null) return null;
            var go = Instantiate(locomotiveModel, transform);
            var t = go.transform;
            t.localPosition = Vector3.zero;
            t.localRotation = Quaternion.identity;
            t.localScale = Vector3.one * world.ModelScale;

            Bounds b = LocalBounds(go);
            float yaw = b.size.x > b.size.z ? 90f : 0f;
            if (flipModel) yaw += 180f;
            t.localRotation = Quaternion.Euler(0f, yaw, 0f);
            b = LocalBounds(go);
            t.localPosition = new Vector3(-b.center.x, -b.min.y, -b.center.z);
            return t;
        }

        private Bounds LocalBounds(GameObject go)
        {
            var renderers = go.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return new Bounds();
            Bounds world = renderers[0].bounds;
            foreach (var r in renderers) world.Encapsulate(r.bounds);
            Vector3 c = transform.InverseTransformPoint(world.center);
            Vector3 s = transform.InverseTransformVector(world.size);
            return new Bounds(c, new Vector3(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z)));
        }
    }
}
