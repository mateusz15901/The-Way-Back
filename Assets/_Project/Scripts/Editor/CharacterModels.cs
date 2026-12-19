using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using TheWayBack.Chapter01;
using TheWayBack.Narrative;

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
        /// <param name="rightFoot">Driving pose: accelerator pad centre, prefab space.</param>
        /// <param name="leftFoot">Driving pose: where the left foot rests (foot rest or clutch), prefab space.</param>
        public static GameObject MakePerson(string prefabName, string character, Pose pose, Material clothing, Material skin,
            Vector3 fallbackOffset = default, Vector3? wheelCentre = null, Vector3? rightFoot = null, Vector3? leftFoot = null)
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
            if (pose == Pose.Driving)
            {
                HandsOnWheel(root, wheelCentre ?? new Vector3(0f, 0.92f, 0.55f));
                // After the hands: the grip may have slid him forward in the seat.
                if (rightFoot.HasValue) FootOnPedal(bones, "r", rightFoot.Value, 35f, 17f);
                if (leftFoot.HasValue) FootOnPedal(bones, "l", leftFoot.Value, 40f, 25f);
            }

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

            // Mouth moves with the voice line (clip names end in the speaker id).
            var lipSync = root.AddComponent<CharacterLipSync>();
            lipSync.speakerIds = SpeakerIds(character);
            return root;
        }

        /// <summary>Voice-clip speaker ids (end of VO_..._id) each model voices.</summary>
        private static string[] SpeakerIds(string character)
        {
            switch (character)
            {
                case "Blake": return new[] { "blake" };
                case "Jack": return new[] { "jack" };
                case "Nurse": return new[] { "nurse" };
                case "Doctor": return new[] { "doctor" };
                case "Paramedic": return new[] { "paramedic", "paramedic2" };
                case "DetectiveHale": return new[] { "ds_hale" };
                case "DetectiveMoreno": return new[] { "dc_moreno" };
                case "NewsAnchor": return new[] { "anchor", "reporter" };
                case "PoliceOfficer": return new[] { "police" };
                default: return new string[0];
            }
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
                // Back against the seat back (reclined about 14°), head brought level again.
                var spine = B("spine_01");
                if (spine != null) spine.rotation = Quaternion.AngleAxis(-13f, Vector3.right) * spine.rotation;
                var neck = B("neck_01");
                if (neck != null) neck.rotation = Quaternion.AngleAxis(10f, Vector3.right) * neck.rotation;
            }
        }

        /// <summary>Steering column tilt from vertical, matching the car interior model (Source~/build_car_interior.py).</summary>
        public const float ColumnTiltDegrees = 25f;

        /// <summary>
        /// Wraps the hands round the rim with the same solver the scene uses at runtime (<see cref="SteeringWheelGrip"/>),
        /// so the prefab already looks right; in 01_TheDrive the component then follows the turning wheel.
        /// </summary>
        private static void HandsOnWheel(GameObject root, Vector3 hub)
        {
            var grip = root.AddComponent<SteeringWheelGrip>();
            float tilt = ColumnTiltDegrees * Mathf.Deg2Rad;
            grip.Solve(new SteeringWheelGrip.WheelFrame
            {
                hub = hub,
                towardsDriver = new Vector3(0f, Mathf.Sin(tilt), -Mathf.Cos(tilt)),
                up = new Vector3(0f, Mathf.Cos(tilt), Mathf.Sin(tilt)),
                radius = 0.183f,
                thickness = 0.02f,
                angle = 0f,
            });
        }

        /// <summary>
        /// Puts the ball of the foot on a pedal pad (tilted 'padDegrees' back from vertical, facing the driver) with the
        /// heel down towards the floor: two-bone leg IK to the ankle, then the foot aimed at the pad.
        /// </summary>
        private static void FootOnPedal(Dictionary<string, Transform> b, string s, Vector3 pad, float padDegrees, float footPitch)
        {
            if (!b.TryGetValue($"thigh_{s}", out var thigh) || !b.TryGetValue($"calf_{s}", out var calf) ||
                !b.TryGetValue($"foot_{s}", out var foot) || !b.TryGetValue($"ball_{s}", out var ball)) return;
            float a = padDegrees * Mathf.Deg2Rad;
            Vector3 padNormal = new Vector3(0f, Mathf.Sin(a), -Mathf.Cos(a));          // faces up and back at the driver
            Vector3 ballTarget = pad + padNormal * 0.03f;                                  // sole thickness
            float p = footPitch * Mathf.Deg2Rad;
            Vector3 footDir = new Vector3(0f, Mathf.Sin(p), Mathf.Cos(p));                // heel low, toes up on the pad
            float footLength = Vector3.Distance(foot.position, ball.position);
            Vector3 ankleTarget = ballTarget - footDir * footLength;
            float side = s == "r" ? 1f : -1f;
            SteeringWheelGrip.TwoBoneIK(thigh, calf, foot, ankleTarget, new Vector3(side * 0.15f, 1f, 0.6f)); // knees up, a little out
            Aim(foot, ball, ballTarget - foot.position);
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
