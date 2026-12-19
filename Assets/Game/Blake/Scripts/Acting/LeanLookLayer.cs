using UnityEngine;

namespace TheWayOut.Blake.Acting
{
    /// <summary>
    /// Leans the body over a point and turns the head to face another (for example a paramedic bending over Blake's face,
    /// or a detective glancing from the screen to the person she is questioning).
    /// </summary>
    public class LeanLookLayer : ActingLayer
    {
        public CueFilter when = CueFilter.Always();
        [Tooltip("What the head faces.")] public Transform lookTarget;
        [Tooltip("Faced instead of the look target while 'alternateWhen' is on (e.g. while this person speaks).")]
        public Transform alternateTarget;
        public CueFilter alternateWhen = new CueFilter { speaker = "none-set" };
        [Tooltip("Where the spine bends towards; the look target when empty.")] public Transform leanTarget;
        [Range(0f, 70f)] public float leanDegrees;
        [Range(0f, 1f)] public float lookWeight = 1f;
        [Range(10f, 90f)] public float maxHeadTurn = 55f;
        [Range(0f, 60f), Tooltip("The head never looks further below the horizon than this (keeps the face up and the hair off it).")]
        public float maxLookDown = 18f;

        public override void Apply(CharacterActor actor, double time)
        {
            float w = when.Weight(time);
            if (w <= 0.001f) return;

            var lean = leanTarget != null ? leanTarget : lookTarget;
            if (lean != null && leanDegrees > 0f) actor.Lean(lean.position, leanDegrees * w);

            if (lookTarget == null) return;
            Vector3 point = lookTarget.position;
            if (alternateTarget != null)
            {
                float alt = alternateWhen.Weight(time);
                point = Vector3.Lerp(point, alternateTarget.position, alt);
            }
            actor.LookAt(point, w * lookWeight, maxHeadTurn, maxLookDown);
        }
    }
}
