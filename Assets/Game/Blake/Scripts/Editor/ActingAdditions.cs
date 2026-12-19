using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using TheWayBack.EditorTools;
using TheWayOut.Blake.Acting;
using TheWayOut.Blake.Cinematics;
using static TheWayBack.EditorTools.GreyboxKit;
using D = TheWayBack.EditorTools.Chapter01DataBuilder;

namespace TheWayOut.Blake.EditorTools
{
    /// <summary>
    /// Brings the people in Blake's scenes to life with <see cref="CharacterActor"/> and its acting layers. Runs after
    /// whichever builder made the scene (registered as <c>Chapter01SceneBuilder.SceneAdditions</c> entries), so it does not
    /// touch the scene builders themselves:
    /// <list type="bullet">
    /// <item><b>03 rescue:</b> the kneeling paramedic leans over Blake and taps his cheek in bursts while he says "Can you hear
    /// me?", "What's your name?" and "Stay with me" (soft tap sounds and a small jolt of the camera); the second paramedic
    /// watches.</item>
    /// <item><b>04 hospital:</b> Blake's own hand comes into view and closes round the nurse's in two squeezes when she asks;
    /// the nurse holds it and looks from his face to his hand. The doctors are made about 12% narrower (shoulders) and gesture while
    /// they speak.</item>
    /// <item><b>05 police interview:</b> DC Moreno has an open laptop in front of her and types what Blake says, glancing up
    /// at him, and uses her hands while she asks questions; DS Hale gestures more quietly.</item>
    /// </list>
    /// Everything is keyed to the subtitle lines on the scene's Timeline, so it follows when lines are re-timed.
    /// </summary>
    [InitializeOnLoad]
    public static class ActingAdditions
    {
        private const string MaterialFolder = "Assets/Game/Blake/Art/Generated/Materials";
        /// <summary>The model is drawn this much narrower side to side (the doctor's shoulders were very wide).</summary>
        private const float DoctorWidth = 0.94f;
        /// <summary>The laptop is turned this much (degrees) so the camera sees the lid at an angle and her hands beside it.</summary>
        private const float LaptopYaw = 28f;

        static ActingAdditions()
        {
            Register(D.RescueScene, AddRescue);
            Register(D.HospitalScene, AddHospital);
            Register(D.PoliceScene, AddPolice);
            // Last, in every scene with people in it: whoever is still standing like a pole gets some life.
            foreach (var scene in new[] { D.NewsCrashScene, D.RescueScene, D.HospitalScene, D.PoliceScene, D.NewsMissingScene })
                Register(scene, AnimateEveryone);
        }

        private static void Register(string scene, System.Action action)
        {
            TheWayBack.EditorTools.Chapter01SceneBuilder.SceneAdditions.TryGetValue(scene, out var existing);
            TheWayBack.EditorTools.Chapter01SceneBuilder.SceneAdditions[scene] = existing + action;
        }

        // ------------------------------------------------------------------ 03 rescue

        public static void AddRescue()
        {
            var root = new GameObject("--- Acting (rescue) ---").transform;
            var medic = FindScene("Paramedic (kneeling)");
            var camera = FindCamera();
            if (medic == null) { Debug.LogWarning("[Acting] No kneeling paramedic in the rescue scene."); return; }

            // Blake lies at the origin; his cheek is just in front of the camera's lower right.
            var cheek = Group(root, "Blake's Cheek (tap target)", new Vector3(0.1f, 0.2f, 0.16f)).transform;

            // Closer than the greybox position (1.1 m away was out of an arm's reach even when leaning), still beside his head.
            Place(medic, new Vector3(0.32f, 0f, 0.5f), cheek.position);

            medic.gameObject.AddComponent<CharacterActor>();
            var paramedicLines = new CueFilter("paramedic", "", 0f, 0.3f, 0.9f, 1.2f);

            var lean = medic.gameObject.AddComponent<LeanLookLayer>();
            lean.when = paramedicLines;
            lean.lookTarget = cheek;
            lean.leanDegrees = 52f;
            lean.maxHeadTurn = 60f;

            var tap = medic.gameObject.AddComponent<ReachLayer>();
            tap.style = ReachLayer.Style.Tap;
            tap.rightHand = true;
            tap.when = paramedicLines;
            tap.target = cheek;
            tap.handLength = 0.07f;
            tap.hoverOffset = new Vector3(0.02f, 0.13f, 0.07f);
            tap.tapInterval = 0.62f;
            tap.tapsPerLine = 4;
            tap.firstTapDelay = 0.5f;

            // Paramedic 2 and the officer get their life from AnimateEveryone (glances, fidgets, gestures on his radio lines).
            if (camera == null) Debug.LogWarning("[Acting] No camera found in the rescue scene.");
        }

