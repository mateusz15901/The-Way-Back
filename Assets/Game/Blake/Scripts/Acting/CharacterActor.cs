using System.Collections.Generic;
using UnityEngine;

namespace TheWayOut.Blake.Acting
{
    /// <summary>
    /// Procedural acting for one MPFB person prefab (Humanoid rig, bones named spine_01.., neck_01, Head, upperarm_l ...).
    /// Every frame, after any Animator/other scripts, it puts the body back to the pose baked into the prefab, adds a
    /// slow breath and head drift, then runs the <see cref="ActingLayer"/>s on the same object. Nothing is keyed by hand:
    /// the layers read the scene's dialogue timing (<see cref="ActingClock"/>).
    /// <para>Bones that cannot be found are skipped, so a placeholder capsule person is left alone.</para>
    /// </summary>
    [DefaultExecutionOrder(500)]
    [DisallowMultipleComponent]
    public class CharacterActor : MonoBehaviour
    {
        [Header("Idle")]
        [Range(6f, 24f)] public float breathsPerMinute = 14f;
        [Range(0f, 2f), Tooltip("Degrees the spine rocks with each breath, split over the spine bones.")]
        public float breathDegrees = 0.8f;
        [Range(0f, 3f), Tooltip("Degrees the head wanders by when nothing else is steering it.")]
        public float headDriftDegrees = 0.9f;

        public Transform Head { get; private set; }
        public Transform Neck { get; private set; }
        public IReadOnlyList<Transform> Spines => _spines;
        /// <summary>Head's forward (the way the face points) in the head bone's own space, from the baked pose.</summary>
        public Vector3 HeadGazeLocal { get; private set; } = Vector3.forward;
        /// <summary>True when the rig was found.</summary>
        public bool Ready { get; private set; }

        private readonly List<Transform> _spines = new List<Transform>();
        private Transform _upperL, _upperR, _lowerL, _lowerR, _handL, _handR;
        private readonly List<Transform> _driven = new List<Transform>();
        private readonly List<Quaternion> _rest = new List<Quaternion>();
        private ActingLayer[] _layers;
        private float _phase;

        private Vector3 _palmL, _palmR, _fingerL, _fingerR;
        /// <summary>Palm normal of a hand in the hand bone's own space (rest pose).</summary>
        public Vector3 PalmLocal(bool right) => right ? _palmR : _palmL;
        /// <summary>Direction the fingers point, in the hand bone's own space (rest pose).</summary>
        public Vector3 FingerLocal(bool right) => right ? _fingerR : _fingerL;

        /// <summary>Turns a hand so the palm faces one way and the fingers another (see <see cref="HandRig.Orient"/>).</summary>
        public void OrientHand(bool right, Vector3 palmWorld, Vector3 fingerWorld, float weight)
        {
            var hand = Hand(right);
            if (hand == null) return;
            HandRig.Orient(LowerArm(right), hand, PalmLocal(right), FingerLocal(right), palmWorld, fingerWorld, weight);
        }

        private void MeasureHand(Transform[] all, bool right)
        {
            var hand = Hand(right);
            string n = right ? "middle_01_r" : "middle_01_l";
            Transform middle = null;
            foreach (var t in all) if (string.Equals(t.name, n, System.StringComparison.OrdinalIgnoreCase)) { middle = t; break; }
            if (hand == null || middle == null || _spines.Count == 0) return;
            HandRig.Measure(hand, middle, _spines[0].position, out var palm, out var finger);
            if (right) { _palmR = palm; _fingerR = finger; } else { _palmL = palm; _fingerL = finger; }
        }

        /// <summary>Keeps a look direction from pointing further below the horizon than <paramref name="maxDown"/> degrees (no bowed head).</summary>
        private static Vector3 LimitDown(Vector3 want, float maxDown)
        {
            want.Normalize();
            float down = -Mathf.Asin(Mathf.Clamp(want.y, -1f, 1f)) * Mathf.Rad2Deg;
            if (down <= maxDown) return want;
            Vector3 flat = new Vector3(want.x, 0f, want.z);
            if (flat.sqrMagnitude < 1e-6f) return want;
            float r = maxDown * Mathf.Deg2Rad;
            return flat.normalized * Mathf.Cos(r) + Vector3.down * Mathf.Sin(r);
        }

        public Transform UpperArm(bool right) => right ? _upperR : _upperL;
        public Transform LowerArm(bool right) => right ? _lowerR : _lowerL;
        public Transform Hand(bool right) => right ? _handR : _handL;

