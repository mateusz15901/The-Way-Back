using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.Events;
using TheWayBack.Audio;
using TheWayBack.Core.Save;
using TheWayBack.Core.Triggers;
using TheWayBack.EditorTools;
using TheWayBack.Narrative;
using TheWayOut.Jack.Phone;
using static TheWayBack.EditorTools.GreyboxKit;
using static TheWayOut.Jack.EditorTools.HouseKit;
using D = TheWayBack.EditorTools.Chapter01DataBuilder;

namespace TheWayOut.Jack.EditorTools
{
    public static partial class JackBasementHouseBuilder
    {
        private const string DialogueFolder = "Assets/Game/Jack/Data/Dialogue";
        private const string VoiceFolder = "Assets/Game/Shared/Audio/VO/07_Fold";
        private const string GeneratedFolder = "Assets/Game/Jack/Art/Generated/House07";
        private const string MumsNumber = "07700 900 416";   // Ofcom's drama range, never a real number

        private const float EavesY = 5.4f;                    // top of the upstairs wall plate
        private const float RoofPitch = 28f;
        private const float RoofOverhang = 0.45f;

        // ------------------------------------------------------------------ roof

        private static void BuildRoof()
        {
            // The house has been enlarged (EnlargeHouse); these are its warped outline.
            float X0 = Wx(JackBasementHouseBuilder.X0), X1 = Wx(JackBasementHouseBuilder.X1), Z0 = Wz(JackBasementHouseBuilder.Z0), Z1 = Wz(JackBasementHouseBuilder.Z1);
            var roof = Group(_outside, "Roof").transform;
            float ridgeZ = (Z0 + Z1) * 0.5f;
            float halfSpan = ridgeZ - Z0 + RoofOverhang;
            float tan = Mathf.Tan(RoofPitch * Mathf.Deg2Rad);
            float ridgeY = EavesY + (ridgeZ - Z0) * tan;
            float slope = halfSpan / Mathf.Cos(RoofPitch * Mathf.Deg2Rad);
            float length = X1 - X0 + 2f * RoofOverhang + 0.4f;
            float midY = ridgeY - halfSpan * 0.5f * tan - 0.05f;
            float midX = (X0 + X1) * 0.5f;

            var south = Slab(roof, "Roof South", new Vector3(midX, midY, ridgeZ - halfSpan * 0.5f), new Vector3(length, 0.1f, slope), _roof);
            south.transform.rotation = Quaternion.Euler(-RoofPitch, 0f, 0f);
            var north = Slab(roof, "Roof North", new Vector3(midX, midY, ridgeZ + halfSpan * 0.5f), new Vector3(length, 0.1f, slope), _roof);
            north.transform.rotation = Quaternion.Euler(RoofPitch, 0f, 0f);
            Slab(roof, "Ridge Cap", new Vector3(midX, ridgeY + 0.02f, ridgeZ), new Vector3(length, 0.1f, 0.3f), _timberDark, false);

            // Brick gable ends and a loft floor so the roof reads as closed from inside the upstairs windows.
            foreach (float x in new[] { X0 - Out, X1 - Out })
                Gable(roof, x, ridgeZ, ridgeY - 0.08f);
            Slab(roof, "Loft Floor", new Vector3(midX, EavesY - 0.02f, ridgeZ), new Vector3(X1 - X0 + 0.2f, 0.1f, Z1 - Z0 + 0.2f), _ceiling, false);

            // Chimney stack on the east gable.
            SlabBox(roof, "Chimney", new Vector3(X1 - 1.3f, EavesY, ridgeZ - 0.4f), new Vector3(X1 - 0.7f, ridgeY + 0.9f, ridgeZ + 0.2f), _brick, false);
            SlabBox(roof, "Chimney Cap", new Vector3(X1 - 1.4f, ridgeY + 0.9f, ridgeZ - 0.5f), new Vector3(X1 - 0.6f, ridgeY + 1.0f, ridgeZ + 0.3f), _timberDark, false);
        }