        // ------------------------------------------------------------------ 04 hospital

        public static void AddHospital()
        {
            var root = new GameObject("--- Acting (hospital) ---").transform;
            var camera = FindCamera();
            foreach (var t in AllSceneTransforms())
                if (t.name.StartsWith("Doctor")) NarrowShoulders(t, DoctorWidth);

            var nurse = FindScene("Nurse");
            if (nurse != null && camera != null)
            {
                // The nurse stands closer in against the bed rail so she can reach his hand over it.
                var hand = BuildBlakeHand(root, new Vector3(0.3f, 0.72f, 0f));
                Place(nurse, new Vector3(0.66f, 0f, -0.05f), hand.grasp.position);
                // The tablet she carries would be in the hand that takes his: she has put it down.
                foreach (var r in nurse.GetComponentsInChildren<Renderer>(true))
                    if (r.name.Contains("Tablet")) r.gameObject.SetActive(false);

                // Hold from her asking until just after she says she has no news (lines 2..4 of DLG_04_Hospital).
                float hold = HoldSeconds();
                // She reaches in and takes his hand BEFORE she asks (contact about 0.5 s before the line starts).
                var holdFilter = new CueFilter("nurse", "squeeze my hand", -1.8f, hold, 1.3f, 1.0f);

                hand.prop.holdWhen = new CueFilter("nurse", "squeeze my hand", -1.3f, hold, 1.0f, 0.9f);

                nurse.gameObject.AddComponent<CharacterActor>();
                var lean = nurse.gameObject.AddComponent<LeanLookLayer>();
                lean.when = CueFilter.Always(1.0f);
                lean.lookTarget = camera.transform;
                lean.alternateTarget = hand.grasp;
                // While he squeezes she looks down at the hand instead of his face.
                lean.alternateWhen = new CueFilter("nurse", "squeeze my hand", 0.2f, hold - 1.0f, 0.5f, 0.7f);
                lean.leanTarget = hand.grasp;
                lean.leanDegrees = 24f;
                lean.lookWeight = 0.9f;

                var reach = nurse.gameObject.AddComponent<ReachLayer>();
                reach.style = ReachLayer.Style.Hold;
                reach.rightHand = Vector3.Dot(hand.grasp.position - nurse.position, nurse.right) > 0f;
                reach.when = holdFilter;
                reach.target = hand.grasp;
                reach.handLength = 0.06f;
                reach.squeezeSource = hand.prop;
            }

            foreach (var t in AllSceneTransforms())
            {
                if (t.name != "Doctor" || (t.parent != null && t.parent.name == "Model")) continue;
                t.gameObject.AddComponent<CharacterActor>();
                var look = t.gameObject.AddComponent<LeanLookLayer>();
                look.when = CueFilter.Always(1.5f);
                look.lookTarget = camera != null ? camera.transform : null;
                look.lookWeight = 0.6f;
                var talk = t.gameObject.AddComponent<TalkGestureLayer>();
                talk.when = new CueFilter("doctor", "", 0f, 0.3f);
                talk.amplitude = 0.5f;
            }
        }

        private struct BlakeHand { public HandSqueezeProp prop; public Transform grasp; }

        private const string BlakeModel = "Assets/_Project/Art/Models/Characters/Blake/Blake.fbx";

        /// <summary>
        /// Blake's right arm as a real human arm: the Blake model cloned, its body mesh trimmed to the triangles that belong to the
        /// right arm (upper arm to fingertips; everything else, hair, eyes and clothes is dropped), and its bones posed by
        /// <see cref="HandSqueezeProp"/>. The curl axes of the finger bones are found numerically here, in the baked pose.
        /// </summary>
        private static BlakeHand BuildBlakeHand(Transform parent, Vector3 position)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(BlakeModel);
            var holder = Group(parent, "Blake's Right Arm", Vector3.zero).transform;
            if (model == null)
            {
                Debug.LogWarning("[Acting] Blake model missing; Blake's hand is not built.");
                return new BlakeHand { prop = holder.gameObject.AddComponent<HandSqueezeProp>(), grasp = Group(holder, "Grasp", position).transform };
            }

