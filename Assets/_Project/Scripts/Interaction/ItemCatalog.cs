using System.Collections.Generic;

namespace TheWayBack.Interaction
{
    /// <summary>
    /// Every item the game knows about. Code-defined for now (small and easy to review); if the list grows,
    /// move it to ScriptableObjects and keep <see cref="Get"/> as the lookup. Order here is the order in the backpack.
    /// </summary>
    public static class ItemCatalog
    {
        private static readonly List<ItemDefinition> Items = new List<ItemDefinition>
        {
            new ItemDefinition
            {
                Id = "flashlight", DisplayName = "Torch", PromptName = "torch", Kind = ItemKind.Key, Icon = "torch",
                Description = "A rubber torch. Press F to switch it on."
            },
            new ItemDefinition
            {
                Id = "bench_key", DisplayName = "Small iron key", PromptName = "small key", Kind = ItemKind.Key, Icon = "key",
                Description = "Too small for a door. A drawer, maybe."
            },
            new ItemDefinition
            {
                Id = "water_bottle", DisplayName = "Bottle of water", PromptName = "bottle of water", Kind = ItemKind.Consumable,
                Icon = "bottle", MaxStack = 6, Water = 35f, UseVerb = "Drink",
                Description = "Half a litre of bottled water. Sealed.",
                UseMessage = "You drink. It's cold and tastes of plastic, and it's the best thing you've had in days."
            },
            new ItemDefinition
            {
                Id = "soup_tin", DisplayName = "Tin of soup", PromptName = "tin of soup", Kind = ItemKind.Consumable,
                Icon = "tin", MaxStack = 6, Food = 30f, Water = 5f, UseVerb = "Eat",
                Description = "Condensed soup, ring-pull lid. Better warm, fine cold.",
                UseMessage = "You eat the soup cold, straight from the tin."
            },
            new ItemDefinition
            {
                Id = "bean_tin", DisplayName = "Tin of baked beans", PromptName = "tin of beans", Kind = ItemKind.Consumable,
                Icon = "tin", MaxStack = 6, Food = 25f, UseVerb = "Eat",
                Description = "Baked beans in tomato sauce. Heavy, filling.",
                UseMessage = "You eat the beans with your fingers. Not pleasant. It helps."
            },
        };

        private static readonly Dictionary<string, ItemDefinition> ById = BuildIndex();

        private static Dictionary<string, ItemDefinition> BuildIndex()
        {
            var map = new Dictionary<string, ItemDefinition>();
            foreach (var item in Items) map[item.Id] = item;
            return map;
        }

        /// <summary>All items in backpack order.</summary>
        public static IReadOnlyList<ItemDefinition> All => Items;

        /// <summary>Definition for an id, or null if it isn't a catalogued item (such items behave as plain key flags).</summary>
        public static ItemDefinition Get(string id) => id != null && ById.TryGetValue(id, out var def) ? def : null;
    }
}
