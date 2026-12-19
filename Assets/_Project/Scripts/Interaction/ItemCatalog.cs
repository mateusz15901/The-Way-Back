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
                Id = "flashlight", BlanketCol = 0, BlanketRow = 0, DisplayName = "Torch", PromptName = "torch", Kind = ItemKind.Key, Icon = "torch", Carry = "side",
                Description = "A rubber torch. Press F to switch it on."
            },
            new ItemDefinition
            {
                Id = "bench_key", BlanketCol = 1, BlanketRow = 0, DisplayName = "Small iron key", PromptName = "small key", Kind = ItemKind.Key, Icon = "key",
                Description = "Too small for a door. A drawer, maybe."
            },
            new ItemDefinition
            {
                Id = "water_bottle", BlanketCol = 0, BlanketRow = 1, DisplayName = "Bottle of water", PromptName = "bottle of water", Kind = ItemKind.Consumable,
                Icon = "bottle", MaxStack = 2, Carry = "side", Water = 35f, UseVerb = "Drink",
                Description = "Half a litre of bottled water. Sealed.",
                UseMessage = "You drink. It's cold and tastes of plastic, and it's the best thing you've had in days."
            },
            new ItemDefinition
            {
                Id = "soup_tin", BlanketCol = 1, BlanketRow = 1, DisplayName = "Tin of soup", PromptName = "tin of soup", Kind = ItemKind.Consumable,
                Icon = "tin", MaxStack = 2, Food = 30f, Water = 5f, UseVerb = "Eat",
                Description = "Condensed soup, ring-pull lid. Better warm, fine cold.",
                UseMessage = "You eat the soup cold, straight from the tin."
            },
            new ItemDefinition
            {
                Id = "bean_tin", BlanketCol = 2, BlanketRow = 1, DisplayName = "Tin of baked beans", PromptName = "tin of beans", Kind = ItemKind.Consumable,
                Icon = "tin", MaxStack = 2, Food = 25f, UseVerb = "Eat",
                Description = "Baked beans in tomato sauce. Heavy, filling.",
                UseMessage = "You eat the beans with your fingers. Not pleasant. It helps."
            },
            new ItemDefinition
            {
                Id = "cloth_rag", BlanketCol = 2, BlanketRow = 2, DisplayName = "Strip of cloth", PromptName = "strip of cloth", Kind = ItemKind.Material, Icon = "generic", MaxStack = 4,
                Description = "Torn from something old. Dry, mostly clean."
            },
            new ItemDefinition
            {
                Id = "stick", BlanketCol = 0, BlanketRow = 3, DisplayName = "Straight stick", PromptName = "stick", Kind = ItemKind.Material, Icon = "generic", MaxStack = 15, Carry = "front",
                Description = "Straight and about as long as a forearm."
            },
            new ItemDefinition
            {
                Id = "bandage", BlanketCol = 0, BlanketRow = 2, DisplayName = "Bandage", PromptName = "bandage", Kind = ItemKind.Consumable, Icon = "generic", MaxStack = 3,
                Health = 25f, UseVerb = "Bandage up", Description = "Cloth wound tight. Stops the worst of it.",
                UseMessage = "You bind the wound as tight as you can stand."
            },
            new ItemDefinition
            {
                Id = "splint", BlanketCol = 1, BlanketRow = 2, DisplayName = "Splint", PromptName = "splint", Kind = ItemKind.Consumable, Icon = "generic", MaxStack = 1,
                Health = 15f, UseVerb = "Use", Description = "Two sticks and cloth. Keeps a limb from moving.",
                UseMessage = "It holds. It hurts less."
            },
        };

        private static readonly Dictionary<string, ItemDefinition> ById = BuildIndex();

        [System.Serializable]
        private class ItemFile { public List<ItemDefinition> items = new List<ItemDefinition>(); }

        /// <summary>
        /// Items from the list above, plus every <c>Resources/TheWayOut/Items/*.json</c> file ({"items":[{...}]}, same fields
        /// as <see cref="ItemDefinition"/>). To add sticks, rocks and so on, add a JSON entry: no code change needed.
        /// </summary>
        private static Dictionary<string, ItemDefinition> BuildIndex()
        {
            foreach (var asset in UnityEngine.Resources.LoadAll<UnityEngine.TextAsset>("TheWayOut/Items"))
            {
                var file = UnityEngine.JsonUtility.FromJson<ItemFile>(asset.text);
                if (file == null) continue;
                foreach (var item in file.items)
                    if (!string.IsNullOrEmpty(item.Id) && !Items.Exists(i => i.Id == item.Id)) Items.Add(item);
            }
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