        /// <summary>A brick triangle (extruded 0.2 m) closing the gable at one end of the roof.</summary>
        private static void Gable(Transform parent, float x, float ridgeZ, float ridgeY)
        {
            float Z0 = Wz(JackBasementHouseBuilder.Z0), Z1 = Wz(JackBasementHouseBuilder.Z1);
            float z0 = Z0 - Out, z1 = Z1 + Out, thick = Ext;
            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            var tris = new List<int>();
            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                int i = v.Count;
                v.AddRange(new[] { a, b, c, d });
                foreach (var p in new[] { a, b, c, d }) uv.Add(new Vector2((p.z + p.x) * 0.45f, p.y * 0.45f));
                tris.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
            }
            void Tri(Vector3 a, Vector3 b, Vector3 c)
            {
                int i = v.Count;
                v.AddRange(new[] { a, b, c });
                foreach (var p in new[] { a, b, c }) uv.Add(new Vector2((p.z + p.x) * 0.45f, p.y * 0.45f));
                tris.AddRange(new[] { i, i + 1, i + 2 });
            }
            float xa = x, xb = x + thick;
            Vector3 a0 = new Vector3(xa, EavesY, z0), a1 = new Vector3(xa, EavesY, z1), a2 = new Vector3(xa, ridgeY, (z0 + z1) * 0.5f);
            Vector3 b0 = new Vector3(xb, EavesY, z0), b1 = new Vector3(xb, EavesY, z1), b2 = new Vector3(xb, ridgeY, (z0 + z1) * 0.5f);
            Tri(a0, a2, a1);          // west-facing face
            Tri(b0, b1, b2);          // east-facing face
            Quad(a0, b0, b2, a2);     // south slope edge
            Quad(a1, a2, b2, b1);     // north slope edge
            Quad(a0, a1, b1, b0);     // underside

            var mesh = new Mesh { name = "Gable" };
            mesh.SetVertices(v);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            ProjectPaths.EnsureFolder(GeneratedFolder);
            string path = $"{GeneratedFolder}/Gable_{(x < 5f ? "West" : "East")}.asset";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(mesh, path);

            var go = new GameObject(x < 5f ? "Gable West" : "Gable East");
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = _brick;
        }

        // ------------------------------------------------------------------ yard, porch, trees

        private static void BuildOutside()
        {
            // The house has been enlarged (EnlargeHouse); these are its warped outline.
            float X0 = Wx(JackBasementHouseBuilder.X0), X1 = Wx(JackBasementHouseBuilder.X1), Z0 = Wz(JackBasementHouseBuilder.Z0), Z1 = Wz(JackBasementHouseBuilder.Z1);
            var ground = PlaceholderArtGenerator.Load("M_ForestFloor");
            const float top = -0.02f, bottom = -0.7f;
            float xa = X0 - Out, xb = X1 + Out, za = Z0 - Out, zb = Z1 + Out;
            var yard = Group(_outside, "Yard").transform;
            SlabBox(yard, "Yard South", new Vector3(-60f, bottom, -60f), new Vector3(70f, top, za), ground);
            SlabBox(yard, "Yard North", new Vector3(-60f, bottom, zb), new Vector3(70f, top, 60f), ground);
            SlabBox(yard, "Yard West", new Vector3(-60f, bottom, za), new Vector3(xa, top, zb), ground);
            SlabBox(yard, "Yard East", new Vector3(xb, bottom, za), new Vector3(70f, top, zb), ground);

            // A beaten track from the front door to the lane, and the front step.
            float d = Wx(5.2f) - 5.2f;   // the front door moved this far east
            var track = Surface("concrete_floor_damaged_01", 0.4f, new Color(0.45f, 0.4f, 0.34f), 0.25f);
            SlabBox(yard, "Front Track", new Vector3(4.6f + d, bottom, -30f), new Vector3(5.8f + d, -0.012f, za), track, false);
            SlabBox(yard, "Front Step", new Vector3(4.55f + d, -0.35f, za - 0.7f), new Vector3(5.85f + d, -0.005f, za), _floorCellar);

            // Porch: a small timber canopy on two posts, with a lamp over the door.
            var porch = Group(_outside, "Porch").transform;
            SlabBox(porch, "Porch Roof", new Vector3(4.1f + d, 2.62f, -1.7f), new Vector3(6.3f + d, 2.72f, za), _timberDark, false);
            SlabBox(porch, "Porch Post West", new Vector3(4.15f + d, 0f, -1.62f), new Vector3(4.27f + d, 2.62f, -1.5f), _timber);
            SlabBox(porch, "Porch Post East", new Vector3(6.13f + d, 0f, -1.62f), new Vector3(6.25f + d, 2.62f, -1.5f), _timber);
            var tilt = Slab(porch, "Porch Cover", new Vector3(5.2f + d, 2.8f, -0.95f), new Vector3(2.5f, 0.06f, 1.9f), _roof, false);
            tilt.transform.rotation = Quaternion.Euler(-8f, 0f, 0f);
            Pendant("Porch Bulb", new Vector3(5.2f + d, 2.62f, -0.75f), 0.1f, Warm, 1.1f, 6f, shadows: false);

            // Moon: dim, blue, through the windows only.
            var moon = new GameObject("Moon Light");
            moon.transform.SetParent(_outside, false);
            moon.transform.rotation = Quaternion.Euler(38f, -28f, 0f);
            var l = moon.AddComponent<Light>();
            l.type = LightType.Directional;
            l.color = new Color(0.45f, 0.55f, 0.85f);
            l.intensity = 0.16f;
            l.shadows = LightShadows.Soft;

            Chapter01SceneBuilder.Ambience(_outside, Sfx("amb_house_night_loop"), 0.45f);

            BuildTreeRing();

            // Invisible edge of the world, comfortably inside the trees.
            var wall = Group(_outside, "World Edge").transform;
            float x0 = -16f, x1 = X1 + 16f, z0 = -16f, z1 = Z1 + 16f;
            foreach (var (n, c, s) in new[]
            {
                ("S", new Vector3((x0 + x1) * 0.5f, 2f, z0), new Vector3(x1 - x0, 4f, 0.5f)),
                ("N", new Vector3((x0 + x1) * 0.5f, 2f, z1), new Vector3(x1 - x0, 4f, 0.5f)),
                ("W", new Vector3(x0, 2f, (z0 + z1) * 0.5f), new Vector3(0.5f, 4f, z1 - z0)),
                ("E", new Vector3(x1, 2f, (z0 + z1) * 0.5f), new Vector3(0.5f, 4f, z1 - z0)),
            })
            {
                var g = Group(wall, "Edge " + n, c);
                g.AddComponent<BoxCollider>().size = s;
            }
        }

