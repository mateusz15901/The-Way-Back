using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using TheWayBack.Core;
using TheWayBack.Core.Save;
using TheWayBack.Narrative;

namespace TheWayOut.Jack.Barks
{
    /// <summary>
    /// Plays Jack's short reactions (<see cref="JackBarkSet"/>) during gameplay: his voice in the player's ears plus a subtitle.
    /// <list type="bullet">
    /// <item>Never talks over scripted dialogue: stays quiet while the <see cref="DialogueRunner"/> plays, and stops at once
    /// when a scripted line starts.</item>
    /// <item>Never talks while control is locked (cinematics, the phone call, a note on screen). Sets with
    /// <see cref="JackBarkSet.waitIfBusySeconds"/> wait for that to end instead of being dropped.</item>
    /// <item>Applies each set's cooldown and play limit, plus a short gap between any two barks.</item>
    /// </list>
    /// One per scene. Add a <see cref="SaveableEntity"/> so play counts survive a save (a one-off line stays one-off).
    /// </summary>
    public class JackBarkPlayer : MonoBehaviour, ISaveable
    {
        [SerializeField, Tooltip("2D source for Jack's voice. Created at runtime if empty.")]
        private AudioSource voice;
        [SerializeField, Min(0f), Tooltip("Silence kept between any two barks.")]
        private float minGapSeconds = 2.5f;
        [SerializeField, Range(0f, 1f), Tooltip("Bark level before the Voice slider. 1 = as recorded. (Renamed from 'volume' so old scenes drop their baked-in 0.3.)")]
        private float barkVolume = 1f;
        [SerializeField, Range(1000f, 22000f), Tooltip("Low-pass cutoff (Hz): a light take-off of harsh highs only, so speech stays clear.")]
        private float lowPassCutoffHz = 9000f;
        [SerializeField, Range(0.85f, 1f), Tooltip("Slightly lower pitch makes a shout sound less strained.")]
        private float pitch = 0.97f;

        private class SetState
        {
            public int Plays;
            public int Next;
            public int Last = -1;
            public float LastTime = float.NegativeInfinity;
        }

        private readonly Dictionary<string, SetState> _states = new Dictionary<string, SetState>();
        private JackBarkSet _pending;
        private float _pendingUntil;
        private Coroutine _speaking;
        private float _quietUntil;
        private DialogueRunner _runner;

        /// <summary>True while Jack is saying a bark.</summary>
        public bool IsSpeaking => _speaking != null;

        private void Awake()
        {
            Services.Register(this);
            if (voice == null)
            {
                voice = gameObject.AddComponent<AudioSource>();
                voice.playOnAwake = false;
                voice.spatialBlend = 0f;
            }
            voice.pitch = pitch;
            var lowPass = voice.GetComponent<AudioLowPassFilter>();   // not '??': Unity's destroyed/missing objects are not C# null
            if (lowPass == null) lowPass = voice.gameObject.AddComponent<AudioLowPassFilter>();
            lowPass.cutoffFrequency = lowPassCutoffHz;
        }

        private void OnDestroy() => Services.Unregister(this);

        private void OnEnable() => Hook(Services.Get<DialogueRunner>());

        private void OnDisable()
        {
            Hook(null);
            StopSpeaking(hideSubtitle: true);
        }

        private void Hook(DialogueRunner runner)
        {
            if (_runner != null) _runner.LineStarted -= OnScriptedLine;
            _runner = runner;
            if (_runner != null) _runner.LineStarted += OnScriptedLine;
        }

        // A scripted line wins: cut the bark without hiding the new subtitle.
        private void OnScriptedLine(DialogueLine line) => StopSpeaking(hideSubtitle: false);

        private void Update()
        {
            if (_runner == null) Hook(Services.Get<DialogueRunner>()); // the Systems prefab can arrive after this scene

            if (_pending == null) return;
            if (Time.time > _pendingUntil) { _pending = null; return; }
            if (CanSpeakNow()) { var set = _pending; _pending = null; Speak(set); }
        }

