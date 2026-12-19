using System;
using System.Collections.Generic;
using UnityEngine;

namespace TheWayOut.Jack.Survival
{
    /// <summary>One finger's angles in degrees: 3 joints x (curl, spread, twist). See <c>hand_poses.json</c>.</summary>
    [Serializable] internal sealed class FingerAngles { public string finger; public float[] angles; }
    [Serializable] internal sealed class HandPoseDef { public string name; public FingerAngles[] fingers; }
    /// <summary>Where a hand sits on the book, in book space (x right, y up the spine, z out of the page, origin = page centre).</summary>
    [Serializable] internal sealed class GripDef { public string name; public string pose; public float[] wrist; public float[] forward; public float[] back; }
    [Serializable] internal sealed class HandPoseFile { public HandPoseDef[] poses; public GripDef[] grips; }

    /// <summary>
    /// Loads <c>Resources/TheWayOut/Arms/hand_poses.json</c> once. Edit that file to tune a pose; no code or rebuild of the models needed.
    /// </summary>
    internal static class HandPoses
    {
        private static HandPoseFile _file;

        public static HandPoseFile File
        {
            get
            {
                if (_file != null) return _file;
                var ta = Resources.Load<TextAsset>("TheWayOut/Arms/hand_poses");
                _file = ta != null ? JsonUtility.FromJson<HandPoseFile>(ta.text) : null;
                if (_file == null) { Debug.LogWarning("Missing or invalid Resources/TheWayOut/Arms/hand_poses.json"); _file = new HandPoseFile { poses = new HandPoseDef[0], grips = new GripDef[0] }; }
                return _file;
            }
        }

        public static HandPoseDef Pose(string name)
        {
            foreach (var p in File.poses) if (p.name == name) return p;
            return null;
        }

        public static GripDef Grip(string name)
        {
            foreach (var g in File.grips) if (g.name == name) return g;
            return null;
        }

        public static Vector3 V(float[] a) => a != null && a.Length >= 3 ? new Vector3(a[0], a[1], a[2]) : Vector3.zero;
    }

    /// <summary>
    /// Finger rig for Jack's first-person hand (rigged arm models from <c>Art/Arms/Source~/build_rigged_arms.py</c>). Every finger
    /// and thumb joint is its own bone and moves independently: <see cref="SetFinger"/> bends one finger, <see cref="SetPose"/> goes
    /// to a named pose from hand_poses.json, and the fingers ease towards their targets so grips close smoothly.
    /// Per bone the rotation is rest * curl * spread * twist, each about an axis found from the rig itself at start-up (the same maths as
    /// <c>Source~/handpose.py</c>, so Blender previews match): curl bends the bone towards the palm, spread swings it towards the thumb
    /// side, twist rolls the palm towards the thumb side. The signs are checked numerically, so they do not depend on the FBX axis conversion.
    /// </summary>
    internal sealed class HandRig : MonoBehaviour
    {
        private static readonly string[] FingerNames = { "index", "middle", "ring", "pinky", "thumb" };
        private const float Speed = 7f;   // ease rate, per second

        private sealed class Bone
        {
            public Transform T; public Quaternion Rest;
            public Vector3 Curl, Spread, Twist;   // axes in the bone's rest frame
            public Vector3 Current, Target;       // degrees: curl, spread, twist
        }

        private readonly Dictionary<string, Bone[]> _fingers = new Dictionary<string, Bone[]>();

        /// <summary>Finds the finger bones under <paramref name="arm"/> (side "l" or "r") and returns the rig, or null if the model has none.</summary>
        public static HandRig Attach(GameObject arm, string side)
        {
            if (arm == null) return null;
            foreach (var an in arm.GetComponentsInChildren<Animator>(true)) an.enabled = false;   // bones are posed by this component only
            var rig = arm.GetComponent<HandRig>();
            if (rig == null) rig = arm.AddComponent<HandRig>();
            return rig.Setup(side) ? rig : null;
        }

