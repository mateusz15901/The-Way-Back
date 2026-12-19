using UnityEngine;

namespace TheWayOut.Blake.Acting
{
    /// <summary>
    /// Both hands on a laptop keyboard. They rest on the keys all the time and type in uneven bursts while the matching
    /// dialogue plays (the detective taking down what Blake is saying), with soft key clicks. Another layer that comes later
    /// (<see cref="TalkGestureLayer"/>) takes the hands off the keys while she is the one speaking.
    /// </summary>
    public class TypingLayer : ActingLayer
    {
        [Tooltip("Middle of the keyboard. Local +x is across the keys, local +z is towards whoever types, +y up.")]
        public Transform keys;
        [Tooltip("Hands settle on the keys after this long.")]
        public CueFilter onKeys = CueFilter.Always(1.2f);
        [Tooltip("The lines she is typing up.")]
        public CueFilter typingWhen = new CueFilter("blake", "", 0.2f, 0.6f, 0.4f, 0.9f);
        public float handSpacing = 0.075f;
        public float hoverHeight = 0.045f;
        [Tooltip("How far behind the finger tips the wrists sit, towards the typist.")]
        public float wristBack = 0.075f;
        public float strokeHeight = 0.011f;
        public float keysPerSecond = 3.6f;
        public float clickVolume = 0.14f;

        private readonly float[] _strokePhase = new float[2];
        private readonly int[] _lastKey = { -1, -1 };

        public override void Apply(CharacterActor actor, double time)
        {
            if (keys == null) return;
            float onWeight = onKeys.Weight(time);
            if (onWeight <= 0.001f) return;
            float typing = typingWhen.Weight(time);
            float t = Time.time;
            // The typist faces the keyboard from its +z side, so her right hand is on the keyboard's -x side: mirror when needed.
            float handSign = Vector3.Dot(actor.transform.right, keys.right) >= 0f ? 1f : -1f;

            for (int h = 0; h < 2; h++)
            {
                bool right = h == 1;
                var upper = actor.UpperArm(right);
                var lower = actor.LowerArm(right);
                var hand = actor.Hand(right);
                if (upper == null || lower == null || hand == null) continue;

                // Uneven bursts: speed and strength wander; each hand has its own rhythm.
                float burst = Mathf.Lerp(0.35f, 1f, Mathf.PerlinNoise(t * 0.9f, h * 7.1f));
                float amp = typing * burst;
                _strokePhase[h] += Time.deltaTime * keysPerSecond * (0.7f + 0.6f * Mathf.PerlinNoise(h * 3.3f, t * 0.6f)) * (0.3f + amp);
                float cycle = _strokePhase[h];
                int keyIndex = Mathf.FloorToInt(cycle);
                float stroke = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(cycle * Mathf.PI * 2f)), 2f);
                if (amp > 0.3f && keyIndex != _lastKey[h] && _lastKey[h] >= 0 && clickVolume > 0f)
                    ActingFoley.Play(ActingFoley.Key, keys.position + keys.right * ((right ? 1f : -1f) * handSign * handSpacing), clickVolume * amp, 0.15f);
                _lastKey[h] = keyIndex;

                float side = (right ? 1f : -1f) * handSign;
                float drift = (Mathf.PerlinNoise(t * 1.3f, 20f + h) - 0.5f) * 0.05f * amp;
                float forward = (Mathf.PerlinNoise(t * 1.1f, 40f + h) - 0.5f) * 0.03f * amp;
                Vector3 local = new Vector3(side * handSpacing + drift, hoverHeight - stroke * strokeHeight * amp, wristBack + forward);
                Vector3 wrist = keys.TransformPoint(local);
                ArmIK.Solve(upper, lower, hand, wrist, ElbowPole(actor, right), onWeight);
            }
        }
    }
}