        private static void BuildTreeRing()
        {
            // The house has been enlarged (EnlargeHouse); these are its warped outline.
            float X0 = Wx(JackBasementHouseBuilder.X0), X1 = Wx(JackBasementHouseBuilder.X1), Z0 = Wz(JackBasementHouseBuilder.Z0), Z1 = Wz(JackBasementHouseBuilder.Z1);
            var trees = new List<(Vector3 position, float height, int seed, bool dead)>();
            var rng = new System.Random(707);
            var centre = new Vector2((X0 + X1) * 0.5f, (Z0 + Z1) * 0.5f);
            int guard = 0;
            while (trees.Count < 56 && guard++ < 4000)
            {
                float x = Mathf.Lerp(-30f, X1 + 29.7f, (float)rng.NextDouble());
                float z = Mathf.Lerp(-28f, Z1 + 28.7f, (float)rng.NextDouble());
                // clear of the house (plus 4 m), and of the track running south from the front door
                bool nearHouse = x > X0 - 4f && x < X1 + 4f && z > Z0 - 4f && z < Z1 + 4f;
                bool inLane = x > Wx(5.2f) - 2.4f && x < Wx(5.2f) + 2.4f && z < Z0;
                if (nearHouse || inLane) continue;
                bool tooClose = false;
                foreach (var t in trees)
                    if ((new Vector2(t.position.x, t.position.z) - new Vector2(x, z)).sqrMagnitude < 9f) { tooClose = true; break; }
                if (tooClose) continue;
                bool dead = rng.NextDouble() < 0.12;
                float height = dead ? Mathf.Lerp(6f, 10f, (float)rng.NextDouble()) : Mathf.Lerp(9f, 19f, (float)rng.NextDouble());
                trees.Add((new Vector3(x, -0.02f, z), height, rng.Next(1, 100000), dead));
            }

            var parent = Group(_outside, "Trees").transform;
            ForestRoadBuilder.BuildTrees(parent, trees, $"{GeneratedFolder}/Trees.asset");

            // Trunk colliders, so nobody walks through a spruce.
            var trunks = Group(parent, "Trunk Colliders").transform;
            int i = 0;
            foreach (var t in trees)
            {
                var g = Group(trunks, $"Trunk_{i++:00}", t.position + Vector3.up * 1.5f);
                var cap = g.AddComponent<CapsuleCollider>();
                cap.radius = Mathf.Lerp(0.2f, 0.4f, t.height / 19f);
                cap.height = 3f;
            }
        }

        // ------------------------------------------------------------------ gameplay

