using System;
using UnityEngine;
using TheWayBack.Audio;
using TheWayBack.Core;

namespace TheWayBack.Interaction
{
    /// <summary>A key item the player picks up (flashlight, key, phone...). Hidden once taken; saved.</summary>
    public class PickupItem : Interactable
    {
        [Header("Item")]
        [SerializeField] private string itemId = "item";
        [SerializeField] private string displayName = "Item";
        [SerializeField] private AudioClip pickupSound;
        [SerializeField, Tooltip("Object hidden when picked up. Defaults to this GameObject.")]
        private GameObject visual;

        private void Awake()
        {
            singleUse = true;
            if (string.IsNullOrEmpty(prompt) || prompt == "Examine") prompt = "Take";
            if (visual == null) visual = gameObject;
        }

        protected override void OnInteract(Interactor interactor)
        {
            Inventory.Add(itemId);
            if (pickupSound != null) Services.Get<AudioManager>()?.Play2D(pickupSound, 0.6f);
            if (string.IsNullOrEmpty(hintOnUse)) EventBus<HintRequested>.Raise(new HintRequested($"Took the {displayName.ToLowerInvariant()}."));
            visual.SetActive(false);
        }

        [Serializable] private struct State { public bool taken; }

        public override string CaptureState() => JsonUtility.ToJson(new State { taken = HasBeenUsed });

        public override void RestoreState(string json)
        {
            HasBeenUsed = JsonUtility.FromJson<State>(json).taken;
            if (HasBeenUsed) visual.SetActive(false);
        }
    }
}
