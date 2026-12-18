using UnityEngine;
using TheWayBack.Core;

namespace TheWayBack.Interaction
{
    /// <summary>
    /// A document the player can read up close: letters, receipts, a torn calendar page.
    /// Environmental storytelling is mostly delivered through these, so text should read like a real document,
    /// not like exposition written for the player.
    /// </summary>
    public class ReadableNote : Interactable
    {
        [Header("Document")]
        [SerializeField] private string title;
        [SerializeField, TextArea(6, 20)] private string body;

        private void Awake()
        {
            if (string.IsNullOrEmpty(prompt) || prompt == "Examine") prompt = "Read";
        }

        protected override void OnInteract(Interactor interactor)
        {
            var view = Services.Get<NoteView>();
            if (view != null) view.Show(title, body);
            else Debug.Log($"[Note] {title}\n{body}");
        }
    }
}
