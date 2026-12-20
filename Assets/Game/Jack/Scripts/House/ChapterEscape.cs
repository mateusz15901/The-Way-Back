using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TheWayBack.Core;
using TheWayBack.Core.Flow;
using TheWayBack.Narrative;
using TheWayBack.Player;

namespace TheWayOut.Jack.House
{
    /// <summary>
    /// The escape attempt. Once <see cref="Arm"/> has been called (Jack steps out of the front door and the car is coming up
    /// the track): when the car stops, Jack recognises who it is and says he has to get into the forest. Reaching the trees
    /// (running down the track towards the car doesn't count) a shot rings out, Jack is hit in the leg and goes down, black.
    /// He wakes where he started, tied to a chair (<see cref="ChairCaptive"/>). Nothing is shown of the people in the car.
    /// Clips load from <c>Resources/TheWayOut/Escape</c> so no scene wiring is needed.
    /// </summary>
    public class ChapterEscape : MonoBehaviour
    {
        private const string Res = "TheWayOut/Escape/";

        [Header("Where the trees start")]
        [Tooltip("House footprint in world XZ (x, z, width, depth).")]
        [SerializeField] private Rect house;
        [Tooltip("Distance from the house walls where the treeline starts.")]
        [SerializeField] private float treeline = 12f;
        [Tooltip("Centre line of the track (world). Within trackHalfWidth of it is still the track, not the trees.")]
        [SerializeField] private Vector3[] track = new Vector3[0];
        [SerializeField] private float trackHalfWidth = 3.5f;

        [Header("What happens")]
        [SerializeField] private SegmentController segment;
        [SerializeField] private CarVisit car;
        [Header("Where Jack woke up (the cellar) and his body model")]
        [SerializeField] private bool hasWake;
        [SerializeField] private Vector3 wakePosition;
        [SerializeField] private float wakeYaw;
        [SerializeField] private GameObject bodyPrefab;
        [SerializeField] private Material[] bodyMaterials;
        [SerializeField] private float fadeSeconds = 0.9f;
        [SerializeField] private string setFlag = "ch01.escaped";
        [SerializeField] private string shotFlag = "ch01.shotInLeg";
        [SerializeField] private string runLine = "Oh shit... it's them. I have to get into the forest!";
        [SerializeField] private string painLine = "Aaagh! My leg!";
        [SerializeField] private float blackSeconds = 3.5f;

        private bool _armed, _arrived, _done, _spoke;
        private Transform _player;
        private FirstPersonController _fpc;
        private Vector3 _wakePos;
        private float _wakeYaw;
        private bool _haveWake;
        private Vector3 _wakeCandidate;
        private float _still;
        private AudioSource _voice, _sfx;

        /// <summary>From now on, reaching the trees ends the escape attempt.</summary>
        public void Arm() { _armed = true; TrySpeakRun(); }

        private void Awake()
        {
            if (car != null) car.Arrived += OnCarArrived;
        }

        private void OnDestroy()
        {
            if (car != null) car.Arrived -= OnCarArrived;
        }

        private void OnCarArrived() { _arrived = true; TrySpeakRun(); }

        private void TrySpeakRun()
        {
            if (_spoke || !_armed || !_arrived) return;
            _spoke = true;
            Speak(Res + "VO_07_Escape_Run_jack", runLine, 4.2f);
        }

        private void Update()
        {
            if (_done) return;
            if (_player == null)
            {
                var p = GameObject.FindWithTag("Player");
                if (p == null) return;
                _player = p.transform;
                _fpc = p.GetComponent<FirstPersonController>();
                if (_fpc != null && bodyPrefab != null) WoundedJack.Ensure(_fpc, bodyPrefab, bodyMaterials);   // Jack's body, visible when looking down
            }
            // Where Jack woke up the first time: the chair goes there. Taken once he has stood still for a moment
            // (the player may still be placed at his spawn point on the first frames).
            if (!_haveWake && hasWake) { _wakePos = wakePosition; _wakeYaw = wakeYaw; _haveWake = true; }
            if (!_haveWake)
            {
                if ((_player.position - _wakeCandidate).sqrMagnitude > 0.0004f) { _wakeCandidate = _player.position; _still = 0f; }
                else _still += Time.deltaTime;
                if (_still > 0.6f) { _wakePos = _wakeCandidate; _wakeYaw = _player.eulerAngles.y; _haveWake = true; }
            }
            if (!_armed) return;
            Vector3 pos = _player.position;
            if (DistanceToHouse(pos) < treeline || DistanceToTrack(pos) < trackHalfWidth) return;
            _done = true;
            StartCoroutine(Run());
        }

