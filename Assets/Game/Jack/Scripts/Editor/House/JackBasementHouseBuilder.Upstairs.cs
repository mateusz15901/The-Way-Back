using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using TheWayBack.Core.Save;
using TheWayBack.Interaction;
using static TheWayBack.EditorTools.GreyboxKit;
using static TheWayOut.Jack.EditorTools.HouseKit;

namespace TheWayOut.Jack.EditorTools
{
    public static partial class JackBasementHouseBuilder
    {
        public const string FrontDoorKeyItem = "front_door_key";

        private static void BuildUpstairs()
        {
            float xl = X0 - Out, xr = X1 + Out, zs = Z0 - Out, zn = Z1 + Out;
            float f0 = UpY - 0.2f;   // floor slab 2.6..2.8
            FloorSlab(_upper, "Floor Master", xl, XA, zs, ZM, f0, UpY, _floorWood, null, _stepsWood);
            FloorSlab(_upper, "Floor Spare Room", xl, XA, ZM, zn, f0, UpY, _floorWood, null, _stepsWood);
            FloorSlab(_upper, "Floor Landing", XA, XB, zs, zn, f0, UpY, _floorWood, HouseStairHole, _stepsWood);
            FloorSlab(_upper, "Floor Study", XB, xr, zs, ZM, f0, UpY, _floorWood, null, _stepsWood);
            FloorSlab(_upper, "Ceiling Upstairs", xl, xr, zs, zn, UpY + Height, UpY + Height + 0.1f, _ceiling);

            // Brick band over the floor slab edge on the outside, so the storeys read as one wall.
            var band = Group(_upper, "Brick Band").transform;
            SlabBox(band, "South", new Vector3(xl - 0.05f, Height, zs - 0.05f), new Vector3(xr + 0.05f, UpY, zs), _brick, false);
            SlabBox(band, "North", new Vector3(xl - 0.05f, Height, zn), new Vector3(xr + 0.05f, UpY, zn + 0.05f), _brick, false);
            SlabBox(band, "West", new Vector3(xl - 0.05f, Height, zs), new Vector3(xl, UpY, zn), _brick, false);
            SlabBox(band, "East", new Vector3(xr, Height, zs), new Vector3(xr + 0.05f, UpY, zn), _brick, false);

            float h = Height;
            W(_upper, "South Wall Master", X0, Z0, XA, Z0, UpY, h, Ext, _wallUpA, new[] { Opening.Window(2.1f) }, -1);
            W(_upper, "South Wall Landing", XA, Z0, XB, Z0, UpY, h, Ext, _wallHall, new[] { Opening.Window(5.2f) }, -1);
            W(_upper, "South Wall Study", XB, Z0, X1, Z0, UpY, h, Ext, _wallUpB, new[] { Opening.Window(8.7f) }, -1);
            W(_upper, "North Wall Spare Room", X0, Z1, XA, Z1, UpY, h, Ext, _wallUpB, new[] { Opening.Window(2.1f) }, 1);
            W(_upper, "North Wall Landing", XA, Z1, XB, Z1, UpY, h, Ext, _wallHall, null, 1);
            W(_upper, "North Wall Rear", XB, Z1, X1, Z1, UpY, h, Ext, _wallUtility, null, 1);
            W(_upper, "West Wall Master", X0, Z0, X0, ZM, UpY, h, Ext, _wallUpA, new[] { Opening.Window(2.1f) }, -1);
            W(_upper, "West Wall Spare Room", X0, ZM, X0, Z1, UpY, h, Ext, _wallUpB, new[] { Opening.Window(5.7f) }, -1);
            W(_upper, "East Wall Study", X1, Z0, X1, ZM, UpY, h, Ext, _wallUpB, new[] { Opening.Window(2.1f) }, 1);
            W(_upper, "East Wall Rear", X1, ZM, X1, Z1, UpY, h, Ext, _wallUtility, null, 1);
            W(_upper, "Master Landing Wall", XA, Z0, XA, ZM, UpY, h, Part, _wallUpA, new[] { Opening.Door(1.5f) });
            W(_upper, "Spare Room Landing Wall", XA, ZM, XA, Z1, UpY, h, Part, _wallUpB, new[] { Opening.Door(5.7f) });
            W(_upper, "Study Landing Wall", XB, Z0, XB, ZM, UpY, h, Part, _wallUpB, new[] { Opening.Door(1.5f) });
            W(_upper, "Landing Rear Wall", XB, ZM, XB, Z1, UpY, h, Part, _wallHall);
            W(_upper, "Master Spare Wall", X0, ZM, XA, ZM, UpY, h, Part, _wallUpB);
            W(_upper, "Study Rear Wall", XB, ZM, X1, ZM, UpY, h, Part, _wallUpB);

            PlaceWindow(_upper, "Window Master South", new Vector3(2.1f, UpY + 0.9f, Z0), North);
            PlaceWindow(_upper, "Window Master West", new Vector3(X0, UpY + 0.9f, 2.1f), East);
            PlaceWindow(_upper, "Window Spare Room North", new Vector3(2.1f, UpY + 0.9f, Z1), South);
            PlaceWindow(_upper, "Window Spare Room West", new Vector3(X0, UpY + 0.9f, 5.7f), East);
            PlaceWindow(_upper, "Window Landing South", new Vector3(5.2f, UpY + 0.9f, Z0), North);
            PlaceWindow(_upper, "Window Study South", new Vector3(8.7f, UpY + 0.9f, Z0), North);
            PlaceWindow(_upper, "Window Study East", new Vector3(X1, UpY + 0.9f, 2.1f), West);

            OperableDoor(_upper, "Door_Master", new Vector3(XA, UpY, 1.5f), West, _doorPaint);
            OperableDoor(_upper, "Door_SpareRoom", new Vector3(XA, UpY, 5.7f), West, _doorPaint);
            OperableDoor(_upper, "Door_Study", new Vector3(XB, UpY, 1.5f), East, _doorPaint);

            BuildLanding();
            BuildMaster();
            BuildSpareRoom();
            BuildStudy();
        }

