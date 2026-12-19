using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TheWayBack.Core;
using TheWayBack.Core.Flow;

namespace TheWayOut.Jack.House
{
    /// <summary>
    /// The end of Chapter One. Once <see cref="Arm"/> has been called (Jack steps out of the front door and the car is
    /// coming up the track), getting into the trees ends the chapter: the screen goes black, and from the dark Jack hears
    /// what happens behind him (the engine stops, car doors, the front door, people going through the house), then
    /// "END OF CHAPTER ONE", and the segment completes. Nobody is seen. Running down the track towards the car doesn't count.
    /// </summary>
    public class ChapterEscape : MonoBehaviour
    {
        [System.Serializable]
        public class Cue
        {
            public float at;
            public AudioClip clip;
            [Range(0f, 1f)] public float volume = 0.7f;
            public float pitch = 1f;
        }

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
        [SerializeField] private float fadeSeconds = 1.6f;
        [Tooltip("Sounds heard from the dark, timed from the moment the screen is black.")]
        [SerializeField] private Cue[] cues = new Cue[0];
        [SerializeField] private float cardAt = 19f;
        [SerializeField] private string cardText = "END OF CHAPTER ONE";
        [SerializeField] private float cardSeconds = 5f;
        [SerializeField] private string setFlag = "ch01.escaped";

        private bool _armed, _done;
        private Transform _player;

        /// <summary>From now on, reaching the trees ends the chapter.</summary>
        public void Arm() => _armed = true;

        private void Update()
        {
            if (!_armed || _done) return;
            if (_player == null)
            {
                var p = GameObject.FindWithTag("Player");
                if (p == null) return;
                _player = p.transform;
            }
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

        private IEnumerator Run()
        {
            ControlLocks.Add(this);
            var story = Services.Get<StoryState>();
            if (story != null && !string.IsNullOrEmpty(setFlag)) story.SetFlag(setFlag);

            var fader = Services.Get<ScreenFader>();
            if (fader != null) yield return fader.FadeToBlack(fadeSeconds);
            else yield return new WaitForSeconds(fadeSeconds);
            if (car != null) car.Halt(2.5f);

            // Heard from the trees: muffled by distance, no picture.
            var go = new GameObject("Escape Sounds");
            go.transform.SetParent(transform, false);
            var src = go.AddComponent<AudioSource>();
            src.spatialBlend = 0f;
            src.playOnAwake = false;
            var lp = go.AddComponent<AudioLowPassFilter>();
            lp.cutoffFrequency = 2200f;

            float t = 0f;
            int next = 0;
            while (t < cardAt)
            {
                while (next < cues.Length && cues[next].at <= t)
                {
                    var c = cues[next++];
                    if (c.clip == null) continue;
                    src.pitch = c.pitch;
                    src.PlayOneShot(c.clip, c.volume);
                }
                t += Time.deltaTime;
                yield return null;
            }

            yield return ShowCard();
            ControlLocks.Remove(this);
            if (segment != null) segment.Complete();
        }

        private IEnumerator ShowCard()
        {
            var canvasGo = new GameObject("End Card", typeof(Canvas), typeof(CanvasGroup));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 32000;               // above the black fader
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            var group = canvasGo.GetComponent<CanvasGroup>();
            group.alpha = 0f;

            var textGo = new GameObject("Text", typeof(RectTransform));
            textGo.transform.SetParent(canvasGo.transform, false);
            var rt = (RectTransform)textGo.transform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            var text = textGo.AddComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.text = cardText;
            text.fontSize = 46;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = new Color(0.86f, 0.86f, 0.84f);

            for (float f = 0f; f < 1f; f += Time.deltaTime / 1.5f) { group.alpha = f; yield return null; }
            group.alpha = 1f;
            yield return new WaitForSeconds(cardSeconds);
            for (float f = 1f; f > 0f; f -= Time.deltaTime / 1.5f) { group.alpha = f; yield return null; }
            group.alpha = 0f;
        }
    }
}