        private float DistanceToHouse(Vector3 p)
        {
            float dx = Mathf.Max(house.xMin - p.x, 0f, p.x - house.xMax);
            float dz = Mathf.Max(house.yMin - p.z, 0f, p.z - house.yMax);
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        private float DistanceToTrack(Vector3 p)
        {
            float best = float.MaxValue;
            var q = new Vector2(p.x, p.z);
            for (int i = 1; i < track.Length; i++)
            {
                var a = new Vector2(track[i - 1].x, track[i - 1].z);
                var b = new Vector2(track[i].x, track[i].z);
                var ab = b - a;
                float t = Mathf.Clamp01(Vector2.Dot(q - a, ab) / Mathf.Max(1e-4f, ab.sqrMagnitude));
                best = Mathf.Min(best, Vector2.Distance(q, a + ab * t));
            }
            return best;
        }

        // ------------------------------------------------------------------ the shot

        private IEnumerator Run()
        {
            ControlLocks.Add(this);
            var story = Services.Get<StoryState>();
            if (story != null)
            {
                if (!string.IsNullOrEmpty(setFlag)) story.SetFlag(setFlag);
                if (!string.IsNullOrEmpty(shotFlag)) story.SetFlag(shotFlag);
            }
            Services.Get<ISubtitleDisplay>()?.Hide();

            // One loud shot from behind him, then the leg goes.
            PlaySfx("sfx_gunshot", 1f);
            if (_fpc != null) WoundedJack.Ensure(_fpc, bodyPrefab, bodyMaterials).Wound();   // from now on he breathes hard and sounds hurt
            yield return new WaitForSeconds(0.2f);
            Speak(Res + "VO_07_Escape_Pain_jack", painLine, 2.8f);
            var flash = MakeFlash();

            // The leg goes: he falls forward and the screen goes black just before his face hits the ground.
            var fader = Services.Get<ScreenFader>();
            Coroutine fade = null;
            Transform piv = null;
            if (_fpc != null)
            {
                piv = Camera.main != null ? Camera.main.transform : null;
                while (piv != null && piv.parent != null && piv.parent != _fpc.transform) piv = piv.parent;
            }
            Vector3 p0 = piv != null ? piv.localPosition : Vector3.zero;
            Quaternion r0 = piv != null ? piv.localRotation : Quaternion.identity;
            const float fall = 1.0f;
            for (float t = 0f; t < fall; t += Time.deltaTime)
            {
                float k = t / fall; k *= k;   // slow at first, then faster as he drops
                if (piv != null)
                {
                    piv.localPosition = p0 + new Vector3(0f, -(p0.y - 0.22f) * k, 0.65f * k);
                    piv.localRotation = r0 * Quaternion.Euler(78f * k, 0f, 8f * k);
                }
                flash.alpha = Mathf.Lerp(0.5f, 0f, t / 1.2f);
                if (fade == null && t > fall * 0.72f && fader != null) fade = fader.FadeToBlack(0.3f);
                yield return null;
            }
            PlaySfx("sfx_body_fall", 0.9f);
            if (fade != null) yield return fade;
            else if (fader != null) yield return fader.FadeToBlack(0.2f);
            else yield return new WaitForSeconds(fadeSeconds);
            Destroy(flash.gameObject);
            if (car != null) car.Halt(0.1f);
            yield return new WaitForSeconds(blackSeconds);

            // Wakes where he started, tied to a chair.
            var chair = new GameObject("Chair (captive)").AddComponent<ChairCaptive>();
            chair.Setup(_wakePos, _wakeYaw, _fpc);
            ControlLocks.Remove(this);
            if (fader != null) yield return fader.FadeFromBlack(2.5f);
            chair.Begin();
        }

        private CanvasGroup MakeFlash()
        {
            var go = new GameObject("Shot Flash", typeof(Canvas), typeof(CanvasGroup));
            go.transform.SetParent(transform, false);
            go.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            go.GetComponent<Canvas>().sortingOrder = 31000;
            var img = new GameObject("Red", typeof(RectTransform), typeof(Image));
            img.transform.SetParent(go.transform, false);
            var rt = (RectTransform)img.transform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            img.GetComponent<Image>().color = new Color(0.55f, 0.02f, 0.02f);
            var g = go.GetComponent<CanvasGroup>();
            g.alpha = 0.5f; g.blocksRaycasts = false;
            return g;
        }

        // ------------------------------------------------------------------ audio

        private void EnsureSources()
        {
            if (_voice == null)
            {
                var v = new GameObject("Escape Voice"); v.transform.SetParent(transform, false);
                _voice = v.AddComponent<AudioSource>(); _voice.spatialBlend = 0f; _voice.playOnAwake = false;
            }
            if (_sfx == null)
            {
                var s = new GameObject("Escape SFX"); s.transform.SetParent(transform, false);   // one source per object (voice mix puts a filter on each)
                _sfx = s.AddComponent<AudioSource>(); _sfx.spatialBlend = 0f; _sfx.playOnAwake = false;
            }
        }

        private void PlaySfx(string name, float volume)
        {
            EnsureSources();
            var clip = Resources.Load<AudioClip>(Res + name);
            if (clip != null) _sfx.PlayOneShot(clip, volume * TheWayBack.Settings.GameSettings.SfxVolume);
        }

        private void Speak(string path, string text, float seconds)
        {
            EnsureSources();
            var clip = Resources.Load<AudioClip>(path);
            if (clip != null)
            {
                _voice.clip = clip;
                _voice.volume = TheWayBack.Settings.GameSettings.VoiceVolume;
                _voice.Play();
                seconds = Mathf.Max(seconds, clip.length);
            }
            var subs = Services.Get<ISubtitleDisplay>();
            if (subs != null) { subs.Show("Jack", text, Color.white); StartCoroutine(HideLater(seconds)); }
        }

        private IEnumerator HideLater(float s)
        {
            yield return new WaitForSeconds(s + 0.3f);
            Services.Get<ISubtitleDisplay>()?.Hide();
        }
    }
}
