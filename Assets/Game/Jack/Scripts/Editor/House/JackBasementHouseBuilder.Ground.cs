using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using TheWayBack.Audio;
using TheWayBack.Core.Save;
using TheWayBack.Interaction;
using static TheWayBack.EditorTools.GreyboxKit;
using static TheWayOut.Jack.EditorTools.HouseKit;

namespace TheWayOut.Jack.EditorTools
{
    public static partial class JackBasementHouseBuilder
    {
        private static Material _doorPaint, _frontDoorPaint;

        /// <summary>A wall with skirting, door linings and (for exterior walls) brick cladding on the outside.</summary>
        private static void W(Transform parent, string name, float ax, float az, float bx, float bz, float y, float h, float t, Material m,
            Opening[] openings = null, int outerSide = 0) =>
            Wall(parent, name, new Vector3(ax, y, az), new Vector3(bx, y, bz), h, t, m, openings, _skirting, _trim, outerSide != 0 ? _brick : null, outerSide);

        /// <summary>Turns one of our models so that the node "frontNode" (handles, say) sits on the side facing <paramref name="desired"/>.</summary>
        private static void FaceOwn(GameObject go, string frontNode, string bodyNode, Vector3 desired)
        {
            if (go == null) return;
            Vector3 from = Horizontal(NodeCentre(go, frontNode) - NodeCentre(go, bodyNode));
            if (from.sqrMagnitude < 1e-5f) return;
            go.transform.RotateAround(go.transform.position, Vector3.up, Vector3.SignedAngle(from, desired, Vector3.up));
        }

        // ------------------------------------------------------------------ ground floor shell

