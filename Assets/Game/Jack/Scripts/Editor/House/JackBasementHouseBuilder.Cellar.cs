using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using TheWayBack.Audio;
using TheWayBack.Core.Save;
using TheWayBack.Interaction;
using static TheWayBack.EditorTools.GreyboxKit;
using static TheWayOut.Jack.EditorTools.HouseKit;
using TheWayOut.Jack.House;

namespace TheWayOut.Jack.EditorTools
{
    public static partial class JackBasementHouseBuilder
    {
        // Cellar: room A (x 6.3..11.2, z 0.1..4.14) is where Jack wakes; room B (z 4.26..7.2) holds the stairs up.
        // The door between them is bolted on B's side. Its hinge pins are on A's side.

        private const float CellarTop = -0.2f;   // cellar walls stop under the ground-floor slab

        private static void BuildCellar()
        {
            float h = CellarTop - BY;
            // Floor and ceiling.
            FloorSlab(_cellar, "Cellar Floor", 6.1f, X1 + Out, Z0 - Out, Z1 + Out, BY - 0.2f, BY, _floorCellar, null, _stepsConcrete);
            FloorSlab(_cellar, "Cellar Ceiling A", 6.1f, X1 + Out, Z0 - Out, ZM, -0.3f, -0.2f, _ceilingCellar);
            FloorSlab(_cellar, "Cellar Ceiling B", 6.1f, X1 + Out, ZM, Z1 + Out, -0.3f, -0.2f, _ceilingCellar, CellarHole);

            // Walls (the west wall and the outer walls are earth-retaining concrete block; the partition is dirty poured concrete).
            Wall(_cellar, "Cellar West Wall", new Vector3(6.2f, BY, Z0), new Vector3(6.2f, BY, Z1), h, Ext, _wallCellar);
            Wall(_cellar, "Cellar South Wall", new Vector3(6.2f, BY, Z0), new Vector3(X1, BY, Z0), h, Ext, _wallCellar,
                new[] { Opening.Window(9.0f, 0.76f, 1.3f, 2.1f) });
            Wall(_cellar, "Cellar East Wall", new Vector3(X1, BY, Z0), new Vector3(X1, BY, Z1), h, Ext, _wallCellar);
            Wall(_cellar, "Cellar North Wall", new Vector3(6.2f, BY, Z1), new Vector3(X1, BY, Z1), h, Ext, _wallCellar);
            Wall(_cellar, "Cellar Partition", new Vector3(6.2f, BY, ZM), new Vector3(X1, BY, ZM), h, Part, _wallCellarDirty,
                new[] { Opening.Door(7.4f) }, null, _trim);

            BuildCellarStairs();
            BuildCellarWindow();
            BuildCellarRoomA();
            BuildCellarDoor();
            BuildCellarLobby();
            BuildCellarGrime();
        }

        // ------------------------------------------------------------------ stairs up to the utility room

        private static void BuildCellarStairs()
        {
            const int steps = 12;
            const float rise = 0.2f, run = 0.215f, xBottom = 11.0f;
            var stairs = Group(_cellar, "Cellar Stairs").transform;
            for (int k = 1; k <= steps; k++)
            {
                float xFar = k == 1 ? 11.2f : xBottom - run * (k - 1);     // the bottom tread runs on to the wall
                float xNear = xBottom - run * k;
                var tread = SlabBox(stairs, $"Step {k}", new Vector3(xNear, BY, 6.2f), new Vector3(xFar, BY + rise * k, 7.2f), _stairWood);
                tread.AddComponent<SurfaceIdentifier>().footsteps = _stepsWood;
            }
            StairRamp(stairs, "Cellar Stair Ramp", new Vector3(xBottom, BY, 6.7f), new Vector3(xBottom - run * steps, BY + rise * steps, 6.7f), 1.0f, Vector3.forward);
            // A handrail along the open side (z 6.2) and a rail round the hole at the top.
            float yTop = -0.2f;
            Rail(stairs, "Cellar Stair Rail", new Vector3(xBottom, BY + 0.9f, 6.22f), new Vector3(8.42f, yTop + 0.9f, 6.22f), 0.9f, 7);
        }