            var inst = Object.Instantiate(model, holder);
            inst.name = "Blake (arm only)";
            var animator = inst.GetComponent<Animator>();
            if (animator != null) Object.DestroyImmediate(animator);

            var bones = new Dictionary<string, Transform>();
            foreach (var t in inst.GetComponentsInChildren<Transform>(true)) bones[t.name.ToLowerInvariant()] = t;
            Transform B(string n) => bones.TryGetValue(n, out var t) ? t : null;
            var upper = B("upperarm_r"); var lower = B("lowerarm_r"); var hand = B("hand_r");

            // Put the arm in place: shoulder behind the bed camera, hand lying on the blanket in front of it.
            Vector3 shoulder = new Vector3(0.2f, position.y + 0.02f, -0.62f);
            inst.transform.position += shoulder - upper.position;

            // Keep only the right-arm triangles of the body mesh.
            var armBones = new HashSet<Transform>();
            foreach (var t in upper.GetComponentsInChildren<Transform>(true)) armBones.Add(t);
            ProjectPaths.EnsureFolder("Assets/Game/Blake/Art/Generated/Meshes");
            foreach (var smr in inst.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (!smr.name.EndsWith("_Body")) { Object.DestroyImmediate(smr.gameObject); continue; }
                var src = smr.sharedMesh;
                var weights = src.boneWeights;
                var smrBones = smr.bones;
                bool InArm(int v)
                {
                    var w = weights[v];
                    int b = w.boneIndex0;
                    float best = w.weight0;
                    if (w.weight1 > best) { best = w.weight1; b = w.boneIndex1; }
                    if (w.weight2 > best) { best = w.weight2; b = w.boneIndex2; }
                    return b >= 0 && b < smrBones.Length && smrBones[b] != null && armBones.Contains(smrBones[b]);
                }
                var mesh = Object.Instantiate(src);
                mesh.name = "BlakeRightArm";
                var tris = src.GetTriangles(0);
                var keep = new List<int>();
                for (int i = 0; i < tris.Length; i += 3)
                    if (InArm(tris[i]) && InArm(tris[i + 1]) && InArm(tris[i + 2])) { keep.Add(tris[i]); keep.Add(tris[i + 1]); keep.Add(tris[i + 2]); }
                mesh.subMeshCount = 1;
                mesh.SetTriangles(keep, 0);
                string path = "Assets/Game/Blake/Art/Generated/Meshes/BlakeRightArm.asset";
                AssetDatabase.DeleteAsset(path);
                AssetDatabase.CreateAsset(mesh, path);
                smr.sharedMesh = mesh;
                smr.updateWhenOffscreen = true;
                smr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            // Frame, curl axes, wrists.
            Vector3 bodyCentre = B("spine_01").position;
            HandRig.Measure(hand, B("middle_01_r"), bodyCentre, out var palmLocal, out var fingerLocal);
            // Calibrate in the final (palm up) pose frame: palm direction in world at rest is what the measure gave.
            Vector3 palmWorld = hand.TransformDirection(palmLocal);
            var fingerBones = new List<Transform>();
            var axes = new List<Vector3>();
            foreach (var finger in new[] { "index", "middle", "ring", "pinky", "thumb" })
            {
                var chain = new[] { B(finger + "_01_r"), B(finger + "_02_r"), B(finger + "_03_r") };
                if (chain[0] == null || chain[1] == null || chain[2] == null) { Debug.LogWarning("[Acting] Missing finger bones for " + finger); return new BlakeHand { prop = holder.gameObject.AddComponent<HandSqueezeProp>(), grasp = Group(holder, "Grasp", position).transform }; }
                var a = HandRig.CalibrateCurl(chain, palmWorld);
                fingerBones.AddRange(chain);
                axes.AddRange(a);
            }

            var prop = holder.gameObject.AddComponent<HandSqueezeProp>();
            prop.upper = upper; prop.lower = lower; prop.hand = hand;
            prop.fingerBones = fingerBones.ToArray();
            prop.curlAxes = axes.ToArray();
            prop.palmLocal = palmLocal; prop.fingerLocal = fingerLocal;
            prop.restWrist = new Vector3(position.x, position.y + 0.02f, -0.12f);
            prop.liftedWrist = prop.restWrist + new Vector3(0f, 0.1f, 0.02f);
            prop.elbowPole = shoulder + new Vector3(0.5f, -0.6f, -0.2f);
            var grasp = Group(holder, "Grasp (nurse's palm lands here)", prop.restWrist).transform;
            prop.grasp = grasp;
            return new BlakeHand { prop = prop, grasp = grasp };
        }