        private static void BuildGameplay()
        {
            _gameplay = Group(null, "--- Gameplay ---").transform;

            _player = (GameObject)PrefabUtility.InstantiatePrefab(PrefabBuilder.Load(PrefabBuilder.PlayerPath));
            _player.transform.SetParent(_gameplay, false);
            _player.transform.position = new Vector3(8.3f, BY + 0.02f, 1.3f);
            _player.transform.rotation = Quaternion.Euler(0f, 55f, 0f);
            Set(_player.GetComponent<TheWayBack.Player.FootstepPlayer>(), "defaultFootsteps", _stepsConcrete);

            AddCheckpoint(_gameplay, "Checkpoint_CellarFreed", new Vector3(7.4f, BY + 1f, 5.2f), new Vector3(2f, 2f, 1.4f), "ch01_cellar_freed");
            AddCheckpoint(_gameplay, "Checkpoint_GroundFloor", new Vector3(5.2f, 1f, 1.8f), new Vector3(1.6f, 2f, 1.6f), "ch01_ground_floor");

            // Footsteps overhead, now and then. The second phone call ends on one.
            var presence = Group(_gameplay, "Upstairs Presence", new Vector3(3f, UpY + 1f, 3.6f));
            var emitter = presence.AddComponent<RandomSoundEmitter>();
            Set(emitter, "clips", new Object[]
            {
                LoadClip("Assets/Game/Jack/Audio/SFX/07_Upstairs/sfx_upstairs_steps_01.wav"),
                LoadClip("Assets/Game/Jack/Audio/SFX/07_Upstairs/sfx_upstairs_steps_02.wav"),
                LoadClip("Assets/Game/Jack/Audio/SFX/07_Upstairs/sfx_upstairs_steps_03.wav"),
            });
            Set(emitter, "intervalSeconds", new Vector2(40f, 90f));
            WirePhoneToUpstairs(emitter);

            // End of this slice: outside the front door he hears someone, and the segment completes.
            var heard = Group(_gameplay, "Dialogue_HearsSomeone", Vector3.zero).AddComponent<DialogueTrigger>();
            Set(heard, "dialogue", HearsSomeone());
            Set(heard, "delaySeconds", 1.2f);
            AddListener(heard, "onFinished", _segment.Complete);

            var end = TriggerBox(_gameplay, "Trigger_EndOfSlice", new Vector3(5.2f, 1f, -2.8f), new Vector3(3.6f, 2f, 1.4f)).gameObject.AddComponent<PlayerTriggerVolume>();
            Set(end, "setFlagOnEnter", "ch01.jack_heard_someone");
            AddListener(end, "onPlayerEnter", emitter.PlayOne);
            AddListener(end, "onPlayerEnter", heard.Play);

            // Waking up: eyes open on the mattress, then control is handed over.
            var wake = TimelineBuilder.Create("TL_07_JackWakes");
            wake.Fade(0, 0.2, 1f, 0f)
                .Vision(0, 3.5, 0f, 0.3f, 1f, 1f, 0.9f, 0.7f, flutter: 0.5f)
                .Vision(3.5, 3, 0.3f, 1f, 1f, 0f, 0.7f, 0.15f)
                .Vision(6.5, 0.5, 1f, 1f, 0f, 0f, 0.15f, 0f);
            wake.Lines(D.LoadDialogue("DLG_07_JackWakes"), 4.2);
            Chapter01SceneBuilder.Cinematic(wake.Finish(7.2), completeSegment: false);
        }

        private static void AddCheckpoint(Transform parent, string name, Vector3 centre, Vector3 size, string id)
        {
            var go = TriggerBox(parent, name, centre, size).gameObject;
            var cp = go.AddComponent<Checkpoint>();
            go.AddComponent<SaveableEntity>();
            Set(cp, "checkpointId", id);
        }

        private static AudioClip LoadClip(string path)
        {
            var c = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            if (c == null) Debug.LogWarning($"[JackHouse] Missing clip {path}.");
            return c;
        }

