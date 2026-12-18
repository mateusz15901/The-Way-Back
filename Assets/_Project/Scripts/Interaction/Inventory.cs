using TheWayBack.Core;

namespace TheWayBack.Interaction
{
    /// <summary>
    /// Key-item inventory. Stored as "item.&lt;id&gt;" story flags, so it is saved automatically
    /// and carries over between scenes and chapters. A grounded horror game rarely needs more than this;
    /// if a full inventory UI is added later, keep this API and swap the storage.
    /// </summary>
    public static class Inventory
    {
        public const string Prefix = "item.";

        public static bool Has(string itemId)
        {
            var story = Services.Get<StoryState>();
            return story != null && !string.IsNullOrEmpty(itemId) && story.HasFlag(Prefix + itemId);
        }

        public static void Add(string itemId) => Services.Get<StoryState>()?.SetFlag(Prefix + itemId, true);

        public static void Remove(string itemId) => Services.Get<StoryState>()?.SetFlag(Prefix + itemId, false);
    }
}