        /// <summary>
        /// How long past the end of "Can you squeeze my hand for me?" the hold lasts: until the end of the nurse's "I don't have
        /// any information about anyone else" (lines 2 to 4 of DLG_04_Hospital), so she keeps hold of him through his question.
        /// </summary>
        private static float HoldSeconds()
        {
            var dialogue = D.LoadDialogue("DLG_04_Hospital");
            if (dialogue == null || dialogue.lines.Count < 5) return 7f;
            float t = dialogue.lines[2].pauseAfter;
            t += dialogue.lines[3].GetDuration() + dialogue.lines[3].pauseAfter;
            t += dialogue.lines[4].GetDuration();
            return Mathf.Max(1f, t);
        }

        // ------------------------------------------------------------------ 05 police interview

        public static void AddPolice()
        {
            var root = new GameObject("--- Acting (interview) ---").transform;
            var camera = FindCamera();
            var moreno = FindScene("DC Moreno");
            var hale = FindScene("DS Hale");
            var notepad = FindScene("Notepad");

            // The notepad moves over to DS Hale; the laptop takes its place in front of DC Moreno.
            if (notepad != null) notepad.position = new Vector3(-0.3f, 0.765f, 0.2f);

            Transform keys = null;
            if (moreno != null)
            {
                // Her chair and she sit in to the table edge (the table is only 0.8 m deep) so her arms reach the keys.
                foreach (var t in AllSceneTransforms())
                {
                    if (t.name.Contains("Chair") && Mathf.Abs(t.position.x - 0.45f) < 0.12f && t.position.z > 0.5f)
                        t.position = new Vector3(t.position.x, t.position.y, 0.62f);
                }
                moreno.position = new Vector3(moreno.position.x, moreno.position.y, 0.72f);
                keys = BuildLaptop(root, new Vector3(0.40f, 0.76f, 0.14f));
            }

            if (moreno != null && keys != null)
            {
                moreno.gameObject.AddComponent<CharacterActor>();
                var look = moreno.gameObject.AddComponent<LeanLookLayer>();
                look.when = CueFilter.Always(1.0f);
                look.lookTarget = keys;                                // reading the screen as she types
                look.alternateTarget = camera != null ? camera.transform : null;
                look.alternateWhen = new CueFilter("dc_moreno", "", -0.2f, 0.8f, 0.4f, 0.8f);
                look.leanTarget = keys;
                look.leanDegrees = 6f;
                look.maxLookDown = 10f;
                look.lookWeight = 0.7f;

                var typing = moreno.gameObject.AddComponent<TypingLayer>();
                typing.keys = keys;
                typing.elbowOut = 0.95f;
                // She types up everything Blake says, a beat after he starts.
                typing.typingWhen = new CueFilter("blake", "", 0.35f, 0.7f, 0.5f, 0.9f);

                var talk = moreno.gameObject.AddComponent<TalkGestureLayer>();   // after the typing: lifts her hands off the keys
                talk.when = new CueFilter("dc_moreno", "", -0.1f, 0.4f, 0.5f, 0.8f);
                talk.amplitude = 0.9f;
                talk.elbowOut = 0.95f;
            }

            if (hale != null)
            {
                hale.gameObject.AddComponent<CharacterActor>();
                var look = hale.gameObject.AddComponent<LeanLookLayer>();
                look.when = CueFilter.Always(1.0f);
                look.lookTarget = camera != null ? camera.transform : null;
                look.lookWeight = 0.8f;
                var talk = hale.gameObject.AddComponent<TalkGestureLayer>();
                talk.when = new CueFilter("ds_hale", "", -0.1f, 0.3f, 0.5f, 0.8f);
                talk.amplitude = 0.7f;
                talk.bothHands = false;
            }
        }