        /// <summary>A timber handrail between two points with turned posts down to the floor (or tread).</summary>
        private static void Rail(Transform parent, string name, Vector3 from, Vector3 to, float postHeight, int posts, bool solid = false)
        {
            if ((to - from).sqrMagnitude < 1e-4f) return;
            var rail = Primitive(PrimitiveType.Cylinder, parent, name, (from + to) / 2f, new Vector3(0.05f, (to - from).magnitude / 2f, 0.05f), _timberDark,
                collider: solid);
            rail.transform.rotation = Quaternion.FromToRotation(Vector3.up, (to - from).normalized);
            for (int i = 0; i <= posts; i++)
            {
                Vector3 p = posts == 0 ? from : Vector3.Lerp(from, to, i / (float)posts);
                // Post stands from the tread below the rail up to the rail.
                var post = Primitive(PrimitiveType.Cylinder, parent, name + " Post", p - Vector3.up * (postHeight / 2f), new Vector3(0.035f, postHeight / 2f, 0.035f),
                    _timberDark, collider: solid);
            }
        }

        // ------------------------------------------------------------------ the cellar window (boarded, high in the south wall)

        private static void BuildCellarWindow()
        {
            var window = PlaceWindow(_cellar, "Cellar Window", new Vector3(9.0f, BY + 1.3f, Z0), North, 0.74f);
            if (window == null) return;
            // Planks nailed across the outside, and the night (nothing but earth) behind them.
            var boards = Group(_cellar, "Window Boards").transform;
            var wood = _timberDark;
            for (int i = 0; i < 4; i++)
            {
                float y = BY + 1.38f + i * 0.19f;
                Slab(boards, "Board", new Vector3(9.0f, y, Z0 - 0.085f), new Vector3(0.95f, 0.15f, 0.03f), wood, collider: false)
                    .transform.localRotation = Quaternion.Euler(0f, 0f, (i % 2 == 0 ? 2.5f : -3f));
            }
            Slab(boards, "Earth Behind", new Vector3(9.0f, BY + 1.7f, Z0 - 0.19f), new Vector3(1.1f, 1.0f, 0.02f), Flat("Earth", new Color(0.015f, 0.012f, 0.01f), 0.05f), collider: false);

            var use = Group(_cellar, "BoardedWindow", new Vector3(9.0f, BY + 1.7f, Z0 + 0.1f));
            var col = use.AddComponent<BoxCollider>();
            col.size = new Vector3(0.9f, 0.9f, 0.3f);
            Examine(use, "Look out", "Boards across the outside, screwed on tight. Nothing out there but earth and dark.", "ch01.jack_saw_boarded_window");
        }

        /// <summary>A window model in a wall opening: origin at the bottom centre of the opening, the sill on the room side.</summary>
        private static GameObject PlaceWindow(Transform parent, string name, Vector3 openingBottomCentre, Vector3 roomSide, float scale = 1f)
        {
            var model = Own("Window", parent, name, openingBottomCentre, 0f, scale);
            if (model == null) return null;
            Vector3 front = Horizontal(NodeCentre(model, "Latch") - NodeCentre(model, "Glass"));
            if (front.sqrMagnitude > 1e-6f)
                model.transform.RotateAround(openingBottomCentre, Vector3.up, Vector3.SignedAngle(front, roomSide, Vector3.up));
            return model;
        }

        // ------------------------------------------------------------------ room A: where Jack wakes