        private void Start()
        {
            var all = GetComponentsInChildren<Transform>(true);
            Transform Find(string n)
            {
                foreach (var t in all) if (string.Equals(t.name, n, System.StringComparison.OrdinalIgnoreCase)) return t;
                return null;
            }

            Head = Find("Head");
            Neck = Find("neck_01");
            _upperL = Find("upperarm_l"); _upperR = Find("upperarm_r");
            _lowerL = Find("lowerarm_l"); _lowerR = Find("lowerarm_r");
            _handL = Find("hand_l"); _handR = Find("hand_r");
            foreach (var t in all) if (t.name.StartsWith("spine_", System.StringComparison.OrdinalIgnoreCase)) _spines.Add(t);
            _spines.Sort((x, y) => string.CompareOrdinal(x.name, y.name));

            Ready = Head != null && _spines.Count > 0;
            if (!Ready) { enabled = false; return; }

            foreach (var t in _spines) Drive(t);
            Drive(Neck); Drive(Head);
            Drive(_upperL); Drive(_upperR); Drive(_lowerL); Drive(_lowerR); Drive(_handL); Drive(_handR);

            MeasureHand(all, false);
            MeasureHand(all, true);
            HeadGazeLocal = Quaternion.Inverse(Head.rotation) * transform.forward;
            _layers = GetComponents<ActingLayer>();
            _phase = StableSeed(name) * 0.0137f;
        }

        /// <summary>A small repeatable number from a name, so two people don't breathe in step (GetInstanceID is obsolete in Unity 6.x).</summary>
        public static int StableSeed(string text)
        {
            int h = 17;
            foreach (char c in text) h = h * 31 + c;
            return h & 0xFFFF;
        }

        private void Drive(Transform t)
        {
            if (t == null) return;
            _driven.Add(t);
            _rest.Add(t.localRotation);
        }

        private void LateUpdate()
        {
            if (!Ready) return;
            for (int i = 0; i < _driven.Count; i++) _driven[i].localRotation = _rest[i];

            Idle();
            double now = ActingClock.Now;
            foreach (var layer in _layers)
                if (layer != null && layer.enabled) layer.Apply(this, now);
        }

        private void Idle()
        {
            float t = Time.time + _phase * 10f;
            float breath = Mathf.Sin(t * breathsPerMinute / 60f * Mathf.PI * 2f) + 0.15f * Mathf.Sin(t * breathsPerMinute / 30f * Mathf.PI * 2f);
            float each = breath * breathDegrees / _spines.Count;
            foreach (var s in _spines) s.rotation = Quaternion.AngleAxis(each, transform.right) * s.rotation;

            // Weight shifting and loose arms: nobody stands like a pole.
            float sway = Mathf.Sin(t * 0.37f) * 1.1f + Mathf.Sin(t * 0.83f + 1.3f) * 0.4f;
            _spines[0].rotation = Quaternion.AngleAxis(sway, transform.forward) * _spines[0].rotation;
            if (_upperL != null) _upperL.rotation = Quaternion.AngleAxis(sway * 0.7f + breath * 0.6f, transform.forward) * _upperL.rotation;
            if (_upperR != null) _upperR.rotation = Quaternion.AngleAxis(sway * 0.7f - breath * 0.6f, transform.forward) * _upperR.rotation;

            if (headDriftDegrees > 0f)
            {
                float yaw = (Mathf.PerlinNoise(t * 0.17f, _phase) - 0.5f) * 2f * headDriftDegrees;
                float pitch = (Mathf.PerlinNoise(_phase, t * 0.13f) - 0.5f) * 2f * headDriftDegrees * 0.6f;
                Head.rotation = Quaternion.AngleAxis(yaw, Vector3.up) * Quaternion.AngleAxis(pitch, transform.right) * Head.rotation;
            }
        }

        /// <summary>Bends the spine forwards (positive) over a point, in degrees spread over the spine bones.</summary>
        public void Lean(Vector3 towardsPoint, float degrees)
        {
            if (Mathf.Abs(degrees) < 0.01f || _spines.Count == 0) return;
            Vector3 d = towardsPoint - transform.position;
            d.y = 0f;
            if (d.sqrMagnitude < 1e-4f) return;
            Vector3 axis = Vector3.Cross(Vector3.up, d.normalized);
            float each = degrees / _spines.Count;
            foreach (var s in _spines) s.rotation = Quaternion.AngleAxis(each, axis) * s.rotation;
        }

        /// <summary>Turns neck and head to face a world point, by at most <paramref name="maxDegrees"/>, blended by <paramref name="weight"/>.</summary>
        public void LookAt(Vector3 point, float weight, float maxDegrees = 55f, float maxDownDegrees = 20f)
        {
            if (Head == null || weight <= 0.001f) return;
            for (int pass = 0; pass < 2; pass++)
            {
                bool neckPass = pass == 0 && Neck != null;
                if (pass == 0 && !neckPass) continue;
                Transform bone = neckPass ? Neck : Head;
                float share = neckPass ? 0.4f : 1f;
                Vector3 want = point - Head.position;
                if (want.sqrMagnitude < 1e-6f) return;
                want = LimitDown(want, maxDownDegrees);
                Vector3 gaze = Head.rotation * HeadGazeLocal;
                Quaternion full = Quaternion.FromToRotation(gaze, want.normalized);
                float angle = Quaternion.Angle(Quaternion.identity, full);
                float limit = angle > 0.01f ? Mathf.Min(1f, maxDegrees / angle) : 1f;
                bone.rotation = Quaternion.Slerp(Quaternion.identity, full, limit * weight * share) * bone.rotation;
            }
        }
    }
}
