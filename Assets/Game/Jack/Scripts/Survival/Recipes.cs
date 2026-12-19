using System.Collections.Generic;
using TheWayBack.Core;
using TheWayBack.Interaction;

namespace TheWayOut.Jack.Survival
{
    /// <summary>One ingredient line of a recipe.</summary>
    [System.Serializable]
    public sealed class RecipeIngredient { public string Item; public int Count = 1; }

    /// <summary>One crafting recipe. Shown in the recipe book, crafted from the pockets view (Tab).</summary>
    [System.Serializable]
    public sealed class RecipeDefinition
    {
        public string Id;
        public string Name;
        public string Description;
        /// <summary>Shown in the book while the recipe is still locked.</summary>
        public string Hint;
        public bool UnlockedFromStart;
        public RecipeIngredient[] Ingredients;
        public string ResultItem;
        public int ResultCount = 1;
    }

    /// <summary>All recipes, plus which are unlocked. Unlocks are story flags "recipe.&lt;id&gt;", so saves carry them.</summary>
    public static class RecipeBook
    {
        public const string FlagPrefix = "recipe.";

        private static RecipeIngredient I(string id, int n) => new RecipeIngredient { Item = id, Count = n };

        [System.Serializable]
        private class RecipeFile { public List<RecipeDefinition> recipes = new List<RecipeDefinition>(); }

        private static readonly List<RecipeDefinition> Defaults = new List<RecipeDefinition>
        {
            new RecipeDefinition
            {
                Id = "bandage", Name = "Bandage", UnlockedFromStart = true,
                Description = "Two strips of cloth, pulled tight over a clean wound. Common sense.",
                Hint = "", Ingredients = new[] { I("cloth_rag", 2) }, ResultItem = "bandage"
            },
            new RecipeDefinition
            {
                Id = "splint", Name = "Splint", UnlockedFromStart = false,
                Description = "Two straight sticks and a strip of cloth hold a broken limb still.",
                Hint = "Somebody here must have set a bone before. Look for a first-aid note.",
                Ingredients = new[] { I("stick", 2), I("cloth_rag", 1) }, ResultItem = "splint"
            },
        };

        /// <summary>
        /// Built-in recipes plus every <c>Resources/TheWayOut/Recipes/*.json</c> file ({"recipes":[{...}]}). New recipes are data only.
        /// </summary>
        public static IReadOnlyList<RecipeDefinition> All => _all ?? (_all = LoadAll());
        private static List<RecipeDefinition> _all;

        private static List<RecipeDefinition> LoadAll()
        {
            var list = new List<RecipeDefinition>(Defaults);
            foreach (var asset in UnityEngine.Resources.LoadAll<UnityEngine.TextAsset>("TheWayOut/Recipes"))
            {
                var file = UnityEngine.JsonUtility.FromJson<RecipeFile>(asset.text);
                if (file == null) continue;
                foreach (var r in file.recipes)
                    if (!string.IsNullOrEmpty(r.Id) && !list.Exists(x => x.Id == r.Id)) list.Add(r);
            }
            return list;
        }

        /// <summary>Raised when a recipe becomes known.</summary>
        public static event System.Action<RecipeDefinition> Unlocked;

        public static RecipeDefinition Get(string id)
        {
            foreach (var r in All) if (r.Id == id) return r;
            return null;
        }

        public static bool IsUnlocked(RecipeDefinition r)
        {
            if (r == null) return false;
            if (r.UnlockedFromStart) return true;
            var story = Services.Get<StoryState>();
            return story != null && story.HasFlag(FlagPrefix + r.Id);
        }

        /// <summary>Unlocks a recipe (call from a note, a pickup or a trigger). Returns true if it was new.</summary>
        public static bool Unlock(string id)
        {
            var r = Get(id);
            var story = Services.Get<StoryState>();
            if (r == null || story == null || IsUnlocked(r)) return false;
            story.SetFlag(FlagPrefix + id);
            Unlocked?.Invoke(r);
            return true;
        }

        public static bool CanCraft(RecipeDefinition r)
        {
            if (!IsUnlocked(r)) return false;
            foreach (var ing in r.Ingredients) if (Backpack.Count(ing.Item) < ing.Count) return false;
            return ResultFits(r);
        }

        /// <summary>The result needs a free pocket unless it stacks onto one already held, or an ingredient empties its pocket.</summary>
        private static bool ResultFits(RecipeDefinition r)
        {
            var res = ItemCatalog.Get(r.ResultItem);
            if (res == null || !res.Stacks) return true;
            int have = Backpack.Count(r.ResultItem);
            if (have > 0) return have + r.ResultCount <= res.MaxStack;
            int freed = 0;
            foreach (var ing in r.Ingredients)
            {
                var d = ItemCatalog.Get(ing.Item);
                if (d != null && d.Stacks && Backpack.Count(ing.Item) == ing.Count) freed++;
            }
            return Backpack.UsedPockets() - freed < Backpack.PocketCount;
        }

        /// <summary>Takes the ingredients and adds the result. Returns false if it can't be made.</summary>
        public static bool Craft(RecipeDefinition r)
        {
            if (!CanCraft(r)) return false;
            foreach (var ing in r.Ingredients) Backpack.Remove(ing.Item, ing.Count);
            Backpack.Add(r.ResultItem, r.ResultCount);
            return true;
        }

        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Unlocked = null;
    }
}