        private static void BuildCellarRoomA()
        {
            var room = Group(_cellar, "Room A (waking)").transform;

            // Bed: a stained mattress on the floor, jugs of water, a sealed bottle.
            Own("OldMattress", room, "Mattress", Floor(7.6f, 1.55f, BY), 0f, 1f, null, true, 0f, 1.9f);
            Prop("plastic_bottle_gallon", room, "Water Jug", Floor(6.5f, 0.42f, BY), East, longest: 0.27f);
            Prop("plastic_bottle_gallon", room, "Water Jug", Floor(6.8f, 0.4f, BY), East, longest: 0.27f, extraYaw: 40f);
            var bottle = Own("WaterBottle", room, "Water_Bottle", Floor(8.55f, 0.55f, BY), 20f, 1f, null, true, 0.325f);
            if (bottle != null) { FitBox(bottle); Examine(bottle, "Look", "Bottled water. Still sealed. Someone left it here for me."); }

            // A crate with the torch on it, and a crate of tinned food.
            var crate = Prop("wooden_crate_01", room, "Crate", Floor(9.35f, 0.65f, BY), South, longest: 0.55f);
            if (crate != null)
                MakePickup("small_plastic_torch", false, room, "Pickup_Torch", On(crate), South, "flashlight", "Torch",
                    "A torch. [F] to switch it on.", longest: 0.2f, extraYaw: 90f);
            var crate2 = Prop("wooden_crate_02", room, "Crate (tins)", Floor(10.15f, 0.7f, BY), South, longest: 0.5f, extraYaw: 12f);
            if (crate2 != null)
            {
                var tins = Prop("russian_food_cans_01", room, "Tins", On(crate2), South, longest: 0.28f, collider: true);
                if (tins != null) Examine(tins, "Look", "Soup, beans, a tin opener. Enough for days. Someone expects me to be here a while.");
            }

            // Shelving along the west wall, and what a cellar like this collects.
            Prop("steel_frame_shelves_01", room, "Steel Shelves", Floor(6.62f, 3.25f, BY), East, height: 1.85f);
            Prop("cardboard_box_01", room, "Cardboard Box", Floor(10.95f, 3.85f, BY), South, height: 0.34f, extraYaw: 20f);
            Prop("Barrel_02", room, "Barrel", Floor(10.65f, 0.55f, BY), South, height: 0.9f);
            Prop("wooden_bucket_01", room, "Bucket", Floor(9.9f, 3.65f, BY), South, height: 0.33f);
            Prop("wooden_stool_01", room, "Stool", Floor(8.7f, 3.4f, BY), North, height: 0.45f, extraYaw: 25f);
            Prop("trashbag", room, "Bin Bag", Floor(10.45f, 3.85f, BY), South, height: 0.5f);
            Prop("metal_jerrycan", room, "Jerrycan", Floor(6.75f, 2.2f, BY), East, height: 0.5f, extraYaw: 15f);

            BuildWorkbench(room);
            BuildKeyHook(room);

            // The painted mark of the group that took him. Opposite the bed so it's the first thing he sees when he sits up.
            var mark = Quad(room, "Fold Mark", new Vector3(9.9f, BY + 1.45f, ZM - 0.06f), South, new Vector2(0.55f, 0.55f), AlphaClip(Decal("FoldMark", "Assets/Game/Shared/Art/TheFold/TheFold_Mark_Painted", Color.white)));
            var markHit = Group(room, "Fold Mark (examine)", new Vector3(9.9f, BY + 1.45f, ZM - 0.2f));
            markHit.AddComponent<BoxCollider>().size = new Vector3(0.6f, 0.6f, 0.3f);
            var markUse = Examine(markHit, "Look at the mark", null, "ch01.jack_saw_fold_mark");
            Say(markHit, markUse, Lines("DLG_07_Fold_Mark", "Jack notices the painted mark on the cellar wall. Unsettled, not scared yet. Normal voice.",
                ("Mark", "Somebody painted that. Took their time over it, too.", 0.3f)), 0.2f);

            // Light: one bare bulb that flickers now and then. Everything beyond it is dark.
            Pendant("Cellar Bulb A", new Vector3(8.6f, -0.3f, 2.1f), 0.16f, Warm, 1.35f, 7f, true, 0.12f);
        }

        private static Material AlphaClip(Material m)
        {
            m.SetFloat("_AlphaClip", 1f);
            m.SetFloat("_Cutoff", 0.35f);
            m.EnableKeyword("_ALPHATEST_ON");
            EditorUtility.SetDirty(m);
            return m;
        }

