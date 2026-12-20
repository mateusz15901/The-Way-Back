using System.Collections.Generic;
using UnityEngine;

namespace TheWayBack.Interaction
{
    /// <summary>
    /// Picks the sound for taking an item. Clips live in <c>Resources/TheWayOut/Audio/Pickup/pickup_&lt;material&gt;_&lt;1-3&gt;</c>;
    /// the material is <see cref="ItemDefinition.PickupSound"/> if set, otherwise guessed from the item id. A random variant is played each time.
    /// </summary>
    public static class PickupSounds
    {
        private const string Folder = "TheWayOut/Audio/Pickup/pickup_";
        private const int Variants = 3;
        private static readonly Dictionary<string, AudioClip> Cache = new Dictionary<string, AudioClip>();

        /// <summary>Material names that have clips: wood, stone, cloth, metal, bottle, tin.</summary>
        public static string MaterialFor(string itemId, ItemDefinition def)
        {
            if (def != null && !string.IsNullOrEmpty(def.PickupSound)) return def.PickupSound;
            switch (itemId)
            {
                case "stick": case "splint": return "wood";
                case "rock": return "stone";
                case "cloth_rag": case "bandage": case "rope": return "cloth";
                case "water_bottle": return "bottle";
                case "soup_tin": case "bean_tin": return "tin";
                case "stone_axe": return "wood";
                case "flashlight": case "bench_key": case "knife": case "small_axe": return "metal";
                default: return "cloth";   // a soft rustle suits most things going into a pocket
            }
        }

        /// <summary>A random pickup clip for the item, or null if none exists.</summary>
        public static AudioClip Get(string itemId, ItemDefinition def)
        {
            string key = Folder + MaterialFor(itemId, def) + "_" + Random.Range(1, Variants + 1);
            if (!Cache.TryGetValue(key, out var clip)) Cache[key] = clip = Resources.Load<AudioClip>(key);
            return clip;
        }
    }
}
