using UnityEngine;
using UnityEngine.InputSystem;

namespace TSim.Runtime.Train
{
    /// <summary>
    /// 3. sahis kamera: hedefin arkasinda ve yukarisinda durur, yumusak takip eder.
    /// Sag fare tusu basiliyken fareyle etrafinda doner, tekerlekle yaklasir/uzaklasir.
    /// </summary>
    public sealed class FollowCamera : MonoBehaviour
    {
        [SerializeField] private Transform target;
        [SerializeField] private float distance = 28f;
        [SerializeField] private float height = 9f;
        [SerializeField] private float smooth = 6f;

        private float _orbit;   // derece, hedefin arkasindan saga/sola

        public void SetTarget(Transform t) => target = t;

        private void LateUpdate()
        {
            if (target == null) return;
            var mouse = Mouse.current;
            if (mouse != null)
            {
                if (mouse.rightButton.isPressed) _orbit += mouse.delta.ReadValue().x * 0.2f;
                distance = Mathf.Clamp(distance - mouse.scroll.ReadValue().y * 0.01f, 10f, 80f);
            }

            Vector3 back = Quaternion.Euler(0f, _orbit, 0f) * -target.forward;
            Vector3 wanted = target.position + back * distance + Vector3.up * height;
            transform.position = Vector3.Lerp(transform.position, wanted, smooth * Time.deltaTime);
            transform.LookAt(target.position + Vector3.up * 3f);
        }
    }
}