        // ------------------------------------------------------------------ landing

        private static void BuildLanding()
        {
            var room = Group(_upper, "Landing").transform;
            Pendant("Landing Bulb", new Vector3(5.2f, UpY + Height, 1.3f), 0.1f, Warm, 1.0f, 5f, true);
            Prop("hanging_picture_frame_01", room, "Picture", Floor(XA + 0.12f, 3.5f, UpY + 1.3f), East, height: 0.45f, collider: false);
            Prop("painted_wooden_nightstand", room, "Landing Table", Floor(4.55f, 0.55f, UpY), East, height: 0.65f);
            Quad(room, "Streaks Landing", new Vector3(XB - 0.065f, UpY + 1.2f, 5.6f), West, new Vector2(1.1f, 2.3f), Decal("StreaksLanding", "Grime_Streaks", new Color(1f, 1f, 1f, 0.8f)));
        }

        // ------------------------------------------------------------------ master bedroom (the front door key is here)

        private static void BuildMaster()
        {
            var room = Group(_upper, "Master Bedroom").transform;
            Slab(room, "Rug", new Vector3(1.9f, UpY + 0.012f, 2.4f), new Vector3(2.4f, 0.024f, 1.8f), _carpet, collider: false);

            var bed = Prop("old_bed_frame", room, "Bed", Floor(1.9f, 3.2f, UpY), South, longest: 2.1f);
            if (bed != null)
            {
                var b = WorldBounds(bed);
                var mattress = Own("OldMattress", room, "Mattress", new Vector3(b.center.x, b.min.y + 0.28f, b.center.z), 0f, 1f, null, true, 0f, Mathf.Max(b.size.x, b.size.z) - 0.1f);
                if (mattress != null)
                {
                    var mb = WorldBounds(mattress);
                    bool bedAlongX = b.size.x > b.size.z, matAlongX = mb.size.x > mb.size.z;
                    if (bedAlongX != matAlongX) mattress.transform.RotateAround(new Vector3(b.center.x, mb.center.y, b.center.z), Vector3.up, 90f);
                }
            }
            var standL = Prop("painted_wooden_nightstand", room, "Nightstand", Floor(0.75f, 3.85f, UpY), South, height: 0.6f);
            var standR = Prop("painted_wooden_nightstand", room, "Nightstand", Floor(3.05f, 3.85f, UpY), South, height: 0.6f);
            if (standR != null)
            {
                var lamp = Own("TableLamp", _fixtures, "Bedside Lamp", On(standR), 0f);
                Lamp(lamp, Warm, 0.95f, 5f);
            }
            if (standL != null) Prop("alarm_clock_01", room, "Alarm Clock", On(standL), South, height: 0.12f, collider: false);

            Prop("painted_wooden_cabinet", room, "Wardrobe", Floor(0.4f, 0.75f, UpY), East, height: 1.8f);
            Prop("ornate_mirror_01", room, "Mirror", Floor(1.9f, ZM - 0.1f, UpY + 1.35f), South, height: 0.8f, collider: false);
            Prop("hanging_picture_frame_02", room, "Picture", Floor(3.5f, ZM - 0.12f, UpY + 1.5f), South, height: 0.4f, collider: false);

            // Chest of drawers by the window: the key to the front door is in the middle drawer.
            var chest = Own("ChestOfDrawers", room, "Chest of Drawers", new Vector3(3.4f, UpY, 0.42f), 0f);
            if (chest != null)
            {
                TurnToFace(chest, "Drawer_Top", North);
                var top = MakeDrawer(chest, "Drawer_Top", North, 0.34f, "Drawer_Top (empty)");
                var mid = MakeDrawer(chest, "Drawer_Mid", North, 0.34f, "Drawer_Mid (key)");
                var bottom = MakeDrawer(chest, "Drawer_Bottom", North, 0.34f, "Drawer_Bottom (empty)");
                var colliders = Group(chest.transform, "Chest Colliders", Vector3.zero);
                colliders.transform.SetPositionAndRotation(chest.transform.position, Quaternion.LookRotation(North, Vector3.up));
                void Block(string n, Vector3 centre, Vector3 size) => Group(colliders.transform, n, centre).AddComponent<BoxCollider>().size = size;
                Block("Top", new Vector3(0f, 1.0f, 0f), new Vector3(1.0f, 0.05f, 0.5f));
                Block("Left", new Vector3(-0.47f, 0.5f, 0f), new Vector3(0.06f, 1.0f, 0.46f));
                Block("Right", new Vector3(0.47f, 0.5f, 0f), new Vector3(0.06f, 1.0f, 0.46f));
                Block("Back", new Vector3(0f, 0.5f, -0.22f), new Vector3(0.9f, 1.0f, 0.04f));

                if (mid != null)
                {
                    var tray = WorldBounds(mid.gameObject, "drawer_mid");
                    MakePickup("OldKey", true, mid.transform, "Pickup_FrontDoorKey", new Vector3(tray.center.x - 0.1f, tray.min.y + 0.016f, tray.center.z - 0.02f),
                        North, FrontDoorKeyItem, "Key", "A brass key. It looks like the one for the front door.", longest: 0.11f);
                }

                // The photograph on top, framed: an older couple on a porch. It's someone's home.
                var frame = Prop("standing_picture_frame_01", room, "Photo_Frame", Floor(3.1f, 0.5f, TopOf(chest) + 0.02f), North, longest: 0.26f, extraYaw: 10f,
                    slotOverrides: new Dictionary<string, Material> { ["artwork"] = SlotMaterial("artwork"), ["glass"] = Glass() });
                if (frame != null)
                    Examine(frame, "Look", "An older couple on a porch. The porch is the one outside this door.");
                Prop("mantel_clock_01", room, "Clock", Floor(3.75f, 0.5f, TopOf(chest) + 0.02f), North, height: 0.2f, collider: false);
            }
        }

