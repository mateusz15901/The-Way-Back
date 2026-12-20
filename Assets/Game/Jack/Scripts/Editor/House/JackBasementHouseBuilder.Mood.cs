using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
#if TWB_URP
using UnityEngine.Rendering.Universal;
#endif
using TheWayBack.Core.Triggers;
using TheWayBack.EditorTools;
using TheWayBack.Interaction;
using TheWayOut.Jack.House;
using static TheWayBack.EditorTools.GreyboxKit;
using static TheWayOut.Jack.EditorTools.HouseKit;

namespace TheWayOut.Jack.EditorTools
{
    /// <summary>
    /// What makes scene 07 frightening rather than just dark, all of it grounded (no ghosts): a colder, grainier grade
    /// (post-processing), the petrol generator behind the house that powers it running out of fuel while Jack is upstairs
    /// (the lights surge and die with it and stay off), and a car that comes up the track the moment Jack takes the front
    /// door key, sits with its lights on the house and its engine running, and reverses away. Nobody gets out.
    /// Runs after the house is enlarged, so the positions here are layout numbers passed through <see cref="Warp"/>.
    /// </summary>
    public static partial class JackBasementHouseBuilder
    {
        private static void BuildMood()
        {
            var root = Group(_gameplay, "Mood").transform;
            BuildGrade(root);
            BuildCarVisit(root);
            BuildGenerator(root);
            BuildAtmosphere(root);
        }

        // ------------------------------------------------------------------ grade

        private static void BuildGrade(Transform parent)
        {
            string path = $"{GeneratedFolder}/VP_07_House.asset";
            ProjectPaths.EnsureFolder(GeneratedFolder);
            AssetDatabase.DeleteAsset(path);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);
#if TWB_URP
            // Neutral, not ACES: ACES on top of a night scene this dark sends everything to black.
            var tone = AddVc<Tonemapping>(profile);
            tone.mode.Override(TonemappingMode.Neutral);

            var color = AddVc<ColorAdjustments>(profile);
            color.postExposure.Override(0.35f);
            color.contrast.Override(8f);
            color.saturation.Override(-18f);
            color.colorFilter.Override(new Color(0.95f, 0.97f, 1f));

            var vignette = AddVc<Vignette>(profile);
            vignette.intensity.Override(0.3f);
            vignette.smoothness.Override(0.5f);

            var grain = AddVc<FilmGrain>(profile);
            grain.type.Override(FilmGrainLookup.Medium4);
            grain.intensity.Override(0.3f);
            grain.response.Override(0.75f);

            var bloom = AddVc<Bloom>(profile);
            bloom.threshold.Override(0.9f);
            bloom.intensity.Override(0.6f);
            bloom.scatter.Override(0.7f);

            var ca = AddVc<ChromaticAberration>(profile);
            ca.intensity.Override(0.1f);
#endif
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();

            var go = Group(parent, "Volume (07 grade)", Vector3.zero);
            var volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 5;
            volume.sharedProfile = profile;
        }

        private static T AddVc<T>(VolumeProfile profile) where T : VolumeComponent
        {
            var c = profile.Add<T>(true);
            c.name = typeof(T).Name;
            AssetDatabase.AddObjectToAsset(c, profile);   // must be a sub-asset or it is lost on reload
            return c;
        }

        // ------------------------------------------------------------------ the car

