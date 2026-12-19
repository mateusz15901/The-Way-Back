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
        [SerializeField, Min(1), Tooltip("How many go into the pockets (stacking items such as tins).")]
        private int quantity = 1;
        [SerializeField] private AudioClip pickupSound;
        [SerializeField, Tooltip("Object hidden when picked up. Defaults to this GameObject.")]
        private GameObject visual;

        /// <summary>
        /// Optional hook a game side sets to play a pickup animation (reach, grab, pocket). Called with the item id, the visual and a
        /// callback; return true if an animation took over (the callback hides the visual when it ends), false to hide it at once.
        /// The pockets are already filled when it is called, so saves are right even if the game is saved mid-animation.
        /// </summary>
        public static Func<string, GameObject, Action, bool> AnimationHook;

        private void Awake()
        {
            singleUse = true;
            if (visual == null) visual = gameObject;
        }

        /// <summary>"Pick up bottle of water": the verb plus the item's lower-case name from the catalogue.</summary>
        public override string GetPrompt(Interactor interactor)
        {
            if (!string.IsNullOrEmpty(prompt) && prompt != "Examine" && prompt != "Take") return prompt;
            var def = ItemCatalog.Get(itemId);
            string name = def != null ? def.PromptName : displayName.ToLowerInvariant();
            return "Pick up " + name;
        }

        protected override void OnInteract(Interactor interactor)
        {
            var def = ItemCatalog.Get(itemId);
            int added = Backpack.Add(itemId, quantity);
            if (pickupSound != null) Services.Get<AudioManager>()?.Play2D(pickupSound, 0.6f);

            if (added == 0 && def != null && def.Stacks)
            {
                // Pockets are full (or this stack is): leave it where it is.
                HasBeenUsed = false;
                EventBus<HintRequested>.Raise(new HintRequested(Backpack.Count(itemId) > 0 ? "I can't carry any more of those." : "My pockets are full."));
                return;
            }

            if (string.IsNullOrEmpty(hintOnUse))
            {
                string name = def != null ? def.PromptName : displayName.ToLowerInvariant();
                EventBus<HintRequested>.Raise(new HintRequested(added > 1 ? $"Took {added} x {name}." : $"Took the {name}."));
            }
            var shown = visual;
            if (AnimationHook != null && AnimationHook(itemId, shown, () => { if (shown != null) shown.SetActive(false); })) return;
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
