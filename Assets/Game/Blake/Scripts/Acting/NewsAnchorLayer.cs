using UnityEngine;

namespace TheWayOut.Blake.Acting
{
    /// <summary>
    /// A seated news presenter: hands clasped on the desk, eyes on the lens with a quick look down at the notes now and then,
    /// blinking every few seconds, and while a line is spoken a small, controlled amount of movement (the clasped hands shift,
    /// a nod with the rhythm of the sentence, the shoulders settle). Everything is keyed to the subtitle lines on the scene's
    /// Timeline through <see cref="CueFilter"/>, so it follows when the voice clips change length.
    /// <para>
    /// The MPFB models have no eyelid blend shape, so the blink looks for one by name (blink / eyes closed) and, when the model
    /// has none, falls back to a tiny dip of the head that reads as a blink at TV distance.
    /// </para>
    /// </summary>
    public class NewsAnchorLayer : ActingLayer
    {
        [Header("Where")]
        [Tooltip("The lens the presenter looks into (the broadcast camera).")]
        public Transform lens;
        [Tooltip("The notes on the desk the presenter glances down at.")]
        public Transform notes;
        [Tooltip("Where the clasped hands rest, in the presenter's own space: x sideways, y up from the floor, z forward.")]
        public Vector3 clasp = new Vector3(0f, 0.81f, 0.40f);
        [Tooltip("Half the gap between the two wrists.")]
        public float wristHalfGap = 0.035f;

        [Header("Speech")]
        public CueFilter speaking = new CueFilter("", "", 0f, 0.15f, 0.25f, 0.5f);

        [Header("Fingers")]
        [Range(0f, 1f), Tooltip("How far the fingers wrap round the other hand.")]
        public float fingerCurl = 0.45f;
        public Vector3 curlDegrees = new Vector3(45f, 60f, 35f);

        private Transform[][] _fingers = new Transform[2][];
        private Quaternion[][] _fingerRest = new Quaternion[2][];
        private Vector3[][] _curlAxes = new Vector3[2][];
        private SkinnedMeshRenderer _blinkMesh;
        private int _blinkShape = -1;
        private float _nextBlink = 1.5f;
        private float _blinkStart = -10f;
        private bool _setup;
        private float _seed;

        private const float BlinkSeconds = 0.17f;

        private void Setup(CharacterActor actor)
        {
            _setup = true;
            _seed = CharacterActor.StableSeed(name) * 0.001f;
            var all = actor.GetComponentsInChildren<Transform>(true);
            Transform Find(string n)
            {
                foreach (var t in all) if (string.Equals(t.name, n, System.StringComparison.OrdinalIgnoreCase)) return t;
                return null;
            }

            for (int h = 0; h < 2; h++)
            {
                bool right = h == 1;
                var hand = actor.Hand(right);
                if (hand == null) continue;
                Vector3 palmWorld = hand.TransformDirection(actor.PalmLocal(right));
                var bones = new System.Collections.Generic.List<Transform>();
                var axes = new System.Collections.Generic.List<Vector3>();
                foreach (var finger in new[] { "index", "middle", "ring", "pinky", "thumb" })
                {
                    string s = right ? "_r" : "_l";
                    var chain = new[] { Find(finger + "_01" + s), Find(finger + "_02" + s), Find(finger + "_03" + s) };
                    if (chain[0] == null || chain[1] == null || chain[2] == null) continue;
                    bones.AddRange(chain);
                    axes.AddRange(HandRig.CalibrateCurl(chain, palmWorld));
                }
                _fingers[h] = bones.ToArray();
                _curlAxes[h] = axes.ToArray();
                _fingerRest[h] = new Quaternion[bones.Count];
                for (int i = 0; i < bones.Count; i++) _fingerRest[h][i] = bones[i].localRotation;
            }

            foreach (var smr in actor.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var mesh = smr.sharedMesh;
                if (mesh == null) continue;
                for (int i = 0; i < mesh.blendShapeCount; i++)
                {
                    string n = mesh.GetBlendShapeName(i).ToLowerInvariant();
                    if (n.Contains("blink") || n.Contains("eyesclosed") || n.Contains("eyes_closed") || n.Contains("eyeclose"))
                    {
                        _blinkMesh = smr; _blinkShape = i; return;
                    }
                }
            }
        }

