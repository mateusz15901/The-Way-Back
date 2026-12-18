using UnityEngine;

namespace TheWayBack.Chapter01
{
    /// <summary>
    /// Keeps a seated character's hands wrapped round a steering wheel rim: two-bone arm IK puts each palm on the
    /// rim, the hand is turned so the fingers point over the rim, and the fingers are curled round it once.
    /// Runs after animation every frame, so the hands follow the wheel as it turns.
    /// Put it on the character's root (the one holding the rigged model). Bones are found by Humanoid mapping,
    /// falling back to the MPFB/Unreal names (upperarm_l, hand_l, index_01_l ...).
    /// </summary>
    [DefaultExecutionOrder(100)] // after SteeringWheel has turned the wheel this frame
    public class SteeringWheelGrip : MonoBehaviour
    {
        /// <summary>Where the wheel is, independent of whether a <see cref="SteeringWheel"/> component exists.</summary>
        public struct WheelFrame
        {
            public Vector3 hub;
            /// <summary>Column direction, unit, pointing from the hub to the driver.</summary>
            public Vector3 towardsDriver;
            /// <summary>12 o'clock with the wheel straight, unit, in the wheel's plane.</summary>
            public Vector3 up;
            public float radius, thickness, angle;

            public Vector3 RimPoint(float clockDegrees, out Vector3 radial)
            {
                Vector3 right = Vector3.Cross(towardsDriver, up).normalized;
                float a = (clockDegrees + angle) * Mathf.Deg2Rad;
                radial = (up * Mathf.Cos(a) + right * Mathf.Sin(a)).normalized;
                return hub + radial * radius;
            }

            public static WheelFrame From(SteeringWheel wheel)
            {
                Vector3 n = wheel.TowardsDriver;
                return new WheelFrame
                {
                    hub = wheel.Wheel != null ? wheel.Wheel.position : wheel.transform.position,
                    towardsDriver = n,
                    up = Vector3.ProjectOnPlane(wheel.transform.up, n).normalized,
                    radius = wheel.RimRadius,
                    thickness = wheel.RimThickness,
                    angle = wheel.Angle,
                };
            }
        }

        [SerializeField] private SteeringWheel wheel;

        [Header("Grip")]
        [SerializeField, Tooltip("Where the right hand holds the rim, degrees clockwise from 12 o'clock (90 = quarter to three). " +
                                 "The left hand mirrors it.")]
        private float gripClock = 72f;
        [SerializeField, Tooltip("How far the palm faces forward (away from the driver) rather than straight at the hub, degrees.")]
        private float palmForward = 20f;
        [SerializeField, Tooltip("Where along the hand (wrist 0 .. knuckles 1) the rim sits in the palm.")]
        private float gripAlongHand = 0.8f;
        [SerializeField, Tooltip("Palm surface distance from the hand bone, metres.")] private float palmDepth = 0.022f;
        [SerializeField, Tooltip("Elbow direction in the character's space (x is mirrored for the left arm).")]
        private Vector3 elbowHint = new Vector3(0.8f, -0.8f, -0.15f);

        [Header("Fingers (degrees per joint, applied once)")]
        [SerializeField] private Vector3 fingerCurl = new Vector3(50f, 72f, 45f);
        [SerializeField] private Vector3 thumbCurl = new Vector3(10f, 20f, 15f);
        [SerializeField, HideInInspector] private bool fingersCurled;

        [Header("Posture")]
        [SerializeField, Tooltip("If the wheel is out of comfortable reach, slide the body forward in the seat up to this many metres (once). " +
                                 "Off by default: the driver's seat is placed so he reaches with his back on the seat (PrefabBuilder.DriverSeatZ).")]
        private float maxSeatSlide;
        [SerializeField, Tooltip("Arm stretch (target distance / arm length) to aim for. Below 1 keeps the elbows bent.")]
        private float comfortableReach = 0.86f;
        [SerializeField, Range(0f, 1f), Tooltip("Share of the wrist's twist given to the forearm, so the wrist doesn't wring like a sweet wrapper.")]
        private float forearmTwistShare = 0.5f;
        [SerializeField, HideInInspector] private bool postureAdjusted;

        [Header("Bones (filled in automatically)")]
        [SerializeField] private Transform upperL, lowerL, handL, upperR, lowerR, handR;

        public SteeringWheel Wheel { get => wheel; set => wheel = value; }

        private void LateUpdate()
        {
            if (wheel == null) return;
            Solve(WheelFrame.From(wheel));
        }

        /// <summary>Poses the hands on the given wheel now (also used by the editor builders).</summary>
        public void Solve(WheelFrame frame)
        {
            if (!ResolveBones()) return;
            if (!postureAdjusted)
            {
                SlideIntoReach(frame);
                postureAdjusted = true;
            }
            if (!fingersCurled)
            {
                CurlFingers("l");
                CurlFingers("r");
                fingersCurled = true;
            }
            GripArm(upperR, lowerR, handR, "r", +1f, frame);
            GripArm(upperL, lowerL, handL, "l", -1f, frame);
        }

