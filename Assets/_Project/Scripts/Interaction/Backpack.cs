using System;
using System.Collections.Generic;
using TheWayBack.Core;

namespace TheWayBack.Interaction
{
    /// <summary>
    /// What Jack carries: a black rucksack (<see cref="Capacity"/> kinds of supply), plus key things (torch, keys, tools) held in
    /// the hand, which never need a pocket so nothing can be soft-locked by full pockets. Nothing here is stored in a new place: key items stay "item.&lt;id&gt;" story flags
    /// (see <see cref="Inventory"/>) and stacking items are story counters "inv.&lt;id&gt;", so the existing save
    /// system, Continue and later chapters carry the backpack with no change to the save format.
    /// </summary>
    public static class Backpack
    {
        public const string CountPrefix = "inv.";

        /// <summary>How many kinds of supply the rucksack holds. Key items (torch, keys, tools) are carried in the hand and take no room.</summary>
        public const int Capacity = 24;

        /// <summary>Kept for old callers.</summary>
        public const int PocketCount = Capacity, SlotCount = Capacity;

        /// <summary>Kinds of supply currently carried.</summary>
        public static int UsedPockets()
        {
            int n = 0;
            foreach (var def in ItemCatalog.All) if (def.Stacks && Count(def.Id) > 0) n++;
            return n;
        }

        /// <summary>True if one more of this item would fit (key items always do).</summary>
        public static bool CanFit(string itemId)
        {
            var def = ItemCatalog.Get(itemId);
            if (def == null || !def.Stacks) return true;
            int have = Count(itemId);
            if (have > 0) return have < def.MaxStack;
            return UsedPockets() < Capacity;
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
                if (UsedPockets() >= Capacity) return 0;   // the rucksack is full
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