        private static void BuildGroundFloor()
        {
            _doorPaint = SlotMaterial("door_paint");
            _frontDoorPaint = Surface("plastered_wall_03", 0.5f, new Color(0.33f, 0.4f, 0.31f), 0.4f);
            float y0 = 0f;

            // Floors: boards in the hall, lounge and dining room, lino in the kitchen and utility room. Slab tops at y 0.
            float xl = X0 - Out, xr = X1 + Out, zs = Z0 - Out, zn = Z1 + Out;
            FloorSlab(_ground, "Floor Lounge", xl, XA, zs, ZM, -0.2f, 0f, _floorWood, null, _stepsWood);
            FloorSlab(_ground, "Floor Dining", xl, XA, ZM, zn, -0.2f, 0f, _floorWood, null, _stepsWood);
            FloorSlab(_ground, "Floor Hall", XA, XB, zs, zn, -0.2f, 0f, _floorWood, null, _stepsWood);
            FloorSlab(_ground, "Floor Kitchen", XB, xr, zs, ZM, -0.2f, 0f, _floorLino, null, _stepsLino);
            FloorSlab(_ground, "Floor Utility", XB, xr, ZM, zn, -0.2f, 0f, _floorLino, CellarHole, _stepsLino);
            // Ceilings (2.5..2.6). The hall has the stairwell hole; the rest of the first floor sits on top of these.
            FloorSlab(_ground, "Ceiling Lounge", xl, XA, zs, ZM, Height, Height + 0.1f, _ceiling);
            FloorSlab(_ground, "Ceiling Dining", xl, XA, ZM, zn, Height, Height + 0.1f, _ceiling);
            FloorSlab(_ground, "Ceiling Hall", XA, XB, zs, zn, Height, Height + 0.1f, _ceiling, HouseStairHole);
            FloorSlab(_ground, "Ceiling Kitchen", XB, xr, zs, ZM, Height, Height + 0.1f, _ceiling);
            FloorSlab(_ground, "Ceiling Utility", XB, xr, ZM, zn, Height, Height + 0.1f, _ceiling);

            // Exterior walls, split by room so each gets its own paper or plaster. Brick on the outside.
            W(_ground, "South Wall Lounge", X0, Z0, XA, Z0, y0, Height, Ext, _wallLounge, new[] { Opening.Window(2.1f) }, -1);
            W(_ground, "South Wall Hall", XA, Z0, XB, Z0, y0, Height, Ext, _wallHall, new[] { Opening.Door(5.2f) }, -1);
            W(_ground, "South Wall Kitchen", XB, Z0, X1, Z0, y0, Height, Ext, _wallKitchen, new[] { Opening.Window(8.7f) }, -1);
            W(_ground, "North Wall Dining", X0, Z1, XA, Z1, y0, Height, Ext, _wallDining, new[] { Opening.Window(2.1f) }, 1);
            W(_ground, "North Wall Hall", XA, Z1, XB, Z1, y0, Height, Ext, _wallHall, null, 1);
            W(_ground, "North Wall Utility", XB, Z1, X1, Z1, y0, Height, Ext, _wallUtility, new[] { Opening.Window(7.2f) }, 1);
            W(_ground, "West Wall Lounge", X0, Z0, X0, ZM, y0, Height, Ext, _wallLounge, new[] { Opening.Window(2.1f) }, -1);
            W(_ground, "West Wall Dining", X0, ZM, X0, Z1, y0, Height, Ext, _wallDining, new[] { Opening.Window(5.7f) }, -1);
            W(_ground, "East Wall Kitchen", X1, Z0, X1, ZM, y0, Height, Ext, _wallKitchen, new[] { Opening.Window(2.1f) }, 1);
            W(_ground, "East Wall Utility", X1, ZM, X1, Z1, y0, Height, Ext, _wallUtility, new[] { Opening.Door(5.2f) }, 1);
            // Partitions.
            W(_ground, "Lounge Hall Wall", XA, Z0, XA, ZM, y0, Height, Part, _wallLounge, new[] { Opening.Door(2.4f) });
            W(_ground, "Dining Hall Wall", XA, ZM, XA, Z1, y0, Height, Part, _wallDining, new[] { Opening.Door(5.7f) });
            W(_ground, "Hall Kitchen Wall", XB, Z0, XB, ZM, y0, Height, Part, _wallHall, new[] { Opening.Door(1.4f) });
            W(_ground, "Hall Utility Wall", XB, ZM, XB, Z1, y0, Height, Part, _wallHall);
            W(_ground, "Lounge Dining Wall", X0, ZM, XA, ZM, y0, Height, Part, _wallDining);
            W(_ground, "Kitchen Utility Wall", XB, ZM, X1, ZM, y0, Height, Part, _wallKitchen, new[] { Opening.Door(10.6f) });

            // Windows (sill on the room side), doors.
            PlaceWindow(_ground, "Window Lounge South", new Vector3(2.1f, 0.9f, Z0), North);
            PlaceWindow(_ground, "Window Lounge West", new Vector3(X0, 0.9f, 2.1f), East);
            PlaceWindow(_ground, "Window Dining North", new Vector3(2.1f, 0.9f, Z1), South);
            PlaceWindow(_ground, "Window Dining West", new Vector3(X0, 0.9f, 5.7f), East);
            PlaceWindow(_ground, "Window Kitchen South", new Vector3(8.7f, 0.9f, Z0), North);
            PlaceWindow(_ground, "Window Kitchen East", new Vector3(X1, 0.9f, 2.1f), West);
            PlaceWindow(_ground, "Window Utility North", new Vector3(7.2f, 0.9f, Z1), South);

            OperableDoor(_ground, "Door_Front (locked)", new Vector3(5.2f, 0f, Z0), North, _frontDoorPaint, true, "front_door_key",
                "Locked. The key's not in it.", "The key turns. Cold air.");
            OperableDoor(_ground, "Door_Side (locked)", new Vector3(X1, 0f, 5.2f), West, _frontDoorPaint, true, null,
                "Locked, and no key hanging anywhere near it.");
            OperableDoor(_ground, "Door_Lounge", new Vector3(XA, 0f, 2.4f), West, _doorPaint);
            OperableDoor(_ground, "Door_Dining", new Vector3(XA, 0f, 5.7f), West, _doorPaint);
            OperableDoor(_ground, "Door_Kitchen", new Vector3(XB, 0f, 1.4f), East, _doorPaint);
            OperableDoor(_ground, "Door_Utility", new Vector3(10.6f, 0f, ZM), North, _doorPaint);

            BuildHouseStairs();
            BuildHall();
            BuildLounge();
            BuildKitchen();
            BuildDining();
            BuildUtility();
        }

