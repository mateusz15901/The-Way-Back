using UnityEngine;

namespace TheWayOut.Jack.House
{
    /// <summary>
    /// Spins the wheels of a vehicle as it moves and turns the front ones a little in bends. Finds the child nodes named
    /// <c>Wheel_FXPos</c>, <c>Wheel_FXNeg</c> (front) and <c>Wheel_RXPos</c>, <c>Wheel_RXNeg</c> (rear); each has its origin on the axle and
    /// spins about its local X. Put it on the vehicle root; it works from how the root moves and turns, so it needs no other wiring.
    /// </summary>
    public class VehicleWheels : MonoBehaviour
    {
        [SerializeField] private float wheelRadius = 0.326f;
        [Tooltip("Most the front wheels turn, in degrees.")]
        [SerializeField] private float maxSteer = 18f;
        [Tooltip("Degrees of wheel turn per degree per second of the van's own turning.")]
        [SerializeField] private float steerPerYawRate = 0.6f;

        private Transform _ref;     // what moves: the parent if there is one (the body may be tilted by a suspension), else this
        private Transform[] _wheels;
        private bool[] _front;
        private float[] _spin;
        private Vector3 _lastPos;
        private float _lastYaw;
        private float _steer;

        private void Awake()
        {
            _ref = transform.parent != null ? transform.parent : transform;
            var list = new System.Collections.Generic.List<Transform>();
            var front = new System.Collections.Generic.List<bool>();
            foreach (var t in GetComponentsInChildren<Transform>(true))
                if (t.name.StartsWith("Wheel_")) { list.Add(t); front.Add(t.name.StartsWith("Wheel_F")); }
            _wheels = list.ToArray();
            _front = front.ToArray();
            _spin = new float[_wheels.Length];
        }

        private void OnEnable()
        {
            _ref = transform.parent != null ? transform.parent : transform;
            _lastPos = _ref.position;
            _lastYaw = _ref.eulerAngles.y;
            _steer = 0f;
        }

        private void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f || _wheels == null) return;

            Vector3 delta = _ref.position - _lastPos;
            float signed = Vector3.Dot(delta, _ref.forward);       // negative when reversing
            _lastPos = _ref.position;

            float yaw = _ref.eulerAngles.y;
            float yawRate = Mathf.DeltaAngle(_lastYaw, yaw) / dt;
            _lastYaw = yaw;
            float target = Mathf.Clamp(yawRate * steerPerYawRate, -maxSteer, maxSteer);
            _steer = Mathf.Lerp(_steer, target, 1f - Mathf.Exp(-6f * dt));

            float spinDelta = signed / wheelRadius * Mathf.Rad2Deg;
            for (int i = 0; i < _wheels.Length; i++)
            {
                _spin[i] = Mathf.Repeat(_spin[i] + spinDelta, 360f);
                // Spin about the axle (local X), then turn the front ones about the vertical (local Y).
                _wheels[i].localRotation = Quaternion.Euler(0f, _front[i] ? _steer : 0f, 0f) * Quaternion.Euler(_spin[i], 0f, 0f);
            }
        }
    }
}
