using System.Collections;
using UnityEngine;
using TheWayBack.Core;
using TheWayBack.Player;

namespace TheWayOut.Jack.Cottage
{
    /// <summary>
    /// Runs the scripted beats of Part 1 (the cottage) that react to what the player has done: after the second phone
    /// call is cut short the watcher comes down to check on Jack and locks the bedroom door ("fix the lock on the
    /// back room"), and once the radio has been overheard it nudges the deadline with a hint now and then.
    /// <para>Everything is driven by story flags, so it works whatever order the player does things in.</para>
    /// </summary>
    public class CottageDirector : MonoBehaviour
    {
        public const string CallCutShortFlag = "ch01.jack_call_cut_short";
        public const string LockedInFlag = "ch01.locked_in";
        public const string RadioFlag = "ch01.overheard_radio";

        [Header("The check")]
        [SerializeField] private TheWayBack.Interaction.Door bedroomDoor;
        [SerializeField, Tooltip("Trigger box covering the bedroom floor.")] private Collider bedroomZone;
        [SerializeField, Tooltip("Where Jack is put if he is not in the bedroom when the check comes.")] private Transform bedroomSpawn;
        [SerializeField, Min(5f), Tooltip("Seconds between the footsteps starting and the door being locked.")] private float checkWarningSeconds = 28f;
        [SerializeField] private Transform upstairsPoint;
        [SerializeField] private AudioClip footstepsCue;
        [SerializeField] private AudioClip lockClip;

        [Header("Deadline reminders")]
        [SerializeField, Min(30f)] private float reminderEverySeconds = 420f;

        private bool _checkStarted;
        private float _radioTime = -1f;
        private int _reminders;

        private void Update()
        {
            var story = Services.Get<StoryState>();
            if (story == null) return;

            if (!_checkStarted && story.HasFlag(CallCutShortFlag))
            {
                _checkStarted = true;
                StartCoroutine(CheckRoutine());
            }

            if (_radioTime < 0f && story.HasFlag(RadioFlag)) _radioTime = Time.time;
            if (_radioTime >= 0f && _reminders < 3 && Time.time - _radioTime > reminderEverySeconds * (_reminders + 1))
            {
                _reminders++;
                Hint(_reminders == 1 ? "Moved before it's light. The truck's coming at seven."
                    : _reminders == 2 ? "It's getting later. They'll be here soon."
                    : "Headlights could show on the track any minute.");
            }
        }

        private IEnumerator CheckRoutine()
        {
            yield return new WaitForSeconds(2.5f);
            Hint("Footsteps above. A key turns in a door somewhere.");
            PlayAt(footstepsCue, upstairsPoint != null ? upstairsPoint.position : transform.position, 1f);
            yield return new WaitForSeconds(checkWarningSeconds);

            var player = Object.FindFirstObjectByType<FirstPersonController>();
            bool inRoom = player != null && bedroomZone != null && bedroomZone.bounds.Contains(player.transform.position);

            ControlLocks.Add(this);
            var fader = Services.Get<ScreenFader>();
            if (!inRoom && player != null && fader != null)
            {
                yield return fader.FadeToBlack(0.7f);
                if (bedroomSpawn != null) player.Teleport(bedroomSpawn.position, bedroomSpawn.eulerAngles.y, 0f);
                yield return new WaitForSeconds(0.6f);
            }
            else yield return new WaitForSeconds(1.2f);

            if (bedroomDoor != null)
            {
                bedroomDoor.Close();
                bedroomDoor.SetLocked(true);
            }
            PlayAt(lockClip, bedroomDoor != null ? bedroomDoor.transform.position : transform.position, 1f);
            Services.Get<StoryState>()?.SetFlag(LockedInFlag);

            if (!inRoom && fader != null) yield return fader.FadeFromBlack(0.9f);
            ControlLocks.Remove(this);
            Hint("The door is locked from outside. Someone has fixed the lock.");
        }

        public static void Hint(string text) => EventBus<HintRequested>.Raise(new HintRequested(text, 4f));

        public static void PlayAt(AudioClip clip, Vector3 position, float volume)
        {
            if (clip != null) AudioSource.PlayClipAtPoint(clip, position, volume);
        }
    }
}
