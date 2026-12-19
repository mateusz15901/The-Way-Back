using UnityEngine;
using TheWayBack.Core;
using TheWayBack.Narrative;

namespace TheWayOut.Blake.Acting
{
    /// <summary>
    /// Reaches one hand to a target while the matching dialogue plays: either holds on it (a nurse holding a patient's
    /// hand) or taps it in bursts (a paramedic tapping an unconscious man's cheek to wake him: "Can you hear me?").
    /// The target is where the palm lands; the wrist stops <see cref="handLength"/> short of it along the arm.
    /// </summary>
    public class ReachLayer : ActingLayer
    {
        public enum Style { Hold, Tap }

        public Style style = Style.Hold;
        public bool rightHand = true;
        public CueFilter when = new CueFilter();
        public Transform target;
        [Tooltip("Wrist stops this far short of the target, along the arm: about the length of a palm.")]
        public float handLength = 0.07f;

        [Header("Tap")]
        [Tooltip("Where the hand waits between taps, relative to the target (world space).")]
        public Vector3 hoverOffset = new Vector3(0f, 0.12f, 0.06f);
        public float tapInterval = 0.62f;
        [Tooltip("Taps in each burst. A burst starts 'firstTapDelay' seconds into the matching line.")]
        public int tapsPerLine = 4;
        public float firstTapDelay = 0.35f;
        public float tapVolume = 0.35f;
        [Range(0f, 1f), Tooltip("Camera jolt for each tap, 0 for none (only when the scene has a CameraShake).")]
        public float cameraJolt = 0.07f;

        [Header("Hold")]
        [Tooltip("When set, the hand presses a few millimetres with each pulse of this squeeze.")]
        public HandSqueezeProp squeezeSource;

        private int _lastTap = -1;

        public override void Apply(CharacterActor actor, double time)
        {
            var upper = actor.UpperArm(rightHand);
            var lower = actor.LowerArm(rightHand);
            var hand = actor.Hand(rightHand);
            if (target == null || upper == null || lower == null || hand == null) return;

            float w = when.Weight(time);
            if (w <= 0.001f) { _lastTap = -1; return; }

            Vector3 contact = target.position;
            Vector3 point = contact;

            if (style == Style.Tap)
            {
                float impulse = 0f;
                float hover = 1f;
                if (when.TryGetWindow(time, out var line))
                {
                    double since = time - line.start - firstTapDelay;
                    double burst = tapsPerLine * tapInterval;
                    if (since >= 0.0 && since < burst)
                    {
                        float phase = (float)(since / tapInterval) % 1f;
                        impulse = Mathf.Pow(0.5f + 0.5f * Mathf.Cos(phase * Mathf.PI * 2f), 5f);
                        int index = Mathf.FloorToInt((float)(since / tapInterval));
                        if (index != _lastTap) { _lastTap = index; OnTap(hand.position, actor); }
                    }
                    else if (since >= burst) hover = 0.55f;   // hand stays close, ready, once the taps are done
                    else _lastTap = -1;
                }
                point = contact + hoverOffset * hover * (1f - impulse);
            }
            else if (squeezeSource != null)
            {
                point += Vector3.down * (0.006f * squeezeSource.Squeeze);
            }

            Vector3 shoulder = upper.position;
            Vector3 dir = point - shoulder;
            Vector3 wrist = dir.sqrMagnitude > 1e-6f ? point - dir.normalized * handLength : point;
            ArmIK.Solve(upper, lower, hand, wrist, ElbowPole(actor, rightHand), w);

            // Palm down on the target, fingers pointing the way the arm reaches (flattened a little so the wrist stays straight).
            Vector3 fingers = Vector3.ProjectOnPlane(point - wrist, Vector3.up);
            if (fingers.sqrMagnitude < 1e-6f) fingers = Vector3.ProjectOnPlane(point - shoulder, Vector3.up);
            actor.OrientHand(rightHand, Vector3.down, fingers + Vector3.down * 0.15f, w);
        }

        private void OnTap(Vector3 at, CharacterActor actor)
        {
            if (tapVolume > 0f) ActingFoley.Play(ActingFoley.Tap, at, tapVolume);
            if (cameraJolt > 0f && Services.TryGet<CameraShake>(out var shake)) shake.AddTrauma(cameraJolt);
        }
    }
}