        /// <summary>
        /// Asks Jack to react with a line from <paramref name="set"/>. Returns false if the set is cooling down, used up,
        /// lost its chance roll, or Jack can't speak now (it may still play shortly if the set waits when busy).
        /// </summary>
        public bool Say(JackBarkSet set)
        {
            if (set == null || set.lines.Count == 0) return false;
            var state = State(set);
            if (set.maxPlays > 0 && state.Plays >= set.maxPlays) return false;
            if (Time.time - state.LastTime < set.cooldownSeconds) return false;
            if (set.chance < 1f && UnityEngine.Random.value > set.chance) return false;

            if (!CanSpeakNow())
            {
                if (set.waitIfBusySeconds > 0f && (_pending == null || _pending == set))
                {
                    _pending = set;
                    _pendingUntil = Time.time + set.waitIfBusySeconds;
                }
                return false;
            }
            Speak(set);
            return true;
        }

        /// <summary>True once a set has reached its play limit.</summary>
        public bool IsUsedUp(JackBarkSet set) => set != null && set.maxPlays > 0 && State(set).Plays >= set.maxPlays;

        private bool CanSpeakNow() =>
            _speaking == null && Time.time >= _quietUntil && !ControlLocks.IsLocked && (_runner == null || !_runner.IsPlaying);

        private void Speak(JackBarkSet set)
        {
            var state = State(set);
            int index = PickLine(set, state);
            state.Plays++;
            state.LastTime = Time.time;
            state.Last = index;
            _speaking = StartCoroutine(Run(set.lines[index]));
        }

        private static int PickLine(JackBarkSet set, SetState state)
        {
            int count = set.lines.Count;
            if (set.order == JackBarkSet.Order.InOrder)
            {
                int i = Mathf.Min(state.Next, count - 1);
                state.Next = i + 1;
                return i;
            }
            if (count == 1) return 0;
            int pick = UnityEngine.Random.Range(0, count - 1);
            if (pick >= state.Last && state.Last >= 0) pick++; // skip the previous line
            return Mathf.Clamp(pick, 0, count - 1);
        }

        private IEnumerator Run(DialogueLine line)
        {
            if (line.voiceClip != null)
            {
                voice.clip = line.voiceClip;
                voice.volume = barkVolume * TheWayBack.Settings.GameSettings.VoiceVolume; // Voice slider in Settings
                voice.Play();
            }

            var subtitles = Services.Get<ISubtitleDisplay>();
            if (subtitles != null && !string.IsNullOrEmpty(line.text))
            {
                string name = line.speaker != null && !line.speaker.hideNameInSubtitles ? line.speaker.displayName : null;
                Color color = line.speaker != null ? line.speaker.subtitleColor : Color.white;
                subtitles.Show(name, line.text, color);
            }

            yield return new WaitForSeconds(line.GetDuration());
            StopSpeaking(hideSubtitle: true);
        }

        private void StopSpeaking(bool hideSubtitle)
        {
            if (_speaking == null) return;
            StopCoroutine(_speaking);
            _speaking = null;
            if (voice != null && voice.isPlaying) voice.Stop();
            if (hideSubtitle) Services.Get<ISubtitleDisplay>()?.Hide();
            _quietUntil = Time.time + minGapSeconds;
        }

        private SetState State(JackBarkSet set)
        {
            if (!_states.TryGetValue(set.name, out var state)) _states[set.name] = state = new SetState();
            return state;
        }

        // ------------------------------------------------------------ saving

        [Serializable] private struct Entry { public string set; public int plays; public int next; }
        [Serializable] private struct SaveData { public List<Entry> sets; }

        public string CaptureState()
        {
            var data = new SaveData { sets = new List<Entry>() };
            foreach (var pair in _states)
                data.sets.Add(new Entry { set = pair.Key, plays = pair.Value.Plays, next = pair.Value.Next });
            return JsonUtility.ToJson(data);
        }

        public void RestoreState(string json)
        {
            _states.Clear();
            var data = JsonUtility.FromJson<SaveData>(json);
            if (data.sets == null) return;
            foreach (var entry in data.sets)
                _states[entry.set] = new SetState { Plays = entry.plays, Next = entry.next };
        }
    }
}
