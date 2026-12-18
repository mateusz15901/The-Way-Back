using UnityEngine;

namespace TheWayBack.Chapter01
{
    /// <summary>
    /// Bends a looping engine sound's pitch with the car's speed (and revs it up when the car is sliding,
    /// as the wheels spin and the driver's foot comes off and on), and fades it out when the car stops.
    /// Put it on the car next to <see cref="CarOnRoad"/>, with a looping AudioSource holding the engine clip.
    /// </summary>
    public class EngineSound : MonoBehaviour
    {
        [SerializeField] private CarOnRoad car;
        [SerializeField] private AudioSource source;
        [SerializeField, Tooltip("Speed (m/s) at which the clip plays at its recorded pitch.")] private float recordedSpeed = 18f;
        [SerializeField] private Vector2 pitchRange = new Vector2(0.55f, 1.6f);
        [SerializeField, Tooltip("Extra pitch per degree of slide (yaw away from the road).")] private float slideRev = 0.012f;
        [SerializeField, Tooltip("Below this speed (m/s) the engine fades out: the car has stopped or stalled.")]
        private float stopSpeed = 1.5f;
        [SerializeField] private float volume = 0.55f;
        [SerializeField] private float response = 4f;

        [SerializeField, Tooltip("Engine speed when the clip plays at its recorded pitch (for the rev counter).")]
        private float recordedRpm = 2800f;

        private float _pitch = 1f, _volume;

        /// <summary>Engine speed for the rev counter: follows the pitch, drops to 0 once the engine has cut out.</summary>
        public float Rpm => _volume > 0.02f ? _pitch * recordedRpm : 0f;

        private void OnEnable()
        {
            if (source == null) return;
            source.loop = true;
            if (!source.isPlaying) source.Play();
        }

        private void Update()
        {
            if (car == null || source == null) return;
            float speed = car.Speed;
            float slide = Mathf.Abs(car.Current.yaw);
            float targetPitch = Mathf.Clamp(Mathf.Lerp(0.6f, 1f, speed / Mathf.Max(0.1f, recordedSpeed)) + slide * slideRev,
                pitchRange.x, pitchRange.y);
            float targetVolume = speed > stopSpeed ? volume : 0f;
            float k = 1f - Mathf.Exp(-response * Time.deltaTime);
            _pitch = Mathf.Lerp(_pitch, targetPitch, k);
            _volume = Mathf.Lerp(_volume, targetVolume, speed > stopSpeed ? k : 1f - Mathf.Exp(-12f * Time.deltaTime));
            source.pitch = _pitch;
            source.volume = _volume;
        }
    }
}
