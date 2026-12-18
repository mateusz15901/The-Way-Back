using UnityEngine;
using TheWayBack.Chapter01;
using TheWayBack.Settings;

namespace TheWayBack.Menu
{
    /// <summary>
    /// Every minute or so a car comes up the road behind the camera: two headlight beams sweep the trees and
    /// wet asphalt, an engine rises and falls, and it disappears into the fog ahead. Only lights and sound exist
    /// (no car model), echoing the car that follows Jack and Blake in the opening drive.
    /// </summary>
    public class MenuHeadlightPass : MonoBehaviour
    {
        [SerializeField] private MenuCameraDrift drift;
        [SerializeField] private RoadPath road;
        [SerializeField] private Light[] lights = new Light[0];
        [SerializeField] private AudioSource engine;
        [SerializeField] private float laneOffset = 1.75f;
        [SerializeField] private float carSpeed = 16f;
        [SerializeField] private float startBehind = 120f;
        [SerializeField] private float endAhead = 160f;
        [SerializeField] private Vector2 interval = new Vector2(45f, 80f);
        [SerializeField] private float firstPassAfter = 16f;
        [SerializeField] private float peakIntensity = 45f;
        [SerializeField, Range(0f, 1f)] private float engineLevel = 0.5f;

        private float _wait;
        private float _offset;
        private bool _driving;

        private void Start()
        {
            _wait = firstPassAfter;
            SetActive(false);
        }

        private void Update()
        {
            if (road == null || drift == null) return;
            float dt = Time.unscaledDeltaTime;

            if (!_driving)
            {
                _wait -= dt;
                if (_wait > 0f) return;
                _driving = true;
                _offset = -startBehind;
                SetActive(true);
            }

            _offset += carSpeed * dt;
            float distance = Mathf.Max(0f, drift.Distance + _offset);
            Vector3 position = road.Position(distance) + road.Right(distance) * laneOffset + Vector3.up * 0.75f;
            Vector3 forward = (road.Position(distance + 6f) - road.Position(distance)).normalized;
            transform.SetPositionAndRotation(position, Quaternion.LookRotation(forward, Vector3.up));

            // Lights swell in, hold, and are swallowed by the fog; the engine follows the same envelope.
            float envelope = Mathf.Clamp01(Mathf.InverseLerp(-startBehind, -startBehind + 50f, _offset)) *
                             Mathf.Clamp01(Mathf.InverseLerp(endAhead, endAhead - 70f, _offset));
            foreach (var l in lights) if (l != null) l.intensity = peakIntensity * envelope;
            if (engine != null) engine.volume = engineLevel * envelope * GameSettings.SfxVolume;

            if (_offset > endAhead)
            {
                _driving = false;
                _wait = Random.Range(interval.x, interval.y);
                SetActive(false);
            }
        }

        private void SetActive(bool on)
        {
            foreach (var l in lights) if (l != null) l.enabled = on;
            if (engine != null)
            {
                if (on && !engine.isPlaying) engine.Play();
                else if (!on) engine.Stop();
            }
        }
    }
}
