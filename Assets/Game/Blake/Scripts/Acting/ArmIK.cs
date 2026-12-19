using UnityEngine;

namespace TheWayOut.Blake.Acting
{
    /// <summary>Small two-bone arm solver used by the acting layers. Axis-agnostic: it only aims bone-to-child directions.</summary>
    public static class ArmIK
    {
        /// <summary>
        /// Bends the arm so the wrist reaches <paramref name="wrist"/> (as far as the arm allows), with the elbow pointing
        /// towards <paramref name="pole"/>. <paramref name="weight"/> blends from the current pose (0) to the solved pose (1).
        /// </summary>
        public static void Solve(Transform upper, Transform lower, Transform hand, Vector3 wrist, Vector3 pole, float weight)
        {
            if (upper == null || lower == null || hand == null || weight <= 0.001f) return;

            Quaternion upperStart = upper.rotation;
            Quaternion lowerStartLocal = lower.localRotation;

            Vector3 a = upper.position;
            Vector3 b = lower.position;
            Vector3 c = hand.position;
            float l1 = (b - a).magnitude;
            float l2 = (c - b).magnitude;
            if (l1 < 1e-4f || l2 < 1e-4f) return;

            Vector3 toTarget = wrist - a;
            float dist = Mathf.Clamp(toTarget.magnitude, 0.05f, (l1 + l2) * 0.995f);
            Vector3 dir = toTarget.sqrMagnitude > 1e-8f ? toTarget.normalized : (c - a).normalized;
            Vector3 reach = a + dir * dist;

            // Elbow position from the law of cosines, bent towards the pole.
            float along = (l1 * l1 - l2 * l2 + dist * dist) / (2f * dist);
            float height = Mathf.Sqrt(Mathf.Max(0f, l1 * l1 - along * along));
            Vector3 side = Vector3.ProjectOnPlane(pole - a, dir);
            if (side.sqrMagnitude < 1e-6f) side = Vector3.ProjectOnPlane(Vector3.down, dir);
            Vector3 elbow = a + dir * along + side.normalized * height;

            upper.rotation = Quaternion.FromToRotation(b - a, elbow - a) * upper.rotation;
            // The lower arm moved with the upper: aim it from the new elbow to the reachable wrist point.
            lower.rotation = Quaternion.FromToRotation(hand.position - lower.position, reach - lower.position) * lower.rotation;

            if (weight < 0.999f)
            {
                Quaternion upperFull = upper.rotation;
                Quaternion lowerFullLocal = lower.localRotation;
                upper.rotation = Quaternion.Slerp(upperStart, upperFull, weight);
                lower.localRotation = Quaternion.Slerp(lowerStartLocal, lowerFullLocal, weight);
            }
        }
    }
}
