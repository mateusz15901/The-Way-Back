using UnityEngine;

namespace TheWayOut.Blake.Cinematics
{
    /// <summary>
    /// Procedural motion for something being pushed or carried: a slow rocking, a step or roll bob, and sharp jolts
    /// at a steady interval (a bed's wheels crossing floor joints, or footfalls). Moves this Transform around the
    /// pose it has when enabled, so put it on a parent of anything a Timeline also moves (for example the "Head"
    /// pivot above a camera that a camera-shot track drives).
    /// </summary>
    public class RideSway : MonoBehaviour
    {
        [Header("Rocking")]
        [SerializeField, Range(0f, 5f), Tooltip("Side-to-side roll, degrees.")] private float roll = 1.2f;
        [SerializeField, Range(0f, 5f), Tooltip("Front-to-back pitch, degrees.")] private float pitch = 0.8f;
        [SerializeField, Range(0f, 5f), Tooltip("Yaw wander, degrees (the bed being steered).")] private float yaw = 0.6f;
        [SerializeField, Range(0.05f, 3f), Tooltip("How fast the rocking wanders, in Hz.")] private float rockFrequency = 0.6f;

        [Header("Bob")]
        [SerializeField, Range(0f, 0.05f), Tooltip("Up-down bob, metres.")] private float bob = 0.006f;
        [SerializeField, Range(0f, 6f), Tooltip("Bob frequency in Hz (steps per second for someone walking).")] private float bobFrequency = 2.2f;

        [Header("Jolts")]
        [SerializeField, Min(0f), Tooltip("Seconds between jolts. 0 = none. Match the clacks in the rolling sound.")]
        private float joltInterval = 0.5f;
        [SerializeField, Range(0f, 0.03f), Tooltip("Height of each jolt, metres.")] private float joltHeight = 0.006f;
        [SerializeField, Range(0f, 3f), Tooltip("Pitch kick of each jolt, degrees.")] private float joltPitch = 0.7f;
        [SerializeField, Range(0f, 1f), Tooltip("Random variation of each jolt's strength.")] private float joltVariation = 0.4f;

        [SerializeField, Tooltip("Different seeds keep several RideSways from moving in sync.")] private float seed = 1.3f;

        private Vector3 _restPosition;
        private Quaternion _restRotation;
        private float _time;

        private void OnEnable()
        {
            _restPosition = transform.localPosition;
            _restRotation = transform.localRotation;
            _time = 0f;
        }

        private void OnDisable() => transform.SetLocalPositionAndRotation(_restPosition, _restRotation);

        private void LateUpdate()
        {
            _time += Time.deltaTime;
            float s = _time * rockFrequency + seed * 10f;

            float r = (Mathf.PerlinNoise(s, seed) - 0.5f) * 2f * roll;
            float p = (Mathf.PerlinNoise(seed, s) - 0.5f) * 2f * pitch;
            float y = (Mathf.PerlinNoise(s * 0.7f, seed + 5f) - 0.5f) * 2f * yaw;
            float up = Mathf.Sin(_time * bobFrequency * Mathf.PI * 2f + seed) * bob;

            if (joltInterval > 0f)
            {
                // Damped kick after each joint: k is the time since the last one.
                float k = Mathf.Repeat(_time + seed, joltInterval);
                int index = Mathf.FloorToInt((_time + seed) / joltInterval);
                float strength = 1f - joltVariation * Mathf.PerlinNoise(index * 0.73f, seed);
                float kick = Mathf.Exp(-k * 28f) * Mathf.Cos(k * 70f) * strength;
                up += kick * joltHeight;
                p += kick * joltPitch;
            }

            transform.SetLocalPositionAndRotation(_restPosition + Vector3.up * up, _restRotation * Quaternion.Euler(p, y, r));
        }
    }
}
