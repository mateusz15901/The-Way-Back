using System;
using System.Collections.Generic;
using UnityEngine;

namespace TheWayOut.Jack.Survival
{
    /// <summary>
    /// Small white icons and the bar ring, drawn into textures at runtime from simple shapes, so the HUD and the backpack
    /// need no art files. Tint them with the UI colour. Replace with painted icons later by changing <see cref="Get"/>.
    /// </summary>
    public static class SurvivalIcons
    {
        private static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();

        /// <summary>Icon by name: heart, drop, food, bottle, tin, key, torch, generic, ring.</summary>
        public static Sprite Get(string name)
        {
            if (Cache.TryGetValue(name, out var sprite) && sprite != null) return sprite;
            switch (name)
            {
                case "ring": sprite = Make(160, Ring); break;
                case "heart": sprite = Make(96, Heart); break;
                case "drop": sprite = Make(96, Drop); break;
                case "food": sprite = Make(96, Bowl); break;
                case "bottle": sprite = Make(128, Bottle); break;
                case "tin": sprite = Make(128, Tin); break;
                case "key": sprite = Make(128, Key); break;
                case "torch": sprite = Make(128, Torch); break;
                default: sprite = Make(128, Box); break;
            }
            Cache[name] = sprite;
            return sprite;
        }

        // Coverage functions take x,y in -1..1 (y up) and return 0..1.

        private static float Ring(float x, float y)
        {
            float d = Mathf.Sqrt(x * x + y * y);
            return Mathf.Clamp01(Mathf.Min(d - 0.80f, 0.98f - d) * 60f + 0.5f);
        }

        private static float Heart(float x, float y)
        {
            x *= 1.4f; y = y * 1.4f + 0.12f;
            float a = x * x + y * y - 1f;
            return a * a * a - x * x * y * y * y <= 0f ? 1f : 0f;
        }

        private static float Drop(float x, float y)
        {
            y = -y; // draw with the tip at the top
            const float cy = 0.28f, r = 0.52f;
            if (y >= cy - 0.0f)
                return x * x + (y - cy) * (y - cy) <= r * r ? 1f : 0f;
            float t = (y + 0.88f) / (cy + 0.88f);
            if (t < 0f) return 0f;
            float w = r * Mathf.Pow(t, 1.35f);
            return Mathf.Abs(x) <= w ? 1f : 0f;
        }

        private static float Bowl(float x, float y)
        {
            // A bowl of food with two curls of steam.
            if (y < -0.05f && y > -0.62f && x * x / 0.64f + (y + 0.05f) * (y + 0.05f) / 0.33f <= 1f) return 1f;
            if (y <= -0.62f && y >= -0.74f && Mathf.Abs(x) < 0.32f) return 1f;
            for (int i = -1; i <= 1; i += 2)
            {
                float cx = i * 0.28f;
                float wave = cx + Mathf.Sin(y * 7f + i) * 0.06f;
                if (y > 0.1f && y < 0.7f && Mathf.Abs(x - wave) < 0.05f) return 1f;
            }
            return 0f;
        }

        private static float Bottle(float x, float y)
        {
            if (y > 0.74f && y < 0.9f && Mathf.Abs(x) < 0.15f) return 1f;           // cap
            if (y > 0.5f && y <= 0.74f && Mathf.Abs(x) < 0.12f) return 1f;                  // neck
            float shoulder = Mathf.Clamp01((0.5f - y) / 0.12f);
            float halfW = Mathf.Lerp(0.12f, 0.32f, shoulder);
            if (y <= 0.5f && y > -0.88f && Mathf.Abs(x) < halfW)
            {
                if (y > -0.2f && y < 0.15f && Mathf.Abs(x) < halfW - 0.08f) return 0.35f;   // label band reads as a lighter gap
                return 1f;
            }
            return 0f;
        }

        private static float Tin(float x, float y)
        {
            if (Mathf.Abs(x) > 0.5f || y < -0.55f || y > 0.55f) return 0f;
            if (Mathf.Abs(y - 0.4f) < 0.04f || Mathf.Abs(y + 0.4f) < 0.04f) return 0.3f; // rims
            return 1f;
        }

        private static float Key(float x, float y)
        {
            float dx = x + 0.45f;
            float d = Mathf.Sqrt(dx * dx + y * y);
            if (d < 0.3f && d > 0.14f) return 1f;                               // bow
            if (x > -0.2f && x < 0.8f && Mathf.Abs(y) < 0.07f) return 1f;       // shaft
            if (x > 0.5f && x < 0.8f && y < 0f && y > -0.3f && Mathf.Abs(x - 0.52f) < 0.07f) return 1f;
            if (x > 0.66f && x < 0.8f && y < 0f && y > -0.22f) return 1f;
            return 0f;
        }

        private static float Torch(float x, float y)
        {
            // Pointing up-right at 45 degrees.
            float u = (x + y) * 0.7071f;   // along the torch
            float v = (x - y) * 0.7071f;   // across
            if (u > -0.7f && u < 0.2f && Mathf.Abs(v) < 0.14f) return 1f;      // handle
            if (u >= 0.2f && u < 0.75f && Mathf.Abs(v) < 0.14f + (u - 0.2f) * 0.35f) return 1f; // head
            if (u >= 0.75f && u < 0.82f && Mathf.Abs(v) < 0.34f) return 1f;    // lens rim
            return 0f;
        }

        private static float Box(float x, float y) =>
            Mathf.Abs(x) < 0.5f && Mathf.Abs(y) < 0.5f ? (Mathf.Abs(x) < 0.04f ? 0.5f : 1f) : 0f;

        private static Sprite Make(int size, Func<float, float, float> coverage)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true) { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[size * size];
            const int ss = 3;   // 3x3 samples per pixel for smooth edges
            for (int j = 0; j < size; j++)
            for (int i = 0; i < size; i++)
            {
                float sum = 0f;
                for (int sy = 0; sy < ss; sy++)
                for (int sx = 0; sx < ss; sx++)
                {
                    float x = ((i + (sx + 0.5f) / ss) / size) * 2f - 1f;
                    float y = ((j + (sy + 0.5f) / ss) / size) * 2f - 1f;
                    sum += coverage(x, y);
                }
                px[j * size + i] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(sum / (ss * ss) * 255f));
            }
            tex.SetPixels32(px);
            tex.Apply(true, true);
            var sprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            sprite.hideFlags = HideFlags.HideAndDontSave;
            return sprite;
        }
    }
}
