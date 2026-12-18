using UnityEngine;
using TheWayBack.Core;

namespace TheWayBack.Narrative
{
    /// <summary>
    /// Perlin-noise camera shake (crash impact, ambulance doors, a nearby slam). Writes local offsets,
    /// so put it on the camera itself, under any parent that moves it. Registers itself as the active shaker.
    /// </summary>
    public class CameraShake : MonoBehaviour
    {
        [SerializeField] private float maxOffset = 0.06f;
        [SerializeField] private float maxAngle = 2.5f;
        [SerializeField] private float frequency = 22f;
        [SerializeField, Tooltip("Trauma lost per second.")]
        private float recovery = 1.4f;

        private float _trauma;
        private float _sustained; // set by Timeline each frame
        private float _seed;
        private Vector3 _restPosition;
        private Quaternion _restRotation;

        private void Awake()
        {
            _seed = Random.value * 100f;
            _restPosition = transform.localPosition;
            _restRotation = transform.localRotation;
        }

        private void OnEnable() => Services.Register(this);
        private void OnDisable()
        {
            Services.Unregister(this);
            transform.localPosition = _restPosition;
            transform.localRotation = _restRotation;
        }

        /// <summary>Adds a one-off impulse (0..1). Shake strength is trauma², which feels more natural.</summary>
        public void AddTrauma(float amount) => _trauma = Mathf.Clamp01(_trauma + amount);

        /// <summary>Holds a minimum shake level for this frame (used by the Timeline track).</summary>
        public void SetSustained(float amount) => _sustained = Mathf.Clamp01(amount);

        private void LateUpdate()
        {
            float level = Mathf.Max(_trauma, _sustained);
            _sustained = 0f;
            _trauma = Mathf.Max(0f, _trauma - recovery * Time.deltaTime);

            if (level <= 0f)
            {
                transform.localPosition = _restPosition;
                transform.localRotation = _restRotation;
                return;
            }

            float shake = level * level;
            float t = Time.time * frequency;
            Vector3 offset = new Vector3(Noise(t, 0f), Noise(t, 1f), Noise(t, 2f)) * (maxOffset * shake);
            Vector3 angles = new Vector3(Noise(t, 3f), Noise(t, 4f), Noise(t, 5f)) * (maxAngle * shake);

            transform.localPosition = _restPosition + offset;
            transform.localRotation = _restRotation * Quaternion.Euler(angles);
        }

        private float Noise(float t, float channel) => Mathf.PerlinNoise(_seed + channel * 17.3f, t) * 2f - 1f;
    }
}
