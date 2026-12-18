using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace TheWayBack.Narrative
{
    /// <summary>
    /// Free, plugin-less lip flap: opens the character's mouth in time with how loud their voice line is.
    /// <list type="bullet">
    /// <item>Finds the line by clip name (<c>VO_&lt;scene&gt;_&lt;n&gt;_&lt;speakerId&gt;</c>), either on a playing Timeline audio
    /// track or on a plain AudioSource (DialogueRunner), so it works with the shared VoiceMix source.</item>
    /// <item>Loudness comes from a 50 Hz envelope read once per clip (<see cref="AudioClip.GetData(float[], int)"/>).
    /// If the clip data cannot be read it flaps with a speech-like rhythm while the line plays.</item>
    /// <item>Mouth: drives the blendshape MouthOpen (also jawOpen / viseme_aa) and mixes in MouthWide / MouthPucker. The character FBXes
    /// carry these as real shape keys (Source~/build_characters.py). A model without one gets a jaw shape generated at runtime (needs Read/Write). If that fails
    /// (mesh not readable, no Head bone) the Head bone nods very slightly instead.</item>
    /// </list>
    /// Added to person prefabs by <c>CharacterModels.MakePerson</c>.
    /// </summary>
    [DisallowMultipleComponent]
    public class CharacterLipSync : MonoBehaviour
    {
        [Tooltip("Speaker ids this character voices, matched against the end of the clip name (e.g. nurse, ds_hale).")]
        public string[] speakerIds = new string[0];

        [Header("Response")]
        [Range(0f, 1f)] public float maxOpen = 0.8f;
        [Tooltip("Envelope below this counts as silence.")]
        [Range(0f, 0.5f)] public float noiseGate = 0.08f;
        public float openSpeed = 18f;
        public float closeSpeed = 10f;
        [Tooltip("How much of MouthWide / MouthPucker is mixed in while talking (0 = jaw only). Needs the shapes in the model.")]
        [Range(0f, 1f)] public float visemeAmount = 0.35f;

        [Header("Generated jaw shape (fallback: only used when the model has no mouth blendshape; the character FBXes now do)")]
        [Tooltip("Mouth line, as a fraction of the head-weighted vertex height measured from the bottom.")]
        [Range(0.1f, 0.6f)] public float mouthHeight = 0.32f;
        [Tooltip("Below this fraction the neck is left alone.")]
        [Range(0.0f, 0.4f)] public float chinHeight = 0.12f;
        [Tooltip("How far the jaw drops at full open, as a fraction of head height.")]
        [Range(0.02f, 0.3f)] public float jawDrop = 0.14f;

        [Header("Fallback nod (no blendshape possible)")]
        public float nodDegrees = 4f;

        private static readonly string[] ShapeNames = { "MouthOpen", "mouthOpen", "jawOpen", "JawOpen", "viseme_aa", "A" };
        private const string GeneratedName = "MouthOpen";
        private const float EnvelopeRate = 50f;

        private static readonly Dictionary<AudioClip, float[]> Envelopes = new Dictionary<AudioClip, float[]>();
        private static readonly float[] NoEnvelope = new float[0];

        // Extra mouth shapes that ship with the character FBXes (Source~/build_characters.py). Optional.
        private const string WideName = "MouthWide";
        private const string PuckerName = "MouthPucker";

        private struct ShapeTarget { public SkinnedMeshRenderer renderer; public int index, wide, pucker; }

        /// <summary>Index of a blendshape by name. Unity may import Blender shape keys as "Mesh.Name", so the suffix counts too.</summary>
        private static int FindShape(Mesh mesh, string shape)
        {
            int i = mesh.GetBlendShapeIndex(shape);
            if (i >= 0) return i;
            string suffix = "." + shape;
            for (int k = 0; k < mesh.blendShapeCount; k++)
            {
                string n = mesh.GetBlendShapeName(k);
                if (string.Equals(n, shape, System.StringComparison.OrdinalIgnoreCase) ||
                    n.EndsWith(suffix, System.StringComparison.OrdinalIgnoreCase)) return k;
            }
            return -1;
        }
        private readonly List<ShapeTarget> _shapes = new List<ShapeTarget>();
        private Transform _head;
        private Quaternion _headRest;
        private bool _ready;
        private float _open;

        private struct TimelineLine { public PlayableDirector director; public double start, end, clipIn; public AudioClip clip; }
        private readonly List<TimelineLine> _timelineLines = new List<TimelineLine>();
        private readonly List<AudioSource> _sources = new List<AudioSource>();
        private float _nextScan;

        private void OnEnable() { _nextScan = 0f; }

        private void Start() => Setup();

        /// <summary>Mouth openness 0..1 right now (for tests/debug).</summary>
        public float Open => _open;

        // ------------------------------------------------------------------ setup

        private void Setup()
        {
            _ready = true;
            foreach (var t in GetComponentsInChildren<Transform>(true))
                if (t.name == "Head") { _head = t; _headRest = t.localRotation; break; }

            var renderers = GetComponentsInChildren<SkinnedMeshRenderer>(true);
            foreach (var r in renderers)
            {
                if (r.sharedMesh == null) continue;
                foreach (string n in ShapeNames)
                {
                    int i = FindShape(r.sharedMesh, n);
                    if (i < 0) continue;
                    _shapes.Add(new ShapeTarget { renderer = r, index = i, wide = FindShape(r.sharedMesh, WideName), pucker = FindShape(r.sharedMesh, PuckerName) });
                    break;
                }
            }
            if (_shapes.Count > 0)
            {
                Debug.Log($"[LipSync] {name}: using real blendshape MouthOpen on {_shapes.Count} mesh(es) (+{System.Linq.Enumerable.Count(_shapes, s => s.wide >= 0)} with MouthWide)", this);
                return;
            }
            {
                var found = new System.Text.StringBuilder();
                foreach (var r in renderers)
                    if (r.sharedMesh != null && r.sharedMesh.blendShapeCount > 0)
                        found.Append(r.name).Append(": ").Append(r.sharedMesh.blendShapeCount).Append(" shapes; ");
                Debug.LogWarning($"[LipSync] {name}: NO MouthOpen blendshape found, using the generated jaw fallback (top lip will follow the bottom). " +
                                 $"Blendshapes on the model: {(found.Length == 0 ? "none - reimport the character FBX (branch claude/face-shape-keys) and rerun Rebuild Placeholder Prefabs and Scenes" : found.ToString())}", this);
            }

            GenerateJawShape(renderers);
        }

        private void GenerateJawShape(SkinnedMeshRenderer[] renderers)
        {
            if (_head == null) return;
            var rootToLocal = transform.worldToLocalMatrix;

            // Pass 1: bounding box of the vertices that follow the Head bone, in character space.
            var per = new List<(SkinnedMeshRenderer r, Mesh mesh, Vector3[] verts, float[] headW, Vector3[] charPos)>();
            bool any = false;
            Vector3 min = Vector3.one * float.MaxValue, max = Vector3.one * float.MinValue;
            foreach (var r in renderers)
            {
                var mesh = r.sharedMesh;
                if (mesh == null || !mesh.isReadable) continue;
                int headBone = System.Array.IndexOf(r.bones, _head);
                if (headBone < 0) continue;
                var verts = mesh.vertices;
                var bw = mesh.boneWeights;
                if (bw.Length != verts.Length) continue;
                var toChar = rootToLocal * r.transform.localToWorldMatrix;
                var w = new float[verts.Length];
                var pos = new Vector3[verts.Length];
                int count = 0;
                for (int i = 0; i < verts.Length; i++)
                {
                    var b = bw[i];
                    float hw = 0f;
                    if (b.boneIndex0 == headBone) hw += b.weight0;
                    if (b.boneIndex1 == headBone) hw += b.weight1;
                    if (b.boneIndex2 == headBone) hw += b.weight2;
                    if (b.boneIndex3 == headBone) hw += b.weight3;
                    w[i] = hw;
                    pos[i] = toChar.MultiplyPoint3x4(verts[i]);
                    if (hw > 0.5f) { min = Vector3.Min(min, pos[i]); max = Vector3.Max(max, pos[i]); count++; any = true; }
                }
                if (count > 0) per.Add((r, mesh, verts, w, pos));
            }
            if (!any) return;

            float height = max.y - min.y;
            if (height < 0.05f) return;
            float mouthY = min.y + mouthHeight * height;
            float chinY = min.y + chinHeight * height;
            float midZ = (min.z + max.z) * 0.5f;
            float depth = Mathf.Max(0.01f, max.z - midZ);
            float halfWidth = Mathf.Max(0.01f, (max.x - min.x) * 0.5f);
            float centreX = (max.x + min.x) * 0.5f;
            float blend = 0.06f * height;

            foreach (var (r, mesh, verts, hw, pos) in per)
            {
                var delta = new Vector3[verts.Length];
                var toMesh = r.transform.worldToLocalMatrix * transform.localToWorldMatrix;
                bool touched = false;
                for (int i = 0; i < verts.Length; i++)
                {
                    if (hw[i] < 0.05f) continue;
                    var p = pos[i];
                    float below = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(mouthY + blend, mouthY - blend, p.y));
                    float fadeNeck = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(chinY - blend, chinY + blend, p.y));
                    float front = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(midZ, midZ + depth * 0.5f, p.z));
                    float side = Mathf.Lerp(1f, 0.35f, Mathf.Clamp01(Mathf.Abs(p.x - centreX) / halfWidth));
                    float wgt = below * fadeNeck * front * side * Mathf.Clamp01(hw[i] * 2f);
                    if (wgt <= 0.001f) continue;
                    var move = new Vector3(0f, -1f, -0.18f) * (jawDrop * height * wgt); // down, a touch back
                    delta[i] = toMesh.MultiplyVector(move);
                    touched = true;
                }
                if (!touched) continue;
                var copy = Instantiate(mesh);
                copy.name = mesh.name + " (lipsync)";
                copy.AddBlendShapeFrame(GeneratedName, 100f, delta, null, null);
                r.sharedMesh = copy;
                _shapes.Add(new ShapeTarget { renderer = r, index = copy.GetBlendShapeIndex(GeneratedName), wide = -1, pucker = -1 });
            }
        }

        // ------------------------------------------------------------------ per frame

        private void Update()
        {
            if (!_ready) Setup();
            if (speakerIds == null || speakerIds.Length == 0) return;

            if (Time.unscaledTime >= _nextScan) { _nextScan = Time.unscaledTime + 0.5f; Scan(); }

            float level = CurrentLevel(out bool speaking);
            float target = speaking ? Mathf.Clamp01((level - noiseGate) / (1f - noiseGate)) * maxOpen : 0f;
            float speed = target > _open ? openSpeed : closeSpeed;
            _open = Mathf.MoveTowards(_open, target, speed * Time.deltaTime);
            Apply(_open);
        }

        private void Apply(float v)
        {
            if (_shapes.Count > 0)
            {
                // Slow, uneven drift between a wide "ee" and a rounded "oo" while the mouth is open; keeps the flap from
                // looking like one hinge. Only models that carry MouthWide / MouthPucker use it.
                float t = Time.time;
                float mix = 0.5f + 0.5f * Mathf.Sin(t * 7.3f) * Mathf.Sin(t * 2.9f + 0.8f);
                float wide = v * visemeAmount * mix * 100f, pucker = v * visemeAmount * (1f - mix) * 100f;
                foreach (var s in _shapes)
                {
                    if (s.renderer == null) continue;
                    s.renderer.SetBlendShapeWeight(s.index, v * 100f);
                    if (s.wide >= 0) s.renderer.SetBlendShapeWeight(s.wide, wide);
                    if (s.pucker >= 0) s.renderer.SetBlendShapeWeight(s.pucker, pucker);
                }
            }
            else if (_head != null)
            {
                _head.localRotation = _headRest * Quaternion.Euler(v * nodDegrees, 0f, 0f);
            }
        }

        private bool Matches(AudioClip clip)
        {
            if (clip == null) return false;
            string n = clip.name;
            foreach (string id in speakerIds)
                if (!string.IsNullOrEmpty(id) && n.EndsWith("_" + id, System.StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        private void Scan()
        {
            _timelineLines.Clear();
            _sources.Clear();
            foreach (var director in FindObjectsByType<PlayableDirector>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (!(director.playableAsset is TimelineAsset tl)) continue;
                foreach (var track in tl.GetOutputTracks())
                {
                    if (!(track is AudioTrack at)) continue;
                    foreach (var tc in at.GetClips())
                    {
                        var clip = (tc.asset as AudioPlayableAsset)?.clip;
                        if (!Matches(clip)) continue;
                        _timelineLines.Add(new TimelineLine { director = director, start = tc.start, end = tc.end, clipIn = tc.clipIn, clip = clip });
                    }
                }
            }
            foreach (var src in FindObjectsByType<AudioSource>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                if (src.clip != null && Matches(src.clip)) _sources.Add(src);
        }

        private float CurrentLevel(out bool speaking)
        {
            speaking = false;
            foreach (var l in _timelineLines)
            {
                if (l.director == null || l.director.state != PlayState.Playing) continue;
                double t = l.director.time;
                if (t < l.start || t >= l.end) continue;
                speaking = true;
                return Sample(l.clip, (float)(t - l.start + l.clipIn));
            }
            foreach (var s in _sources)
            {
                if (s == null || !s.isPlaying) continue;
                speaking = true;
                return Sample(s.clip, s.time);
            }
            return 0f;
        }

        private static float Sample(AudioClip clip, float time)
        {
            var env = GetEnvelope(clip);
            if (env.Length == 0)
            {
                // Clip data unreadable: syllable-like flap (about 5 per second, uneven).
                float a = Mathf.Abs(Mathf.Sin(time * 15.5f)), b = Mathf.Abs(Mathf.Sin(time * 8.3f + 1.7f));
                return Mathf.Clamp01(0.25f + 0.6f * a * (0.5f + 0.5f * b));
            }
            int i = Mathf.Clamp(Mathf.RoundToInt(time * EnvelopeRate), 0, env.Length - 1);
            return env[i];
        }

        private static float[] GetEnvelope(AudioClip clip)
        {
            if (Envelopes.TryGetValue(clip, out var cached)) return cached;
            float[] env = NoEnvelope;
            try
            {
                int channels = clip.channels;
                var data = new float[clip.samples * channels];
                if (clip.samples > 0 && clip.GetData(data, 0))
                {
                    int window = Mathf.Max(1, Mathf.RoundToInt(clip.frequency / EnvelopeRate));
                    int n = clip.samples / window + 1;
                    env = new float[n];
                    float peak = 0.0001f;
                    for (int i = 0; i < n; i++)
                    {
                        double sum = 0; int cnt = 0;
                        int from = i * window, to = Mathf.Min(clip.samples, from + window);
                        for (int f = from; f < to; f++) { float v = data[f * channels]; sum += v * v; cnt++; }
                        float rms = cnt > 0 ? Mathf.Sqrt((float)(sum / cnt)) : 0f;
                        env[i] = rms;
                        if (rms > peak) peak = rms;
                    }
                    // Normalise to the loud parts, lightly smoothed (3 taps) so it doesn't chatter.
                    for (int i = 0; i < n; i++) env[i] = Mathf.Clamp01(env[i] / (peak * 0.7f));
                    for (int i = 1; i < n - 1; i++) env[i] = (env[i - 1] + env[i] * 2f + env[i + 1]) * 0.25f;
                }
            }
            catch (System.Exception) { env = NoEnvelope; }
            Envelopes[clip] = env;
            return env;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Envelopes.Clear();
    }
}
