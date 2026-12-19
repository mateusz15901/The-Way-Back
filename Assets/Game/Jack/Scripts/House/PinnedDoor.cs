using System.Collections;
using UnityEngine;
using TheWayBack.Audio;
using TheWayBack.Core;
using TheWayOut.Jack.Survival;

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
        [SerializeField, Tooltip("Jack's voice when the door lands on him (\"Ah! ...Christ. My chest.\").")] private AudioClip painLine;
        [SerializeField, Tooltip("Jack's voice as he shoves it off (\"Get it off me.\").")] private AudioClip pushLine;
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
            // Most of the time the leaf comes down towards Jack, so it takes him with it: it lands leaning on him, he goes down, then he shoves it off and stands up.
            var stage = HandStage.Instance;
            bool onJack = stage != null && stage.CanKnockDown;
            float rest = onJack ? 0.7f : 1f;
            float seconds = 0.9f * Mathf.Sqrt(rest);
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                float k = t / seconds;
                Lay(rest * k * k);                      // accelerates like something heavy falling
                yield return null;
            }
            Lay(rest);
            if (fallSound != null) Services.Get<AudioManager>()?.PlayAt(fallSound, leaf.position, 1f, 0.9f);
            if (!onJack)
            {
                EventBus<HintRequested>.Raise(new HintRequested("The door's down. Nothing between me and the stairs.", 4f));
                yield break;
            }

            yield return stage.Collapse(0.3f);
            EventBus<HintRequested>.Raise(new HintRequested("Ah! ...Christ. My chest.", 4.5f));
            Speak(painLine);
            yield return new WaitForSecondsRealtime(painLine != null ? painLine.length + 0.5f : 2.4f);
            EventBus<HintRequested>.Raise(new HintRequested("Get it off me.", 2f));
            Speak(pushLine);
            yield return new WaitForSecondsRealtime(pushLine != null ? pushLine.length + 0.3f : 1.0f);
            yield return stage.PushHands(1.2f, k => Lay(Mathf.Lerp(rest, 1f, k)));
            if (fallSound != null) Services.Get<AudioManager>()?.PlayAt(fallSound, leaf.position, 0.8f, 1.1f);
            yield return stage.StandUp(0.9f);
            EventBus<HintRequested>.Raise(new HintRequested("The door's down. Nothing between me and the stairs.", 4f));
        }

        private static void Speak(AudioClip clip)
        {
            var cam = Camera.main;
            if (clip != null && cam != null) Services.Get<AudioManager>()?.PlayAt(clip, cam.transform.position, 1f, 1f);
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
