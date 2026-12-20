using System;

namespace TheWayBack.Interaction
{
    /// <summary>What an item is, for the backpack. Key items live in the old "item.&lt;id&gt;" flags; consumables are counted.</summary>
    public enum ItemKind
    {
        /// <summary>Quest item (torch, key). One of it, never used up, saved as a story flag.</summary>
        Key,
        /// <summary>Something eaten or drunk. Stacks, saved as a count.</summary>
        Consumable,
        /// <summary>Raw material for crafting (later). Stacks.</summary>
        Material
    }

    /// <summary>Static description of one item. Registered in <see cref="ItemCatalog"/>.</summary>
    [Serializable]
    public sealed class ItemDefinition
    {
        public string Id;
        public string DisplayName;
        /// <summary>Lower-case name used in prompts: "Pick up bottle of water".</summary>
        public string PromptName;
        public string Description;
        public ItemKind Kind;
        /// <summary>Which drawn icon the UI uses: bottle, tin, key, torch, generic.</summary>
        public string Icon = "generic";
        /// <summary>Optional Resources path to a model/prefab for the 3D preview and later world drops (data only).</summary>
        public string Model;
        public int MaxStack = 99;

        /// <summary>
        /// Where the 3D rucksack carries it. "" = inside (the default); "side" = standing in a side bottle pocket, "front" = in the front pocket's mouth,
        /// "strap" = lashed across the front webbing. Only 2 items fit each outside place; the rest go inside. Data only, set it in the items JSON.
        /// </summary>
        public string Carry = "";
        /// <summary>True for tiny things you hold in a hand (a leaf, a pebble): these cannot be kept in the rucksack's quick places. Data only.</summary>
        public bool Tiny;
        /// <summary>Scales the 3D model in the rucksack view (1 = real size). The model is looked up at <see cref="Model"/>, else "TheWayOut/Backpack/Items/&lt;Id&gt;".</summary>
        public float ModelScale = 1f;

        /// <summary>
        /// Fixed spot on the blanket (Space): column 0 = left, row 0 = nearest to the player. -1 / -1 = none given, the item then takes the first free
        /// spot in catalogue order. The number of pieces laid out is never more than <see cref="MaxStack"/>. Data only, set it in the items JSON.
        /// </summary>
        public int BlanketCol = -1, BlanketRow = -1;

        /// <summary>Pickup sound material: wood, stone, cloth, metal, bottle or tin. Empty = guessed from the id (see <see cref="PickupSounds"/>). Data only.</summary>
        public string PickupSound = "";

        /// <summary>Effect when used, in percent of a full bar. Positive restores.</summary>
        public float Food, Water, Health;
        /// <summary>"Eat", "Drink", or null if the item cannot be used.</summary>
        public string UseVerb;
        /// <summary>Line shown after using it.</summary>
        public string UseMessage;

        public bool IsUsable => !string.IsNullOrEmpty(UseVerb);

        public bool Stacks => Kind != ItemKind.Key;
    }
}
