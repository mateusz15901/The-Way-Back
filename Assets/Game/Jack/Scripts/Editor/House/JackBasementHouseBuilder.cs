using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using TheWayBack.Audio;
using TheWayBack.Core.Flow;
using TheWayBack.Core.Save;
using TheWayBack.Core.Triggers;
using TheWayBack.EditorTools;
using TheWayBack.Interaction;
using TheWayBack.Narrative;
using TheWayOut.Jack.House;
using static TheWayBack.EditorTools.GreyboxKit;
using static TheWayOut.Jack.EditorTools.HouseKit;
using D = TheWayBack.EditorTools.Chapter01DataBuilder;

namespace TheWayOut.Jack.EditorTools
{
    /// <summary>
    /// Scene 07 (<c>07_JackWakes</c>), rebuilt: Jack wakes in a filthy cellar, works out how to get out (a key on a hook
    /// opens the workbench drawer, the drawer holds a hammer and a screwdriver, the two drive the hinge pins out of the
    /// bolted cellar door), climbs the cellar stairs into a fully modelled house (hall, lounge, kitchen, dining room,
    /// utility room, and upstairs a landing, master bedroom, spare room and study), finds the front door key upstairs and
    /// walks out into a yard ringed by spruce.
    /// <para>
    /// Replaces the old greybox room, hallway and the cottage built on top of it (see CLAUDE.md Status Log). Registered as the
    /// <c>Chapter01SceneBuilder.SceneOverrides</c> entry for 07, so "Rebuild Placeholder Prefabs and Scenes" builds it. The
    /// bark voices, the Fold hints and the hall phone are still added on top by their own <c>SceneAdditions</c>.
    /// </para>
    /// <para>
    /// Walls, floors and stair treads are architecture (slabs with world-scale UVs). Everything Jack can see, touch, light
    /// or use is a model: CC0 Poly Haven props, or our own Blender models (<c>Assets/Game/Jack/Art/House</c>, sources in
    /// <c>Source~</c>). Every light is placed at a visible fixture's bulb.
    /// </para>
    /// <para>
    /// Layout: x east, z north. Ground floor y = 0, upstairs floor y = 2.8, cellar floor y = -2.6. House footprint 11.3 by 7.3 m.
    /// </para>
    /// </summary>
    [InitializeOnLoad]
    public static partial class JackBasementHouseBuilder
    {
        // ---- layout (centre lines of the walls)
        private const float X0 = 0f, XA = 4.2f, XB = 6.2f, X1 = 11.3f;     // west wall, lounge|hall, hall|kitchen, east wall
        private const float Z0 = 0f, ZM = 4.2f, Z1 = 7.3f;                  // south wall, front|back rooms, north wall
        private const float Out = 0.1f;                                     // half the exterior wall thickness
        private const float Ext = 0.2f, Part = 0.12f;                       // wall thicknesses
        private const float Height = 2.5f;                                  // storey height under the ceiling slab
        private const float UpY = 2.8f;                                     // upstairs floor level
        private const float BY = -2.6f;                                     // cellar floor level

        // The cellar stairs rise east along the north wall (x 7.8..10.45, z 6.2..7.2) and the house stairs run north along the hall's east wall.
        private static readonly Rect CellarHole = new Rect(7.75f, 6.2f, 10.45f - 7.75f, 1.0f);      // x, z, width (x), depth (z); ends at the cellar stairs' top riser
        private static readonly Rect HouseStairHole = new Rect(5.2f, 2.2f, 6.14f - 5.2f, 15 * 0.268f);   // top landing z 6.22..7.2 is a full metre deep

        private static readonly List<string> Report = new List<string>();

        static JackBasementHouseBuilder()
        {
            Chapter01SceneBuilder.SceneOverrides[D.JackScene] = Build;
        }

        // ---- materials (set by Materials())
        private static Material _wallLounge, _wallHall, _wallKitchen, _wallDining, _wallUpA, _wallUpB, _wallUtility, _wallCellar, _wallCellarDirty;
        private static Material _floorWood, _floorLino, _floorCellar, _carpet, _ceiling, _ceilingCellar, _skirting, _trim, _brick, _roof, _timber, _timberDark, _stairWood;
        private static FootstepSet _stepsWood, _stepsConcrete, _stepsLino;

