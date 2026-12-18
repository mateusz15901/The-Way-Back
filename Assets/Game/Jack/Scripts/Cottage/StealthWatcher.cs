using System.Collections;
using UnityEngine;
using TheWayBack.Core;
using TheWayBack.Player;

namespace TheWayOut.Jack.Cottage
{
    /// <summary>
    /// The woman upstairs who is guarding Jack. She never speaks to him and is never shown from the front. She cycles
    /// between reading, drinking from her flask (both safe) and listening (every creak counts). Three noticed noises
    /// and she walks Jack back to the foot of the stairs in silence; nothing else is taken from him.
    /// <para>Noise comes from <see cref="CreakBoard"/> (while she listens) or <see cref="NoteDownstairsNoise"/>.</para>
    /// </summary>
    public class StealthWatcher : MonoBehaviour
    {
        public enum Attention { Reading, Drinking, Listening }

        [SerializeField, Tooltip("The seated figure; turned towards the stairs while she listens.")] private Transform body;
        [SerializeField, Tooltip("Trigger box covering the whole upstairs room.")] private Collider upstairsZone;
        [SerializeField] private Transform caughtSpawn;
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private AudioClip hiss;
        [SerializeField] private AudioClip creak;
        [SerializeField, Min(1)] private int noisesToCatch = 3;
        [SerializeField] private float listenYaw = 100f;

        public Attention Current { get; private set; } = Attention.Reading;
        public bool IsListening => Current == Attention.Listening;

        private float _timer = 8f;
        private int _noises;
        private float _lastNoiseAt = -100f;
        private bool _busy;
        private float _baseYaw;
        private FirstPersonController _player;

        private void Start() => _baseYaw = body != null ? body.localEulerAngles.y : 0f;

        private void Update()
        {
            if (_busy) return;
            if (_player == null) _player = Object.FindFirstObjectByType<FirstPersonController>();

            _timer -= Time.deltaTime;
            if (_timer <= 0f) NextState();

            if (Time.time - _lastNoiseAt > 40f) _noises = 0;

            if (body != null)
            {
                float target = _baseYaw + (IsListening ? listenYaw : 0f);
                var euler = body.localEulerAngles;
                euler.y = Mathf.LerpAngle(euler.y, target, Time.deltaTime * 2.5f);
                body.localEulerAngles = euler;
            }
        }

        private bool PlayerUpstairs =>
            _player != null && upstairsZone != null && upstairsZone.bounds.Contains(_player.transform.position);

        private void NextState()
        {
            if (Current == Attention.Reading)
            {
                Current = Random.value < 0.5f ? Attention.Listening : Attention.Drinking;
                _timer = Current == Attention.Listening ? Random.Range(4f, 6f) : Random.Range(3f, 5f);
                if (Current == Attention.Listening && audioSource != null && hiss != null) audioSource.PlayOneShot(hiss, 0.8f);
            }
            else
            {
                Current = Attention.Reading;
                _timer = Random.Range(7f, 11f);
            }
        }

        /// <summary>A noise made upstairs (a creaking board). Counts only while she is listening.</summary>
        public void NoteNoise()
        {
            if (_busy || !PlayerUpstairs) return;
            if (audioSource != null && creak != null) audioSource.PlayOneShot(creak, 0.9f);
            if (!IsListening) return;

            _noises++;
            _lastNoiseAt = Time.time;
            CottageDirector.Hint(_noises >= noisesToCatch ? "She is on her feet." : "She heard that. Stay still.");
            if (_noises >= noisesToCatch) StartCoroutine(Caught());
        }

        /// <summary>A noise made downstairs (fuse box, door pins). She pauses and the floor creaks; no penalty.</summary>
        public void NoteDownstairsNoise()
        {
            if (audioSource != null && creak != null) audioSource.PlayOneShot(creak, 0.6f);
            if (Current == Attention.Reading) _timer = Mathf.Min(_timer, 1.5f);
        }

        private IEnumerator Caught()
        {
            _busy = true;
            ControlLocks.Add(this);
            var fader = Services.Get<ScreenFader>();
            if (fader != null) yield return fader.FadeToBlack(0.8f);
            if (_player != null && caughtSpawn != null) _player.Teleport(caughtSpawn.position, caughtSpawn.eulerAngles.y, 0f);
            _noises = 0;
            Current = Attention.Reading;
            _timer = 10f;
            yield return new WaitForSeconds(1.2f);
            if (fader != null) yield return fader.FadeFromBlack(0.9f);
            ControlLocks.Remove(this);
            CottageDirector.Hint("She walked you back down without a word. She didn't take anything.");
            _busy = false;
        }
    }
}
