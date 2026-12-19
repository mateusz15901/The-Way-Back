using UnityEngine;

namespace TheWayOut.Blake.Acting
{
    /// <summary>
    /// One piece of acting on a <see cref="CharacterActor"/> (lean and look, reach, type, gesture). Layers run in
    /// component order, each blending from whatever the layers before it left, after the actor has reset the body to
    /// its baked pose and added the idle breathing.
    /// </summary>
    [RequireComponent(typeof(CharacterActor))]
    public abstract class ActingLayer : MonoBehaviour
    {
        /// <param name="time">Scene Timeline time in seconds.</param>
        public abstract void Apply(CharacterActor actor, double time);

        /// <summary>Elbow pole point for an arm: out to the side, down and a little back.</summary>
        [Tooltip("How far out to the side the elbow is pushed (keeps the arm clear of the chest).")]
        public float elbowOut = 0.6f;

        protected Vector3 ElbowPole(CharacterActor actor, bool right)
        {
            var shoulder = actor.UpperArm(right);
            Vector3 local = new Vector3(right ? elbowOut : -elbowOut, -0.6f, -0.35f);
            return (shoulder != null ? shoulder.position : actor.transform.position) + actor.transform.TransformDirection(local);
        }
    }
}