        public override void Apply(CharacterActor actor, double time)
        {
            if (!_setup) Setup(actor);
            float t = Time.time + _seed * 7f;
            float talk = speaking.Weight(time);
            var body = actor.transform;

            // ---- Hands: clasped on the desk, shifting a little while she or he talks. -------------------------------------
            Vector3 centre = clasp;
            centre.x += (Mathf.PerlinNoise(t * 0.5f, _seed) - 0.5f) * 0.016f * talk;
            centre.y += (Mathf.PerlinNoise(_seed + 3f, t * 0.6f) - 0.5f) * 0.014f * talk
                        + Mathf.Sin(t * 1.9f) * 0.002f * talk;
            centre.z += (Mathf.PerlinNoise(t * 0.4f, _seed + 8f) - 0.5f) * 0.03f * talk;
            for (int h = 0; h < 2; h++)
            {
                bool right = h == 1;
                var upper = actor.UpperArm(right);
                var lower = actor.LowerArm(right);
                var hand = actor.Hand(right);
                if (upper == null || lower == null || hand == null) continue;
                Vector3 local = centre + new Vector3((right ? 1f : -1f) * wristHalfGap, 0f, 0f);
                // Desk height is in character space measured from the floor, not from the shoulder.
                Vector3 wrist = body.TransformPoint(local);
                ArmIK.Solve(upper, lower, hand, wrist, ElbowPole(actor, right), 1f);

                // Palms turned in towards each other, fingers pointing at the lens and a little down onto the desk.
                Vector3 inward = body.right * (right ? -1f : 1f);
                Vector3 fingers = body.forward - body.up * 0.18f + inward * 0.12f;
                actor.OrientHand(right, inward - body.up * 0.15f, fingers, 1f);

                var bones = _fingers[h];
                if (bones == null) continue;
                for (int i = 0; i < bones.Length; i++)
                {
                    bool thumb = i >= 12;
                    float deg = curlDegrees[i % 3] * fingerCurl * (thumb ? 0.5f : 1f);
                    bones[i].localRotation = _fingerRest[h][i] * Quaternion.AngleAxis(deg, _curlAxes[h][i]);
                }
            }

            // ---- Gaze: the lens, with a quick look down at the notes every eight or nine seconds. ------------------------
            float notesGlance = 0f;
            float cycle = (t + 3f) % 8.5f;
            if (cycle > 7.3f) notesGlance = Mathf.Sin(Mathf.PI * Mathf.Clamp01((cycle - 7.3f) / 1.2f));
            if (lens != null) actor.LookAt(lens.position, 0.95f * (1f - notesGlance), 55f, 25f);
            if (notes != null && notesGlance > 0.01f) actor.LookAt(notes.position, 0.9f * notesGlance, 55f, 40f);

            // ---- Speaking: a nod with the sentence, shoulders settling. --------------------------------------------------
            if (actor.Head != null && talk > 0.001f)
            {
                float nod = Mathf.Sin(t * 2.3f + _seed) * 0.8f + (Mathf.PerlinNoise(t * 0.9f, 31f) - 0.5f) * 2.2f;
                float tilt = (Mathf.PerlinNoise(11f, t * 0.5f) - 0.5f) * 2.4f;
                float turn = (Mathf.PerlinNoise(t * 0.35f, 53f) - 0.5f) * 3f;
                actor.Head.rotation = Quaternion.AngleAxis(nod * talk, body.right) * Quaternion.AngleAxis(tilt * talk, body.forward)
                                      * Quaternion.AngleAxis(turn * talk, body.up) * actor.Head.rotation;
            }

            Blink(actor);
        }

        private void Blink(CharacterActor actor)
        {
            if (Time.time >= _nextBlink)
            {
                _blinkStart = Time.time;
                // Mostly every two to five seconds, now and then a double blink.
                _nextBlink = Time.time + (Random.value < 0.18f ? 0.35f : Random.Range(2.2f, 5.2f));
            }
            float u = (Time.time - _blinkStart) / BlinkSeconds;
            float closed = u >= 0f && u <= 1f ? Mathf.Sin(u * Mathf.PI) : 0f;
            if (_blinkMesh != null && _blinkShape >= 0)
                _blinkMesh.SetBlendShapeWeight(_blinkShape, closed * 100f);
            else if (actor.Head != null && closed > 0f)
                actor.Head.rotation = Quaternion.AngleAxis(closed * 0.9f, actor.transform.right) * actor.Head.rotation;
        }
    }
}