        private static void BuildWorkbench(Transform room)
        {
            var bench = Own("Workbench", room, "Workbench", Floor(10.8f, 2.55f, BY), 0f);
            if (bench == null) return;
            TurnToFace(bench, "Drawer", West);

            // Colliders that leave the drawer opening free (one box around everything would swallow the drawer).
            var col = Group(bench.transform, "Workbench Colliders", Vector3.zero);
            col.transform.SetPositionAndRotation(bench.transform.position, Quaternion.LookRotation(West, Vector3.up));
            void Block(string n, Vector3 centre, Vector3 size)
            {
                var g = Group(col.transform, n, centre);
                g.AddComponent<BoxCollider>().size = size;
            }
            Block("Top", new Vector3(0f, 0.87f, 0f), new Vector3(1.6f, 0.06f, 0.7f));
            Block("Left End", new Vector3(-0.74f, 0.42f, 0f), new Vector3(0.12f, 0.84f, 0.7f));
            Block("Right End", new Vector3(0.74f, 0.42f, 0f), new Vector3(0.12f, 0.84f, 0.7f));
            Block("Back", new Vector3(0f, 0.42f, 0.31f), new Vector3(1.5f, 0.84f, 0.06f));

            // The drawer: locked. The key hangs on the hook in the corner.
            var drawer = MakeDrawer(bench, "Drawer", West, 0.42f, "Bench Drawer", "bench_key", true,
                "Locked. There's a small keyhole. There must be a key somewhere down here.");
            if (drawer != null)
            {
                var tray = WorldBounds(drawer.gameObject, "drawer");
                float trayFloor = tray.min.y + 0.014f;
                Vector3 along = Quaternion.LookRotation(West, Vector3.up) * Vector3.right;       // the bench's length
                MakePickup("cross_pein_hammer", false, drawer.transform, "Pickup_Hammer", new Vector3(tray.center.x, trayFloor, tray.center.z) - along * 0.17f,
                    West, "hammer", "Hammer", "A claw hammer. Heavy enough to do some damage.", longest: 0.3f, extraYaw: 90f);
                MakePickup("flathead_screwdriver", false, drawer.transform, "Pickup_Screwdriver", new Vector3(tray.center.x, trayFloor, tray.center.z) + along * 0.2f,
                    West, "screwdriver", "Screwdriver", "A flat screwdriver. Strong enough to use as a punch.", longest: 0.2f, extraYaw: 90f);
            }

            // On the bench: a toolbox with nothing in it, pliers, an oil can and the torn page Jack reads.
            float top = BY + 0.9f;
            Vector3 benchPos = bench.transform.position;
            Vector3 L = Quaternion.LookRotation(West, Vector3.up) * Vector3.right;
            var toolbox = Prop("metal_toolbox", room, "Toolbox", new Vector3(benchPos.x, top, benchPos.z) + L * 0.45f, West, longest: 0.48f);
            if (toolbox != null) Examine(toolbox, "Open", "Empty. Someone's cleared out everything useful.");
            Prop("pliers", room, "Pliers", new Vector3(benchPos.x, top, benchPos.z) - L * 0.55f, West, longest: 0.2f, collider: false, extraYaw: 35f);
            Prop("small_oil_can_01", room, "Oil Can", new Vector3(benchPos.x + 0.08f, top, benchPos.z) - L * 0.1f, West, height: 0.16f, collider: false);

            var note = Own("Notebook", room, "Note_ShoppingList", new Vector3(benchPos.x - 0.1f, top, benchPos.z) - L * 0.3f, 80f);
            if (note != null)
            {
                FitBox(note);
                Note(note, "Torn notebook page",
                    "water x6\ntins (soup, beans)\nbleach\ncable ties - the strong ones\nbatteries AA\n\nfix the lock on the back room\nmove the car",
                    "ch01.jack_read_list");
            }
        }

        private static void BuildKeyHook(Transform room)
        {
            // West wall, in the dark corner above the end of the mattress. Only the torch finds it.
            Vector3 hookAt = new Vector3(6.304f, BY + 1.5f, 0.5f);
            Own("WallHook", room, "Key Hook", hookAt, YawFacing(East));
            var pivot = new GameObject("Pickup_BenchKey");
            pivot.transform.SetParent(room, false);
            pivot.transform.position = hookAt + East * 0.045f + Vector3.down * 0.05f;
            // The pickup and its save state stay on the (always active) root; only the visual child is hidden when taken,
            // so the "taken" state is still saved afterwards.
            var visual = new GameObject("Key Visual");
            visual.transform.SetParent(pivot.transform, false);
            var model = Own("OldKey", visual.transform, "Key", pivot.transform.position, 0f, 1.35f);
            if (model != null) model.transform.localRotation = Quaternion.Euler(0f, 0f, -90f);   // ring up, hanging from the hook
            var box = visual.AddComponent<BoxCollider>();
            box.center = Vector3.zero;
            box.size = new Vector3(0.12f, 0.16f, 0.12f);
            var pickup = pivot.AddComponent<PickupItem>();
            Set(pickup, "visual", visual);
            Set(pickup, "itemId", "bench_key");
            Set(pickup, "displayName", "Key");
            Set(pickup, "pickupSound", Sfx("sfx_pickup"));
            Set(pickup, "hintOnUse", "A small iron key, too small for a door. A drawer, maybe.");
            pivot.AddComponent<SaveableEntity>();
        }

        // ------------------------------------------------------------------ the cellar door

        private static void BuildCellarDoor()
        {
            var paint = Surface("dark_wooden_planks", 0.8f, new Color(0.55f, 0.5f, 0.44f), 0.3f);
            var root = HangDoor(_cellar, "Cellar Door", Floor(7.4f, ZM, BY), South, paint);
            if (root == null) return;

            var pinned = root.AddComponent<PinnedDoor>();
            var leafCollider = root.GetComponent<BoxCollider>();
            Set(pinned, "leaf", root.transform);
            Set(pinned, "fallDirection", South);
            Set(pinned, "pinsNeeded", 2);
            Set(pinned, "fallSound", Sfx("sfx_distant_thud"));
            Set(pinned, "collidersToDisable", new Object[] { leafCollider });

            var bolted = Examine(root, "Try the door", "Bolted from the other side. The hinges are on this side, though. Rusted, but there.", "ch01.jack_tried_cellar_door");

            foreach (var pinName in new[] { "Pin_Top", "Pin_Bottom" })
            {
                var pin = FindNode(root, pinName);
                if (pin == null) continue;
                var pinBox = FitBox(pin.gameObject);
                Pad(pinBox, 0.05f);
                var use = pin.gameObject.AddComponent<DoorHingePin>();
                Set(use, "door", pinned);
                Set(use, "prompt", "Knock out the hinge pin");
                SetStrings(use, "requiredItems", "hammer", "screwdriver");
                Set(use, "missingHint", "Rusted in solid. I'd need something to punch it out with, and something heavy to hit that with.");
                Set(use, "useSound", Sfx("sfx_distant_thud"));
                Set(use, "failSound", Sfx("sfx_door_locked"));
                pin.gameObject.AddComponent<SaveableEntity>();
            }
            root.AddComponent<SaveableEntity>();
        }