        // ------------------------------------------------------------------ arms and hands

        private void GripArm(Transform upper, Transform lower, Transform hand, string s, float side, WheelFrame frame)
        {
            Transform index = Bone($"index_01_{s}"), middle = Bone($"middle_01_{s}"), pinky = Bone($"pinky_01_{s}");
            if (index == null || middle == null || pinky == null) return;

            Vector3 wristTarget = WristTarget(frame, side, hand, middle, out Vector3 fingers, out Vector3 palm);

            Vector3 hint = transform.TransformDirection(new Vector3(elbowHint.x * side, elbowHint.y, elbowHint.z));
            TwoBoneIK(upper, lower, hand, wristTarget, hint);

            // Turn the hand: current (fingers, palm) frame -> wanted frame.
            Vector3 f0 = middle.position - hand.position;
            Vector3 k0 = pinky.position - index.position;
            Vector3 p0 = side > 0f ? Vector3.Cross(k0, f0) : Vector3.Cross(f0, k0);
            if (f0.sqrMagnitude < 1e-8f || p0.sqrMagnitude < 1e-8f) return;
            Quaternion current = Quaternion.LookRotation(f0, p0);
            Quaternion wanted = Quaternion.LookRotation(fingers, palm);
            Quaternion delta = wanted * Quaternion.Inverse(current);
            Quaternion target = delta * hand.rotation;

            // Give part of the twist about the forearm to the forearm itself (it turns about the line through the
            // wrist, so the hand stays where the IK put it), then set the hand's final rotation.
            Vector3 forearm = (hand.position - lower.position).normalized;
            if (forearmTwistShare > 0f && forearm.sqrMagnitude > 0.5f)
            {
                Quaternion twist = TwistAbout(delta, forearm);
                lower.rotation = Quaternion.Slerp(Quaternion.identity, twist, forearmTwistShare) * lower.rotation;
            }
            hand.rotation = target;
        }

        /// <summary>Where the wrist (hand bone) must be for the palm to sit on the rim, and the wanted hand directions.</summary>
        private Vector3 WristTarget(WheelFrame frame, float side, Transform hand, Transform middle, out Vector3 fingers, out Vector3 palm)
        {
            Vector3 rimCentre = frame.RimPoint(side * gripClock, out Vector3 radial);
            Vector3 n = frame.towardsDriver;
            // Palm faces in towards the hub and a little forward; fingers reach forward over the rim.
            palm = (-radial * Mathf.Cos(palmForward * Mathf.Deg2Rad) - n * Mathf.Sin(palmForward * Mathf.Deg2Rad)).normalized;
            fingers = Vector3.ProjectOnPlane(-n, palm).normalized;
            float handLength = Vector3.Distance(hand.position, middle.position);
            Vector3 contact = rimCentre - palm * frame.thickness;              // rim surface touching the palm
            return contact - fingers * (handLength * gripAlongHand) - palm * palmDepth;
        }

        /// <summary>
        /// Moves the body (the rigged model under this root) forward in the seat in small steps until both hands can
        /// reach the rim with bent elbows. The spine is left alone, so he sits upright.
        /// </summary>
        private void SlideIntoReach(WheelFrame frame)
        {
            var animator = GetComponentInChildren<Animator>();
            Transform body = animator != null ? animator.transform : (transform.childCount > 0 ? transform.GetChild(0) : null);
            Transform middleL = Bone("middle_01_l"), middleR = Bone("middle_01_r");
            if (body == null || body == transform || middleL == null || middleR == null) return;

            float Stretch(Transform upper, Transform lower, Transform hand, Transform middle, float side)
            {
                float reach = Vector3.Distance(upper.position, lower.position) + Vector3.Distance(lower.position, hand.position);
                Vector3 target = WristTarget(frame, side, hand, middle, out _, out _);
                return reach > 1e-4f ? Vector3.Distance(upper.position, target) / reach : 0f;
            }

            const float step = 0.01f;
            for (float slid = 0f; slid < maxSeatSlide; slid += step)
            {
                float worst = Mathf.Max(Stretch(upperL, lowerL, handL, middleL, -1f), Stretch(upperR, lowerR, handR, middleR, 1f));
                if (worst <= comfortableReach) break;
                body.position += transform.forward * step;
            }
        }

        /// <summary>Places 'hand' at 'target' (world) by bending upper/lower; 'hint' is where the elbow should point.</summary>
        public static void TwoBoneIK(Transform upper, Transform lower, Transform hand, Vector3 target, Vector3 hint)
        {
            Vector3 root = upper.position;
            float a = Vector3.Distance(upper.position, lower.position);
            float c = Vector3.Distance(lower.position, hand.position);
            Vector3 toTarget = target - root;
            float d = Mathf.Clamp(toTarget.magnitude, 0.01f, a + c - 0.001f);
            Vector3 dir = toTarget.normalized;
            float cosA = Mathf.Clamp((a * a + d * d - c * c) / (2f * a * d), -1f, 1f);
            float sinA = Mathf.Sqrt(1f - cosA * cosA);
            Vector3 bend = Vector3.ProjectOnPlane(hint, dir).normalized;
            Vector3 elbow = root + dir * (a * cosA) + bend * (a * sinA);
            Aim(upper, lower.position - upper.position, elbow - root);
            Aim(lower, hand.position - lower.position, root + dir * d - lower.position);
        }

