using UnityEngine;

namespace TheWayOut.Blake.Acting
{
    /// <summary>
    /// Blake's own hand as he would see it from the bed: it rests just below the bottom of the frame, rises into view when
    /// the nurse takes it, and closes round hers in a weak squeeze with a firmer second pulse when she asks "Can you squeeze
    /// my hand for me?". The finger pivots are made by the scene builder (curl is a rotation about each pivot's local X, up).
    /// </summary>
    public class HandSqueezeProp : MonoBehaviour
    {
        [Tooltip("The nurse's line that starts it: the hand lifts for the whole of the hold window, the squeeze follows the line.")]
        public CueFilter holdWhen = new CueFilter("nurse", "squeeze my hand", -0.4f, 0f, 0.8f, 0.9f);
        [Tooltip("Finger and thumb pivots to curl: knuckle pivots first, then each one's next joint pivot.")]
        public Transform[] knuckles = new Transform[0];
        public Transform[] middleJoints = new Transform[0];
        public Transform thumb;
        [Range(0f, 100f)] public float knuckleCurl = 62f;
        [Range(0f, 100f)] public float middleCurl = 72f;
        [Range(0f, 60f)] public float thumbCurl = 30f;
        public float liftHeight = 0.1f;
        [Tooltip("Seconds after the nurse finishes asking before his fingers close.")]
        public float reactionDelay = 0.35f;

        /// <summary>0 open .. 1 full squeeze right now (read by the nurse's hand for her small response).</summary>
        public float Squeeze { get; private set; }
        /// <summary>0 resting on the blanket .. 1 lifted to the nurse.</summary>
        public float Lift { get; private set; }

        private Vector3 _restPosition;
        private Quaternion[] _knuckleRest, _middleRest;
        private Quaternion _thumbRest;

        // (seconds after he starts, strength): a weak close, a firmer pulse, a second softer one, then slowly letting go.
        private static readonly Vector2[] Curve =
        {
            new Vector2(0f, 0f), new Vector2(0.35f, 0.6f), new Vector2(0.7f, 0.5f), new Vector2(0.95f, 1.0f), new Vector2(1.4f, 0.65f),
            new Vector2(1.75f, 0.95f), new Vector2(2.9f, 0.85f), new Vector2(4.6f, 0.2f),
        };

        private void Start()
        {
            _restPosition = transform.position;
            _knuckleRest = new Quaternion[knuckles.Length];
            for (int i = 0; i < knuckles.Length; i++) _knuckleRest[i] = knuckles[i].localRotation;
            _middleRest = new Quaternion[middleJoints.Length];
            for (int i = 0; i < middleJoints.Length; i++) _middleRest[i] = middleJoints[i].localRotation;
            if (thumb != null) _thumbRest = thumb.localRotation;
        }

        private void LateUpdate()
        {
            double t = ActingClock.Now;
            Lift = holdWhen.Weight(t);
            transform.position = _restPosition + Vector3.up * (liftHeight * Lift);

            Squeeze = 0f;
            if (holdWhen.TryGetFirst(out var first))
            {
                double start = first.end - holdWhen.endOffset + reactionDelay; // the end of her line, without the hold offset
                float s = (float)(t - start);
                Squeeze = Sample(s) * Lift;
            }

            for (int i = 0; i < knuckles.Length; i++)
                if (knuckles[i] != null) knuckles[i].localRotation = _knuckleRest[i] * Quaternion.Euler(-knuckleCurl * Squeeze, 0f, 0f);
            for (int i = 0; i < middleJoints.Length; i++)
                if (middleJoints[i] != null) middleJoints[i].localRotation = _middleRest[i] * Quaternion.Euler(-middleCurl * Squeeze, 0f, 0f);
            if (thumb != null) thumb.localRotation = _thumbRest * Quaternion.Euler(0f, -thumbCurl * Squeeze, 0f);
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