        // ------------------------------------------------------------------ stairs up

        private static void BuildHouseStairs()
        {
            const int steps = 15;
            const float rise = 0.175f, run = 0.268f;
            float x0 = HouseStairHole.xMin, x1 = HouseStairHole.xMax, z0 = HouseStairHole.yMin;
            var stairs = Group(_ground, "House Stairs").transform;
            for (int k = 1; k <= steps; k++)
            {
                var tread = SlabBox(stairs, $"Step {k}", new Vector3(x0, 0f, z0 + run * (k - 1)), new Vector3(x1, rise * k, z0 + run * k), _stairWood);
                tread.AddComponent<SurfaceIdentifier>().footsteps = _stepsWood;
            }
            // Balustrade on the open (west) side: newel posts, a sloped handrail and spindles.
            float zEnd = z0 + run * steps;
            Rail(stairs, "Stair Rail", new Vector3(x0 + 0.03f, 0.9f + rise, z0 + run), new Vector3(x0 + 0.03f, 0.9f + rise * steps, zEnd), 0.9f, 10);
            // And round the stairwell upstairs (west and south sides; the way on at the north end stays open).
            Rail(stairs, "Landing Rail West", new Vector3(x0 + 0.03f, UpY + 0.9f, z0 + 0.1f), new Vector3(x0 + 0.03f, UpY + 0.9f, zEnd - 0.05f), 0.9f, 8, solid: true);
            Rail(stairs, "Landing Rail South", new Vector3(x0 + 0.03f, UpY + 0.9f, z0 + 0.1f), new Vector3(x1 - 0.03f, UpY + 0.9f, z0 + 0.1f), 0.9f, 3, solid: true);
        }

        // ------------------------------------------------------------------ hall

        private static void BuildHall()
        {
            var room = Group(_ground, "Hall").transform;
            Pendant("Hall Bulb", new Vector3(4.7f, Height, 1.7f), 0f, Warm, 1.15f, 5.5f);

            // Hall table with the phone, and a mirror above it.
            var table = Prop("side_table_01", room, "Hall Table", Floor(4.5f, 1.25f), East, height: 0.75f);
            if (table != null)
            {
                BuildPhone(room, On(table), West);   // the model's front is its back: West turns it to face the player standing in the hall
                AddMirror(Prop("ornate_mirror_01", room, "Hall Mirror", Floor(4.285f, 1.3f, 1.25f), East, height: 0.85f, collider: false), East);
            }

            // Coats on hooks, with wellies below. Three of everything: the same coat, the same boots.
            var coats = Group(room, "Fold Coats and Boots", new Vector3(4.3f, 0f, 3.55f));
            for (int i = 0; i < 3; i++)
            {
                float z = 3.15f + i * 0.4f;
                Own("WallHook", coats.transform, "Coat Hook", new Vector3(4.264f, 1.78f, z), YawFacing(East));
                Own("HangingCoat", coats.transform, "Coat", new Vector3(4.31f, 0.68f, z), YawFacing(East), 1f, null, true, 1.08f);
                Prop("rubber_boots", coats.transform, "Rubber Boots", Floor(4.42f, z), East, height: 0.34f, collider: false);
            }
            var coatBox = coats.AddComponent<BoxCollider>();
            // Kept flat against the wall: the hall between the coats and the stairs is under a metre wide.
            coatBox.center = new Vector3(-0.05f, 1.2f, 0f);
            coatBox.size = new Vector3(0.2f, 1.4f, 1.3f);
            var coatUse = Examine(coats, "Examine", null, "ch01.jack_saw_fold_coats");
            Say(coats, coatUse, Lines("DLG_07_Fold_Coats", "Three identical coats and boots by the door. First sign there is more than one of them.",
                ("Coats_01", "Three coats. All the same.", 0.5f),
                ("Coats_02", "Same boots. Same size. There's more than one of them.", 0.3f)), 0.2f);

            // Painted board over the front door.
            var signMat = AlphaClip(Decal("FoldSign", "Assets/Game/Shared/Art/TheFold/TheFold_Sign_ShutTheGate", Color.white));
            Quad(room, "Fold Sign", new Vector3(5.2f, 2.05f, Z0 + 0.105f), North, new Vector2(0.9f, 0.22f), signMat);
            var signHit = Group(room, "Fold Sign (examine)", new Vector3(5.2f, 2.05f, Z0 + 0.2f));
            signHit.AddComponent<BoxCollider>().size = new Vector3(0.95f, 0.28f, 0.2f);
            var signUse = Examine(signHit, "Examine", null, "ch01.jack_saw_fold_sign");
            Say(signHit, signUse, Lines("DLG_07_Fold_Sign", "Sees the painted SHUT THE GATE board with the mark again. Flat, uneasy.",
                ("Sign", "Shut the gate. That mark again.", 0.3f)), 0.2f);

            // Grandfather clock at the end of the hall, a coat of damp above the stairs.
            // (no clocks anywhere in the house)
        }

