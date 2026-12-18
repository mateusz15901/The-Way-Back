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
    /// What makes scene 07 frightening rather than just dark: a colder, harsher grade (post-processing), a few explainable
    /// things that happen once in the house (a board creaks upstairs, a door shuts somewhere while the hall and landing
    /// bulbs die for a moment, something heavy knocks outside), and a car that comes up the track the moment Jack takes the
    /// front door key, sits with its lights on the house and its engine running, and reverses away. Nobody gets out.
    /// Runs after the house is enlarged, so the positions here are layout numbers passed through <see cref="Warp"/>.
    /// </summary>
    public static partial class JackBasementHouseBuilder
    {
        private static void BuildMood()
        {
            var root = Group(_gameplay, "Mood").transform;
            BuildGrade(root);
            BuildCarVisit(root);
            BuildScares(root);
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
            var tone = AddVc<Tonemapping>(profile);
            tone.mode.Override(TonemappingMode.ACES);

            var color = AddVc<ColorAdjustments>(profile);
            color.postExposure.Override(0.5f);
            color.contrast.Override(12f);
            color.saturation.Override(-24f);
            color.colorFilter.Override(new Color(0.9f, 0.95f, 1f));

            var lgg = AddVc<LiftGammaGain>(profile);
            lgg.lift.Override(new Vector4(0.98f, 0.99f, 1.03f, 0f));   // w stays 0: a negative lift crushes a night scene to black
            lgg.gain.Override(new Vector4(1.02f, 1f, 0.97f, 0f));

            var vignette = AddVc<Vignette>(profile);
            vignette.intensity.Override(0.34f);
            vignette.smoothness.Override(0.5f);

            var grain = AddVc<FilmGrain>(profile);
            grain.type.Override(FilmGrainLookup.Medium4);
            grain.intensity.Override(0.35f);
            grain.response.Override(0.75f);

            var bloom = AddVc<Bloom>(profile);
            bloom.threshold.Override(0.9f);
            bloom.intensity.Override(0.6f);
            bloom.scatter.Override(0.7f);

            var ca = AddVc<ChromaticAberration>(profile);
            ca.intensity.Override(0.12f);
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

            var car = Group(visitGo.transform, "Car (lights only)", path[0]).transform;
            var lights = new Light[2];
            for (int s = 0; s < 2; s++)
            {
                var lg = Group(car, s == 0 ? "Headlight L" : "Headlight R", Vector3.zero);
                lg.transform.localPosition = new Vector3(s == 0 ? -0.75f : 0.75f, 0.7f, 2.1f);
                lg.transform.localRotation = Quaternion.Euler(4f, 0f, 0f);
                var l = lg.AddComponent<Light>();
                l.type = LightType.Spot;
                l.color = new Color(1f, 0.95f, 0.85f);
                l.intensity = 9f;
                l.range = 48f;
                l.spotAngle = 55f;
                l.innerSpotAngle = 22f;
                l.shadows = s == 0 ? LightShadows.Soft : LightShadows.None;
                lights[s] = l;

                var lens = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                lens.name = "Lens";
                Object.DestroyImmediate(lens.GetComponent<Collider>());
                lens.transform.SetParent(lg.transform, false);
                lens.transform.localScale = new Vector3(0.22f, 0.12f, 0.06f);
                var r = lens.GetComponent<Renderer>();
                r.sharedMaterial = LensMaterial();
                r.shadowCastingMode = ShadowCastingMode.Off;
            }

            var engine = car.gameObject.AddComponent<AudioSource>();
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

            var oneShots = car.gameObject.AddComponent<AudioSource>();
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

            var key = FindDeep(_upper, "Pickup_FrontDoorKey");
            var pickup = key != null ? key.GetComponent<PickupItem>() : null;
            if (pickup == null) { Debug.LogWarning("[JackHouse] No front door key pickup found; the car will never come."); return; }
            AddListener(pickup, "onInteract", visit.Begin);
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

        // ------------------------------------------------------------------ things that happen once in the house

        private static void BuildScares(Transform parent)
        {
            var hall = FindLamp("Hall Bulb");
            var landing = FindLamp("Landing Bulb");

            // Out of the kitchen into the hall: a board creaks on the landing, right above him.
            Scare(parent, "Scare_HallCreak", new Vector3(5.3f, 1f, 1.4f), new Vector2(1.2f, 1.4f),
                "sfx_floor_creak", Warp(new Vector3(5.2f, UpY + 0.1f, 2.4f)), 0.4f, 0.95f, null, 0f);

            // Through from the utility room into the kitchen: something heavy knocks against the outside of the house.
            Scare(parent, "Scare_KitchenThud", new Vector3(10.6f, 1f, 3.4f), new Vector2(1.2f, 1.2f),
                "sfx_distant_thud", Warp(new Vector3(X1 + 1.5f, 0.8f, 3.2f)), 1.2f, 1f, null, 0f);

            // Into the master bedroom: a door shuts downstairs, and the hall and landing bulbs die for a few seconds.
            Scare(parent, "Scare_MasterDoor", new Vector3(3.5f, UpY + 1f, 1.5f), new Vector2(1.0f, 1.4f),
                "sfx_door_close", Warp(new Vector3(5.2f, 1f, 0.6f)), 0.8f, 1f, new[] { hall, landing }, 2.6f);
        }

        private static void Scare(Transform parent, string name, Vector3 layoutCentre, Vector2 layoutSize, string clip,
            Vector3 soundAt, float delay, float volume, GameObject[] lamps, float lightsOutSeconds)
        {
            Vector3 c = Warp(layoutCentre);
            var box = TriggerBox(parent, name, c, new Vector3(layoutSize.x * Grow, 2f, layoutSize.y * Grow));
            var trigger = box.gameObject.AddComponent<PlayerTriggerVolume>();
            var scare = box.gameObject.AddComponent<HouseScare>();
            var at = Group(box.transform, "Sound From", soundAt).transform;
            at.position = soundAt;
            Set(scare, "delay", delay);
            Set(scare, "clip", Sfx(clip));
            Set(scare, "volume", volume);
            Set(scare, "soundAt", at);
            if (lamps != null)
            {
                var lights = new System.Collections.Generic.List<Light>();
                var glow = new System.Collections.Generic.List<GameObject>();
                foreach (var lamp in lamps)
                {
                    if (lamp == null) continue;
                    lights.AddRange(lamp.GetComponentsInChildren<Light>(true));
                    foreach (var n in new[] { "Bulb", "Filament" })
                    {
                        var t = FindNode(lamp, n);
                        if (t != null) glow.Add(t.gameObject);
                    }
                }
                SetObjects(scare, "lightsOut", lights.ToArray());
                SetObjects(scare, "glowOut", glow.ToArray());
                Set(scare, "lightsOutSeconds", lightsOutSeconds);
            }
            AddListener(trigger, "onPlayerEnter", scare.Play);
        }

        private static GameObject FindLamp(string name)
        {
            var t = FindDeep(_fixtures, name);
            if (t == null) Debug.LogWarning($"[JackHouse] No lamp called '{name}' for the lights-out scare.");
            return t != null ? t.gameObject : null;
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