        /// <summary>The part of rotation 'q' that turns about 'axis' (swing-twist decomposition).</summary>
        private static Quaternion TwistAbout(Quaternion q, Vector3 axis)
        {
            Vector3 v = new Vector3(q.x, q.y, q.z);
            Vector3 p = Vector3.Project(v, axis);
            var twist = new Quaternion(p.x, p.y, p.z, q.w);
            float m = Mathf.Sqrt(twist.x * twist.x + twist.y * twist.y + twist.z * twist.z + twist.w * twist.w);
            if (m < 1e-6f) return Quaternion.identity;
            return new Quaternion(twist.x / m, twist.y / m, twist.z / m, twist.w / m);
        }

        private static void Aim(Transform bone, Vector3 current, Vector3 wanted)
        {
            if (current.sqrMagnitude < 1e-10f || wanted.sqrMagnitude < 1e-10f) return;
            bone.rotation = Quaternion.FromToRotation(current, wanted) * bone.rotation;
        }

        // ------------------------------------------------------------------ fingers

        private void CurlFingers(string s)
        {
            Transform hand = Bone($"hand_{s}"), index = Bone($"index_01_{s}"), middle = Bone($"middle_01_{s}"), pinky = Bone($"pinky_01_{s}");
            if (hand == null || index == null || middle == null || pinky == null) return;
            Vector3 f0 = middle.position - hand.position;
            Vector3 k0 = pinky.position - index.position;
            Vector3 palm = (s == "r" ? Vector3.Cross(k0, f0) : Vector3.Cross(f0, k0)).normalized;

            foreach (var finger in new[] { "index", "middle", "ring", "pinky" })
                CurlChain(Bone($"{finger}_01_{s}"), Bone($"{finger}_02_{s}"), Bone($"{finger}_03_{s}"), palm, fingerCurl);
            CurlChain(Bone($"thumb_01_{s}"), Bone($"thumb_02_{s}"), Bone($"thumb_03_{s}"), palm, thumbCurl);
        }

        /// <summary>Bends each joint so its bone turns towards the palm side.</summary>
        private static void CurlChain(Transform j1, Transform j2, Transform j3, Vector3 palm, Vector3 degrees)
        {
            if (j1 == null || j2 == null) return;
            Vector3 axis = Vector3.Cross(j2.position - j1.position, palm);
            if (axis.sqrMagnitude < 1e-10f) return;
            axis.Normalize();
            // The axis stays roughly the same along a finger, so one axis per chain keeps all joints bending in one plane.
            j1.rotation = Quaternion.AngleAxis(degrees.x, axis) * j1.rotation;
            j2.rotation = Quaternion.AngleAxis(degrees.y, axis) * j2.rotation;
            if (j3 != null) j3.rotation = Quaternion.AngleAxis(degrees.z, axis) * j3.rotation;
        }

        // ------------------------------------------------------------------ bones

        private bool ResolveBones()
        {
            if (handL != null && handR != null && upperL != null && upperR != null && lowerL != null && lowerR != null) return true;
            var animator = GetComponentInChildren<Animator>();
            Transform H(HumanBodyBones b, string name)
            {
                Transform t = null;
                if (animator != null && animator.isHuman) t = animator.GetBoneTransform(b);
                return t != null ? t : Bone(name);
            }
            upperL = H(HumanBodyBones.LeftUpperArm, "upperarm_l");
            lowerL = H(HumanBodyBones.LeftLowerArm, "lowerarm_l");
            handL = H(HumanBodyBones.LeftHand, "hand_l");
            upperR = H(HumanBodyBones.RightUpperArm, "upperarm_r");
            lowerR = H(HumanBodyBones.RightLowerArm, "lowerarm_r");
            handR = H(HumanBodyBones.RightHand, "hand_r");
            return handL != null && handR != null && upperL != null && upperR != null && lowerL != null && lowerR != null;
        }

        private Transform Bone(string name)
        {
            Transform hand = name.EndsWith("_l") ? handL : name.EndsWith("_r") ? handR : null;
            Transform found = hand != null ? FindDeep(hand, name) : null;
            return found != null ? found : FindDeep(transform, name);
        }

        private static Transform FindDeep(Transform parent, string name)
        {
            if (parent.name == name) return parent;
            foreach (Transform child in parent)
            {
                var t = FindDeep(child, name);
                if (t != null) return t;
            }
            return null;
        }
    }
}
