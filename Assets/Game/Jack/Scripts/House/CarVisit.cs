using System.Collections;
using UnityEngine;

namespace TheWayOut.Jack.House
{
    /// <summary>
    /// A van comes up the track to the house at night, sits with its headlights on the front of the house and its engine
    /// running, then reverses away. Nobody gets out. Started once by <see cref="Begin"/> (scene 07 wires it to taking the
    /// front door key). The car is only ever seen as two headlights in the fog; what Jack hears is the engine and his own heart.
    /// </summary>
    public class CarVisit : MonoBehaviour
    {
        [Tooltip("Moves along the path; holds the headlights and the engine audio.")]
        [SerializeField] private Transform car;
        [Tooltip("World points from where the car appears to where it stops, in order.")]
        [SerializeField] private Vector3[] path = new Vector3[0];
        [SerializeField] private float speed = 4.5f;
        [SerializeField] private float reverseSpeed = 2.6f;
        [SerializeField] private float idleSeconds = 22f;
        [SerializeField] private float startDelay = 2.5f;
        [SerializeField] private AudioSource engine;
        [SerializeField] private AudioSource heartbeat;
        [SerializeField] private AudioSource oneShots;
        [SerializeField] private AudioClip stopSound;
        [SerializeField] private Light[] headlights = new Light[0];
        [SerializeField] private float heartbeatVolume = 0.8f;
        [Tooltip("Faint light cones in the mist in front of the headlights; they fade with the lights.")]
        [SerializeField] private Renderer[] beams = new Renderer[0];
        [SerializeField] private Color beamColor = new Color(0.9f, 0.88f, 0.78f, 0.35f);

        [Tooltip("Stay at the house with the engine running instead of reversing away after idleSeconds.")]
        [SerializeField] private bool stays;

        private MaterialPropertyBlock _mpb;
        private Coroutine _run;

        private bool _started;

        /// <summary>Raised once, when the car has driven up and stopped in front of the house.</summary>
        public event System.Action Arrived;

        private void Awake()
        {
            if (car != null) car.gameObject.SetActive(false);
        }

        /// <summary>Starts the visit (only once).</summary>
        public void Begin()
        {
            if (_started || car == null || path.Length < 2) return;
            _started = true;
            _run = StartCoroutine(Run());
        }

        /// <summary>Stops the car where it is and turns the engine off over <paramref name="seconds"/> (the lights stay on).</summary>
        public void Halt(float seconds)
        {
            if (_run != null) StopCoroutine(_run);
            _run = null;
            if (engine != null && engine.isPlaying) StartCoroutine(EngineOff(seconds));
        }

        private IEnumerator EngineOff(float seconds)
        {
            float v = engine.volume, p = engine.pitch;
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                float k = t / seconds;
                engine.volume = v * (1f - k);
                engine.pitch = Mathf.Lerp(p, p * 0.6f, k);
                yield return null;
            }
            engine.Stop();
        }

        private IEnumerator Run()
        {
            yield return new WaitForSeconds(startDelay);
            car.gameObject.SetActive(true);
            SetBeams(1f);
            car.position = path[0];
            car.rotation = Quaternion.LookRotation(Flat(path[1] - path[0]), Vector3.up);
            float[] full = new float[headlights.Length];
            for (int i = 0; i < headlights.Length; i++) full[i] = headlights[i].intensity;
            if (engine != null) { engine.volume = 0f; engine.Play(); }

            // Up the track.
            for (int i = 1; i < path.Length; i++)
            {
                Vector3 from = path[i - 1], to = path[i];
                float len = Vector3.Distance(from, to), t = 0f;
                Quaternion look = Quaternion.LookRotation(Flat(to - from), Vector3.up);
                while (t < len)
                {
                    float slow = i == path.Length - 1 ? Mathf.Lerp(1f, 0.25f, t / len) : 1f;
                    t += speed * slow * Time.deltaTime;
                    car.position = Vector3.Lerp(from, to, Mathf.Clamp01(t / len));
                    car.rotation = Quaternion.Slerp(car.rotation, look, Time.deltaTime * 2f);
                    if (engine != null) engine.volume = Mathf.MoveTowards(engine.volume, 1f, Time.deltaTime * 0.4f);
                    if (heartbeat != null && i >= path.Length - 2 && !heartbeat.isPlaying) { heartbeat.volume = 0f; heartbeat.Play(); }
                    if (heartbeat != null && heartbeat.isPlaying) heartbeat.volume = Mathf.MoveTowards(heartbeat.volume, heartbeatVolume, Time.deltaTime * 0.3f);
                    yield return null;
                }
            }
            Arrived?.Invoke();
            if (oneShots != null && stopSound != null) oneShots.PlayOneShot(stopSound);
            if (engine != null) engine.pitch = 0.9f;

            // Sitting there with the lights on the house.
            float idle = 0f;
            while (stays || idle < idleSeconds)
            {
                idle += Time.deltaTime;
                if (heartbeat != null) heartbeat.volume = Mathf.MoveTowards(heartbeat.volume, heartbeatVolume, Time.deltaTime * 0.3f);
                yield return null;
            }

            // Reverses back down the track, lights still on the house, and is gone.
            if (engine != null) engine.pitch = 1.05f;
            for (int i = path.Length - 1; i > 0; i--)
            {
                Vector3 from = path[i], to = path[i - 1];
                float len = Vector3.Distance(from, to), t = 0f;
                while (t < len)
                {
                    t += reverseSpeed * Time.deltaTime;
                    car.position = Vector3.Lerp(from, to, Mathf.Clamp01(t / len));
                    float fade = i == 1 ? 1f - Mathf.Clamp01(t / len) : 1f;
                    for (int k = 0; k < headlights.Length; k++) headlights[k].intensity = full[k] * fade;
                    SetBeams(fade);
                    if (engine != null) engine.volume = Mathf.Min(engine.volume, 0.2f + 0.8f * fade);
                    if (heartbeat != null) heartbeat.volume = Mathf.MoveTowards(heartbeat.volume, i == 1 ? 0f : heartbeatVolume * 0.7f, Time.deltaTime * 0.15f);
                    yield return null;
                }
            }
            if (engine != null) engine.Stop();
            if (heartbeat != null)
            {
                while (heartbeat.volume > 0.01f) { heartbeat.volume = Mathf.MoveTowards(heartbeat.volume, 0f, Time.deltaTime * 0.2f); yield return null; }
                heartbeat.Stop();
            }
            car.gameObject.SetActive(false);
        }

        private void SetBeams(float fade)
        {
            if (beams == null) return;
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            var c = beamColor; c.a *= fade;
            foreach (var b in beams)
            {
                if (b == null) continue;
                b.GetPropertyBlock(_mpb);
                _mpb.SetColor("_BaseColor", c);
                b.SetPropertyBlock(_mpb);
            }
        }

        private static Vector3 Flat(Vector3 v) { v.y = 0f; return v.sqrMagnitude < 1e-6f ? Vector3.forward : v.normalized; }
    }
}
