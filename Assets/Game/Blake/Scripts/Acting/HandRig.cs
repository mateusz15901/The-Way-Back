using UnityEngine;

namespace TheWayOut.Blake.Acting
{
    /// <summary>
    /// Hand frame helpers for the MPFB rig: which way the palm and the fingers point in the hand bone's own space (measured
    /// once in the baked rest pose, arms hanging, palms towards the body), a swing/twist split so the forearm shares the
    /// wrist's twist, and finger-curl axis calibration found numerically (no guessing which bone axis closes the fist).
    /// </summary>
    public static class HandRig
    {
        /// <summary>Measures the palm normal and finger direction of <paramref name="hand"/> in its own space, in the rest pose.</summary>
        public static void Measure(Transform hand, Transform middleKnuckle, Vector3 bodyCentre, out Vector3 palmLocal, out Vector3 fingerLocal)
        {
            Vector3 finger = (middleKnuckle.position - hand.position).normalized;
            Vector3 palm = Vector3.ProjectOnPlane(bodyCentre - hand.position, finger);
            if (palm.sqrMagnitude < 1e-6f) palm = Vector3.ProjectOnPlane(Vector3.forward, finger);
            palm.Normalize();
            palmLocal = hand.InverseTransformDirection(palm);
            fingerLocal = hand.InverseTransformDirection(finger);
        }

        /// <summary>
        /// Turns the hand so its palm faces <paramref name="palmWorld"/> and its fingers point along <paramref name="fingerWorld"/>.
        /// Part of the twist is given to the lower arm so the wrist does not wring like a candy wrapper.
        /// </summary>
        public static void Orient(Transform lower, Transform hand, Vector3 palmLocal, Vector3 fingerLocal, Vector3 palmWorld, Vector3 fingerWorld, float weight)
        {
            if (weight <= 0.001f || fingerWorld.sqrMagnitude < 1e-6f || palmWorld.sqrMagnitude < 1e-6f) return;
            Vector3 p = Vector3.ProjectOnPlane(palmWorld, fingerWorld.normalized);
            if (p.sqrMagnitude < 1e-6f) return;
            Quaternion want = Quaternion.LookRotation(fingerWorld.normalized, p.normalized);

            if (lower != null)
            {
                Quaternion delta0 = want * Quaternion.Inverse(Current(hand, palmLocal, fingerLocal));
                Vector3 axis = hand.position - lower.position;
                if (axis.sqrMagnitude > 1e-8f)
                {
                    axis.Normalize();
                    float twist = 2f * Mathf.Atan2(Vector3.Dot(new Vector3(delta0.x, delta0.y, delta0.z), axis), delta0.w) * Mathf.Rad2Deg;
                    twist = Mathf.DeltaAngle(0f, twist);
                    lower.rotation = Quaternion.AngleAxis(twist * 0.55f * weight, axis) * lower.rotation;
                }
            }
            Quaternion delta = want * Quaternion.Inverse(Current(hand, palmLocal, fingerLocal));
            hand.rotation = Quaternion.Slerp(Quaternion.identity, delta, weight) * hand.rotation;
        }

        private static Quaternion Current(Transform hand, Vector3 palmLocal, Vector3 fingerLocal)
        {
            Vector3 f = hand.TransformDirection(fingerLocal);
            Vector3 p = Vector3.ProjectOnPlane(hand.TransformDirection(palmLocal), f);
            return Quaternion.LookRotation(f, p.sqrMagnitude > 1e-8f ? p.normalized : Vector3.up);
        }

        /// <summary>
        /// For each bone in a finger chain, finds the local axis (and sign) about which a positive rotation moves the fingertip towards
        /// the palm. Done by trying the four axes across the bone and measuring where the tip goes.
        /// </summary>
        public static Vector3[] CalibrateCurl(Transform[] chain, Vector3 palmWorld)
        {
            var axes = new Vector3[chain.Length];
            Vector3 tipWorld = chain[chain.Length - 1].position + (chain[chain.Length - 1].position - chain[chain.Length - 2].position).normalized * 0.025f;
            for (int i = 0; i < chain.Length; i++)
            {
                var bone = chain[i];
                Vector3 tipLocal = bone.InverseTransformPoint(tipWorld);
                Vector3 lengthAxis = tipLocal.sqrMagnitude > 1e-8f ? tipLocal.normalized : Vector3.up;
                Quaternion rest = bone.localRotation;
                float best = -1f;
                Vector3 bestAxis = Vector3.right;
                foreach (var a in new[] { Vector3.right, Vector3.left, Vector3.forward, Vector3.back })
                {
                    if (Mathf.Abs(Vector3.Dot(a, lengthAxis)) > 0.7f) continue;
                    bone.localRotation = rest * Quaternion.AngleAxis(20f, a);
                    float score = Vector3.Dot(bone.TransformPoint(tipLocal) - tipWorld, palmWorld);
                    if (score > best) { best = score; bestAxis = a; }
                }
                bone.localRotation = rest;
                axes[i] = bestAxis;
            }
            return axes;
        }
    }
}
