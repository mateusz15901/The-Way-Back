using System.Collections.Generic;
using UnityEngine;

namespace TheWayOut.Jack.House
{
    /// <summary>
    /// Keeps a vehicle model on uneven ground. Put it on the model, a child of the object that something else moves along its
    /// path (the parent only gets its position and yaw set). Every frame it finds the terrain height under each wheel, tilts and lifts
    /// the model so all the wheels sit on the ground (pitch with the slope, roll with the camber) and moves the objects that
    /// should follow the body (children of the parent whose names start with "Headlight") by the same amount.
    /// Wheels are the descendants named <c>Wheel_*</c>; each one's origin must be on its axle.
    /// </summary>
    public class VehicleSuspension : MonoBehaviour
    {
        [Tooltip("Most the body may pitch or roll, in degrees.")]
        [SerializeField] private float maxTilt = 14f;
        [Tooltip("How quickly the body settles onto a new slope (per second). Lower is softer.")]
        [SerializeField] private float settle = 7f;
        [Tooltip("Names of siblings that follow the body (headlights).")]
        [SerializeField] private string followPrefix = "Headlight";

        private Transform _parent;
        private Vector3[] _contact;            // rest contact point of each wheel, in parent space
        private Vector3 _restPos;
        private Quaternion _restRot;
        private Transform[] _followers;
        private Vector3[] _followPos;
        private Quaternion[] _followRot;
        private Quaternion _tilt = Quaternion.identity;
        private bool _ready;

        private void Awake()
        {
            _parent = transform.parent;
            if (_parent == null) { enabled = false; return; }
            _restPos = transform.localPosition;
            _restRot = transform.localRotation;

            var points = new List<Vector3>();
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                if (!t.name.StartsWith("Wheel_")) continue;
                Vector3 axle = _parent.InverseTransformPoint(t.position);
                Vector3 ground = _parent.InverseTransformPoint(transform.position);   // the model's origin is on the ground
                points.Add(new Vector3(axle.x, ground.y, axle.z));
            }
            if (points.Count < 3) { Debug.LogWarning("[VehicleSuspension] Needs at least three Wheel_* nodes."); enabled = false; return; }
            _contact = points.ToArray();

            var fl = new List<Transform>();
            foreach (Transform s in _parent)
                if (s != transform && s.name.StartsWith(followPrefix)) fl.Add(s);
            _followers = fl.ToArray();
            _followPos = new Vector3[_followers.Length];
            _followRot = new Quaternion[_followers.Length];
            for (int i = 0; i < _followers.Length; i++) { _followPos[i] = _followers[i].localPosition; _followRot[i] = _followers[i].localRotation; }
            _ready = true;
        }

        private void LateUpdate()
        {
            if (!_ready) return;
            var terrain = Terrain.activeTerrain;
            if (terrain == null) return;
            float dt = Time.deltaTime;

            // Ground height under each wheel, from where the parent is now (not from the tilted body).
            int n = _contact.Length;
            var h = new float[n];
            float mean = 0f;
            for (int i = 0; i < n; i++)
            {
                Vector3 w = _parent.TransformPoint(_contact[i]);
                h[i] = terrain.SampleHeight(w) + terrain.transform.position.y;
                mean += h[i];
            }
            mean /= n;

            // Least-squares plane through the wheel heights, in the parent's frame: height = mean + a * x + b * z.
            float cx = 0f, cz = 0f;
            for (int i = 0; i < n; i++) { cx += _contact[i].x; cz += _contact[i].z; }
            cx /= n; cz /= n;
            float sxx = 0f, szz = 0f, sxh = 0f, szh = 0f;
            for (int i = 0; i < n; i++)
            {
                float dx = _contact[i].x - cx, dz = _contact[i].z - cz, dh = h[i] - mean;
                sxx += dx * dx; szz += dz * dz; sxh += dx * dh; szh += dz * dh;
            }
            float a = sxx > 1e-4f ? sxh / sxx : 0f;
            float b = szz > 1e-4f ? szh / szz : 0f;
            Quaternion target = Quaternion.FromToRotation(Vector3.up, new Vector3(-a, 1f, -b).normalized);
            if (Quaternion.Angle(Quaternion.identity, target) > maxTilt) target = Quaternion.RotateTowards(Quaternion.identity, target, maxTilt);

            _tilt = Quaternion.Slerp(_tilt, target, 1f - Mathf.Exp(-settle * dt));
            transform.localRotation = _tilt * _restRot;

            // Lift so no wheel is below the ground: the lowest-resting wheel just touches.
            transform.localPosition = _restPos;
            float lift = float.NegativeInfinity;
            for (int i = 0; i < n; i++)
            {
                Vector3 rest = _contact[i] - _restPos;                       // where this wheel touches, relative to the model's origin
                Vector3 now = transform.localPosition + _tilt * rest;       // after tilting about the origin (local position is still rest)
                float need = h[i] - _parent.TransformPoint(now).y;
                if (need > lift) lift = need;
            }
            Vector3 up = _parent.InverseTransformVector(Vector3.up * lift);
            transform.localPosition = _restPos + up;

            for (int i = 0; i < _followers.Length; i++)
            {
                _followers[i].localPosition = _restPos + up + _tilt * (_followPos[i] - _restPos);
                _followers[i].localRotation = _tilt * _followRot[i];
            }
        }
    }
}
