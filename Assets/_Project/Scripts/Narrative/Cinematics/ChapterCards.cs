using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using TheWayBack.Core;
using TheWayBack.Core.UI;

namespace TheWayBack.Narrative
{
    /// <summary>
    /// Two plain black text cards, drawn by code (no scene or prefab setup):
    /// <list type="bullet">
    /// <item><b>Backstory</b> after the player presses New Game: who the brothers are, ages, the date, where they are
    /// driving from and to. Hooks <see cref="MainMenuController.NewGameHook"/>, then starts the game when it ends.</item>
    /// <item><b>Jack card</b> when a playable segment (scene 07) starts: black screen, "JACK", a timestamp and
    /// an unknown location, so the player knows the perspective has changed. The game world is frozen
    /// (time scale 0, audio paused, controls locked) while the card is up.</item>
    /// </list>
    /// Text is typed out letter by letter; any key or click finishes the line, then moves on. Edit the text and the date below.
    /// The game is set in the late 2000s: see <see cref="Year"/>.
    /// </summary>
    public class ChapterCards : MonoBehaviour
    {
        // ------------------------------------------------------------------ story data (edit here)

        /// <summary>The year the game is set in.</summary>
        public const string Year = "2009";

        private static readonly string[] Backstory =
        {
            "THURSDAY 22 OCTOBER " + Year,
            "BLAKE REEVE, 24.\nJACK REEVE, 27.",
            "Every Thursday Jack drives out to Fernley to have dinner with their dad.\nTonight Blake came with him.",
            "Now they are driving home to the city, across Ashby Vale, in the rain.",
            "22:41",
        };

        /// <summary>Segment id of the police interview scene (see Chapter01DataBuilder).</summary>
        private const string PoliceSegmentId = "police";

        private static readonly string[] PoliceCards =
        {
            "SATURDAY 24 OCTOBER " + Year + "\n10:20",
            "ASHBY VALE POLICE STATION\nInterview Room 2",
            "Two days after the crash. The hospital has let Blake go.\nThe police have some questions.",
        };

        private const string JackName = "JACK";
        private const string JackStamp = "FRIDAY 23 OCTOBER " + Year + "   05:52";
        private const string JackPlace = "Location unknown";

        // ------------------------------------------------------------------ timing

        internal const float CharsPerSecond = 22f, FadeOut = 1.0f, HoldMin = 2.4f, HoldPerChar = 0.045f, Gap = 0.6f;

        // ------------------------------------------------------------------ runtime

        private const int BodySize = 32, SubSize = 22, NameSize = 64;

        private static ChapterCards _instance;
        private AudioSource _audio;
        private AudioClip[] _ticks;
        private AudioClip _space, _carriage;

