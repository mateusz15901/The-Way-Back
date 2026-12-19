using UnityEngine;
using TheWayBack.Core.Save;
using TheWayBack.Interaction;
using static TheWayBack.EditorTools.GreyboxKit;
using static TheWayOut.Jack.EditorTools.HouseKit;

namespace TheWayOut.Jack.EditorTools
{
    public static partial class JackBasementHouseBuilder
    {
        /// <summary>
        /// Turns an already placed model into a backpack pickup (water, soup, beans...). The pickup and its save state stay on an
        /// always-active root; only the model, with its collider, is hidden when taken, so "taken" is saved and survives Continue.
        /// The prompt reads "Pick up &lt;name&gt;" from <see cref="ItemCatalog"/>.
        /// </summary>
        private static PickupItem WrapPickup(GameObject model, string name, string itemId, int quantity, string hint = null)
        {
            if (model == null) return null;
            var def = ItemCatalog.Get(itemId);
            if (def == null) { Debug.LogError($"[JackHouse] No catalogue item '{itemId}'."); return null; }

            var box = model.GetComponent<BoxCollider>() ?? FitBox(model);
            Pad(box, 0.02f);

            var root = new GameObject(name);
            root.transform.SetParent(model.transform.parent, false);
            root.transform.position = model.transform.position;
            model.transform.SetParent(root.transform, true);
            model.name = name + " Model";

            var pickup = root.AddComponent<PickupItem>();
            Set(pickup, "visual", model);
            Set(pickup, "itemId", itemId);
            Set(pickup, "displayName", def.DisplayName);
            Set(pickup, "quantity", quantity);
            Set(pickup, "pickupSound", Sfx("sfx_pickup"));
            if (!string.IsNullOrEmpty(hint)) Set(pickup, "hintOnUse", hint);
            root.AddComponent<SaveableEntity>();
            return pickup;
        }
    }
}