        // ---- scene roots
        private static Transform _cellar, _ground, _upper, _outside, _gameplay, _fixtures;
        private static SegmentController _segment;
        private static GameObject _player;

        private static void Materials()
        {
            _wallLounge = Surface("decrepit_wallpaper", 0.45f, new Color(0.86f, 0.8f, 0.68f), 0.5f);
            _wallDining = Surface("decrepit_wallpaper", 0.45f, new Color(0.7f, 0.78f, 0.74f), 0.5f);
            _wallUpA = Surface("decrepit_wallpaper", 0.45f, new Color(0.84f, 0.74f, 0.74f), 0.5f);
            _wallUpB = Surface("decrepit_wallpaper", 0.45f, new Color(0.72f, 0.74f, 0.84f), 0.5f);
            _wallHall = Surface("plastered_wall_03", 0.4f, new Color(0.82f, 0.78f, 0.68f), 0.4f);
            _wallKitchen = Surface("worn_cracked_plaster", 0.4f, new Color(0.78f, 0.82f, 0.76f), 0.4f);
            _wallUtility = Surface("worn_cracked_plaster", 0.4f, new Color(0.7f, 0.7f, 0.66f), 0.3f);
            _wallCellar = Surface("concrete_block_wall", 0.45f, new Color(0.62f, 0.6f, 0.56f), 0.35f);
            _wallCellarDirty = Surface("dirty_concrete", 0.4f, new Color(0.6f, 0.58f, 0.52f), 0.35f);
            _floorWood = Surface("old_wood_floor", 0.5f, new Color(0.8f, 0.75f, 0.68f), 0.6f);
            _floorLino = Surface("old_linoleum_flooring_01", 0.5f, new Color(0.8f, 0.8f, 0.74f), 0.6f);
            _floorCellar = Surface("concrete_floor_damaged_01", 0.4f, new Color(0.55f, 0.53f, 0.5f), 0.4f);
            _carpet = Surface("dirty_carpet", 0.6f, new Color(0.7f, 0.62f, 0.55f), 0.2f);
            _ceiling = Surface("ceiling_interior", 0.5f, new Color(0.85f, 0.83f, 0.78f), 0.2f);
            _ceilingCellar = Surface("dirty_concrete", 0.4f, new Color(0.45f, 0.44f, 0.4f), 0.2f);
            _skirting = Surface("dark_wooden_planks", 0.6f, new Color(0.62f, 0.6f, 0.56f), 0.4f);
            _trim = Surface("brown_planks_04", 0.6f, new Color(0.75f, 0.72f, 0.66f), 0.4f);
            _brick = Surface("brick_wall_005", 0.45f, new Color(0.85f, 0.8f, 0.78f), 0.3f);
            _roof = Surface("grey_roof_tiles", 0.5f, new Color(0.7f, 0.7f, 0.72f), 0.3f);
            _timber = Surface("brown_planks_04", 0.6f, new Color(0.7f, 0.64f, 0.56f), 0.4f);
            _timberDark = Surface("dark_wooden_planks", 0.6f, new Color(0.75f, 0.72f, 0.66f), 0.4f);
            _stairWood = Surface("brown_planks_04", 0.6f, new Color(0.55f, 0.5f, 0.44f), 0.4f);
            _stepsWood = D.LoadFootsteps("Footsteps_Wood");
            _stepsConcrete = D.LoadFootsteps("Footsteps_Concrete");
            _stepsLino = D.LoadFootsteps("Footsteps_Lino");
        }

        // ------------------------------------------------------------------ entry

