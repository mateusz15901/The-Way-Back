using UnityEngine;

namespace TheWayBack.Chapter01
{
    /// <summary>
    /// Places a car on a <see cref="RoadPath"/>: at a distance along it, in its lane, plus any scripted
    /// slide (sideways offset, yaw, roll, pitch, drop). Works out how far the steering wheel should be turned
    /// for the bend it is in and passes that to an optional <see cref="SteeringWheel"/>.
    /// Driven every frame by <see cref="CarRouteTrack"/> on the Timeline, or by calling <see cref="SetState"/>.
    /// </summary>
    public class CarOnRoad : MonoBehaviour
    {
        /// <summary>Where the car is and how it is moving relative to the road. Angles in degrees.</summary>
        public struct State
        {
            /// <summary>Metres from the start of the road.</summary>
            public float distance;
            /// <summary>Metres to the right of the lane centre.</summary>
            public float lateral;
            /// <summary>Nose right of the road direction.</summary>
            public float yaw;
            /// <summary>Positive lifts the right side.</summary>
            public float roll;
            /// <summary>Positive is nose down.</summary>
            public float pitch;
            /// <summary>Metres up (negative drops the car, e.g. into a ditch).</summary>
            public float heave;
            /// <summary>Steering wheel degrees added to what the bend needs (counter-steering). Positive is right.</summary>
            public float extraSteer;
        }

        [SerializeField] private RoadPath road;
        [SerializeField, Tooltip("Metres right of the centre line (drive on the right).")]
        private float laneOffset = 1.75f;
        [SerializeField, Tooltip("Where the car sits before anything drives it.")]
        private float startDistance;

        [Header("Steering")]
        [SerializeField] private SteeringWheel steeringWheel;
        [SerializeField, Tooltip("Front to rear axle, metres.")] private float wheelbase = 2.55f;
        [SerializeField, Tooltip("Steering wheel degrees per degree of front-wheel angle.")] private float steeringRatio = 15f;
        [SerializeField, Tooltip("Metres ahead the driver steers for.")] private float lookAhead = 6f;

        [Header("Body")]
        [SerializeField, Tooltip("Degrees of body roll per g of cornering.")] private float rollPerG = 2.5f;
        [SerializeField, Tooltip("Optional. Kept on the road at the car's distance with no slide applied " +
                                 "(things that follow the road, like the headlights behind, use it).")]
        private Transform roadAnchor;

        private State _state;
        private float _lastDistance;
        private float _speed;
        private bool _hasLast;

        public RoadPath Road => road;
        public State Current => _state;
        /// <summary>Metres per second, measured from the last two states.</summary>
        public float Speed => _speed;

        private void Start()
        {
            if (!_hasLast) SetState(new State { distance = startDistance });
        }

        /// <summary>Moves the car to the given state on the road.</summary>
        public void SetState(State state)
        {
            _state = state;
            if (road == null || road.Count < 2) return;

            float dt = Application.isPlaying ? Time.deltaTime : 0f;
            if (_hasLast && dt > 0f) _speed = Mathf.Lerp(_speed, Mathf.Abs(state.distance - _lastDistance) / dt, 0.2f);
            _lastDistance = state.distance;
            _hasLast = true;

            Vector3 centre = road.Position(state.distance);
            Vector3 forward = road.Tangent(state.distance);
            Vector3 right = road.Right(state.distance);
            Quaternion onRoad = Quaternion.LookRotation(forward, Vector3.up);

            // Lean out of bends a little (lateral g = v² · curvature).
            float curvature = road.Curvature(state.distance);
            float lateralG = _speed * _speed * curvature / 9.81f;
            float bodyRoll = Mathf.Clamp(lateralG * rollPerG, -4f, 4f);

            Vector3 position = centre + right * (laneOffset + state.lateral) + Vector3.up * state.heave;
            Quaternion rotation = onRoad * Quaternion.Euler(state.pitch, state.yaw, state.roll + bodyRoll);
            transform.SetPositionAndRotation(position, rotation);

            if (roadAnchor != null) roadAnchor.SetPositionAndRotation(centre + right * laneOffset, onRoad);

            if (steeringWheel != null)
            {
                float ahead = road.Curvature(state.distance + lookAhead);
                float wheelAngle = Mathf.Atan(wheelbase * ahead) * Mathf.Rad2Deg * steeringRatio;
                steeringWheel.TargetAngle = wheelAngle + state.extraSteer;
            }
        }
    }
}
