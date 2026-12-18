using UnityEngine;

namespace TheWayBack.Chapter01
{
    /// <summary>
    /// Alternating red/blue strobe for emergency vehicles. Assign pairs of lights; real light bars use
    /// irregular double-flash patterns, which read as more authentic than a simple on/off.
    /// </summary>
    public class EmergencyLightFlasher : MonoBehaviour
    {
        [SerializeField] private Light[] redLights;
        [SerializeField] private Light[] blueLights;
        [SerializeField] private float intensity = 6f;
        [SerializeField] private float cycleSeconds = 0.9f;
        [SerializeField, Tooltip("Offsets the pattern so several vehicles don't flash in sync.")]
        private float phaseOffset;

        private void Update()
        {
            float phase = Mathf.Repeat((Time.time + phaseOffset) / cycleSeconds, 1f);
            // Double flash: red at 0.00-0.08 and 0.14-0.22, blue at 0.50-0.58 and 0.64-0.72.
            bool red = phase < 0.08f || (phase > 0.14f && phase < 0.22f);
            bool blue = (phase > 0.5f && phase < 0.58f) || (phase > 0.64f && phase < 0.72f);
            Set(redLights, red);
            Set(blueLights, blue);
        }

        private void Set(Light[] lights, bool on)
        {
            if (lights == null) return;
            foreach (var l in lights)
                if (l != null) l.intensity = on ? intensity : 0f;
        }
    }
}