        private static void Build()
        {
            Report.Clear();
            HouseKit.Begin();
            if (HouseKit.LfsMissing())
                Debug.LogError("[JackHouse] Building anyway, but models and textures will be missing until Git LFS files are pulled.");

            Materials();
            Chapter01SceneBuilder.Lighting(new Color(0.08f, 0.088f, 0.11f), new Color(0.028f, 0.034f, 0.046f), 0.024f);   // night mist between the trees (fog colour is matched to the sky in BuildSky)
            _segment = Chapter01SceneBuilder.Segment(holdBlack: true);

            var env = new GameObject("--- House ---").transform;
            _cellar = Group(env, "Cellar").transform;
            _ground = Group(env, "Ground Floor").transform;
            _upper = Group(env, "Upstairs").transform;
            _outside = Group(env, "Outside").transform;
            _fixtures = Group(env, "Lights and Fixtures").transform;

            BuildCellar();
            BuildGroundFloor();
            BuildUpstairs();
            BuildGameplay();
            // The layout numbers above make a small cottage; stretch it in plan so rooms and the hall feel like a real house.
            // Doors, windows and wall thicknesses keep their size. Everything built after this uses warped coordinates.
            EnlargeHouse(_cellar, _ground, _upper, _fixtures, _gameplay);
            BuildStairRamps();
            BuildRoof();
            BuildOutside();
            BuildMood();

            // Fog belongs outside: thin it out while the player is inside the house volume.
            var fogGo = new GameObject("Indoor Fog");
            var indoorFog = fogGo.AddComponent<IndoorFog>();
            indoorFog.Configure(new Bounds(
                new Vector3((Wx(X0) + Wx(X1)) * 0.5f, (BY + UpY + 3.2f) * 0.5f, (Wz(Z0) + Wz(Z1)) * 0.5f),
                new Vector3(Wx(X1) - Wx(X0) + 0.2f, UpY + 3.2f - BY + 1f, Wz(Z1) - Wz(Z0) + 0.2f)), 0.024f);

            HouseKit.Finish();
            string summary = $"[JackHouse] 07_JackWakes built: {ModelsPlaced} models placed, {ModelsMissing} missing.";
            if (ModelsMissing > 0) Debug.LogWarning(summary + " The warnings above name the missing files.");
            else Debug.Log(summary);
        }

        // ------------------------------------------------------------------ shared helpers

        private static Vector3 Floor(float x, float z, float y = 0f) => new Vector3(x, y, z);

        private static void Lights(Transform parent, GameObject fixture) { if (fixture != null) fixture.transform.SetParent(parent, true); }

        /// <summary>Bare bulb on a flex. "shorten" metres are taken out of the flex so low cellar ceilings keep the bulb above head height.</summary>
        private static GameObject Pendant(string name, Vector3 ceilingPoint, float shorten, Color colour, float intensity, float range,
            bool shadows = true, float flicker = 0f)
        {
            var go = Own("PendantBulb", _fixtures, name, ceilingPoint, 0f);
            if (go == null) return null;
            if (shorten > 0f)
            {
                var cord = FindNode(go, "Cord");
                if (cord != null) cord.localScale = new Vector3(cord.localScale.x, cord.localScale.y * (0.36f - shorten) / 0.36f, cord.localScale.z);
                foreach (var n in new[] { "Socket", "Bulb", "Filament" })
                {
                    var t = FindNode(go, n);
                    if (t != null) t.position += Vector3.up * shorten;
                }
            }
            Lamp(go, colour, intensity, range, shadows, flicker);
            return go;
        }

        private static readonly Color Warm = new Color(1f, 0.74f, 0.45f);
        private static readonly Color Cold = new Color(0.85f, 0.9f, 1f);

        private static GameObject CeilingLamp(string name, Vector3 ceilingPoint, float intensity, float range, bool shadows = true)
        {
            var go = Own("CeilingLight", _fixtures, name, ceilingPoint, 0f);
            Lamp(go, Warm, intensity, range, shadows);
            return go;
        }

        /// <summary>Top surface height of a placed prop, for standing things on it.</summary>
        private static float TopOf(GameObject go) => WorldBounds(go).max.y;

        private static Vector3 On(GameObject go, float dx = 0f, float dz = 0f)
        {
            var b = WorldBounds(go);
            return new Vector3(b.center.x + dx, b.max.y, b.center.z + dz);
        }

        // ------------------------------------------------------------------ doors

