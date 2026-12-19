using TheWayBack.Core;

namespace TheWayBack.Interaction
{
    /// <summary>
    /// Key-item inventory. Stored as "item.&lt;id&gt;" story flags, so it is saved automatically
    /// and carries over between scenes and chapters. The backpack (Tab) is built on this API and on
    /// <see cref="Backpack"/>, which adds stacking items for food and water.
    /// </summary>
    public static class Inventory
    {
        public const string Prefix = "item.";

        public static bool Has(string itemId) => Backpack.Count(itemId) > 0;

        /// <summary>Adds one of the item. Catalogued consumables stack in the <see cref="Backpack"/>; others are flags.</summary>
        public static void Add(string itemId, int amount = 1) => Backpack.Add(itemId, amount);

        public static void Remove(string itemId) => Backpack.Remove(itemId);
    }
}
