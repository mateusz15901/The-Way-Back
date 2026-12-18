using UnityEngine;
using TheWayBack.Core;

namespace TheWayOut.Jack.Cottage
{
    /// <summary>
    /// The bedroom door after it has been locked from outside. The hinge pins are on Jack's side: with a screwdriver
    /// he can knock them all out and lift the door off. Each <see cref="HingePin"/> reports here.
    /// </summary>
    public class HingeDoor : MonoBehaviour
    {
        public const string FreedFlag = "ch01.door_freed";

        [SerializeField] private GameObject doorToRemove;
        [SerializeField, Min(1)] private int pinsNeeded = 3;
        [SerializeField] private StealthWatcher watcher;
        [SerializeField] private AudioClip liftClip;

        private int _removed;

        public void PinRemoved()
        {
            _removed++;
            if (watcher != null) watcher.NoteDownstairsNoise();

            if (_removed < pinsNeeded)
            {
                CottageDirector.Hint($"One pin out. {pinsNeeded - _removed} to go.");
                return;
            }

            if (doorToRemove != null) doorToRemove.SetActive(false);
            CottageDirector.PlayAt(liftClip, transform.position, 1f);
            Services.Get<StoryState>()?.SetFlag(FreedFlag);
            CottageDirector.Hint("The door lifts off its hinges.");
        }
    }
}