        /// <summary>
        /// An open laptop on the table, hinge towards Blake, screen towards the detective (so Blake sees the back of the
        /// lid and the screen lights her face). Returns the middle of the keyboard (local +z is towards the typist).
        /// </summary>
        private static Transform BuildLaptop(Transform parent, Vector3 position)
        {
            ProjectPaths.EnsureFolder(MaterialFolder);
            var plastic = GetOrCreateUnlit("M_Blake_LaptopShell", new Color(0.46f, 0.47f, 0.5f));
            var dark = GetOrCreateUnlit("M_Blake_LaptopKeys", new Color(0.05f, 0.05f, 0.055f));
            var screen = GetOrCreateEmissive("M_Blake_LaptopScreen2", new Color(0.62f, 0.78f, 0.95f));

            var laptop = Group(parent, "Laptop (DC Moreno)", position, LaptopYaw).transform;
            Box(laptop, "Base", new Vector3(0f, 0.008f, 0.11f), new Vector3(0.32f, 0.016f, 0.22f), plastic, collider: false);
            var keys = Group(laptop, "Keyboard", new Vector3(0f, 0.0175f, 0.125f)).transform;
            Box(keys, "Keys", Vector3.zero, new Vector3(0.28f, 0.002f, 0.13f), dark, collider: false);
            Box(laptop, "Trackpad", new Vector3(0f, 0.0165f, 0.2f), new Vector3(0.09f, 0.001f, 0.05f), plastic, collider: false);

            var lid = Group(laptop, "Lid", new Vector3(0f, 0.016f, 0.003f)).transform;
            lid.localRotation = Quaternion.Euler(-14f, 0f, 0f);   // leaning back, away from the typist
            Box(lid, "Shell", new Vector3(0f, 0.105f, 0f), new Vector3(0.32f, 0.21f, 0.008f), plastic, collider: false);
            Box(lid, "Screen", new Vector3(0f, 0.105f, 0.0045f), new Vector3(0.29f, 0.18f, 0.001f), screen, collider: false);
            // Faint rows of text on the screen so it reads as a page being typed into.
            for (int i = 0; i < 7; i++)
            {
                float width = 0.2f - 0.03f * ((i * 5) % 4);
                Box(lid, $"Line {i + 1}", new Vector3(-0.1f + width * 0.5f - 0.0f, 0.165f - i * 0.022f, 0.0052f), new Vector3(width, 0.006f, 0.0006f),
                    GetOrCreateUnlit("M_Blake_LaptopText", new Color(0.18f, 0.24f, 0.32f)), collider: false);
            }
            // The screen's glow on her face and on the table.
            PointLight(lid, "Screen Glow", new Vector3(0f, 0.12f, 0.18f), new Color(0.7f, 0.85f, 1f), 0.45f, 1.3f, LightShadows.None);
            return keys;
        }

        // ------------------------------------------------------------------ everyone else

        /// <summary>
        /// Gives every person in the open scene who has no <see cref="CharacterActor"/> yet: breathing and weight shift (from the
        /// actor), glances between Blake (the camera) and other points, small hand movements while standing, and gestures
        /// while their own voice lines play. Skips the car scene (those hands are on the wheel), sleepers and photographs.
        /// </summary>
        public static void AnimateEveryone()
        {
            var camera = FindCamera();
            var people = new List<Transform>();
            foreach (var t in AllSceneTransforms())
            {
                if (t.Find("Model") == null || t.GetComponent<CharacterActor>() != null) continue;
                string n = t.name.ToLowerInvariant();
                if (n.Contains("photo") || n.Contains("mum") || n.Contains("sleep") || t.GetComponentInChildren<SleepingBreath>(true) != null) continue;
                if (t.GetComponent<TheWayBack.Chapter01.SteeringWheelGrip>() != null) continue;
                people.Add(t);
            }
            foreach (var person in people)
            {
                person.gameObject.AddComponent<CharacterActor>();
                bool crew = person.name.Contains("(");       // the A&E crew running beside the trolley
                if (camera != null)
                {
                    var glance = person.gameObject.AddComponent<GlanceLayer>();
                    glance.mainTarget = camera.transform;
                    var spots = new List<Transform>();
                    foreach (var side in new[] { -1f, 1f })
                    {
                        var spot = Group(person, side < 0 ? "Glance Left" : "Glance Right", new Vector3(side * 1.6f, 1.5f, 1.2f)).transform;
                        spots.Add(spot);
                    }
                    glance.otherTargets = spots.ToArray();
                    glance.holdSeconds = crew ? new Vector2(1.2f, 2.5f) : new Vector2(1.8f, 4.5f);
                }

                string speaker = SpeakerFor(person.name);
                if (!crew && person.GetComponent<TypingLayer>() == null && person.GetComponent<TalkGestureLayer>() == null)
                {
                    // Hands are never completely still: a small fidget while listening...
                    var idle = person.gameObject.AddComponent<TalkGestureLayer>();
                    idle.when = CueFilter.Always(2f);
                    idle.amplitude = 0.3f;
                    idle.bothHands = false;
                    idle.nodDegrees = new Vector2(0.5f, 0.5f);
                    // ...and proper gestures while they speak.
                    if (speaker != null)
                    {
                        var talk = person.gameObject.AddComponent<TalkGestureLayer>();
                        talk.when = new CueFilter(speaker, "", 0f, 0.3f);
                        talk.amplitude = 0.7f;
                    }
                }
            }
        }