        // ------------------------------------------------------------------ lounge

        /// <summary>
        /// Lays a working mirror (a Quad with <see cref="PlanarMirror"/>) over the glass of a mirror prop. The prop's glass is only painted in its
        /// texture, so the quad covers the inner part of the frame and sits just in front of it. <paramref name="facing"/> is the way the mirror faces.
        /// </summary>
        private static void AddMirror(GameObject prop, Vector3 facing)
        {
            if (prop == null) return;
            var rs = prop.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return;
            Bounds b = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
            Vector3 tangent = Vector3.Cross(Vector3.up, facing).normalized;
            float width = Mathf.Abs(tangent.x) * b.size.x + Mathf.Abs(tangent.z) * b.size.z;
            float depth = Mathf.Abs(facing.x) * b.size.x + Mathf.Abs(facing.z) * b.size.z;
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.DestroyImmediate(quad.GetComponent<Collider>());
            quad.name = "Mirror Glass";
            quad.transform.SetParent(prop.transform.parent, true);
            // Measured on the ornate mirror: the glass is the arched opening inside the frame, 88% of the prop's width, from 4% to 95% of its height,
            // with straight sides up to 81% of the glass and a rounded top above that.
            quad.transform.position = b.center + Vector3.up * (-0.0065f * b.size.y) + facing * (depth * 0.5f + 0.004f);
            quad.transform.rotation = Quaternion.LookRotation(-facing, Vector3.up);          // a Quad shows its face towards -Z
            quad.transform.localScale = new Vector3(width * 0.877f, b.size.y * 0.907f, 1f);
            var mirror = quad.AddComponent<TheWayOut.Jack.House.PlanarMirror>();
            mirror.shape = TheWayOut.Jack.House.PlanarMirror.GlassShape.Arch;
            mirror.archSpring = 0.812f;
            mirror.bodyPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Art/Models/Characters/Jack/Jack.fbx");
            mirror.bodyMaterials = MirrorBodyMaterials();
        }

        private static Material[] _mirrorBodyMats;

