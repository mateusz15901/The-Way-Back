using UnityEngine;

namespace TheWayOut.Blake.Cinematics
{
    /// <summary>
    /// A very slow breathing movement for a sleeping figure: the blanket over her ribs rises and falls a few millimetres.
    /// Put it on the object that is scaled (the blanket mesh); it scales that object about its own pivot.
    /// </summary>
    public class SleepingBreath : MonoBehaviour
    {
        [SerializeField, Tooltip("Breaths per minute. Asleep is about 12.")]
        private float breathsPerMinute = 12f;
        [SerializeField, Range(0f, 0.05f), Tooltip("How far the chest rises, as a fraction of the object's height.")]
        private float rise = 0.012f;
        [SerializeField, Range(0f, 0.02f), Tooltip("How much the object widens with the breath.")]
        private float widen = 0.004f;
        [SerializeField, Tooltip("Starts the breath at a different point so two sleepers don't match.")]
        private float phase;

        private Vector3 _rest;

        private void Awake() => _rest = transform.localScale;

        private void Update()
        {
            // Breath in a bit faster than out: a skewed sine, not a perfect one.
            float t = Time.time * breathsPerMinute / 60f * Mathf.PI * 2f + phase;
            float s = Mathf.Sin(t) + 0.18f * Mathf.Sin(2f * t);
            transform.localScale = new Vector3(_rest.x * (1f + widen * s), _rest.y * (1f + rise * s), _rest.z * (1f + widen * s));
        }
    }
}
