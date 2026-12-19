using UnityEngine;

namespace TheWayOut.Blake.Acting
{
    /// <summary>
    /// Open-handed gestures that go with someone's own voice lines (asking questions, explaining): the hands lift from
    /// wherever they were, drift in front of the chest in slow, uneven movements, and settle back when she or he stops.
    /// </summary>
    public class TalkGestureLayer : ActingLayer
    {
        public CueFilter when = new CueFilter();
        [Range(0f, 1.5f)] public float amplitude = 1f;
        [Tooltip("Gesture only with the right hand (a restrained speaker) or both.")]
        public bool bothHands = true;
        [Tooltip("Where the gestures centre, in front of the chest, in character space: y up from the shoulder line, z forward.")]
        public Vector3 centre = new Vector3(0f, -0.2f, 0.34f);
        public Vector2 nodDegrees = new Vector2(2.5f, 2f);

        public override void Apply(CharacterActor actor, double time)
        {
            float w = when.Weight(time);
            if (w <= 0.001f) return;
            float t = Time.time;
            var body = actor.transform;

            for (int h = 0; h < 2; h++)
            {
                bool right = h == 1;
                if (!right && !bothHands) continue;
                var upper = actor.UpperArm(right);
                var lower = actor.LowerArm(right);
                var hand = actor.Hand(right);
                if (upper == null || lower == null || hand == null) continue;

                float seed = h * 11.3f + CharacterActor.StableSeed(actor.name) * 0.0007f;
                float push = Mathf.PerlinNoise(t * 0.55f, seed) - 0.5f;          // in and out
                float lift = Mathf.PerlinNoise(t * 0.7f, seed + 5f) - 0.5f;      // up and down
                float sweep = Mathf.PerlinNoise(t * 0.45f, seed + 9f) - 0.5f;    // side to side
                float accent = Mathf.Pow(Mathf.PerlinNoise(t * 1.6f, seed + 2f), 3f); // a beat now and then
                float quiet = h == 0 ? 0.6f : 1f;                                // the left hand moves less

                float side = right ? 1f : -1f;
                Vector3 local = new Vector3(
                    -side * 0.07f + sweep * 0.2f * quiet * amplitude,
                    centre.y + (lift * 0.16f * quiet + accent * 0.07f) * amplitude,
                    centre.z + push * 0.2f * quiet * amplitude);
                Vector3 wrist = upper.position + body.TransformDirection(local);
                ArmIK.Solve(upper, lower, hand, wrist, ElbowPole(actor, right), w);

                // Palm turns over a little as the hand opens out.
                Vector3 axis = (hand.position - lower.position);
                if (axis.sqrMagnitude > 1e-6f) hand.rotation = Quaternion.AngleAxis((right ? 1f : -1f) * (20f * lift + 10f * accent) * w, axis.normalized) * hand.rotation;
            }

            // A small nod and tilt with the rhythm of speech.
            if (actor.Head != null)
            {
                float nod = (Mathf.PerlinNoise(t * 0.9f, 77f) - 0.5f) * 2f * nodDegrees.x * w;
                float tilt = (Mathf.PerlinNoise(77f, t * 0.6f) - 0.5f) * 2f * nodDegrees.y * w;
                actor.Head.rotation = Quaternion.AngleAxis(nod, body.right) * Quaternion.AngleAxis(tilt, body.forward) * actor.Head.rotation;
            }
        }
    }
}