        /// <summary>Lit materials for Jack's reflection (skin, clothes, shoes, hair, eyes), created once under the generated folder.</summary>
        private static Material[] MirrorBodyMaterials()
        {
            if (_mirrorBodyMats != null && _mirrorBodyMats[0] != null) return _mirrorBodyMats;
            ProjectPathsEnsure();
            const string tex = "Assets/_Project/Art/Models/Characters/Jack/Textures/";
            _mirrorBodyMats = new[]
            {
                BodyMat("M_MirrorSkin", tex + "young_lightskinned_male_diffuse2.png", Color.white, 0.25f),
                BodyMat("M_MirrorClothes", tex + "male_casualsuit06_diffuse.png", Color.white, 0.1f),
                BodyMat("M_MirrorShoes", tex + "shoes06_diffuse.png", Color.white, 0.2f),
                BodyMat("M_MirrorHair", null, new Color(0.13f, 0.1f, 0.08f), 0.2f),
                BodyMat("M_MirrorEyes", tex + "brown_eye.png", Color.white, 0.6f),
            };
            return _mirrorBodyMats;
        }

        private static Material BodyMat(string name, string texturePath, Color colour, float smoothness)
        {
            string path = $"{GeneratedFolder}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, path);
            }
            var t = texturePath != null ? AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath) : null;
            m.SetTexture("_BaseMap", t);
            m.SetColor("_BaseColor", colour);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static void BuildLounge()
        {
            var room = Group(_ground, "Lounge").transform;
            Slab(room, "Rug", new Vector3(2.0f, 0.012f, 2.3f), new Vector3(2.7f, 0.024f, 1.9f), _carpet, collider: false);
            var sofa = Prop("Sofa_01", room, "Sofa", Floor(2.0f, 3.62f), South, longest: 2.0f);
            // (the throw pillows floated above the sofa back and are gone)
            var table = Prop("CoffeeTable_01", room, "Coffee Table", Floor(2.0f, 2.25f), South, longest: 1.1f);
            if (table != null) Prop("ceramic_vase_01", room, "Vase", On(table), South, height: 0.26f, collider: false);
            Prop("ArmChair_01", room, "Armchair", Floor(3.35f, 1.0f), West, height: 0.9f);
            Prop("Rockingchair_01", room, "Rocking Chair", Floor(0.75f, 0.95f), East, height: 0.95f, extraYaw: 15f);
            Prop("wooden_bookshelf_worn", room, "Bookshelf", Floor(0.33f, 3.15f), East, height: 1.9f);
            Prop("hanging_picture_frame_01", room, "Picture", Floor(3.5f, Z0 + 0.12f, 1.3f), North, height: 0.45f, collider: false);
            Prop("hanging_picture_frame_02", room, "Picture", Floor(0.85f, ZM - 0.12f, 1.45f), South, height: 0.4f, collider: false);
            AddMirror(Prop("ornate_mirror_01", room, "Mirror", Floor(XA - 0.1f, 3.5f, 1.2f), West, height: 0.85f, collider: false), West);
            var radiator = Own("Radiator", room, "Radiator", new Vector3(X0 + 0.14f, 0.12f, 2.1f), YawFacing(East));

            // A standard lamp by the sofa: the room's only light.
            var lamp = Own("FloorLamp", _fixtures, "Floor Lamp", Floor(3.55f, 3.7f), 0f);
            Lamp(lamp, Warm, 1.2f, 5.5f);
        }

        // ------------------------------------------------------------------ kitchen

