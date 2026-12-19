using System.Collections.Generic;
using TheWayBack.Core;
using TheWayBack.Interaction;

namespace TheWayOut.Jack.Survival
{
    /// <summary>
    /// The six quick places on the outside of the rucksack (two side bottle pockets, two in the front pocket, two lashed on the straps) and what the player
    /// has chosen to keep in each. Any item Jack carries can go in any place, except tiny things (<see cref="ItemDefinition.Tiny"/>, like leaves).
    /// Until the player changes something, the places are filled from each item's <see cref="ItemDefinition.Carry"/> hint, exactly as before.
    /// <para>
    /// Saved as story flags <c>quick.&lt;slot&gt;.&lt;itemId&gt;</c> plus <c>quick.custom</c>, so the save format is unchanged. An assigned item that is no longer carried simply leaves its place empty
    /// (the choice is kept, so picking it up again puts it back).
    /// </para>
    /// </summary>
    public static class QuickSlots
    {
        /// <summary>Slot names. The marker empties on the rucksack model are called <c>S_&lt;place&gt;_&lt;n&gt;</c>.</summary>
        public static readonly string[] Names = { "side_1", "side_2", "front_1", "front_2", "strap_1", "strap_2" };

        public static int Count => Names.Length;
        private const string Custom = "quick.custom";
        private const string Prefix = "quick.";

        /// <summary>"side", "front" or "strap".</summary>
        public static string Place(int slot) => Names[slot].Substring(0, Names[slot].IndexOf('_'));
        /// <summary>1 or 2.</summary>
        public static int Number(int slot) => Names[slot][Names[slot].Length - 1] - '0';

        /// <summary>True if the item can be kept in a quick place: anything carried and not tiny.</summary>
        public static bool Eligible(ItemDefinition def) => def != null && !def.Tiny && Backpack.Count(def.Id) > 0;

        /// <summary>The item id in a slot, or null when empty (or the item is no longer carried).</summary>
        public static string Get(int slot)
        {
            var story = Services.Get<StoryState>(); if (story == null) return null;
            string id = Chosen(story, slot);
            if (id == null && !story.HasFlag(Custom)) id = DefaultFor(story, slot);
            if (id == null) return null;
            var def = ItemCatalog.Get(id);
            return def != null && Backpack.Count(id) > 0 ? id : null;
        }

        /// <summary>Puts an item in a slot. If it was already in another slot the two swap, so nothing gets lost. Null or empty empties the slot.</summary>
        public static void Assign(int slot, string itemId)
        {
            var story = Services.Get<StoryState>(); if (story == null || slot < 0 || slot >= Count) return;
            Materialize(story);
            string old = Chosen(story, slot);
            if (!string.IsNullOrEmpty(itemId))
            {
                for (int s = 0; s < Count; s++)
                {
                    if (s == slot || Chosen(story, s) != itemId) continue;
                    Write(story, s, old);   // swap with where it was
                    old = null; break;
                }
            }
            Write(story, slot, string.IsNullOrEmpty(itemId) ? null : itemId);
            Backpack.NotifyReloaded();
        }

        /// <summary>Slot the item sits in, or -1.</summary>
        public static int SlotOf(string itemId)
        {
            for (int s = 0; s < Count; s++) if (Get(s) == itemId) return s;
            return -1;
        }

        /// <summary>
        /// The next choice for a slot when the player cycles: empty, then each eligible item in catalogue order. <paramref name="dir"/> is +1 or -1.
        /// An item sitting in another slot is offered too (picking it swaps).
        /// </summary>
        public static string Cycle(int slot, int dir)
        {
            var options = new List<string> { null };
            foreach (var def in ItemCatalog.All) if (Eligible(def)) options.Add(def.Id);
            string cur = Get(slot);
            int i = options.IndexOf(cur); if (i < 0) i = 0;
            return options[((i + dir) % options.Count + options.Count) % options.Count];
        }

        // ------------------------------------------------------------------ storage

        private static string Chosen(StoryState story, int slot)
        {
            string p = Prefix + Names[slot] + ".";
            foreach (var f in story.Flags) if (f.StartsWith(p, System.StringComparison.Ordinal)) return f.Substring(p.Length);
            return null;
        }

        private static void Write(StoryState story, int slot, string id)
        {
            string p = Prefix + Names[slot] + ".";
            var old = new List<string>();
            foreach (var f in story.Flags) if (f.StartsWith(p, System.StringComparison.Ordinal)) old.Add(f);
            foreach (var f in old) story.SetFlag(f, false);
            if (!string.IsNullOrEmpty(id)) story.SetFlag(p + id, true);
        }

        /// <summary>Turns the automatic fill into explicit choices the first time the player changes anything.</summary>
        private static void Materialize(StoryState story)
        {
            if (story.HasFlag(Custom)) return;
            var auto = new string[Count];
            for (int s = 0; s < Count; s++) auto[s] = DefaultFor(story, s);
            story.SetFlag(Custom, true);
            for (int s = 0; s < Count; s++) Write(story, s, auto[s]);
        }

        /// <summary>The old behaviour: carried items with a <see cref="ItemDefinition.Carry"/> hint fill that place's two slots in catalogue order.</summary>
        private static string DefaultFor(StoryState story, int slot)
        {
            string place = Place(slot); int want = Number(slot), n = 0;
            foreach (var def in ItemCatalog.All)
            {
                if (def.Tiny || def.Carry != place || Backpack.Count(def.Id) <= 0) continue;
                if (++n == want) return def.Id;
            }
            return null;
        }
    }
}
