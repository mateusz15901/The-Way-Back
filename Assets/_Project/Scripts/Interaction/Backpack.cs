using System;
using System.Collections.Generic;
using TheWayBack.Core;

namespace TheWayBack.Interaction
{
    /// <summary>
    /// What Jack carries: two trouser pockets (right and left, <see cref="PerPocket"/> kinds of supply each), plus key things (torch, keys, tools) held in
    /// the hand, which never need a pocket so nothing can be soft-locked by full pockets. Nothing here is stored in a new place: key items stay "item.&lt;id&gt;" story flags
    /// (see <see cref="Inventory"/>) and stacking items are story counters "inv.&lt;id&gt;", so the existing save
    /// system, Continue and later chapters carry the backpack with no change to the save format.
    /// </summary>
    public static class Backpack
    {
        public const string CountPrefix = "inv.";

        /// <summary>Jack has two pockets he can reach into: the right (1) and the left (2).</summary>
        public const int Right = 1, Left = 2;

        /// <summary>How many kinds of supply fit in one pocket.</summary>
        public const int PerPocket = 3;

        /// <summary>Kinds of supply Jack can carry in total. Key items take no pocket.</summary>
        public const int PocketCount = 2 * PerPocket;

        /// <summary>Kept for old callers.</summary>
        public const int SlotCount = PocketCount;

        private const string PocketPrefix = "pocket.";

        /// <summary>Kinds of supply currently carried.</summary>
        public static int UsedPockets()
        {
            int n = 0;
            foreach (var def in ItemCatalog.All) if (def.Stacks && Count(def.Id) > 0) n++;
            return n;
        }

        /// <summary>Which pocket (<see cref="Right"/> or <see cref="Left"/>) a carried supply sits in; 0 if not carried or a key item.
        /// Stored as a story counter so it is saved; supplies from older saves are put in a pocket the first time they are asked about.</summary>
        public static int PocketOf(string itemId)
        {
            var def = ItemCatalog.Get(itemId);
            var story = Services.Get<StoryState>();
            if (story == null || def == null || !def.Stacks || Count(itemId) <= 0) return 0;
            int p = story.GetCounter(PocketPrefix + itemId);
            if (p == Right || p == Left) return p;
            p = FreePocket();
            if (p == 0) p = Right;   // an old save with too many kinds: keep them, in the right pocket
            story.SetCounter(PocketPrefix + itemId, p);
            return p;
        }

        /// <summary>Supplies in one pocket, in catalogue order.</summary>
        public static List<ItemDefinition> ItemsIn(int pocket)
        {
            var list = new List<ItemDefinition>();
            foreach (var def in ItemCatalog.All) if (def.Stacks && Count(def.Id) > 0 && PocketOf(def.Id) == pocket) list.Add(def);
            return list;
        }

        /// <summary>A pocket with room for another kind of supply: the right one first, then the left. 0 if both are full.</summary>
        public static int FreePocket()
        {
            foreach (int p in new[] { Right, Left })
            {
                int n = 0;
                var story = Services.Get<StoryState>();
                foreach (var def in ItemCatalog.All)
                    if (def.Stacks && Count(def.Id) > 0 && story != null && story.GetCounter(PocketPrefix + def.Id) == p) n++;
                if (n < PerPocket) return p;
            }
            return 0;
        }

        /// <summary>True if one more of this item would fit (key items always do).</summary>
        public static bool CanFit(string itemId)
        {
            var def = ItemCatalog.Get(itemId);
            if (def == null || !def.Stacks) return true;
            int have = Count(itemId);
            if (have > 0) return have < def.MaxStack;
            return FreePocket() != 0;
        }

        /// <summary>Raised whenever the contents change.</summary>
        public static event Action Changed;

        public static int Count(string itemId)
        {
            var def = ItemCatalog.Get(itemId);
            var story = Services.Get<StoryState>();
            if (story == null || string.IsNullOrEmpty(itemId)) return 0;
            if (def == null || !def.Stacks) return story.HasFlag(Inventory.Prefix + itemId) ? 1 : 0;
            return story.GetCounter(CountPrefix + itemId);
        }

        /// <summary>Adds items. Returns how many were actually added (a stack may be full).</summary>
        public static int Add(string itemId, int amount = 1)
        {
            var def = ItemCatalog.Get(itemId);
            var story = Services.Get<StoryState>();
            if (story == null || string.IsNullOrEmpty(itemId) || amount <= 0) return 0;

            if (def == null || !def.Stacks)
            {
                story.SetFlag(Inventory.Prefix + itemId, true);
                Changed?.Invoke();
                return 1;
            }

            int have = story.GetCounter(CountPrefix + itemId);
            if (have == 0)
            {
                int pocket = FreePocket();
                if (pocket == 0) return 0;   // both pockets are full
                story.SetCounter(PocketPrefix + itemId, pocket);
            }
            int added = Math.Max(0, Math.Min(amount, def.MaxStack - have));
            if (added > 0)
            {
                story.SetCounter(CountPrefix + itemId, have + added);
                Changed?.Invoke();
            }
            return added;
        }

        /// <summary>Removes items. Returns false (and removes nothing) if there aren't enough.</summary>
        public static bool Remove(string itemId, int amount = 1)
        {
            var def = ItemCatalog.Get(itemId);
            var story = Services.Get<StoryState>();
            if (story == null || string.IsNullOrEmpty(itemId) || amount <= 0) return false;

            if (def == null || !def.Stacks)
            {
                if (!story.HasFlag(Inventory.Prefix + itemId)) return false;
                story.SetFlag(Inventory.Prefix + itemId, false);
                Changed?.Invoke();
                return true;
            }

            int have = story.GetCounter(CountPrefix + itemId);
            if (have < amount) return false;
            story.SetCounter(CountPrefix + itemId, have - amount);
            if (have - amount == 0) story.SetCounter(PocketPrefix + itemId, 0);
            Changed?.Invoke();
            return true;
        }

        /// <summary>What the backpack holds right now, in catalogue order.</summary>
        public static List<KeyValuePair<ItemDefinition, int>> Contents()
        {
            var list = new List<KeyValuePair<ItemDefinition, int>>();
            foreach (var def in ItemCatalog.All)
            {
                int n = Count(def.Id);
                if (n > 0) list.Add(new KeyValuePair<ItemDefinition, int>(def, n));
            }
            return list;
        }

        /// <summary>Tells listeners (the pockets view) to refresh after a save was loaded.</summary>
        public static void NotifyReloaded() => Changed?.Invoke();

        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Changed = null;
    }
}