        private static void BuildKitchen()
        {
            var room = Group(_ground, "Kitchen").transform;
            // Along the north wall: fridge, units, cooker.
            var fridge = Own("Fridge", room, "Fridge", new Vector3(6.75f, 0f, ZM - 0.4f), 0f);
            FaceOwn(fridge, "Handles", "Body", South);
            if (fridge != null) FitBox(fridge);
            var units = Own("KitchenUnit", room, "Kitchen Units", new Vector3(8.05f, 0f, ZM - 0.37f), 0f);
            FaceOwn(units, "Handles", "Carcass", South);
            if (units != null) FitBox(units);
            var stove = Prop("electric_stove", room, "Cooker", Floor(9.45f, ZM - 0.4f), South, height: 0.9f);
            if (stove != null) Prop("pot_enamel_01", room, "Pot", On(stove), South, longest: 0.26f, collider: false);
            Prop("vintage_electric_kettle", room, "Kettle", Floor(7.45f, ZM - 0.4f, 0.92f), South, height: 0.24f, collider: false);
            // Sink under the south window.
            var sink = Own("SinkUnit", room, "Sink Unit", new Vector3(8.7f, 0f, Z0 + 0.4f), 0f);
            FaceOwn(sink, "Handles", "Carcass", North);
            if (sink != null) FitBox(sink);

            // Table and chairs, with the exercise book left on it.
            var table = Prop("round_wooden_table_01", room, "Kitchen Table", Floor(8.3f, 2.0f), South, height: 0.76f);
            Prop("painted_wooden_chair_01", room, "Chair", Floor(7.55f, 2.0f), East, height: 0.9f);
            Prop("painted_wooden_chair_01", room, "Chair", Floor(9.05f, 2.05f), West, height: 0.9f, extraYaw: 12f);
            if (table != null)
            {
                // Left out for him to find: a bottle of water and two tins of beans.
                var tableBottle = Own("WaterBottle", room, "Water_Bottle", On(table, -0.2f, 0.22f), 200f, 1f, null, true, 0.325f);
                if (tableBottle != null) { FitBox(tableBottle); WrapPickup(tableBottle, "Pickup_WaterBottle_Kitchen", "water_bottle", 1); }
                var beans = Prop("russian_food_cans_01", room, "Beans", On(table, -0.3f, -0.18f), South, longest: 0.2f, collider: true, extraYaw: 30f);
                if (beans != null) WrapPickup(beans, "Pickup_BeanTins", "bean_tin", 2);

                var ledger = Own("Notebook", room, "Fold Ledger", On(table, 0.08f, 0.05f), 20f);
                if (ledger != null)
                {
                    FitBox(ledger);
                    Note(ledger, "Exercise book, the cover marked with the same circle",
                        "WEEK 50\n\n" +
                        "Mon — feed run, Ashby. (D.)\n" +
                        "Tue — top field fence. (all)\n" +
                        "Wed — water + tins to the cottage. Check the back room lock.\n" +
                        "Thu — Fernley. Collect. (J.)   [crossed out]\n" +
                        "Fri — Old Mill Rd. Both cars. Lay-by past the bridge.\n" +
                        "Sat — \n" +
                        "Sun — all up to the farm.\n\n" +
                        "Gate this week: M. / C. / R.",
                        "ch01.jack_read_fold_ledger");
                    var use = ledger.GetComponent<Interactable>();
                    Say(ledger, use, Lines("DLG_07_Fold_Ledger", "Reads the ledger, stops on Fernley. Quiet realisation, not panic. Normal voice.",
                        ("Ledger", "Fernley. Dad lives in Fernley.", 0.3f)), 1.2f);
                }
            }

            // House rules pinned beside the fridge.
            var rulesMat = AlphaClip(Decal("NotePage", JackPropTextures + "/Note_Page", Color.white));
            var rules = Quad(room, "Fold House Rules", new Vector3(XB + 0.065f, 1.5f, 2.9f), East, new Vector2(0.21f, 0.3f), rulesMat, 2f);
            rules.AddComponent<BoxCollider>().size = new Vector3(1f, 1f, 0.5f);
            Note(rules, "Sheet pinned by the door",
                "THIS HOUSE\n\n" +
                "Boots off at the door. Coats on the hooks.\n" +
                "Nobody goes in the back room on their own.\n" +
                "Water and food at 8 and 6. Leave it inside the door.\n" +
                "Don't talk to him. Don't answer him.\n" +
                "Lights off by ten.\n" +
                "Gate shut. Always.\n\n" +
                "Nothing leaves the Fold.",
                "ch01.jack_read_fold_rules");
            Say(rules, rules.GetComponent<Interactable>(), Lines("DLG_07_Fold_Rules", "Reads the rules, realises the 'him' is him. Normal volume, slow.",
                ("Rules", "\"Don't talk to him.\" ...That's me. That's about me.", 0.3f)), 1.2f);

            Prop("wicker_basket_01", room, "Basket", Floor(10.7f, 0.65f), North, height: 0.4f);
            CeilingLamp("Kitchen Light", new Vector3(8.7f, Height, 2.0f), 1.4f, 6.2f);
        }

