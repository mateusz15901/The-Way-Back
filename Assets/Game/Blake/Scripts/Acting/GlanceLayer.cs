using UnityEngine;

namespace TheWayOut.Blake.Acting
{
    /// <summary>
    /// Keeps a bystander alive: the head turns now and then between a main target (usually Blake, i.e. the camera) and a few
    /// other points, holding each for a couple of seconds, with a smooth glide between them.
    /// </summary>
    public class GlanceLayer : ActingLayer
    {
        [Tooltip("The main thing this person watches; chosen about half the time.")]
        public Transform mainTarget;
        [Tooltip("Other places to glance at (a vehicle, the door, a colleague).")]
        public Transform[] otherTargets = new Transform[0];
        public Vector2 holdSeconds = new Vector2(1.8f, 4.5f);
        [Range(0f, 1f)] public float weight = 0.85f;
        public float maxHeadTurn = 60f;

        private Vector3 _point;
        private Transform _current;
        private float _nextChange;
        private bool _started;

        public override void Apply(CharacterActor actor, double time)
        {
            if (mainTarget == null) return;
            if (!_started) { _started = true; _current = mainTarget; _point = mainTarget.position; }

            if (Time.time >= _nextChange)
            {
                bool other = otherTargets.Length > 0 && Random.value > 0.5f;
                _current = other ? otherTargets[Random.Range(0, otherTargets.Length)] : mainTarget;
                if (_current == null) _current = mainTarget;
                _nextChange = Time.time + Random.Range(holdSeconds.x, holdSeconds.y);
            }
            _point = Vector3.Lerp(_point, _current.position, 1f - Mathf.Exp(-3.5f * Time.deltaTime));
            actor.LookAt(_point, weight * Mathf.Clamp01((float)time / 1.5f + 0.3f), maxHeadTurn);
        }
    }
}