        // ------------------------------------------------------------------ spare room

        private static void BuildSpareRoom()
        {
            var room = Group(_upper, "Spare Room").transform;
            Pendant("Spare Room Bulb", new Vector3(2.0f, UpY + Height, 5.7f), 0.1f, Warm, 0.9f, 5f, true);
            Prop("painted_wooden_shelves", room, "Shelves", Floor(0.32f, 5.1f, UpY), East, height: 1.5f);
            var crate = Prop("wooden_crate_01", room, "Crate", Floor(3.5f, 6.8f, UpY), South, longest: 0.55f, extraYaw: 10f);
            Prop("wooden_crate_02", room, "Crate", Floor(3.5f, 6.8f, UpY + 0.5f), South, longest: 0.48f, extraYaw: -22f);
            Prop("cardboard_box_01", room, "Box", Floor(2.7f, 6.85f, UpY), South, height: 0.34f, extraYaw: 5f);
            Prop("wicker_basket_01", room, "Basket", Floor(1.2f, 6.7f, UpY), South, height: 0.4f);
            Prop("painted_wooden_chair_01", room, "Chair", Floor(2.9f, 4.8f, UpY), East, height: 0.9f, extraYaw: 20f);
            Prop("round_wooden_table_01", room, "Table", Floor(2.0f, 5.6f, UpY), South, height: 0.72f);
            Prop("vintage_oil_lamp", room, "Oil Lamp", Floor(2.0f, 5.6f, UpY + 0.74f), South, height: 0.28f, collider: false);
            Quad(room, "Damp Spare Room", new Vector3(2.5f, UpY + 2.4f, 5.7f), Vector3.down, new Vector2(2.4f, 2.0f), Decal("DampSpare", "Grime_Damp", new Color(1f, 1f, 1f, 0.85f)), 15f);
        }