        // ------------------------------------------------------------------ dining room

        private static void BuildDining()
        {
            var room = Group(_ground, "Dining Room").transform;
            Slab(room, "Rug", new Vector3(2.0f, 0.012f, 5.7f), new Vector3(2.9f, 0.024f, 2.3f), _carpet, collider: false);
            Prop("dining_table", room, "Dining Table", Floor(2.0f, 5.7f), North, longest: 1.8f);
            Prop("dining_chair_02", room, "Dining Chair", Floor(0.95f, 5.7f), East, height: 0.95f);
            Prop("dining_chair_02", room, "Dining Chair", Floor(3.05f, 5.7f), West, height: 0.95f);
            Prop("dining_chair_02", room, "Dining Chair", Floor(2.0f, 4.75f), North, height: 0.95f);
            Prop("dining_chair_02", room, "Dining Chair", Floor(2.0f, 6.65f), South, height: 0.95f);
            var cabinet = Prop("painted_wooden_cabinet", room, "Sideboard", Floor(3.35f, Z1 - 0.4f), South, height: 1.0f);
            Prop("painted_wooden_shelves", room, "Shelves", Floor(0.3f, 4.8f), East, height: 1.5f);
            Prop("hanging_picture_frame_02", room, "Picture", Floor(0.9f, Z1 - 0.12f, 1.4f), South, height: 0.45f, collider: false);
            // (the mantel clock showed its insides through a glass dome and made no sense: removed)

            // The lamp on the sideboard is the only light in here.
            if (cabinet != null)
            {
                var lamp = Own("TableLamp", _fixtures, "Dining Lamp", On(cabinet, 0.45f, 0f), 0f);
                Lamp(lamp, Warm, 0.8f, 4.5f);
            }
        }

        // ------------------------------------------------------------------ utility room (the cellar stairs go down here)

        private static void BuildUtility()
        {
            var room = Group(_ground, "Utility Room").transform;
            Prop("steel_frame_shelves_01", room, "Shelves", Floor(6.55f, 5.7f), East, height: 1.8f);
            Prop("power_box_01", room, "Fuse Box", Floor(XB + 0.12f, 6.4f, 1.45f), East, height: 0.4f, collider: false);
            Prop("cardboard_box_01", room, "Box", Floor(7.4f, 4.75f), South, height: 0.34f, extraYaw: -10f);
            Prop("wooden_bucket_01", room, "Mop Bucket", Floor(6.55f, 6.95f), South, height: 0.33f);
            Prop("rubber_boots", room, "Rubber Boots", Floor(9.6f, 4.45f), North, height: 0.34f, collider: false);
            Prop("wooden_stool_01", room, "Stool", Floor(8.0f, 4.55f), North, height: 0.45f);

            // Rail round the cellar stairs hole on its south and west edges; the east end (the top step) stays open.
            Rail(room, "Cellar Hole Rail", new Vector3(CellarHole.xMin + 0.03f, 0.95f, CellarHole.yMin + 0.03f), new Vector3(CellarHole.xMax - 0.05f, 0.95f, CellarHole.yMin + 0.03f), 0.95f, 5, solid: true);
            Rail(room, "Cellar Hole Rail West", new Vector3(CellarHole.xMin + 0.03f, 0.95f, CellarHole.yMin + 0.03f), new Vector3(CellarHole.xMin + 0.03f, 0.95f, CellarHole.yMax - 0.05f), 0.95f, 2, solid: true);

            Pendant("Utility Bulb", new Vector3(7.8f, Height, 5.6f), 0.1f, Cold, 1.0f, 5.5f, true, 0.2f);
        }
    }
}
