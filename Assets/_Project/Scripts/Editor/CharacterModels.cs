using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace TheWayBack.EditorTools
{
    /// <summary>
    /// Builds person prefabs from the Blender/MPFB character models (Art/Models/Characters/NAME/NAME.fbx).
    /// The model is nested under the prefab root and posed in edit mode (relaxed arms, seated, kneeling or
    /// driving) by aiming its bones, so no animation is needed yet. When the model is missing, the capsule
    /// placeholder is built instead, so the project still builds on machines without the models.
    /// </summary>
    public static class CharacterModels
    {
        public const string Folder = ProjectPaths.Root + "/Art/Models/Characters";

        public enum Pose { Standing, Seated, Kneeling, Driving }

        public static GameObject LoadModel(string character) =>
            AssetDatabase.LoadAssetAtPath<GameObject>($"{Folder}/{character}/{character}.fbx");

        /// <param name="fallbackOffset">Where the capsule placeholder sits inside the prefab (e.g. sunk for "kneeling").</param>
        /// <param name="wheelCentre">Driving pose: steering wheel hub in the prefab's local space (hands are placed on its rim).</param>
        public static GameObject MakePerson(string prefabName, string character, Pose pose, Material clothing, Material skin,
            Vector3 fallbackOffset = default, Vector3? wheelCentre = null)
        {
            var model = string.IsNullOrEmpty(character) ? null : LoadModel(character);
            if (model == null)
            {
                bool seated = pose == Pose.Seated || pose == Pose.Driving;
                var placeholder = GreyboxKit.MakePerson(null, prefabName, Vector3.zero, 0f, clothing, skin, seated);
                foreach (Transform child in placeholder.transform) child.localPosition += fallbackOffset;
                return placeholder;
            }

            var root = new GameObject(prefabName);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(model, root.transform);
            instance.name = "Model";
            instance.transform.localPosition = Vector3.zero;
            instance.transform.localRotation = Quaternion.identity;

            var bones = new Dictionary<string, Transform>();
            foreach (var t in instance.GetComponentsInChildren<Transform>(true)) bones[t.name] = t;

            ApplyPose(instance.transform, bones, pose);
            if (pose == Pose.Driving) HandsOnWheel(bones, wheelCentre ?? new Vector3(0f, 0.92f, 0.62f));

            // Collider sized to the pose.
            var col = root.AddComponent<CapsuleCollider>();
            col.radius = 0.25f;
            switch (pose)
            {
                case Pose.Standing: col.height = 1.75f; col.center = new Vector3(0f, 0.875f, 0f); break;
                case Pose.Kneeling: col.height = 1.25f; col.center = new Vector3(0f, 0.625f, 0f); break;
                default: col.height = 1.35f; col.center = new Vector3(0f, 0.68f, 0.1f); break;
            }

            var animator = instance.GetComponent<Animator>();
            if (animator != null) animator.cullingMode = AnimatorCullingMode.CullCompletely;
            return root;
        }

        // ------------------------------------------------------------------ posing

        private static void ApplyPose(Transform model, Dictionary<string, Transform> b, Pose pose)
        {
            Transform B(string n) => b.TryGetValue(n, out var t) ? t : null;
            Vector3 fwd = Vector3.forward, up = Vector3.up;

            foreach (var s in new[] { "l", "r" })
            {
                var upper = B($"upperarm_{s}");
                var lower = B($"lowerarm_{s}");
                var hand = B($"hand_{s}");
                if (upper == null || lower == null || hand == null) continue;
                // Which side is this arm on? (+1 = +X side of the prefab)
                float side = Mathf.Sign(upper.position.x - model.position.x);
                Vector3 o = Vector3.right * side;
                switch (pose)
                {
                    case Pose.Standing:
                        Aim(upper, lower, -up + o * 0.18f + fwd * 0.04f);
                        Aim(lower, hand, -up + o * 0.06f + fwd * 0.22f);
                        break;
                    case Pose.Seated:
                        Aim(upper, lower, -up + o * 0.12f + fwd * 0.45f);
                        Aim(lower, hand, fwd + o * -0.15f - up * 0.25f);
                        break;
                    case Pose.Kneeling:
                        Aim(upper, lower, -up * 0.7f + fwd * 0.7f + o * 0.15f);
                        Aim(lower, hand, -up * 0.6f + fwd * 0.8f - o * 0.1f);
                        break;
                    case Pose.Driving:
                        Aim(upper, lower, -up * 0.45f + fwd + o * 0.05f);
                        Aim(lower, hand, up * 0.35f + fwd - o * 0.35f);
                        break;
                }
            }

            if (pose == Pose.Standing) return;

            var pelvis = B("pelvis");
            foreach (var s in new[] { "l", "r" })
            {
                var thigh = B($"thigh_{s}");
                var calf = B($"calf_{s}");
                var foot = B($"foot_{s}");
                var ball = B($"ball_{s}");
                if (thigh == null || calf == null || foot == null) continue;
                float side = Mathf.Sign(thigh.position.x - model.position.x);
                Vector3 o = Vector3.right * side;
                if (pose == Pose.Kneeling)
                {
                    Aim(thigh, calf, -up + fwd * 0.12f + o * 0.06f);
                    Aim(calf, foot, -fwd - up * 0.12f);
                    if (ball != null) Aim(foot, ball, -fwd * 0.3f - up);
                }
                else
                {
                    Aim(thigh, calf, fwd - up * 0.08f + o * 0.1f);
                    Aim(calf, foot, -up + fwd * (pose == Pose.Driving ? 0.45f : 0.12f));
                    if (ball != null) Aim(foot, ball, fwd - up * 0.15f);
                }
            }

            // Drop the body so the hips sit on the seat / the knees on the ground.
            if (pelvis == null) return;
            float targetHip = pose == Pose.Kneeling ? 0.0f : 0.5f;
            float current;
            if (pose == Pose.Kneeling)
            {
                var calf = B("calf_l");
                current = calf != null ? calf.position.y - 0.07f : 0f;  // knee joint resting on the ground
            }
            else current = pelvis.position.y;
            model.position += Vector3.up * (targetHip - current);
            if (pose == Pose.Seated) model.position += Vector3.back * 0.12f; // hips back into the seat
            if (pose == Pose.Driving)
            {
                // Lean into the wheel a little so it's within reach.
                var spine = B("spine_01");
                if (spine != null) spine.rotation = Quaternion.AngleAxis(14f, Vector3.right) * spine.rotation;
            }
        }

        private static void HandsOnWheel(Dictionary<string, Transform> b, Vector3 hub)
        {
            foreach (var s in new[] { "l", "r" })
            {
                if (!b.TryGetValue($"upperarm_{s}", out var upper) || !b.TryGetValue($"lowerarm_{s}", out var lower) ||
                    !b.TryGetValue($"hand_{s}", out var hand)) continue;
                float side = Mathf.Sign(upper.position.x - hub.x);
                // Quarter-to-three grip, a little behind the rim so the fingers wrap it.
                var grip = hub + new Vector3(side * 0.17f, 0.04f, -0.05f);
                TwoBoneIK(upper, lower, hand, grip, new Vector3(side * 0.6f, -1f, -0.2f));
            }
        }

        /// <summary>Places hand at target (world) by bending upper/lower; hint is the direction the elbow should point.</summary>
        private static void TwoBoneIK(Transform upper, Transform lower, Transform hand, Vector3 target, Vector3 hint)
        {
            Vector3 root = upper.position;
            float a = Vector3.Distance(upper.position, lower.position);
            float c = Vector3.Distance(lower.position, hand.position);
            Vector3 toT = target - root;
            float d = Mathf.Clamp(toT.magnitude, 0.01f, a + c - 0.001f);
            Vector3 dir = toT.normalized;
            float cosA = Mathf.Clamp((a * a + d * d - c * c) / (2f * a * d), -1f, 1f);
            float sinA = Mathf.Sqrt(1f - cosA * cosA);
            Vector3 bend = (hint - Vector3.Dot(hint, dir) * dir).normalized;
            Vector3 elbow = root + dir * (a * cosA) + bend * (a * sinA);
            Aim(upper, lower, elbow - root);
            Aim(lower, hand, target - lower.position);
        }

        /// <summary>Rotates bone so that the direction bone -> child points along dir (world space).</summary>
        private static void Aim(Transform bone, Transform child, Vector3 dir)
        {
            var current = child.position - bone.position;
            if (current.sqrMagnitude < 1e-8f) return;
            bone.rotation = Quaternion.FromToRotation(current, dir.normalized) * bone.rotation;
        }
    }
}