        // ------------------------------------------------------------------ room B: the stair lobby

        private static void BuildCellarLobby()
        {
            var room = Group(_cellar, "Room B (stairs)").transform;
            Prop("tool_cart", room, "Tool Cart", Floor(6.6f, 5.6f, BY), East, height: 0.85f);
            Prop("Barrel_02", room, "Barrel", Floor(6.75f, 6.75f, BY), South, height: 0.9f);
            Prop("metal_jerrycan", room, "Jerrycan", Floor(7.5f, 6.85f, BY), South, height: 0.5f);
            Prop("metal_jerrycan", room, "Jerrycan", Floor(7.85f, 6.8f, BY), South, height: 0.5f, extraYaw: 30f);
            Prop("wooden_crate_02", room, "Crate", Floor(10.4f, 5.0f, BY), West, longest: 0.5f, extraYaw: 8f);
            Prop("wooden_crate_02", room, "Crate", Floor(10.4f, 5.0f, BY + 0.5f), West, longest: 0.48f, extraYaw: -14f);
            Prop("wooden_bucket_01", room, "Bucket", Floor(9.3f, 5.6f, BY), South, height: 0.33f);

            Pendant("Cellar Bulb B", new Vector3(8.2f, -0.3f, 5.2f), 0.16f, Warm, 1.1f, 6f, true, 0f);
        }

        // ------------------------------------------------------------------ dirt

        private static void BuildCellarGrime()
        {
            var g = Group(_cellar, "Grime").transform;
            var damp = Decal("Damp", "Grime_Damp", new Color(1f, 1f, 1f, 0.9f));
            var streaks = Decal("Streaks", "Grime_Streaks", new Color(1f, 1f, 1f, 0.9f));
            var floor = Decal("FloorStain", "Grime_Floor", new Color(1f, 1f, 1f, 0.95f));

            Quad(g, "Damp West", new Vector3(6.305f, BY + 1.6f, 3.0f), East, new Vector2(1.7f, 1.4f), damp);
            Quad(g, "Damp South", new Vector3(7.4f, BY + 1.2f, Z0 + 0.105f), North, new Vector2(1.5f, 1.3f), damp, 15f);
            Quad(g, "Damp Ceiling", new Vector3(10.2f, -0.305f, 3.3f), Vector3.down, new Vector2(2.4f, 2.0f), damp, 30f);
            Quad(g, "Damp Ceiling B", new Vector3(7.2f, -0.305f, 5.7f), Vector3.down, new Vector2(2.2f, 1.8f), damp, -20f);
            Quad(g, "Streaks South", new Vector3(10.2f, BY + 1.25f, Z0 + 0.105f), North, new Vector2(1.3f, 2.3f), streaks);
            Quad(g, "Streaks East", new Vector3(X1 - 0.105f, BY + 1.2f, 1.1f), West, new Vector2(1.3f, 2.3f), streaks);
            Quad(g, "Streaks Partition", new Vector3(8.8f, BY + 1.2f, ZM - 0.065f), South, new Vector2(1.2f, 2.3f), streaks);
            Quad(g, "Streaks North", new Vector3(9.6f, BY + 1.2f, Z1 - 0.105f), South, new Vector2(1.5f, 2.3f), streaks);
            Quad(g, "Floor Stain A", new Vector3(8.4f, BY + 0.006f, 2.9f), Vector3.up, new Vector2(2.6f, 2.6f), floor);
            Quad(g, "Floor Stain B", new Vector3(10.0f, BY + 0.007f, 1.4f), Vector3.up, new Vector2(1.8f, 1.8f), floor, 90f);
            Quad(g, "Floor Stain C", new Vector3(8.6f, BY + 0.006f, 5.4f), Vector3.up, new Vector2(2.4f, 2.4f), floor, 200f);
        }
    }
}