        /// <summary>
        /// Hangs one of our panel doors in a wall opening. The door is turned so its hinge pins face
        /// <paramref name="swingToward"/> (the side it opens towards) and its hinge edge is placed on the correct jamb.
        /// The returned root is at the hinge, unrotated, so <see cref="Door"/> can turn it about Y.
        /// </summary>
        private static GameObject HangDoor(Transform parent, string name, Vector3 openingCentre, Vector3 swingToward, Material paint, float openingWidth = 0.88f)
        {
            var model = Own("PanelDoor", parent, name + " Model", Vector3.zero, 0f, 1f, new Dictionary<string, Material> { ["door_paint"] = paint });
            if (model == null) return null;
            // Which face the pins stick out of: pin minus leaf centre also contains the run along the leaf (the pins are on the
            // hinge edge, the leaf centre is half a door away), so take that component out and keep only the thickness direction.
            Vector3 along = Horizontal(NodeCentre(model, "Leaf") - model.transform.position).normalized;
            Vector3 pins = Horizontal(NodeCentre(model, "Pin_Top") - NodeCentre(model, "Leaf"));
            pins -= along * Vector3.Dot(pins, along);
            if (pins.sqrMagnitude > 1e-4f)
                model.transform.rotation = Quaternion.Euler(0f, Vector3.SignedAngle(pins, swingToward, Vector3.up), 0f) * model.transform.rotation;
            Vector3 extent = Horizontal(NodeCentre(model, "Leaf") - model.transform.position).normalized;   // hinge (origin) -> leaf centre
            Vector3 hinge = openingCentre - extent * 0.43f;
            hinge.y = openingCentre.y;
            model.transform.position = hinge;

            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = hinge;
            model.transform.SetParent(root.transform, true);

            var leaf = WorldBounds(model, "leaf");
            var box = root.AddComponent<BoxCollider>();
            box.center = root.transform.InverseTransformPoint(leaf.center);
            box.size = leaf.size;
            return root;
        }

        private static float SwingSign(GameObject doorRoot, Vector3 swingToward)
        {
            var model = doorRoot.transform.GetChild(0).gameObject;
            Vector3 extent = Horizontal(NodeCentre(model, "Leaf") - doorRoot.transform.position).normalized;
            return Vector3.SignedAngle(extent, swingToward, Vector3.up) >= 0f ? 1f : -1f;
        }

        /// <summary>A door Jack can open and close (optionally locked, optionally with a key).</summary>
        private static Door OperableDoor(Transform parent, string name, Vector3 openingCentre, Vector3 swingToward, Material paint,
            bool locked = false, string keyItem = null, string lockedHint = "It's locked.", string unlockedHint = "Unlocked.")
        {
            var root = HangDoor(parent, name, openingCentre, swingToward, paint);
            if (root == null) return null;
            var door = root.AddComponent<Door>();
            Set(door, "hinge", root.transform);
            Set(door, "openAngle", 100f * SwingSign(root, swingToward));
            Set(door, "locked", locked);
            if (!string.IsNullOrEmpty(keyItem)) Set(door, "keyItemId", keyItem);
            Set(door, "lockedHint", lockedHint);
            Set(door, "unlockedHint", unlockedHint);
            Set(door, "openSound", Sfx("sfx_door_creak"));
            Set(door, "closeSound", Sfx("sfx_door_close"));
            Set(door, "lockedSound", Sfx("sfx_door_locked"));
            Set(door, "prompt", "Open");
            root.AddComponent<SaveableEntity>();
            return door;
        }

        // ------------------------------------------------------------------ drawers

