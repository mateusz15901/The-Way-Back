using System;
using UnityEngine;
using TheWayBack.Audio;
using TheWayBack.Core;
using TheWayBack.Core.Save;

namespace TheWayBack.Player
{
    /// <summary>
    /// Toggleable light attached to the camera. Only usable once the player has the item
    /// (story flag "item.&lt;requiredItemId&gt;"), so a scene can make the player find it first.
    /// Leave requiredItemId empty to always allow it.
    /// </summary>
    public class Flashlight : MonoBehaviour, ISaveable
    {
        [SerializeField] private PlayerInputReader input;
        [SerializeField] private Light lightSource;
        [SerializeField] private string requiredItemId = "flashlight";
        [SerializeField] private AudioClip toggleSound;
        [SerializeField, Tooltip("Small lag behind the camera makes the beam feel hand-held.")]
        private float followSharpness = 14f;

        private bool _isOn;
        private Quaternion _smoothedRotation;

        public bool IsOn => _isOn;

        /// <summary>The beam's light, so a held torch model can copy its settings and take over as the light source.</summary>
        public Light Beam => lightSource;

        private void Awake()
        {
            if (input == null) input = GetComponentInParent<PlayerInputReader>();
            _smoothedRotation = transform.rotation;
            SetOn(false, playSound: false);
        }

        private void OnEnable() { if (input != null) input.FlashlightPressed += Toggle; }
        private void OnDisable() { if (input != null) input.FlashlightPressed -= Toggle; }

        private void LateUpdate()
        {
            if (lightSource == null || transform.parent == null) return;
            _smoothedRotation = Quaternion.Slerp(_smoothedRotation, transform.parent.rotation, followSharpness * Time.deltaTime);
            lightSource.transform.rotation = _smoothedRotation;
        }

        public bool IsAvailable()
        {
            if (string.IsNullOrEmpty(requiredItemId)) return true;
            var story = Services.Get<StoryState>();
            return story != null && story.HasFlag("item." + requiredItemId);
        }

        public void Toggle()
        {
            if (ControlLocks.IsLocked || !IsAvailable()) return;
            SetOn(!_isOn, playSound: true);
        }

        public void SetOn(bool on, bool playSound)
        {
            _isOn = on;
            if (lightSource != null) lightSource.enabled = on;
            if (playSound && toggleSound != null) Services.Get<AudioManager>()?.Play2D(toggleSound, 0.5f);
        }

        [Serializable] private struct State { public bool on; }
        public string CaptureState() => JsonUtility.ToJson(new State { on = _isOn });
        public void RestoreState(string json) => SetOn(JsonUtility.FromJson<State>(json).on && IsAvailable(), false);
    }
}