        internal static Font LoadFont()
        {
            // Courier Prime (OFL), shared Resources folder; falls back to the built-in font if it is missing.
            var f = Resources.Load<Font>("TheWayOut/Fonts/CourierPrime-Regular");
            return f != null ? f : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        private CanvasGroup _root;
        private Text _text;
        private Text _sub;
        private bool _running;
        private bool _awaitingSegment;
        private float _awaitingSince;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Spawn()
        {
            var go = new GameObject("[ChapterCards]");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<ChapterCards>();
            MainMenuController.NewGameHook = _instance.PlayBackstory;
        }

        private void OnEnable() => EventBus<SegmentStarted>.Subscribe(OnSegmentStarted);
        private void OnDisable() => EventBus<SegmentStarted>.Unsubscribe(OnSegmentStarted);

        private void Awake()
        {
            var canvasGo = new GameObject("Canvas");
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 32000;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();
            _root = canvasGo.AddComponent<CanvasGroup>();

            var bg = new GameObject("Black").AddComponent<Image>();
            bg.transform.SetParent(canvasGo.transform, false);
            bg.color = Color.black;
            bg.raycastTarget = true; // swallows clicks on the menu underneath
            Stretch(bg.rectTransform);

            _text = MakeText(canvasGo.transform, "Text", BodySize, TextAnchor.MiddleCenter, 0.5f);
            _sub = MakeText(canvasGo.transform, "Sub", SubSize, TextAnchor.UpperCenter, 0.4f);
            _sub.color = new Color(0.62f, 0.62f, 0.62f, 1f);
            _audio = gameObject.AddComponent<AudioSource>();
            _audio.playOnAwake = false;
            _audio.spatialBlend = 0f;
            _audio.ignoreListenerPause = true; // still audible while the world is frozen under the Jack card
            BuildSounds();
            Hide();
        }

        // ------------------------------------------------------------------ typewriter sounds (synthesised)

        private void BuildSounds()
        {
            _ticks = new AudioClip[4];
            for (int i = 0; i < _ticks.Length; i++) _ticks[i] = Clack("tick" + i, 0.05f, 1800f + i * 260f, 150f + i * 12f, 0.55f, 70 + i);
            _space = Clack("space", 0.07f, 900f, 95f, 0.5f, 90);
            _carriage = Clack("return", 0.16f, 700f, 70f, 0.8f, 99);
        }

        private static AudioClip Clack(string name, float seconds, float clickHz, float thumpHz, float gain, int seed)
        {
            const int rate = 44100;
            int n = (int)(seconds * rate);
            var data = new float[n];
            var rng = new System.Random(seed);
            float prev = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                float hp = noise - prev; // crude high-pass: a sharp metallic click
                prev = noise;
                float click = hp * Mathf.Exp(-t * clickHz * 0.22f);
                float thump = Mathf.Sin(2f * Mathf.PI * thumpHz * t) * Mathf.Exp(-t * 90f);
                data[i] = Mathf.Clamp((click * 0.6f + thump * 0.8f) * gain, -1f, 1f);
            }
            var clip = AudioClip.Create(name, n, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private void Play(AudioClip clip, float volume)
        {
            if (_audio == null || clip == null) return;
            _audio.pitch = UnityEngine.Random.Range(0.94f, 1.06f);
            _audio.PlayOneShot(clip, volume);
        }

        private static void Tick(char c)
        {
            if (_instance == null) return;
            if (c == '\n') _instance.Play(_instance._carriage, 0.7f);
            else if (c == ' ') _instance.Play(_instance._space, 0.35f);
            else _instance.Play(_instance._ticks[UnityEngine.Random.Range(0, _instance._ticks.Length)], 0.5f);
        }

        private static Text MakeText(Transform parent, string name, int size, TextAnchor anchor, float yAnchor)
        {
            var t = new GameObject(name).AddComponent<Text>();
            t.transform.SetParent(parent, false);
            t.font = LoadFont();
            t.fontSize = size;
            t.alignment = anchor;
            t.color = new Color(0.9f, 0.9f, 0.9f, 1f);
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.lineSpacing = 1.3f;
            var rt = t.rectTransform;
            rt.anchorMin = new Vector2(0.15f, yAnchor);
            rt.anchorMax = new Vector2(0.85f, yAnchor);
            rt.pivot = new Vector2(0.5f, anchor == TextAnchor.UpperCenter ? 1f : 0.5f);
            rt.sizeDelta = new Vector2(0f, 400f);
            rt.anchoredPosition = Vector2.zero;
            return t;
        }

        private static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        private void Hide()
        {
            _root.alpha = 0f;
            _root.blocksRaycasts = false;
            _text.color = Fade(_text.color, 0f);
            _sub.color = Fade(_sub.color, 0f);
        }

        private static Color Fade(Color c, float a) { c.a = a; return c; }

        // ------------------------------------------------------------------ backstory

        /// <summary>Plays the backstory cards, then calls <paramref name="startGame"/>.</summary>
        private void PlayBackstory(Action startGame)
        {
            if (_running) return;
            StartCoroutine(BackstoryRoutine(startGame));
        }

        private IEnumerator BackstoryRoutine(Action startGame)
        {
            _running = true;
            _sub.text = "";
            _root.blocksRaycasts = true;
            yield return Alpha(_root, 0f, 1f, 0.8f);

            foreach (string line in Backstory)
            {
                yield return ShowText(_text, line);
            }

            yield return new WaitForSecondsRealtime(Gap);
            // Stay black over the loading screen; SegmentStarted of the first scene fades us out.
            _awaitingSegment = true;
            _awaitingSince = Time.unscaledTime;
            startGame();
            _running = false;
        }

        private void Update()
        {
            if (!_awaitingSegment) return;
            if (Time.unscaledTime - _awaitingSince > 20f) ReleaseAfterWait(); // never leave the screen black
        }

        private void ReleaseAfterWait()
        {
            _awaitingSegment = false;
            StartCoroutine(FadeAway());
        }

        private IEnumerator FadeAway()
        {
            yield return Alpha(_root, _root.alpha, 0f, 1.2f);
            Hide();
        }

        // ------------------------------------------------------------------ Jack card

        private void OnSegmentStarted(SegmentStarted evt)
        {
            if (_awaitingSegment)
            {
                // The first scene of a new game: reveal it.
                ReleaseAfterWait();
                return;
            }
            if (evt.IsPlayable && !_running) StartCoroutine(JackRoutine());
            else if (!evt.IsPlayable && evt.SegmentId == PoliceSegmentId && !_running) StartCoroutine(PoliceRoutine());
        }

        private IEnumerator PoliceRoutine()
        {
            _running = true;
            ControlLocks.Add(this);
            _sub.text = "";
            _text.text = "";
            _root.alpha = 1f; // opaque in the same frame the scene starts
            _root.blocksRaycasts = true;
            _text.color = Fade(_text.color, 0f);
            SetFrozen(true); // the interview timeline waits behind the cards
            yield return new WaitForSecondsRealtime(0.8f);
            foreach (string line in PoliceCards) yield return ShowText(_text, line);
            SetFrozen(false);
            ControlLocks.Remove(this);
            yield return Alpha(_root, 1f, 0f, 1.5f);
            Hide();
            _running = false;
        }

        private IEnumerator JackRoutine()
        {
            _running = true;
            ControlLocks.Add(this);
            _text.text = JackName;
            _text.fontSize = NameSize;
            _text.rectTransform.anchorMin = new Vector2(0.15f, 0.55f);
            _text.rectTransform.anchorMax = new Vector2(0.85f, 0.55f);
            _sub.text = JackStamp + "\n" + JackPlace;
            _root.alpha = 1f; // opaque in the same frame the scene starts, so no flash of the world
            _root.blocksRaycasts = true;
            _text.color = Fade(_text.color, 0f);
            _sub.color = Fade(_sub.color, 0f);

            SetFrozen(true);
            yield return new WaitForSecondsRealtime(0.8f);
            string stamp = _sub.text;
            _sub.text = "";
            yield return Type(_text, JackName, 6f);
            yield return new WaitForSecondsRealtime(0.4f);
            _sub.color = Fade(_sub.color, 1f);
            yield return Type(_sub, stamp, CharsPerSecond);
            yield return WaitSkippable(2.8f);
            yield return Alpha(_text, 1f, 0f, FadeOut, _sub);
            yield return new WaitForSecondsRealtime(0.5f);

            SetFrozen(false);
            ControlLocks.Remove(this);
            _text.fontSize = BodySize;
            _text.rectTransform.anchorMin = new Vector2(0.15f, 0.5f);
            _text.rectTransform.anchorMax = new Vector2(0.85f, 0.5f);
            yield return Alpha(_root, 1f, 0f, 1.5f);
            Hide();
            _running = false;
        }

        private static void SetFrozen(bool frozen)
        {
            if (PauseState.IsPaused) return; // the pause menu owns time while it is open
            Time.timeScale = frozen ? 0f : 1f;
            AudioListener.pause = frozen;
        }

        // ------------------------------------------------------------------ helpers

        private IEnumerator ShowText(Text t, string line)
        {
            yield return Type(t, line, CharsPerSecond);
            yield return WaitSkippable(HoldMin + line.Length * HoldPerChar);
            yield return Alpha(t, 1f, 0f, FadeOut);
            yield return new WaitForSecondsRealtime(Gap);
        }

        /// <summary>Types <paramref name="full"/> into <paramref name="t"/> letter by letter. A key press finishes it.</summary>
        internal static IEnumerator Type(Text t, string full, float charsPerSecond)
        {
            t.color = Fade(t.color, 1f);
            t.supportRichText = true;
            const string hide = "<color=#00000000>";
            int shown = 0;
            float clock = 0f;
            while (shown < full.Length)
            {
                clock += Time.unscaledDeltaTime;
                int target = Mathf.Min(full.Length, Mathf.FloorToInt(clock * charsPerSecond));
                if (clock > 0.4f && AnyPress()) { shown = full.Length; }
                else
                {
                    // One key sound per letter typed this frame, never more than 2 at once.
                    int sounds = 0;
                    for (; shown < target; shown++)
                        if (sounds++ < 2) Tick(full[shown]);
                }
                // A dot-style cursor sits after the last typed letter; the untyped rest is invisible, so the
                // centred layout stays put.
                string cursor = shown < full.Length && Mathf.FloorToInt(clock * 6f) % 2 == 0 ? "." : " ";
                t.text = shown < full.Length ? full.Substring(0, shown) + cursor + hide + full.Substring(shown) + "</color>" : full;
                yield return null;
            }
            t.text = full;
        }

        private static IEnumerator WaitSkippable(float seconds)
        {
            yield return null; // swallow the press that opened the card
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
            {
                if (t > 0.5f && AnyPress()) yield break;
                yield return null;
            }
        }

        private static bool AnyPress()
        {
            var k = Keyboard.current;
            var m = Mouse.current;
            return (k != null && (k.spaceKey.wasPressedThisFrame || k.enterKey.wasPressedThisFrame || k.escapeKey.wasPressedThisFrame))
                || (m != null && m.leftButton.wasPressedThisFrame);
        }

        private static IEnumerator Alpha(CanvasGroup g, float from, float to, float seconds)
        {
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
            {
                g.alpha = Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t / seconds));
                yield return null;
            }
            g.alpha = to;
        }

        private static IEnumerator Alpha(Text text, float from, float to, float seconds, Text also = null)
        {
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
            {
                float a = Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t / seconds));
                text.color = Fade(text.color, a);
                if (also != null) also.color = Fade(also.color, a);
                yield return null;
            }
            text.color = Fade(text.color, to);
            if (also != null) also.color = Fade(also.color, to);
        }
    }
}
