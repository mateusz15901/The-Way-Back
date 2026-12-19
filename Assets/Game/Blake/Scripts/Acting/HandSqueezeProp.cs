using UnityEngine;

namespace TheWayOut.Blake.Acting
{
    /// <summary>
    /// Blake's own right arm as he sees it from the bed: a real hand and forearm (the Blake character's mesh trimmed to the arm,
    /// bones posed here), lying on the blanket just below the frame. When the nurse reaches for it, it rises a little to meet her and,
    /// after she asks "Can you squeeze my hand for me?", the fingers close round hers in a weak squeeze with a firmer second
    /// pulse, then slowly let go. The scene builder (<c>ActingAdditions.BuildBlakeHand</c>) wires the bones and the calibrated curl axes.
    /// </summary>
    [DefaultExecutionOrder(400)]
    public class HandSqueezeProp : MonoBehaviour
    {
        [Tooltip("When the hand comes up to meet the nurse (before she asks) and how long she holds it.")]
        public CueFilter holdWhen = new CueFilter("nurse", "squeeze my hand", -1.2f, 0f, 1.0f, 0.9f);
        public Transform upper, lower, hand;
        [Tooltip("Index, middle, ring, pinky, thumb: three bones each (15 in all), with the curl axis of every bone.")]
        public Transform[] fingerBones = new Transform[0];
        public Vector3[] curlAxes = new Vector3[0];
        public Vector3 palmLocal, fingerLocal;
        public Vector3 restWrist, liftedWrist, elbowPole;
        [Tooltip("Moved onto the palm every frame: where the nurse's hand lands.")]
        public Transform grasp;
        [Tooltip("Degrees each finger bone closes at full curl (knuckle, middle, tip); the thumb uses 0.5 of it.")]
        public Vector3 curlDegrees = new Vector3(60f, 80f, 50f);
        [Range(0f, 1f)] public float relaxedCurl = 0.3f;
        [Range(0f, 1f)] public float squeezedCurl = 0.9f;
        [Tooltip("Seconds after the nurse finishes asking before his fingers close.")]
        public float reactionDelay = 0.35f;

        /// <summary>0 open .. 1 full squeeze right now (read by the nurse's hand for her small response).</summary>
        public float Squeeze { get; private set; }
        /// <summary>0 resting on the blanket .. 1 raised to the nurse.</summary>
        public float Lift { get; private set; }

        private Quaternion _upperRest, _lowerRest, _handRest;
        private Quaternion[] _fingerRest;
        private bool _ready;

        // (seconds after he starts, strength): a weak close, a firmer pulse, a second softer one, then slowly letting go.
        private static readonly Vector2[] Curve =
        {
            new Vector2(0f, 0f), new Vector2(0.35f, 0.6f), new Vector2(0.7f, 0.5f), new Vector2(0.95f, 1.0f), new Vector2(1.4f, 0.65f),
            new Vector2(1.75f, 0.95f), new Vector2(2.9f, 0.85f), new Vector2(4.6f, 0.2f),
        };

        private void Start()
        {
            if (upper == null || lower == null || hand == null) return;
            _upperRest = upper.localRotation; _lowerRest = lower.localRotation; _handRest = hand.localRotation;
            _fingerRest = new Quaternion[fingerBones.Length];
            for (int i = 0; i < fingerBones.Length; i++) _fingerRest[i] = fingerBones[i] != null ? fingerBones[i].localRotation : Quaternion.identity;
            _ready = true;
        }

        private void LateUpdate()
        {
            if (!_ready) return;
            double t = ActingClock.Now;
            Lift = holdWhen.Weight(t);

            Squeeze = 0f;
            if (holdWhen.TryGetFirst(out var first))
            {
                double start = first.end - holdWhen.endOffset + reactionDelay; // the end of her line, without the hold offset
                Squeeze = Sample((float)(t - start)) * Lift;
            }

            upper.localRotation = _upperRest; lower.localRotation = _lowerRest; hand.localRotation = _handRest;
            Vector3 wrist = Vector3.Lerp(restWrist, liftedWrist, Lift);
            ArmIK.Solve(upper, lower, hand, wrist, elbowPole, 1f);
            // Palm up, fingers pointing away from him, tilted a touch inwards.
            HandRig.Orient(lower, hand, palmLocal, fingerLocal, new Vector3(-0.2f, 1f, 0f), Vector3.forward + Vector3.left * 0.12f, 1f);

            if (grasp != null) grasp.position = hand.position + hand.TransformDirection(fingerLocal) * 0.05f + hand.TransformDirection(palmLocal) * 0.045f;

            float curl = Mathf.Lerp(relaxedCurl, squeezedCurl, Squeeze);
            for (int i = 0; i < fingerBones.Length && i < curlAxes.Length; i++)
            {
                if (fingerBones[i] == null) continue;
                int joint = i % 3;
                bool thumb = i >= 12;
                float deg = curlDegrees[joint] * curl * (thumb ? 0.5f : 1f);
                fingerBones[i].localRotation = _fingerRest[i] * Quaternion.AngleAxis(deg, curlAxes[i]);
            }
        }

        private static float Sample(float s)
        {
            if (s <= Curve[0].x) return 0f;
            for (int i = 1; i < Curve.Length; i++)
            {
                if (s > Curve[i].x) continue;
                float u = Mathf.InverseLerp(Curve[i - 1].x, Curve[i].x, s);
                u = u * u * (3f - 2f * u);
                return Mathf.Lerp(Curve[i - 1].y, Curve[i].y, u);
            }
            return Curve[Curve.Length - 1].y;
        }
    }
}
