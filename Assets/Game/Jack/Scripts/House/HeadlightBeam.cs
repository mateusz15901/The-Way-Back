using UnityEngine;

namespace TheWayOut.Jack.House
{
    /// <summary>
    /// Keeps the faint cone of lit mist in front of a headlight from poking through walls: every frame it casts a few rays down the
    /// beam and shrinks the cone (uniformly, so the spread stays the same) to the nearest solid surface. Put it on the cone's object,
    /// a child of the headlight (the beam points along the headlight's +Z). The light itself is a shadow-casting spot light, so what it
    /// lights is blocked by walls as well.
    /// </summary>
    [DisallowMultipleComponent]
    public class HeadlightBeam : MonoBehaviour
    {
        [Tooltip("Length of the cone mesh at scale 1, in metres.")]
        [SerializeField] private float fullLength = 30f;
        [Tooltip("Half angle of the cone in degrees; the side rays use it.")]
        [SerializeField] private float halfAngle = 11f;
        [Tooltip("How quickly the cone grows and shrinks, per second.")]
        [SerializeField] private float follow = 12f;

        private Transform _lamp;
        private int _mask;
        private float _k = 1f;

        private void Awake()
        {
            _lamp = transform.parent != null ? transform.parent : transform;
            int player = LayerMask.GetMask("Player");
            _mask = ~player;
        }

        private void OnEnable() => _k = 1f;

        private void LateUpdate()
        {
            Vector3 origin = _lamp.position;
            Vector3 fwd = _lamp.forward;
            fwd.y = 0f;                                   // ignore the slight downward tilt so the ground doesn't cut the cone short
            fwd = fwd.sqrMagnitude < 1e-4 ? _lamp.forward : fwd.normalized;
            Vector3 right = Vector3.Cross(Vector3.up, fwd);

            float nearest = fullLength;
            float spread = Mathf.Tan(halfAngle * 0.7f * Mathf.Deg2Rad);
            for (int i = 0; i < 5; i++)
            {
                Vector3 dir = fwd;
                if (i == 1) dir += right * spread;
                else if (i == 2) dir -= right * spread;
                else if (i == 3) dir += Vector3.up * spread;
                else if (i == 4) dir -= Vector3.up * spread * 0.3f;
                if (Physics.Raycast(origin, dir.normalized, out var hit, fullLength, _mask, QueryTriggerInteraction.Ignore) && hit.distance < nearest)
                    nearest = hit.distance;
            }

            float target = Mathf.Clamp(nearest * 0.98f / fullLength, 0.04f, 1f);
            _k = Mathf.MoveTowards(_k, target, follow * Time.deltaTime * Mathf.Max(0.2f, Mathf.Abs(target - _k) * 4f));
            transform.localScale = new Vector3(_k, _k, _k);
        }
    }
}
