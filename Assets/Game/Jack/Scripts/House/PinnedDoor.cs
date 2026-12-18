using System.Collections;
using UnityEngine;
using TheWayBack.Audio;
using TheWayBack.Core;

namespace TheWayOut.Jack.House
{
    /// <summary>
    /// The cellar door: bolted on the far side, but its hinge pins are on Jack's side. When every
    /// <see cref="DoorHingePin"/> has been knocked out the leaf drops flat towards Jack and the way is open.
    /// Put this on the door's root; "leaf" is the transform that falls (pivot at the bottom hinge edge), and
    /// "fallDirection" the horizontal direction it falls in (into Jack's room).
    /// </summary>
    public class PinnedDoor : MonoBehaviour
    {
        public const string FreedFlag = "ch01.cellar_door_freed";

        [SerializeField] private Transform leaf;
        [SerializeField] private Vector3 fallDirection = Vector3.forward;
        [SerializeField, Min(1)] private int pinsNeeded = 2;
        [SerializeField] private AudioClip fallSound;
        [SerializeField, Tooltip("Colliders switched off as soon as the door starts to fall (the leaf and its 'bolted' interactable).")]
        private Collider[] collidersToDisable;

        private int _removed;
        private bool _freed;

        /// <summary>Called by each pin. "restored" is true when it is only being put back from a saved game.</summary>
        public void PinRemoved(bool restored)
        {
            _removed++;
            if (_freed) return;
            if (_removed < pinsNeeded)
            {
                if (!restored) EventBus<HintRequested>.Raise(new HintRequested($"One pin out. {pinsNeeded - _removed} to go.", 3f));
                return;
            }

            _freed = true;
            Services.Get<StoryState>()?.SetFlag(FreedFlag);
            foreach (var c in collidersToDisable) if (c != null) c.enabled = false;
            if (restored || !isActiveAndEnabled) { Lay(1f); return; }
            EventBus<HintRequested>.Raise(new HintRequested("That's the last pin. The door sags on its hinges...", 4f));
            StartCoroutine(Fall());
        }

        private IEnumerator Fall()
        {
            yield return new WaitForSeconds(0.7f);
            const float seconds = 0.9f;
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                float k = t / seconds;
                Lay(k * k);                      // accelerates like something heavy falling
                yield return null;
            }
            Lay(1f);
            if (fallSound != null) Services.Get<AudioManager>()?.PlayAt(fallSound, leaf.position, 1f, 0.9f);
            EventBus<HintRequested>.Raise(new HintRequested("The door's down. Nothing between me and the stairs.", 4f));
        }

        private Quaternion _start;
        private bool _haveStart;

        private void Lay(float amount)
        {
            if (leaf == null) return;
            if (!_haveStart) { _start = leaf.rotation; _haveStart = true; }
            Vector3 dir = new Vector3(fallDirection.x, 0f, fallDirection.z).normalized;
            Vector3 axis = Vector3.Cross(Vector3.up, dir);
            leaf.rotation = Quaternion.AngleAxis(Mathf.Lerp(0f, 87f, amount), axis) * _start;
        }
    }
}