        /// <summary>
        /// Turns the model parts called "<paramref name="node"/>" and "<paramref name="node"/>_Handle" into a real sliding
        /// drawer facing <paramref name="front"/>. Returns the drawer's moving root (the Drawer component sits on it).
        /// </summary>
        private static Props.Drawer MakeDrawer(GameObject model, string node, Vector3 front, float travel, string niceName,
            string keyItem = null, bool locked = false, string lockedHint = "Locked.")
        {
            var parts = new List<Transform>();
            foreach (var t in model.GetComponentsInChildren<Transform>(true))
                if (t.name == node || t.name == node + "_Handle") parts.Add(t);
            if (parts.Count == 0) { Debug.LogWarning($"[JackHouse] {model.name} has no drawer node '{node}'."); return null; }

            Bounds b = default;
            bool any = false;
            foreach (var p in parts)
                foreach (var r in p.GetComponentsInChildren<Renderer>())
                {
                    if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
                }

            var slide = new GameObject(niceName);
            slide.transform.SetParent(model.transform, true);
            slide.transform.position = b.center;
            slide.transform.rotation = Quaternion.LookRotation(-front, Vector3.up);   // local -Z points out of the front
            foreach (var p in parts) p.SetParent(slide.transform, true);
            // Collider on the drawer front only (local -Z is out of the front). A box round the whole drawer would
            // swallow the interaction ray, so nothing lying in the open tray could be picked up.
            var frontBox = FitBox(slide);
            float depth = 0.07f / Mathf.Max(Mathf.Abs(slide.transform.lossyScale.z), 1e-4f);
            float zFront = frontBox.center.z - frontBox.size.z * 0.5f;
            frontBox.center = new Vector3(frontBox.center.x, frontBox.center.y, zFront + depth * 0.5f);
            frontBox.size = new Vector3(frontBox.size.x, frontBox.size.y, depth);

            var drawer = slide.AddComponent<Props.Drawer>();
            Set(drawer, "slide", slide.transform);
            Set(drawer, "prompt", "Open");
            Set(drawer, "openDistance", travel);
            Set(drawer, "openSound", Sfx("sfx_door_creak"));
            Set(drawer, "closeSound", Sfx("sfx_door_close"));
            Set(drawer, "stuckSound", Sfx("sfx_door_locked"));
            if (!string.IsNullOrEmpty(keyItem)) Set(drawer, "keyItemId", keyItem);
            Set(drawer, "locked", locked);
            Set(drawer, "lockedHint", lockedHint);
            slide.AddComponent<SaveableEntity>();
            return drawer;
        }

        /// <summary>Which way a model's drawers face, measured from the handle of node "<paramref name="node"/>" away from the model's centre.</summary>
        private static void TurnToFace(GameObject model, string node, Vector3 desired)
        {
            Vector3 from = Horizontal(NodeCentre(model, node + "_Handle") - WorldBounds(model).center);
            if (from.sqrMagnitude < 1e-4f) return;
            model.transform.rotation = Quaternion.Euler(0f, Vector3.SignedAngle(from, desired, Vector3.up), 0f) * model.transform.rotation;
        }

        /// <summary>Picks up/pickable item standing at a point, with a model for its look.</summary>
        private static PickupItem MakePickup(string model, bool ownModel, Transform parent, string name, Vector3 floorPoint, Vector3 facing,
            string itemId, string displayName, string hint, float longest = 0.3f, float height = 0f, float extraYaw = 0f)
        {
            var go = ownModel ? Own(model, parent, name, floorPoint, YawFacing(facing), 1f, null, false, height, longest)
                              : Prop(model, parent, name, floorPoint, facing, height, longest, collider: false, extraYaw: extraYaw);
            if (go == null) return null;
            var box = FitBox(go);
            Pad(box, 0.02f);     // a little easier to aim at, in metres
            // The pickup and its save state live on a root that stays active; only the model (with its collider) is hidden
            // when taken. Otherwise a taken item's state is never saved and it comes back on Continue.
            var root = new GameObject(name);
            root.transform.SetParent(go.transform.parent, false);
            root.transform.position = go.transform.position;
            go.transform.SetParent(root.transform, true);
            go.name = name + " Model";
            var pickup = root.AddComponent<PickupItem>();
            Set(pickup, "visual", go);
            Set(pickup, "itemId", itemId);
            Set(pickup, "displayName", displayName);
            Set(pickup, "pickupSound", Sfx("sfx_pickup"));
            if (!string.IsNullOrEmpty(hint)) Set(pickup, "hintOnUse", hint);
            root.AddComponent<SaveableEntity>();
            return pickup;
        }
    }
}