        private bool Setup(string side)
        {
            _fingers.Clear();
            var all = GetComponentsInChildren<Transform>(true);
            Transform Find(string n) { foreach (var t in all) if (t.name == n) return t; return null; }
            Transform wristPt = Find("WristPt"), backPt = Find("BackPt");
            if (wristPt == null || backPt == null) return false;
            Vector3 back = (backPt.position - wristPt.position).normalized;
            Transform th = Find("thumb_01_" + side), mid = Find("middle_01_" + side);
            if (th == null || mid == null) return false;
            Vector3 thumbSide = th.position - mid.position;
            foreach (var f in FingerNames)
            {
                var b = new Bone[3];
                for (int i = 0; i < 3; i++)
                {
                    var t = Find(string.Format("{0}_0{1}_{2}", f, i + 1, side));
                    if (t == null) return false;
                    b[i] = new Bone { T = t, Rest = t.localRotation };
                }
                for (int i = 0; i < 3; i++)
                {
                    // Direction of the bone: towards the next joint (the last bone reuses the previous segment's direction).
                    Vector3 d = i < 2 ? b[i + 1].T.position - b[i].T.position : b[2].T.position - b[1].T.position;
                    d.Normalize();
                    Vector3 ts = Vector3.ProjectOnPlane(thumbSide, d).normalized, palm = -back;
                    Vector3 a = Vector3.Cross(back, d).normalized;
                    if (Vector3.Dot(Quaternion.AngleAxis(10f, a) * d, palm) < Vector3.Dot(d, palm)) a = -a;
                    Vector3 s = back;
                    if (Vector3.Dot(Quaternion.AngleAxis(10f, s) * d, ts) < Vector3.Dot(d, ts)) s = -s;
                    Vector3 tw = d;
                    if (Vector3.Dot(Quaternion.AngleAxis(10f, tw) * palm, ts) < Vector3.Dot(palm, ts)) tw = -tw;
                    Quaternion inv = Quaternion.Inverse(b[i].T.rotation);
                    b[i].Curl = inv * a; b[i].Spread = inv * s; b[i].Twist = inv * tw;
                }
                _fingers[f] = b;
            }
            return true;
        }

        /// <summary>Goes to a named pose from hand_poses.json; <paramref name="snap"/> jumps there at once instead of easing.</summary>
        public void SetPose(string name, bool snap = false)
        {
            var def = HandPoses.Pose(name);
            if (def == null) { if (name != "rest") Debug.LogWarning("Unknown hand pose " + name); }
            foreach (var kv in _fingers) for (int i = 0; i < 3; i++) kv.Value[i].Target = Vector3.zero;
            if (def != null)
                foreach (var f in def.fingers)
                {
                    if (!_fingers.TryGetValue(f.finger, out var bones) || f.angles == null) continue;
                    for (int i = 0; i < 3 && i * 3 + 2 < f.angles.Length; i++)
                        bones[i].Target = new Vector3(f.angles[i * 3], f.angles[i * 3 + 1], f.angles[i * 3 + 2]);
                }
            if (snap) { foreach (var kv in _fingers) foreach (var b in kv.Value) b.Current = b.Target; Apply(); }
        }

        /// <summary>Bends one finger on its own, whatever the current pose. Angles are degrees for joint 1..3 (curl only; spread and twist stay as they are).</summary>
        public void SetFinger(string finger, float curl1, float curl2, float curl3)
        {
            if (!_fingers.TryGetValue(finger, out var b)) return;
            b[0].Target.x = curl1; b[1].Target.x = curl2; b[2].Target.x = curl3;
        }

        private void LateUpdate()
        {
            float k = 1f - Mathf.Exp(-Speed * Time.unscaledDeltaTime);
            foreach (var kv in _fingers) foreach (var b in kv.Value) b.Current = Vector3.Lerp(b.Current, b.Target, k);
            Apply();
        }

        private void Apply()
        {
            foreach (var kv in _fingers)
                foreach (var b in kv.Value)
                    b.T.localRotation = b.Rest * Quaternion.AngleAxis(b.Current.x, b.Curl) * Quaternion.AngleAxis(b.Current.y, b.Spread) * Quaternion.AngleAxis(b.Current.z, b.Twist);
        }
    }
}
