using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using TheWayBack.Core;
using TheWayBack.Narrative;

namespace TheWayOut.Jack.Phone
{
    /// <summary>
    /// Plays a scripted landline call from the caller's side: lift the handset, dial tone, dial while a line is
    /// spoken, ringback while more lines are spoken, then hang up. Several attempts run back to back (call, hang up,
    /// try again). Nobody answers; what happens when each attempt stops ringing is up to the scene (a UnityEvent).
    /// <para>
    /// Chapter 1 use: Jack phones his mum from the hall phone in 07_JackWakes. The other end of these exact calls
    /// is the phone buzzing on the coffee table in 02_NewsCrash, so keep the ring lengths here and the "Phone
    /// Ringing" clips in TL_02_NewsCrash roughly in step if you change either.
    /// </para>
    /// Freezes the player while it runs. Lines go through the scene's <see cref="DialogueRunner"/>.
    /// </summary>
    public class PhoneCall : MonoBehaviour
    {
        /// <summary>One go at calling: dial, ring, hang up.</summary>
        [Serializable]
        public class Attempt
        {
            [Tooltip("Spoken while dialling (optional).")]
            public DialogueAsset whileDialling;
            [Tooltip("Digits to dial. Spaces are pauses between groups.")]
            public string number = "07700 900 416";
            [Min(0.02f), Tooltip("Seconds between key presses.")]
            public float keySpacing = 0.22f;
            [Min(0f), Tooltip("Silence between the last digit and the first ring.")]
            public float connectDelay = 1.4f;
            [Min(0f), Tooltip("How long it rings before the call ends. Waits for the lines below to finish too.")]
            public float ringSeconds = 8f;
            [Tooltip("Spoken while it rings (optional).")]
            public DialogueAsset whileRinging;
            [Min(0f)] public float whileRingingDelay = 1f;
            [Tooltip("Invoked when this attempt stops ringing, just before the handset goes down.")]
            public UnityEvent onRingEnd = new UnityEvent();
            [Min(0f)] public float hangUpDelay = 0.25f;
        }

        [SerializeField] private PhoneLineAudio line;
        [SerializeField, Tooltip("Shown while the phone is not in use (hidden while Jack holds it).")]
        private GameObject handsetOnCradle;
        [SerializeField] private List<Attempt> attempts = new List<Attempt>();
        [SerializeField, Min(0f)] private float dialToneSeconds = 0.9f;
        [SerializeField, Min(0f)] private float pauseBetweenAttempts = 0.4f;
        [SerializeField, Tooltip("Optional story flag set when the last attempt has hung up.")]
        private string setFlagWhenDone;
        [SerializeField] private UnityEvent onFinished = new UnityEvent();

        public bool IsRunning { get; private set; }

        /// <summary>The attempts, in order. Exposed for editor tools that build the scene.</summary>
        public List<Attempt> Attempts => attempts;

        public void Begin()
        {
            if (IsRunning || line == null) return;
            StartCoroutine(Run());
        }

        private void OnDisable()
        {
            if (!IsRunning) return;
            // Scene unloading mid-call: don't leave the player frozen.
            IsRunning = false;
            ControlLocks.Remove(this);
        }

        private IEnumerator Run()
        {
            IsRunning = true;
            ControlLocks.Add(this);

            for (int i = 0; i < attempts.Count; i++)
            {
                var attempt = attempts[i];
                if (i > 0) yield return new WaitForSeconds(pauseBetweenAttempts);

                // Lift the handset.
                SetHandsetOnCradle(false);
                line.Clunk();
                yield return new WaitForSeconds(0.3f);
                line.DialTone();
                yield return new WaitForSeconds(dialToneSeconds);

                // Dial while he says the number.
                var dialling = Say(attempt.whileDialling);
                yield return new WaitForSeconds(line.Dial(attempt.number, attempt.keySpacing));
                yield return dialling.Wait();

                // Connecting, then ringing.
                line.Silence();
                yield return new WaitForSeconds(attempt.connectDelay);
                line.Ringback();
                float ringStart = Time.time;
                yield return new WaitForSeconds(attempt.whileRingingDelay);
                var ringing = Say(attempt.whileRinging);
                yield return ringing.Wait();
                float left = attempt.ringSeconds - (Time.time - ringStart);
                if (left > 0f) yield return new WaitForSeconds(left);

                // Nobody answered. Put it down.
                attempt.onRingEnd.Invoke();
                yield return new WaitForSeconds(attempt.hangUpDelay);
                line.Silence();
                line.Clunk();
                SetHandsetOnCradle(true);
            }

            if (!string.IsNullOrEmpty(setFlagWhenDone)) Services.Get<StoryState>()?.SetFlag(setFlagWhenDone);
            ControlLocks.Remove(this);
            IsRunning = false;
            onFinished.Invoke();
        }

        private void SetHandsetOnCradle(bool onCradle)
        {
            if (handsetOnCradle != null) handsetOnCradle.SetActive(onCradle);
        }

        /// <summary>Starts a dialogue; the returned handle waits until it has finished (or was cut off).</summary>
        private static Speech Say(DialogueAsset dialogue)
        {
            var speech = new Speech();
            var runner = Services.Get<DialogueRunner>();
            if (dialogue == null || runner == null)
            {
                speech.Done = true;
                return speech;
            }
            runner.Play(dialogue, () => speech.Done = true);
            speech.Runner = runner;
            speech.Dialogue = dialogue;
            return speech;
        }

        private class Speech
        {
            public bool Done;
            public DialogueRunner Runner;
            public DialogueAsset Dialogue;

            public IEnumerator Wait()
            {
                // Also stop waiting if something else took over the runner.
                while (!Done && Runner != null && Runner.Current == Dialogue) yield return null;
            }
        }
    }
}