        private static void BuildCarVisit(Transform parent)
        {
            var visitGo = Group(parent, "Car Visit", Vector3.zero);
            var visit = visitGo.AddComponent<CarVisit>();

            // Up the track from deep in the trees to about 14 m short of the front door.
            float zEnd = _houseRect.yMin - 14f;
            var path = new Vector3[6];
            for (int i = 0; i < path.Length; i++)
            {
                float z = Mathf.Lerp(-95f, zEnd, i / (float)(path.Length - 1));
                float x = TrackX(z);
                path[i] = new Vector3(x, Ground(x, z) + 0.05f, z);
            }

            var car = Group(visitGo.transform, "Van", path[0]).transform;
            bool hasVan = BuildVan(car);   // unmarked panel van; falls back to bare lights if the model is missing
            var lights = new Light[2];
            var beams = new System.Collections.Generic.List<Object>();
            for (int s = 0; s < 2; s++)
            {
                var lg = Group(car, s == 0 ? "Headlight L" : "Headlight R", Vector3.zero);
                lg.transform.localPosition = hasVan ? new Vector3(s == 0 ? -VanHeadlight.x : VanHeadlight.x, VanHeadlight.y, VanHeadlight.z) : new Vector3(s == 0 ? -0.75f : 0.75f, 0.7f, 2.1f);
                lg.transform.localRotation = Quaternion.Euler(4f, 0f, 0f);
                var l = lg.AddComponent<Light>();
                l.type = LightType.Spot;
                l.color = new Color(1f, 0.95f, 0.85f);
                l.intensity = 9f;
                l.range = 48f;
                l.spotAngle = 55f;
                l.innerSpotAngle = 22f;
                l.shadows = LightShadows.Soft;   // both lamps cast shadows, so walls block the light
                l.shadowStrength = 1f;
                l.shadowNearPlane = 0.2f;
                lights[s] = l;
                var beam = BuildBeamCone(lg.transform, 30f, 11f);
                beam.gameObject.AddComponent<HeadlightBeam>();   // stops the cone at walls
                beams.Add(beam);

                if (hasVan) continue;   // the van model has its own lamp lenses
                var lens = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                lens.name = "Lens";
                Object.DestroyImmediate(lens.GetComponent<Collider>());
                lens.transform.SetParent(lg.transform, false);
                lens.transform.localScale = new Vector3(0.22f, 0.12f, 0.06f);
                var r = lens.GetComponent<Renderer>();
                r.sharedMaterial = LensMaterial();
                r.shadowCastingMode = ShadowCastingMode.Off;
            }

            // One AudioSource per GameObject: the shared voice mix puts a DuckFilter on each source's object, and a filter can only serve one source.
            var engine = Group(car, "Engine Audio", Vector3.zero).AddComponent<AudioSource>();
            engine.clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Game/Jack/Audio/SFX/07_Car/sfx_car_idle_outside_loop.wav");
            if (engine.clip == null) Debug.LogWarning("[JackHouse] Missing the car idle loop.");
            engine.loop = true;
            engine.playOnAwake = false;
            engine.spatialBlend = 1f;
            engine.rolloffMode = AudioRolloffMode.Linear;
            engine.minDistance = 6f;
            engine.maxDistance = 120f;
            engine.dopplerLevel = 0.3f;

            var heart = visitGo.AddComponent<AudioSource>();
            heart.clip = Sfx("sfx_heartbeat_loop");
            heart.loop = true;
            heart.playOnAwake = false;
            heart.spatialBlend = 0f;

            var oneShots = Group(car, "One-shot Audio", Vector3.zero).AddComponent<AudioSource>();
            oneShots.playOnAwake = false;
            oneShots.spatialBlend = 1f;
            oneShots.minDistance = 6f;
            oneShots.maxDistance = 80f;

            Set(visit, "car", car);
            SetVectors(visit, "path", path);
            Set(visit, "engine", engine);
            Set(visit, "heartbeat", heart);
            Set(visit, "oneShots", oneShots);
            Set(visit, "stopSound", Sfx("sfx_distant_thud"));
            SetObjects(visit, "headlights", lights);
            SetObjects(visit, "beams", beams.ToArray());

            Set(visit, "stays", true);
            Set(visit, "speed", 6.5f);
            Set(visit, "startDelay", 0.8f);
            Set(visit, "stopSound", null);

            // The car comes when Jack steps out of the front door, not before: he sees the lights coming up the track.
            if (_frontDoorOut == null) { Debug.LogWarning("[JackHouse] No front door trigger; the car will never come."); return; }
            AddListener(_frontDoorOut, "onPlayerEnter", visit.Begin);
            BuildEscape(parent, visit);
        }

        // ------------------------------------------------------------------ end of the chapter

