using System.Collections;
using UnityEngine;
using TheWayBack.Core;
using TheWayBack.Core.Flow;
using TheWayBack.Player;

namespace TheWayOut.Jack.Cottage
{
    /// <summary>
    /// The last stretch of Part 1. When Jack steps out of the front door, headlights climb the track and a truck
    /// pulls up; two people sweep the yard with torches. They check three times: unless Jack is out of the open yard
    /// (in the woodshed) or already in the trees, he is walked back to the door and has to try again. Reaching the
    /// treeline ends the segment.
    /// </summary>
    public class YardArrival : MonoBehaviour
    {
        public const string BegunFlag = "ch01.yard_arrival";
        public const string EscapedFlag = "ch01.escaped_cottage";

        [Header("Truck")]
        [SerializeField] private Transform truck;
        [SerializeField] private Transform truckStart;
        [SerializeField] private Transform truckStop;
        [SerializeField, Min(2f)] private float driveSeconds = 16f;
        [SerializeField] private AudioSource engine;

        [Header("Searchers")]
        [SerializeField] private Transform[] searchers;
        [SerializeField, Min(2f)] private float sweepSeconds = 7f;
        [SerializeField] private int sweepsToPass = 3;

        [Header("Zones")]
        [SerializeField, Tooltip("The open yard between the door and the trees.")] private Collider yardZone;
        [SerializeField, Tooltip("Inside the woodshed.")] private Collider hideZone;
        [SerializeField] private Transform restartSpawn;

        private bool _begun;
        private bool _escaped;
        private FirstPersonController _player;

        /// <summary>Wired to the trigger just outside the front door.</summary>
        public void Begin()
        {
            if (_begun) return;
            _begun = true;
            Services.Get<StoryState>()?.SetFlag(BegunFlag);
            StartCoroutine(Run());
        }

        /// <summary>Wired to the treeline trigger: Jack made it into the woods.</summary>
        public void Escaped()
        {
            if (_escaped) return;
            _escaped = true;
            Services.Get<StoryState>()?.SetFlag(EscapedFlag);
            CottageDirector.Hint("Into the trees. Keep moving.");
            StartCoroutine(Finish());
        }

        private IEnumerator Finish()
        {
            yield return new WaitForSeconds(2.5f);
            var segment = Object.FindFirstObjectByType<SegmentController>();
            if (segment != null) segment.Complete();
        }

        private IEnumerator Run()
        {
            _player = Object.FindFirstObjectByType<FirstPersonController>();
            CottageDirector.Hint("Headlights on the track. Two sets.");
            if (engine != null) engine.Play();

            for (float t = 0f; t < driveSeconds && !_escaped; t += Time.deltaTime)
            {
                if (truck != null && truckStart != null && truckStop != null)
                    truck.position = Vector3.Lerp(truckStart.position, truckStop.position, Mathf.SmoothStep(0f, 1f, t / driveSeconds));
                yield return null;
            }
            if (engine != null) engine.Stop();

            yield return new WaitForSeconds(3f);
            CottageDirector.Hint("Torches in the yard. Get out of sight.");

            int passed = 0;
            while (!_escaped && passed < sweepsToPass)
            {
                for (float t = 0f; t < sweepSeconds && !_escaped; t += Time.deltaTime)
                {
                    for (int i = 0; i < searchers.Length; i++)
                    {
                        if (searchers[i] == null) continue;
                        var e = searchers[i].localEulerAngles;
                        e.y = Mathf.Sin(Time.time * (0.8f + 0.3f * i) + i) * 55f + 180f;
                        searchers[i].localEulerAngles = e;
                    }
                    yield return null;
                }
                if (_escaped) yield break;

                if (Exposed())
                {
                    yield return Caught();
                    passed = 0;
                }
                else passed++;
            }

            // They give up on the yard and go back inside; the way to the trees is clear.
            foreach (var s in searchers) if (s != null) s.gameObject.SetActive(false);
            if (!_escaped) CottageDirector.Hint("They've gone in. Now run.");
        }

        private bool Exposed()
        {
            if (_player == null || yardZone == null) return false;
            var p = _player.transform.position;
            return yardZone.bounds.Contains(p) && !(hideZone != null && hideZone.bounds.Contains(p));
        }

        private IEnumerator Caught()
        {
            ControlLocks.Add(this);
            var fader = Services.Get<ScreenFader>();
            if (fader != null) yield return fader.FadeToBlack(0.7f);
            if (_player != null && restartSpawn != null) _player.Teleport(restartSpawn.position, restartSpawn.eulerAngles.y, 0f);
            yield return new WaitForSeconds(1f);
            if (fader != null) yield return fader.FadeFromBlack(0.8f);
            ControlLocks.Remove(this);
            CottageDirector.Hint("A hand on your arm, a torch in your face, and then the door again. Try the woodshed.");
        }
    }
}
