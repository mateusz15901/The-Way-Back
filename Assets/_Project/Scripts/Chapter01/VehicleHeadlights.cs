using System;
using UnityEngine;

namespace TheWayBack.Chapter01
{
    /// <summary>
    /// A pair (or more) of vehicle headlights that can blend between dipped and full beam, fade in as the vehicle
    /// appears, and hold a distance behind a target. Used for the car that comes up behind the brothers in
    /// 01_TheDrive: there is no car model, only its lights, because the player never turns round to see it.
    /// Driven by <see cref="VehicleHeadlightsTrack"/> on the scene's Timeline, or by calling <see cref="Apply"/>.
    /// </summary>
    [ExecuteAlways]
    public class VehicleHeadlights : MonoBehaviour
    {
        /// <summary>Shape of the beam at one setting. Pitch is degrees downwards.</summary>
        [Serializable]
        public struct BeamSettings
        {
            public float intensity;
            public float range;
            [Range(1f, 179f)] public float spotAngle;
            public float pitch;

            public BeamSettings(float intensity, float range, float spotAngle, float pitch)
            {
                this.intensity = intensity;
                this.range = range;
                this.spotAngle = spotAngle;
                this.pitch = pitch;
            }
        }

        [SerializeField, Tooltip("Spot lights, children of this object, pointing along its forward axis.")]
        private Light[] lights;

        [SerializeField] private BeamSettings dipped = new BeamSettings(30f, 40f, 60f, 7f);
        [SerializeField] private BeamSettings full = new BeamSettings(120f, 120f, 40f, 1f);

        [SerializeField, Tooltip("Optional unshadowed lights for the glare that bounces round a cabin the beams hit from behind. " +
                                 "Scaled by presence, mostly by full beam.")]
        private Light[] spillLights;
        [SerializeField] private float spillIntensity = 3f;

        [SerializeField, Range(0f, 1f), Tooltip("0 = off, 1 = fully on. Used to fade the vehicle in from far away.")]
        private float presence;
        [SerializeField, Range(0f, 1f), Tooltip("0 = dipped beam, 1 = full beam.")]
        private float highBeam;

        [Header("Following")]
        [SerializeField, Tooltip("Optional. When set, this object sits 'distanceBehind' metres behind the target, facing the same way.")]
        private Transform followTarget;
        [SerializeField, Min(0f)] private float distanceBehind = 30f;
        [SerializeField, Tooltip("Small vertical sway (metres) so the lights read as a moving car, not a lamp post.")]
        private float sway = 0.03f;

        /// <summary>0 = off, 1 = fully on.</summary>
        public float Presence => presence;
        /// <summary>0 = dipped, 1 = full beam.</summary>
        public float HighBeam => highBeam;
        /// <summary>Metres behind the follow target.</summary>
        public float DistanceBehind => distanceBehind;

        /// <summary>Sets the lights' state. Values are clamped; distance is ignored when there is no follow target.</summary>
        public void Apply(float newPresence, float newHighBeam, float newDistanceBehind)
        {
            presence = Mathf.Clamp01(newPresence);
            highBeam = Mathf.Clamp01(newHighBeam);
            distanceBehind = Mathf.Max(0f, newDistanceBehind);
            Refresh();
        }

        private void OnEnable() => Refresh();
        private void OnValidate() => Refresh();
        private void LateUpdate() => Place();

        private void Refresh()
        {
            float h = Mathf.SmoothStep(0f, 1f, highBeam);
            float intensity = Mathf.Lerp(dipped.intensity, full.intensity, h) * presence;
            float range = Mathf.Lerp(dipped.range, full.range, h);
            float angle = Mathf.Lerp(dipped.spotAngle, full.spotAngle, h);
            float pitch = Mathf.Lerp(dipped.pitch, full.pitch, h);
            foreach (var l in lights ?? Array.Empty<Light>())
            {
                if (l == null) continue;
                l.enabled = intensity > 0.001f;
                l.intensity = intensity;
                l.range = range;
                l.spotAngle = angle;
                l.innerSpotAngle = angle * 0.55f;
                l.transform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
            }
            if (spillLights != null)
            {
                float spill = spillIntensity * presence * Mathf.Lerp(0.2f, 1f, h);
                foreach (var l in spillLights)
                {
                    if (l == null) continue;
                    l.enabled = spill > 0.001f;
                    l.intensity = spill;
                }
            }
            Place();
        }

        private void Place()
        {
            if (followTarget == null) return;
            float t = Application.isPlaying ? Time.time : 0f;
            var offset = Vector3.up * (Mathf.Sin(t * 7.3f) * 0.6f + Mathf.Sin(t * 2.1f) * 0.4f) * sway * presence;
            transform.SetPositionAndRotation(followTarget.position - followTarget.forward * distanceBehind + offset,
                followTarget.rotation);
        }
    }
}
