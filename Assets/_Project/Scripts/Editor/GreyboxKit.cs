using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace TheWayBack.EditorTools
{
    /// <summary>
    /// Helpers for building greybox geometry, lights, people and UI from code.
    /// Everything built here is placeholder: real models replace the primitives, but the GameObject
    /// names, hierarchy and components stay as the template for the art pass.
    /// </summary>
    public static class GreyboxKit
    {
        // ------------------------------------------------------------------ geometry

        public static GameObject Group(Transform parent, string name, Vector3 localPosition = default, float yaw = 0f)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            return go;
        }

        public static GameObject Box(Transform parent, string name, Vector3 localPosition, Vector3 size, Material material,
            Vector3 euler = default, bool collider = true) =>
            Primitive(PrimitiveType.Cube, parent, name, localPosition, size, material, euler, collider);

        public static GameObject Primitive(PrimitiveType type, Transform parent, string name, Vector3 localPosition,
            Vector3 scale, Material material, Vector3 euler = default, bool collider = true)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localRotation = Quaternion.Euler(euler);
            go.transform.localScale = scale;
            if (material != null) go.GetComponent<Renderer>().sharedMaterial = material;
            if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        /// <summary>A room shell: floor, ceiling and four walls (inner size), with an optional door gap in one wall.</summary>
        public static GameObject Room(Transform parent, string name, Vector3 center, Vector3 innerSize, Material floor,
            Material walls, Material ceiling, float wallThickness = 0.15f, string doorWall = null, float doorOffset = 0f,
            float doorWidth = 1f, float doorHeight = 2.1f, string omitWall = null)
        {
            var root = Group(parent, name, center);
            var t = root.transform;
            float w = innerSize.x, h = innerSize.y, d = innerSize.z, k = wallThickness;

            Box(t, "Floor", new Vector3(0f, -k / 2f, 0f), new Vector3(w + 2 * k, k, d + 2 * k), floor);
            Box(t, "Ceiling", new Vector3(0f, h + k / 2f, 0f), new Vector3(w + 2 * k, k, d + 2 * k), ceiling);

            if (omitWall != "north") WallWithOptionalDoor(t, "Wall_North", new Vector3(0f, h / 2f, d / 2f + k / 2f), new Vector3(w + 2 * k, h, k), walls, doorWall == "north", doorOffset, doorWidth, doorHeight, alongX: true);
            if (omitWall != "south") WallWithOptionalDoor(t, "Wall_South", new Vector3(0f, h / 2f, -d / 2f - k / 2f), new Vector3(w + 2 * k, h, k), walls, doorWall == "south", doorOffset, doorWidth, doorHeight, alongX: true);
            if (omitWall != "east") WallWithOptionalDoor(t, "Wall_East", new Vector3(w / 2f + k / 2f, h / 2f, 0f), new Vector3(k, h, d), walls, doorWall == "east", doorOffset, doorWidth, doorHeight, alongX: false);
            if (omitWall != "west") WallWithOptionalDoor(t, "Wall_West", new Vector3(-w / 2f - k / 2f, h / 2f, 0f), new Vector3(k, h, d), walls, doorWall == "west", doorOffset, doorWidth, doorHeight, alongX: false);
            return root;
        }

        private static void WallWithOptionalDoor(Transform parent, string name, Vector3 center, Vector3 size, Material mat,
            bool hasDoor, float offset, float doorWidth, float doorHeight, bool alongX)
        {
            if (!hasDoor)
            {
                Box(parent, name, center, size, mat);
                return;
            }

            float length = alongX ? size.x : size.z;
            float height = size.y;
            float thickness = alongX ? size.z : size.x;
            float leftLen = length / 2f + offset - doorWidth / 2f;
            float rightLen = length / 2f - offset - doorWidth / 2f;
            Vector3 axis = alongX ? Vector3.right : Vector3.forward;

            var group = Group(parent, name, center).transform;
            Vector3 SizeFor(float len, float hgt) => alongX ? new Vector3(len, hgt, thickness) : new Vector3(thickness, hgt, len);

            Box(group, "Left", axis * (-length / 2f + leftLen / 2f), SizeFor(leftLen, height), mat);
            Box(group, "Right", axis * (length / 2f - rightLen / 2f), SizeFor(rightLen, height), mat);
            float lintel = height - doorHeight;
            Box(group, "Lintel", axis * offset + Vector3.up * (height / 2f - lintel / 2f), SizeFor(doorWidth, lintel), mat);
        }

        /// <summary>
        /// Placeholder human: capsule body, head sphere at ~1.65 m. The "Head" child is where voices come from
        /// and where the real character's head bone will be.
        /// </summary>
        public static GameObject MakePerson(Transform parent, string name, Vector3 localPosition, float yaw, Material clothing,
            Material skin, bool seated = false)
        {
            var root = Group(parent, name, localPosition, yaw);
            float bodyHeight = seated ? 0.95f : 1.45f;
            float bodyBase = seated ? 0.35f : 0f;
            Primitive(PrimitiveType.Capsule, root.transform, "Body", new Vector3(0f, bodyBase + bodyHeight / 2f, 0f),
                new Vector3(0.45f, bodyHeight / 2f, 0.3f), clothing);
            var head = Primitive(PrimitiveType.Sphere, root.transform, "Head",
                new Vector3(0f, bodyBase + bodyHeight + 0.13f, 0f), new Vector3(0.21f, 0.25f, 0.23f), skin, collider: false);
            head.name = "Head";
            return root;
        }

        public static Light PointLight(Transform parent, string name, Vector3 localPosition, Color color, float intensity,
            float range, LightShadows shadows = LightShadows.Soft)
        {
            var go = Group(parent, name, localPosition);
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = color;
            light.intensity = intensity;
            light.range = range;
            light.shadows = shadows;
            return light;
        }

        public static Light SpotLight(Transform parent, string name, Vector3 localPosition, Vector3 euler, Color color,
            float intensity, float range, float angle, LightShadows shadows = LightShadows.Soft)
        {
            var go = Group(parent, name, localPosition);
            go.transform.localRotation = Quaternion.Euler(euler);
            var light = go.AddComponent<Light>();
            light.type = LightType.Spot;
            light.color = color;
            light.intensity = intensity;
            light.range = range;
            light.spotAngle = angle;
            light.innerSpotAngle = angle * 0.6f;
            light.shadows = shadows;
            return light;
        }

        public static AudioSource LoopingSource(Transform parent, string name, Vector3 localPosition, AudioClip clip,
            float volume, float spatialBlend, float maxDistance = 20f)
        {
            var go = Group(parent, name, localPosition);
            var source = go.AddComponent<AudioSource>();
            source.clip = clip;
            source.loop = true;
            source.playOnAwake = true;
            source.volume = volume;
            source.spatialBlend = spatialBlend;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.maxDistance = maxDistance;
            return source;
        }

        // ------------------------------------------------------------------ UI

        private static Font _font;

        public static Font UIFont => _font != null ? _font : (_font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));

        public static Canvas UICanvas(Transform parent, string name, int sortingOrder)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            return canvas;
        }

        public static RectTransform UIRect(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax,
            Vector2 offsetMin = default, Vector2 offsetMax = default, Vector2? pivot = null)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = pivot ?? new Vector2(0.5f, 0.5f);
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;
            return rect;
        }

        public static RectTransform UIStretch(Transform parent, string name) => UIRect(parent, name, Vector2.zero, Vector2.one);

        public static Image UIImage(RectTransform rect, Color color)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        public static Text UIText(RectTransform rect, string content, int size, TextAnchor alignment, Color color,
            FontStyle style = FontStyle.Normal, bool shadow = true)
        {
            var text = rect.gameObject.AddComponent<Text>();
            text.font = UIFont;
            text.text = content;
            text.fontSize = size;
            text.alignment = alignment;
            text.color = color;
            text.fontStyle = style;
            text.supportRichText = true;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            if (shadow)
            {
                var s = rect.gameObject.AddComponent<Shadow>();
                s.effectColor = new Color(0f, 0f, 0f, 0.85f);
                s.effectDistance = new Vector2(2f, -2f);
            }
            return text;
        }

        public static Button UIButton(Transform parent, string name, string label, Vector2 anchoredPosition, Vector2 size)
        {
            var rect = UIRect(parent, name, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            rect.sizeDelta = size;
            rect.anchoredPosition = anchoredPosition;
            var image = UIImage(rect, Color.white);
            image.raycastTarget = true;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            var colors = button.colors; // tint multiplies the white image
            colors.normalColor = new Color(1f, 1f, 1f, 0.04f);
            colors.highlightedColor = new Color(1f, 1f, 1f, 0.16f);
            colors.selectedColor = new Color(1f, 1f, 1f, 0.16f);
            colors.pressedColor = new Color(1f, 1f, 1f, 0.25f);
            colors.disabledColor = new Color(1f, 1f, 1f, 0.01f);
            button.colors = colors;
            UIText(UIStretch(rect, "Label"), label, 30, TextAnchor.MiddleCenter, new Color(0.85f, 0.85f, 0.82f));
            return button;
        }

        // ------------------------------------------------------------------ serialization helpers

        /// <summary>Assigns a serialized (possibly private) field by name.</summary>
        public static void Set(Object target, string field, object value)
        {
            var so = new SerializedObject(target);
            var prop = so.FindProperty(field);
            if (prop == null)
            {
                Debug.LogError($"[Setup] {target.GetType().Name} has no serialized field '{field}'.");
                return;
            }

            switch (value)
            {
                case Object o: prop.objectReferenceValue = o; break;
                case null: prop.objectReferenceValue = null; break;
                case bool b: prop.boolValue = b; break;
                case int i when prop.propertyType == SerializedPropertyType.Enum: prop.enumValueIndex = i; break;
                case int i: prop.intValue = i; break;
                case float f: prop.floatValue = f; break;
                case string s: prop.stringValue = s; break;
                case Color c: prop.colorValue = c; break;
                case Vector2 v2: prop.vector2Value = v2; break;
                case Vector3 v3: prop.vector3Value = v3; break;
                case Object[] array:
                    prop.arraySize = array.Length;
                    for (int n = 0; n < array.Length; n++) prop.GetArrayElementAtIndex(n).objectReferenceValue = array[n];
                    break;
                default:
                    Debug.LogError($"[Setup] Unsupported value type {value.GetType()} for '{field}'.");
                    return;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Adds a persistent (saved-in-scene) listener to a serialized UnityEvent field.</summary>
        public static void AddListener(Object owner, string eventField, UnityAction action)
        {
            var field = FindField(owner.GetType(), eventField);
            if (field?.GetValue(owner) is UnityEvent unityEvent)
            {
                UnityEditor.Events.UnityEventTools.AddPersistentListener(unityEvent, action);
                EditorUtility.SetDirty(owner);
            }
            else
            {
                Debug.LogError($"[Setup] {owner.GetType().Name}.{eventField} is not a UnityEvent.");
            }
        }

        private static FieldInfo FindField(Type type, string name)
        {
            for (var t = type; t != null; t = t.BaseType)
            {
                var f = t.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (f != null) return f;
            }
            return null;
        }
    }
}
