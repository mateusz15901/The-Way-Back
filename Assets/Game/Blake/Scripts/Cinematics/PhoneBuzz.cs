using UnityEngine;

namespace TheWayOut.Blake.Cinematics
{
    /// <summary>
    /// A phone on vibrate, ringing while this GameObject is active (switch it with a Timeline Activation track).
    /// Put it on the phone's "Ringing" child that also holds the lit screen. The phone body rattles and creeps a little
    /// on the table in pulses, with a vibration sound made at runtime.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class PhoneBuzz : MonoBehaviour
    {
        [SerializeField, Tooltip("The phone body that moves. Usually this object's parent.")]
        private Transform body;
        [SerializeField, Min(0.05f)] private float pulseOn = 0.45f;
        [SerializeField, Min(0.05f)] private float pulseOff = 0.6f;
        [SerializeField, Range(0f, 0.005f)] private float rattle = 0.0009f;
        [SerializeField, Range(0f, 10f), Tooltip("Degrees per second the phone turns while it buzzes.")]
        private float creep = 1.2f;
        [SerializeField, Range(0f, 1f)] private float volume = 0.8f;

        private AudioSource _source;
        private Vector3 _restPosition;
        private Quaternion _restRotation;
        private float _time, _turn;
        private static AudioClip _clip;

        private void Awake()
        {
            _source = GetComponent<AudioSource>();
            if (body == null) body = transform.parent != null ? transform.parent : transform;
        }

        private void OnEnable()
        {
            _restPosition = body.localPosition;
            _restRotation = body.localRotation;
            _time = 0f;
            _turn = 0f;
            _source.clip = _clip != null ? _clip : (_clip = MakeVibrationClip());
            _source.loop = true;
            _source.volume = 0f;
            _source.Play();
        }

        private void OnDisable()
        {
            if (_source != null) _source.Stop();
            if (body != null) body.localPosition = _restPosition;
            // The phone stays where it crept to, like a real one.
        }

        private void Update()
        {
            _time += Time.deltaTime;
            bool on = _time % (pulseOn + pulseOff) < pulseOn;
            _source.volume = Mathf.MoveTowards(_source.volume, on ? volume : 0f, Time.deltaTime * 25f);

            if (on)
            {
                _turn += creep * Time.deltaTime;
                body.localPosition = _restPosition + new Vector3(
                    Random.Range(-rattle, rattle), Random.Range(0f, rattle * 0.5f), Random.Range(-rattle, rattle));
            }
            else
            {
                body.localPosition = _restPosition;
            }
            body.localRotation = _restRotation * Quaternion.Euler(0f, _turn, 0f);
        }

        /// <summary>One second of a small motor rattling against a table (loops cleanly).</summary>
        private static AudioClip MakeVibrationClip()
        {
            const int rate = 44100;
            var data = new float[rate];
            var random = new System.Random(7);
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)rate;
                float motor = Mathf.Sin(2f * Mathf.PI * 170f * t);
                float buzz = Mathf.Sign(Mathf.Sin(2f * Mathf.PI * 170f * t)) * 0.35f;       // rattle on the table
                float harmonic = Mathf.Sin(2f * Mathf.PI * 340f * t) * 0.2f;
                float grit = ((float)random.NextDouble() * 2f - 1f) * 0.08f;
                data[i] = (motor * 0.45f + buzz + harmonic + grit) * 0.5f;
            }
            var clip = AudioClip.Create("Phone Vibration", data.Length, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