        private static string SpeakerFor(string name)
        {
            string n = name.ToLowerInvariant();
            if (n.Contains("paramedic 2")) return "paramedic2";
            if (n.Contains("paramedic")) return "paramedic";
            if (n.Contains("nurse")) return "nurse";
            if (n.Contains("doctor")) return "doctor";
            if (n.Contains("officer") || n.Contains("police")) return "police";
            if (n.Contains("anchor")) return "anchor";
            if (n.Contains("hale")) return "ds_hale";
            if (n.Contains("moreno")) return "dc_moreno";
            return null;
        }

        // ------------------------------------------------------------------ helpers

        /// <summary>Scales the doctor down evenly (6% smaller, so narrower shoulders too). Never non-uniformly: that skews rotated arm bones.</summary>
        private static void NarrowShoulders(Transform person, float widthScale)
        {
            var model = person.Find("Model");
            if (model == null) return;
            var s = model.localScale;
            model.localScale = s * widthScale;   // uniform: a non-uniform scale above rotated bones skews every arm pose
        }

        /// <summary>Moves a person and turns them to face a point (yaw only).</summary>
        private static void Place(Transform person, Vector3 position, Vector3 facing)
        {
            person.position = position;
            Vector3 d = facing - position;
            d.y = 0f;
            if (d.sqrMagnitude > 1e-4f) person.rotation = Quaternion.LookRotation(d.normalized, Vector3.up);
        }

        private static IEnumerable<Transform> AllSceneTransforms()
        {
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (t.gameObject.scene.IsValid()) yield return t;
        }

        /// <summary>
        /// The person prop named <paramref name="name"/>. Each person has a second node of the same name inside its "Model"
        /// (the FBX armature node); that one must never be moved or given a CharacterActor, so it is skipped.
        /// </summary>
        private static Transform FindScene(string name)
        {
            Transform fallback = null;
            foreach (var t in AllSceneTransforms())
            {
                if (t.name != name) continue;
                if (t.parent != null && t.parent.name == "Model") { fallback = fallback != null ? fallback : t; continue; }
                return t;
            }
            return fallback;
        }

        private static Camera FindCamera()
        {
            foreach (var c in Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (c.gameObject.scene.IsValid() && (c.name == "Cinematic Camera" || c.name.StartsWith("Ward Camera") || c.name.StartsWith("Arrival Camera"))) return c;
            foreach (var c in Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (c.gameObject.scene.IsValid()) return c;
            return null;
        }

        /// <summary>A lit (glowing) flat colour: the laptop screen.</summary>
        private static Material GetOrCreateEmissive(string name, Color color)
        {
            string path = $"{MaterialFolder}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) return material;
            material = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard")) { name = name };
            material.SetColor("_BaseColor", color * 0.4f);
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", color * 2.2f);
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        private static Material GetOrCreateUnlit(string name, Color color)
        {
            string path = $"{MaterialFolder}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) return material;
            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Standard");
            material = new Material(shader) { name = name };
            material.SetColor("_BaseColor", color);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }
    }
}