        // ------------------------------------------------------------------ study

        private static void BuildStudy()
        {
            var room = Group(_upper, "Study").transform;
            var desk = Prop("wooden_table_02", room, "Desk", Floor(9.3f, 0.85f, UpY), South, longest: 1.5f);
            Prop("painted_wooden_chair_02", room, "Desk Chair", Floor(9.3f, 1.65f, UpY), South, height: 0.92f, extraYaw: 18f);
            if (desk != null)
            {
                var lamp = Own("TableLamp", _fixtures, "Desk Lamp", On(desk, 0.5f, 0f), 0f);
                Lamp(lamp, Warm, 1.0f, 5.2f);
                Prop("vintage_radio_transceiver", room, "Radio", On(desk, -0.45f, 0f), South, longest: 0.3f, collider: true);
                Prop("alarm_clock_01", room, "Alarm Clock", On(desk, 0.1f, 0.1f), South, height: 0.1f, collider: false);
            }
            Prop("painted_wooden_shelves", room, "Shelves", Floor(X1 - 0.35f, 2.6f, UpY), West, height: 1.6f);
            Prop("wooden_crate_01", room, "Crate", Floor(6.75f, 3.7f, UpY), East, longest: 0.5f, extraYaw: 8f);
            Prop("wall_clock", room, "Wall Clock", Floor(8.0f, ZM - 0.12f, UpY + 1.8f), South, height: 0.3f, collider: false);
            Prop("hanging_picture_frame_01", room, "Picture", Floor(10.3f, ZM - 0.12f, UpY + 1.4f), South, height: 0.5f, collider: false);
            Quad(room, "Streaks Study", new Vector3(XB + 0.065f, UpY + 1.2f, 3.2f), East, new Vector2(1.2f, 2.3f), Decal("StreaksStudy", "Grime_Streaks", new Color(1f, 1f, 1f, 0.8f)));
        }
    }
}
