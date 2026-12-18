using UnityEngine;

namespace TheWayBack.Chapter01
{
    /// <summary>
    /// Turns a steering wheel mesh about its column towards <see cref="TargetAngle"/>, with the speed limit and
    /// slight lag of a real driver's hands, and tells hand IK where points on the rim are as it turns.
    /// Put it on the car root and point 'wheel' at the wheel mesh (its pivot must be the hub).
    /// </summary>
    public class SteeringWheel : MonoBehaviour
    {
        [SerializeField, Tooltip("The wheel mesh. Its pivot must be at the hub.")] private Transform wheel;
        [SerializeField, Tooltip("Column direction in the car root's space, pointing from the hub towards the driver.")]
        private Vector3 columnTowardsDriver = new Vector3(0f, 0.4226f, -0.9063f); // column tilted 25° from vertical
        [SerializeField, Tooltip("Rim radius to the middle of the grip, metres.")] private float rimRadius = 0.183f;
        [SerializeField, Tooltip("Thickness of the rim tube (radius), metres.")] private float rimThickness = 0.02f;

        [Header("Motion")]
        [SerializeField, Tooltip("Seconds to settle on a new angle.")] private float smoothTime = 0.12f;
        [SerializeField, Tooltip("Fastest the hands can turn it, degrees per second.")] private float maxSpeed = 900f;
        [SerializeField] private float maxAngle = 540f;

        private Quaternion _restLocal;
        private bool _hasRest;
        private float _angle, _velocity;

        /// <summary>Degrees the wheel should turn to. Positive is clockwise from the driver's seat (turning right).</summary>
        public float TargetAngle { get; set; }
        /// <summary>Degrees the wheel is turned right now.</summary>
        public float Angle => _angle;
        public float RimRadius => rimRadius;
        public float RimThickness => rimThickness;
        public Transform Wheel => wheel;

        private void Awake() => CaptureRest();

        private void CaptureRest()
        {
            if (_hasRest || wheel == null) return;
            _restLocal = wheel.localRotation;
            _hasRest = true;
        }

        private void LateUpdate()
        {
            if (wheel == null) return;
            CaptureRest();
            float target = Mathf.Clamp(TargetAngle, -maxAngle, maxAngle);
            _angle = Application.isPlaying
                ? Mathf.SmoothDamp(_angle, target, ref _velocity, smoothTime, maxSpeed)
                : target;
            Vector3 axisWorld = transform.TransformDirection(columnTowardsDriver.normalized);
            Vector3 axisParent = wheel.parent != null ? wheel.parent.InverseTransformDirection(axisWorld) : axisWorld;
            wheel.localRotation = Quaternion.AngleAxis(_angle, axisParent) * _restLocal;
        }

        /// <summary>Unit column direction (world) pointing from the hub towards the driver.</summary>
        public Vector3 TowardsDriver => transform.TransformDirection(columnTowardsDriver.normalized);

        /// <summary>
        /// A point on the middle of the rim tube, at a clock angle measured on the wheel itself (so it turns with it).
        /// 0° is the top of the wheel when straight, 90° is the right-hand side (3 o'clock), -90° the left.
        /// </summary>
        /// <param name="radial">Unit vector from the hub out through that point.</param>
        public Vector3 RimPoint(float clockDegrees, out Vector3 radial)
        {
            Vector3 n = TowardsDriver;
            Vector3 hub = wheel != null ? wheel.position : transform.position;
            // Wheel "up" (12 o'clock) and "right" (3 o'clock) when straight, in the column's plane.
            Vector3 up = Vector3.ProjectOnPlane(transform.up, n).normalized;
            Vector3 right = Vector3.Cross(n, up).normalized; // n points at the driver, so this is the driver's right
            float a = (clockDegrees + _angle) * Mathf.Deg2Rad;
            radial = (up * Mathf.Cos(a) + right * Mathf.Sin(a)).normalized;
            return hub + radial * rimRadius;
        }
    }
}
