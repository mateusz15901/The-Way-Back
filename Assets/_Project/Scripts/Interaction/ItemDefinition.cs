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

        /// <summary>Optional text on the back of the item (a note, a photo, the phone). Shown when the player flips it over in the pockets view (F).</summary>
        public string BackText;
        /// <summary>Optional text on the front, shown under the 3D item in the pockets view. Falls back to <see cref="Description"/>.</summary>
        public string FrontText;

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
