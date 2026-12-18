using System;
using System.Collections;
using UnityEngine;
using TheWayBack.Core;

namespace TheWayBack.Narrative
{
    /// <summary>
    /// Plays a <see cref="DialogueAsset"/> in real time: voice clip (positional via DialogueSpeaker, else 2D),
    /// subtitle, then the next line. Used for in-game conversations outside Timeline.
    /// Inside cinematics, author subtitles on a Subtitle track instead (the Timeline owns timing there).
    /// Lives on the Systems prefab.
    /// </summary>
    public class DialogueRunner : MonoBehaviour
    {
        [SerializeField, Tooltip("Fallback source for lines whose speaker has no DialogueSpeaker in the scene.")]
        private AudioSource voiceSource2D;

        private Coroutine _routine;
        private AudioSource _currentSource;
        private readonly System.Collections.Generic.Dictionary<AudioSource, float> _baseVoiceVolume = new System.Collections.Generic.Dictionary<AudioSource, float>();
        private Action _onComplete;
        private bool _locksControl;

        public bool IsPlaying => _routine != null;
        public DialogueAsset Current { get; private set; }

        public event Action<DialogueLine> LineStarted;
        public event Action<DialogueAsset> DialogueFinished;

        private void Awake() => Services.Register(this);
        private void OnDestroy() => Services.Unregister(this);

        /// <param name="lockControl">Freeze the player while it plays (most scripted moments shouldn't).</param>
        public void Play(DialogueAsset dialogue, Action onComplete = null, bool lockControl = false)
        {
            if (dialogue == null) return;
            Stop();
            Current = dialogue;
            _onComplete = onComplete;
            _locksControl = lockControl;
            if (lockControl) ControlLocks.Add(this);
            _routine = StartCoroutine(Run(dialogue));
        }

        public void Stop()
        {
            if (_routine == null) return;
            StopCoroutine(_routine);
            Finish(invokeCallback: false);
        }

        private IEnumerator Run(DialogueAsset dialogue)
        {
            var subtitles = Services.Get<ISubtitleDisplay>();
            var story = Services.Get<StoryState>();

            foreach (var line in dialogue.lines)
            {
                if (!string.IsNullOrEmpty(line.setFlag)) story?.SetFlag(line.setFlag);
                LineStarted?.Invoke(line);

                _currentSource = null;
                if (line.voiceClip != null)
                {
                    var speaker = DialogueSpeaker.Find(line.speaker);
                    _currentSource = speaker != null ? speaker.Source : voiceSource2D;
                    if (_currentSource != null)
                    {
                        _currentSource.clip = line.voiceClip;
                        // Voice slider: scale the source's own authored volume (remembered the first time it speaks).
                        if (!_baseVoiceVolume.TryGetValue(_currentSource, out float baseVolume))
                            _baseVoiceVolume[_currentSource] = baseVolume = _currentSource.volume;
                        _currentSource.volume = baseVolume * TheWayBack.Settings.GameSettings.VoiceVolume;
                        _currentSource.Play();
                    }
                }

                if (subtitles != null && !string.IsNullOrEmpty(line.text))
                {
                    string name = line.speaker != null && !line.speaker.hideNameInSubtitles ? line.speaker.displayName : null;
                    Color color = line.speaker != null ? line.speaker.subtitleColor : Color.white;
                    subtitles.Show(name, line.text, color);
                }

                yield return new WaitForSeconds(line.GetDuration());
                subtitles?.Hide();
                if (line.pauseAfter > 0f) yield return new WaitForSeconds(line.pauseAfter);
            }

            Finish(invokeCallback: true);
        }

        private void Finish(bool invokeCallback)
        {
            var finished = Current;
            var callback = _onComplete;

            if (_currentSource != null && _currentSource.isPlaying) _currentSource.Stop();
            Services.Get<ISubtitleDisplay>()?.Hide();
            if (_locksControl) ControlLocks.Remove(this);

            _routine = null;
            _currentSource = null;
            _onComplete = null;
            _locksControl = false;
            Current = null;

            if (!invokeCallback) return;
            DialogueFinished?.Invoke(finished);
            callback?.Invoke();
        }
    }
}