        private static DialogueAsset HearsSomeone()
        {
            string path = $"{ProjectPaths.Dialogue}/DLG_07_JackHearsSomeone.asset";
            var asset = AssetDatabase.LoadAssetAtPath<DialogueAsset>(path);
            if (asset != null) return asset;
            asset = ScriptableObject.CreateInstance<DialogueAsset>();
            asset.dialogueId = "07_jack_hears_someone";
            asset.lines.Add(new DialogueLine { speaker = D.Character("jack"), text = "...Hello?", pauseAfter = 2.5f });
            asset.lines.Add(new DialogueLine { speaker = D.Character("jack"), text = "Is someone there?", pauseAfter = 3f });
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        // ------------------------------------------------------------------ hall phone

        /// <summary>
        /// The hall landline, standing on <paramref name="tableTop"/> facing <paramref name="facing"/>. Jack rings his mum; nobody
        /// answers (she is asleep on the sofa in 02_NewsCrash). The second call is cut short by footsteps upstairs.
        /// </summary>
        private static void BuildPhone(Transform parent, Vector3 tableTop, Vector3 facing)
        {
            var root = Group(parent, "Hall Phone", tableTop);
            var baseGo = Own("Phone_Base", root.transform, "Landline", tableTop, YawFacing(facing), 1f, null, true, 0f, 0.25f);
            if (baseGo == null) return;
            var handset = Own("Phone_Handset", root.transform, "Handset (on cradle)", tableTop + Vector3.up * 0.07f, YawFacing(facing), 1f, null, true, 0f, 0.21f);
            var box = FitBox(baseGo);
            Pad(box, 0.03f);

            var source = baseGo.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            var lineAudio = baseGo.AddComponent<PhoneLineAudio>();

            var call = baseGo.AddComponent<PhoneCall>();
            Set(call, "line", lineAudio);
            if (handset != null) Set(call, "handsetOnCradle", handset);
            Set(call, "setFlagWhenDone", "ch01.jack_call_cut_short");

            call.Attempts.Clear();
            call.Attempts.Add(new PhoneCall.Attempt
            {
                whileDialling = Dialogue("DLG_07_PhoneDial1"), number = MumsNumber, keySpacing = 0.26f, connectDelay = 1.4f, ringSeconds = 8f,
                whileRinging = Dialogue("DLG_07_PhoneRing1"), whileRingingDelay = 1f, hangUpDelay = 0.3f,
            });
            var second = new PhoneCall.Attempt
            {
                whileDialling = Dialogue("DLG_07_PhoneDial2"), number = MumsNumber, keySpacing = 0.12f, connectDelay = 1.2f, ringSeconds = 3.2f,
                whileRinging = Dialogue("DLG_07_PhoneRing2"), whileRingingDelay = 0.8f, hangUpDelay = 0.35f,
            };
            call.Attempts.Add(second);
            _phoneSecondCall = second;
            _phoneCall = call;

            var use = baseGo.AddComponent<LandlinePhone>();
            Set(use, "call", call);
            Set(use, "prompt", "Use phone");
            Set(use, "singleUse", true);
            Set(use, "setFlagOnUse", "ch01.jack_called_mum");
            baseGo.AddComponent<SaveableEntity>();
        }

        private static PhoneCall.Attempt _phoneSecondCall;
        private static PhoneCall _phoneCall;

        /// <summary>The footsteps emitter is built after the hall, so the phone's second call is wired to it afterwards.</summary>
        private static void WirePhoneToUpstairs(RandomSoundEmitter emitter)
        {
            if (_phoneSecondCall == null || emitter == null) return;
            UnityEventTools.AddPersistentListener(_phoneSecondCall.onRingEnd, new UnityAction(emitter.PlayOne));
            EditorUtility.SetDirty(_phoneCall);
            _phoneSecondCall = null;
            _phoneCall = null;
        }

        private static DialogueAsset Dialogue(string name)
        {
            var asset = AssetDatabase.LoadAssetAtPath<DialogueAsset>($"{DialogueFolder}/{name}.asset");
            if (asset == null) Debug.LogWarning($"[JackHouse] Missing {DialogueFolder}/{name}.asset; that part of the call will be silent.");
            return asset;
        }

        // ------------------------------------------------------------------ dialogue

        /// <summary>Creates or refreshes a dialogue asset of Jack's lines; links VO_07_Fold_&lt;key&gt;_jack.mp3 when present.</summary>
        private static DialogueAsset Lines(string assetName, string notes, params (string key, string text, float pauseAfter)[] lines)
        {
            ProjectPaths.EnsureFolder(DialogueFolder);
            string path = $"{DialogueFolder}/{assetName}.asset";
            var asset = AssetDatabase.LoadAssetAtPath<DialogueAsset>(path);
            bool isNew = asset == null;
            if (isNew) asset = ScriptableObject.CreateInstance<DialogueAsset>();

            var jack = D.Character("jack");
            asset.dialogueId = assetName.Replace("DLG_", "").ToLowerInvariant();
            asset.directorNotes = notes;
            asset.lines.Clear();
            foreach (var (key, text, pause) in lines)
                asset.lines.Add(new DialogueLine
                {
                    speaker = jack,
                    text = text,
                    voiceClip = AssetDatabase.LoadAssetAtPath<AudioClip>($"{VoiceFolder}/VO_07_Fold_{key}_jack.mp3"),
                    pauseAfter = pause,
                });

            if (isNew) AssetDatabase.CreateAsset(asset, path);
            else EditorUtility.SetDirty(asset);
            return asset;
        }
    }
}