        private static void BuildEscape(Transform parent, CarVisit visit)
        {
            var escape = Group(parent, "Chapter Escape (into the trees)", Vector3.zero).AddComponent<ChapterEscape>();
            var rectSo = new SerializedObject(escape);
            rectSo.FindProperty("house").rectValue = _houseRect;
            rectSo.ApplyModifiedPropertiesWithoutUndo();
            var track = new System.Collections.Generic.List<Vector3>();
            for (float z = _houseRect.yMin; z > -110f; z -= 4f) track.Add(new Vector3(TrackX(z), 0f, z));
            SetVectors(escape, "track", track.ToArray());
            Set(escape, "treeline", 11f);
            Set(escape, "trackHalfWidth", 3.5f);
            Set(escape, "segment", _segment);
            Set(escape, "car", visit);

            var door = LoadClip("Assets/Game/Jack/Audio/SFX/07_Car/sfx_car_door_outside.wav");
            var steps1 = LoadClip("Assets/Game/Jack/Audio/SFX/07_Upstairs/sfx_upstairs_steps_01.wav");
            var steps2 = LoadClip("Assets/Game/Jack/Audio/SFX/07_Upstairs/sfx_upstairs_steps_02.wav");
            // What Jack hears from the dark: they get out, go in, and go through the house. Times from the moment the screen is black.
            var cues = new (float at, AudioClip clip, float volume, float pitch)[]
            {
                (2.8f, door, 0.75f, 0.96f),
                (3.5f, door, 0.65f, 1.04f),
                (6.6f, Sfx("sfx_door_creak"), 0.5f, 0.9f),
                (8.2f, steps2, 0.5f, 1f),
                (11.8f, Sfx("sfx_door_close"), 0.45f, 0.92f),
                (13.6f, steps1, 0.42f, 0.97f),
                (16.4f, Sfx("sfx_distant_thud"), 0.55f, 0.95f),
            };
            var so = new SerializedObject(escape);
            var prop = so.FindProperty("cues");
            prop.arraySize = cues.Length;
            for (int i = 0; i < cues.Length; i++)
            {
                var e = prop.GetArrayElementAtIndex(i);
                e.FindPropertyRelative("at").floatValue = cues[i].at;
                e.FindPropertyRelative("clip").objectReferenceValue = cues[i].clip;
                e.FindPropertyRelative("volume").floatValue = cues[i].volume;
                e.FindPropertyRelative("pitch").floatValue = cues[i].pitch;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            Set(escape, "cardAt", 20f);
            AddListener(_frontDoorOut, "onPlayerEnter", escape.Arm);
        }

        private static Material _lens;
        private static Material LensMaterial()
        {
            if (_lens != null) return _lens;
            string path = $"{GeneratedFolder}/M_CarLens.mat";
            _lens = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (_lens != null) return _lens;
            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            _lens = new Material(shader) { color = new Color(1f, 0.97f, 0.9f) };
            if (_lens.HasProperty("_BaseColor")) _lens.SetColor("_BaseColor", new Color(4f, 3.8f, 3.4f));
            AssetDatabase.CreateAsset(_lens, path);
            return _lens;
        }

        // ------------------------------------------------------------------ the generator

        private static void BuildGenerator(Transform parent)
        {
            // Behind the house, off the back wall by the utility room: heard faintly indoors the whole time.
            var at = Warp(new Vector3(9.4f, 0f, Z1 + 2.6f));
            at.y = (_terrain != null ? Ground(at.x, at.z) : 0f) + 0.5f;
            var go = Group(parent, "Generator (behind the house)", at);
            go.transform.position = at;

            var engine = go.AddComponent<AudioSource>();
            engine.clip = LoadClip(GeneratorAudio + "/sfx_generator_running_loop.wav");
            engine.loop = true;
            engine.playOnAwake = true;
            engine.volume = 0.55f;
            engine.spatialBlend = 1f;
            engine.rolloffMode = AudioRolloffMode.Linear;
            engine.minDistance = 4f;
            engine.maxDistance = 40f;

            // Every electric light in and on the house (ceiling bulbs, table lamps, the porch); not the moon.
            var lights = new System.Collections.Generic.List<Light>();
            var bulbs = new System.Collections.Generic.List<Renderer>();
            var glow = new System.Collections.Generic.List<GameObject>();
            foreach (var houseRoot in new[] { _cellar, _ground, _upper, _fixtures, _outside })
            {
                if (houseRoot == null) continue;
                foreach (var l in houseRoot.GetComponentsInChildren<Light>(true))
                    if (l.type != LightType.Directional && !lights.Contains(l)) lights.Add(l);
                foreach (var r in houseRoot.GetComponentsInChildren<Renderer>(true))
                {
                    string n = r.name.ToLowerInvariant();
                    if (n.Contains("filament")) glow.Add(r.gameObject);
                    else if (n.Contains("bulb") && !bulbs.Contains(r)) bulbs.Add(r);
                }
            }

            var failure = go.AddComponent<GeneratorFailure>();
            Set(failure, "engine", engine);
            Set(failure, "diesClip", LoadClip(GeneratorAudio + "/sfx_generator_dies.wav"));
            Set(failure, "bulbOff", BulbOffMaterial());
            SetObjects(failure, "lights", lights.ToArray());
            SetObjects(failure, "bulbs", bulbs.ToArray());
            SetObjects(failure, "glow", glow.ToArray());

            // It runs dry while Jack is upstairs, as he goes into the master bedroom (where the front door key is).
            var box = TriggerBox(parent, "Trigger_GeneratorDies", Warp(new Vector3(3.5f, UpY + 1f, 1.5f)), new Vector3(1.0f * Grow, 2f, 1.4f * Grow));
            var trigger = box.gameObject.AddComponent<PlayerTriggerVolume>();
            AddListener(trigger, "onPlayerEnter", failure.Fail);
        }

        private const string GeneratorAudio = "Assets/Game/Jack/Audio/SFX/07_Generator";

        private static Material BulbOffMaterial()
        {
            string path = $"{GeneratedFolder}/M_BulbOff.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m != null) return m;
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            m = new Material(shader) { color = new Color(0.82f, 0.82f, 0.8f) };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", new Color(0.82f, 0.82f, 0.8f, 1f));
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.85f);
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        // ------------------------------------------------------------------ helpers

        private static Transform FindDeep(Transform root, string name)
        {
            if (root == null) return null;
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t;
            return null;
        }

        private static void SetObjects(Object target, string field, Object[] values)
        {
            var so = new SerializedObject(target);
            var prop = so.FindProperty(field);
            if (prop == null) { Debug.LogError($"[JackHouse] {target.GetType().Name} has no field '{field}'."); return; }
            prop.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) prop.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetVectors(Object target, string field, Vector3[] values)
        {
            var so = new SerializedObject(target);
            var prop = so.FindProperty(field);
            if (prop == null) { Debug.LogError($"[JackHouse] {target.GetType().Name} has no field '{field}'."); return; }
            prop.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) prop.GetArrayElementAtIndex(i).vector3Value = values[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
