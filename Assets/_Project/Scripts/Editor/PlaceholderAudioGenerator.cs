using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace TheWayBack.EditorTools
{
    /// <summary>
    /// Synthesises placeholder sound effects and ambience loops as .wav files, so every system has something
    /// audible before real recordings/library sounds arrive. Deterministic (fixed seeds), so regenerating
    /// produces identical files. Replace any file in place (same name) and references keep working.
    /// </summary>
    public static class PlaceholderAudioGenerator
    {
        public const string Folder = ProjectPaths.Root + "/Audio/Placeholder";
        private const int Rate = 44100;

        public static void GenerateAll(bool overwrite)
        {
            ProjectPaths.EnsureFolder(Folder);

            Make("amb_rain_loop", 12f, overwrite, Rain, loopFade: 1.5f);
            Make("amb_wind_loop", 12f, overwrite, Wind, loopFade: 2f);
            Make("amb_car_interior_loop", 8f, overwrite, CarInterior, loopFade: 1f);
            Make("amb_engine_loop", 6f, overwrite, Engine, loopFade: 0.5f);
            Make("amb_siren_distant_loop", 8f, overwrite, SirenDistant, loopFade: 0.8f);
            Make("amb_hospital_roomtone_loop", 10f, overwrite, HospitalRoomTone, loopFade: 1f);
            Make("amb_house_night_loop", 12f, overwrite, HouseNight, loopFade: 2f);
            Make("amb_newsroom_loop", 6f, overwrite, NewsroomBed, loopFade: 0.5f);

            Make("sfx_car_crash", 3.5f, overwrite, CarCrash);
            Make("sfx_tyre_skid", 3.0f, overwrite, TyreSkid);
            Make("sfx_heartbeat_loop", 2f, overwrite, Heartbeat);
            Make("sfx_monitor_beep", 0.18f, overwrite, MonitorBeep);
            Make("amb_monitor_loop", 1f, overwrite, MonitorLoop); // one beep per second, ~60 bpm
            Make("sfx_tinnitus", 5f, overwrite, Tinnitus);
            Make("sfx_news_sting", 3f, overwrite, NewsSting);
            Make("sfx_door_creak", 1.6f, overwrite, DoorCreak);
            Make("sfx_door_close", 0.8f, overwrite, DoorClose);
            Make("sfx_door_locked", 0.45f, overwrite, DoorLocked);
            Make("sfx_distant_thud", 1.4f, overwrite, DistantThud);
            Make("sfx_floor_creak", 1.2f, overwrite, FloorCreak);
            Make("sfx_flashlight_click", 0.12f, overwrite, Click);
            Make("sfx_pickup", 0.4f, overwrite, Pickup);

            for (int i = 1; i <= 4; i++)
            {
                int seed = i;
                Make($"fs_concrete_{i:00}", 0.35f, overwrite, d => Footstep(d, seed, 0.18f, 0.035f));
                Make($"fs_wood_{i:00}", 0.4f, overwrite, d => Footstep(d, seed + 10, 0.08f, 0.06f, woodBody: true));
                Make($"fs_lino_{i:00}", 0.3f, overwrite, d => Footstep(d, seed + 20, 0.3f, 0.025f));
            }

            AssetDatabase.Refresh();
        }

        public static AudioClip Load(string name) =>
            AssetDatabase.LoadAssetAtPath<AudioClip>($"{Folder}/{name}.wav");

        // ------------------------------------------------------------------ file output

        /// <param name="loopFade">When > 0 the sound is made seamlessly loopable with this crossfade length.</param>
        private static void Make(string name, float seconds, bool overwrite, Action<float[]> synth, float loopFade = 0f)
        {
            string path = $"{Folder}/{name}.wav";
            if (!overwrite && File.Exists(path)) return;
            var data = new float[Mathf.CeilToInt((seconds + loopFade) * Rate)];
            synth(data);
            if (loopFade > 0f) data = MakeLoop(data, loopFade);
            Normalize(data, 0.89f);
            WriteWav(path, data);
        }

        private static void WriteWav(string path, float[] samples)
        {
            using var stream = new FileStream(path, FileMode.Create);
            using var writer = new BinaryWriter(stream);
            int byteCount = samples.Length * 2;
            writer.Write(new[] { 'R', 'I', 'F', 'F' });
            writer.Write(36 + byteCount);
            writer.Write(new[] { 'W', 'A', 'V', 'E', 'f', 'm', 't', ' ' });
            writer.Write(16);
            writer.Write((short)1);      // PCM
            writer.Write((short)1);      // mono
            writer.Write(Rate);
            writer.Write(Rate * 2);      // byte rate
            writer.Write((short)2);      // block align
            writer.Write((short)16);     // bits per sample
            writer.Write(new[] { 'd', 'a', 't', 'a' });
            writer.Write(byteCount);
            foreach (float s in samples)
                writer.Write((short)Mathf.Clamp(Mathf.RoundToInt(s * 32767f), -32768, 32767));
        }

        // ------------------------------------------------------------------ DSP helpers

        private static void Normalize(float[] d, float peak)
        {
            float max = 0f;
            foreach (float s in d) max = Mathf.Max(max, Mathf.Abs(s));
            if (max < 1e-6f) return;
            float k = peak / max;
            for (int i = 0; i < d.Length; i++) d[i] *= k;
        }

        /// <summary>
        /// Returns a seamlessly looping copy: the last fadeSeconds are crossfaded into the start and then dropped,
        /// so the end of the loop flows directly into its beginning.
        /// </summary>
        private static float[] MakeLoop(float[] d, float fadeSeconds)
        {
            int fade = Mathf.Min((int)(fadeSeconds * Rate), d.Length / 3);
            int n = d.Length - fade;
            var result = new float[n];
            Array.Copy(d, result, n);
            for (int i = 0; i < fade; i++)
            {
                float k = (float)i / fade;
                result[i] = d[n + i] * (1f - k) + d[i] * k;
            }
            return result;
        }

        private static float OnePoleCoefficient(float cutoffHz) => 1f - Mathf.Exp(-2f * Mathf.PI * cutoffHz / Rate);

        private static void LowPass(float[] d, float cutoffHz)
        {
            float a = OnePoleCoefficient(cutoffHz), y = 0f;
            for (int i = 0; i < d.Length; i++) { y += a * (d[i] - y); d[i] = y; }
        }

        private static void HighPass(float[] d, float cutoffHz)
        {
            float a = OnePoleCoefficient(cutoffHz), low = 0f;
            for (int i = 0; i < d.Length; i++) { low += a * (d[i] - low); d[i] -= low; }
        }

        private static float[] WhiteNoise(int length, int seed)
        {
            var rng = new System.Random(seed);
            var d = new float[length];
            for (int i = 0; i < length; i++) d[i] = (float)(rng.NextDouble() * 2.0 - 1.0);
            return d;
        }

        private static float[] BrownNoise(int length, int seed)
        {
            var white = WhiteNoise(length, seed);
            float y = 0f;
            for (int i = 0; i < length; i++)
            {
                y = (y + white[i] * 0.02f) * 0.998f;
                white[i] = y;
            }
            return white;
        }

        private static void Mix(float[] target, float[] source, float gain, int offset = 0)
        {
            for (int i = 0; i < source.Length && i + offset < target.Length; i++)
                if (i + offset >= 0) target[i + offset] += source[i] * gain;
        }

        private static float Env(float t, float attack, float decay) =>
            t < 0f ? 0f : t < attack ? t / attack : Mathf.Exp(-(t - attack) / decay);

        /// <summary>Very cheap "room": a few feedback delays, enough to stop synth sounds feeling dry.</summary>
        private static void Room(float[] d, float wet, float size)
        {
            int[] delays = { (int)(0.029f * size * Rate), (int)(0.037f * size * Rate), (int)(0.043f * size * Rate), (int)(0.053f * size * Rate) };
            var output = (float[])d.Clone();
            foreach (int delay in delays)
            {
                var line = new float[d.Length];
                for (int i = delay; i < d.Length; i++) line[i] = d[i - delay] + line[i - delay] * 0.6f;
                LowPass(line, 3500f);
                Mix(output, line, wet / delays.Length);
            }
            Array.Copy(output, d, d.Length);
        }

        // ------------------------------------------------------------------ ambience

        private static void Rain(float[] d)
        {
            var hiss = WhiteNoise(d.Length, 11);
            LowPass(hiss, 6000f);
            HighPass(hiss, 400f);
            Mix(d, hiss, 0.35f);

            var body = BrownNoise(d.Length, 12);
            Mix(d, body, 1.2f);

            // Individual drops hitting glass and metal.
            var rng = new System.Random(13);
            for (int n = 0; n < d.Length / 900; n++)
            {
                int start = rng.Next(d.Length);
                float freq = 1800f + (float)rng.NextDouble() * 3500f;
                float amp = 0.05f + (float)rng.NextDouble() * 0.12f;
                for (int i = 0; i < 900 && start + i < d.Length; i++)
                {
                    float t = i / (float)Rate;
                    d[start + i] += Mathf.Sin(2f * Mathf.PI * freq * t) * amp * Mathf.Exp(-t / 0.004f);
                }
            }
        }

        private static void Wind(float[] d)
        {
            var noise = BrownNoise(d.Length, 21);
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                float gust = 0.55f + 0.45f * Mathf.Sin(2f * Mathf.PI * t / 6f) * Mathf.Sin(2f * Mathf.PI * t / 2.4f + 1f);
                d[i] = noise[i] * gust;
            }
            LowPass(d, 900f);
        }

        private static void CarInterior(float[] d)
        {
            // Engine: low harmonic hum (frequencies chosen to complete whole cycles in 8s for a clean loop).
            float f0 = 33.75f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                float s = 0f;
                for (int h = 1; h <= 6; h++) s += Mathf.Sin(2f * Mathf.PI * f0 * h * t + h) / (h * 1.3f);
                d[i] = s * 0.25f;
            }
            var road = BrownNoise(d.Length, 31);
            LowPass(road, 400f);
            Mix(d, road, 3f);
            var tyre = WhiteNoise(d.Length, 32);
            LowPass(tyre, 1500f);
            HighPass(tyre, 300f);
            Mix(d, tyre, 0.05f);
        }

        /// <summary>
        /// Four-cylinder petrol engine at a steady cruise (~2200 rpm, 73 Hz firing): harmonic body, a pulse per
        /// firing, and a little combustion rasp. Played on its own source so EngineSound can bend its pitch with speed.
        /// </summary>
        private static void Engine(float[] d)
        {
            const float firing = 220f / 3f; // whole cycles in 6 s
            var rasp = WhiteNoise(d.Length, 42);
            LowPass(rasp, 2200f);
            HighPass(rasp, 250f);
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                float phase = firing * t;
                float s = 0f;
                s += Mathf.Sin(2f * Mathf.PI * phase * 0.5f) * 0.45f;            // crank rotation
                s += Mathf.Sin(2f * Mathf.PI * phase) * 0.9f;                    // firing
                s += Mathf.Sin(2f * Mathf.PI * phase * 2f + 0.7f) * 0.45f;
                s += Mathf.Sin(2f * Mathf.PI * phase * 3f + 1.9f) * 0.22f;
                s += Mathf.Sin(2f * Mathf.PI * phase * 4f + 0.3f) * 0.12f;
                float pulse = Mathf.Pow(0.5f + 0.5f * Mathf.Cos(2f * Mathf.PI * phase), 6f); // each cylinder firing
                d[i] = s * (0.6f + 0.4f * pulse) + rasp[i] * 0.35f * pulse;
            }
            LowPass(d, 1400f);
            // Cabin muffling and a bit of body resonance.
            var hum = BrownNoise(d.Length, 43);
            LowPass(hum, 120f);
            Mix(d, hum, 1.5f);
        }

        /// <summary>
        /// Losing grip on a wet road, timed to the 2.8 s slide in 01_TheDrive: water spray hiss from the start, tyre
        /// squeal in bursts as the back swings each way, then gravel and undergrowth as it leaves the road.
        /// </summary>
        private static void TyreSkid(float[] d)
        {
            var spray = WhiteNoise(d.Length, 51);
            HighPass(spray, 1200f);
            LowPass(spray, 7000f);
            var gravel = WhiteNoise(d.Length, 52);
            LowPass(gravel, 900f);
            var rng = new System.Random(53);
            float phase = 0f, wobble = 0f, grain = 0f;
            (float start, float end, float pitch)[] squeals = { (0.25f, 0.95f, 1050f), (1.15f, 1.75f, 880f), (1.9f, 2.45f, 980f) };
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                float sprayEnv = Mathf.Clamp01(t / 0.25f) * (t < 2.35f ? 1f : Mathf.Clamp01((2.7f - t) / 0.35f));
                float s = spray[i] * 0.22f * sprayEnv;

                foreach (var (start, end, pitch) in squeals)
                {
                    if (t < start || t > end) continue;
                    float u = (t - start) / (end - start);
                    float env = Mathf.Sin(Mathf.PI * u);
                    env *= env;
                    wobble += ((float)rng.NextDouble() - 0.5f) * 0.02f;
                    wobble *= 0.999f;
                    float freq = pitch * (1f + 0.06f * Mathf.Sin(2f * Mathf.PI * 3.1f * t) + wobble) * (1f - 0.12f * u);
                    phase += freq / Rate;
                    // Stick-slip: the rubber grabs and lets go dozens of times a second.
                    float chatter = 0.55f + 0.45f * Mathf.Sin(2f * Mathf.PI * 47f * t + Mathf.Sin(2f * Mathf.PI * 7f * t) * 3f);
                    float tone = Mathf.Sin(2f * Mathf.PI * phase) + 0.45f * Mathf.Sin(4f * Mathf.PI * phase + 0.5f) + 0.2f * Mathf.Sin(6f * Mathf.PI * phase);
                    s += tone * env * chatter * 0.5f;
                }

                // Off the tarmac: gravel spits, then grass and branches dragging.
                if (t > 2.2f)
                {
                    grain = (float)rng.NextDouble() < 0.004f ? 1f : grain * 0.995f;
                    float off = Mathf.Clamp01((t - 2.2f) / 0.15f);
                    s += gravel[i] * off * (0.35f + 0.6f * grain);
                }
                d[i] = s;
            }
            Room(d, 0.25f, 0.6f);
        }

        private static void SirenDistant(float[] d)
        {
            float phase = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                // "Wail": slow sweep up and down, 4 seconds per cycle (two cycles in the loop).
                float sweep = 0.5f - 0.5f * Mathf.Cos(2f * Mathf.PI * t / 4f);
                float freq = 650f + 700f * sweep;
                phase += 2f * Mathf.PI * freq / Rate;
                d[i] = Mathf.Sin(phase) * 0.6f + Mathf.Sin(phase * 2f) * 0.2f;
            }
            LowPass(d, 1800f);
            Room(d, 0.9f, 3f);
            var air = BrownNoise(d.Length, 41);
            Mix(d, air, 0.8f);
        }

        private static void HospitalRoomTone(float[] d)
        {
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                // Fluorescent hum (mains 50 Hz and harmonics) and ventilation.
                d[i] = Mathf.Sin(2f * Mathf.PI * 100f * t) * 0.05f + Mathf.Sin(2f * Mathf.PI * 150f * t) * 0.02f
                       + Mathf.Sin(2f * Mathf.PI * 50f * t) * 0.03f;
            }
            var hvac = BrownNoise(d.Length, 51);
            LowPass(hvac, 700f);
            Mix(d, hvac, 1.5f);
        }

        private static void HouseNight(float[] d)
        {
            var air = BrownNoise(d.Length, 61);
            LowPass(air, 300f);
            Mix(d, air, 1f);
            // Wind against the outside walls, very low.
            var wind = BrownNoise(d.Length, 62);
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                d[i] += wind[i] * (0.3f + 0.3f * Mathf.Sin(2f * Mathf.PI * t / 12f));
            }
            LowPass(d, 600f);
        }

        private static void NewsroomBed(float[] d)
        {
            // Quiet, tense pulse under the anchor (a placeholder for a licensed news bed).
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                float beat = Mathf.Repeat(t, 0.75f);
                d[i] = Mathf.Sin(2f * Mathf.PI * 55f * t) * Mathf.Exp(-beat / 0.25f) * 0.6f
                       + Mathf.Sin(2f * Mathf.PI * 220f * t) * 0.03f + Mathf.Sin(2f * Mathf.PI * 329.63f * t) * 0.02f;
            }
        }

        // ------------------------------------------------------------------ one-shots

        private static void CarCrash(float[] d)
        {
            var rng = new System.Random(71);
            // Main impact: huge low thump + broadband crunch.
            var crunch = WhiteNoise(d.Length, 72);
            LowPass(crunch, 2500f);
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                d[i] = crunch[i] * Env(t, 0.003f, 0.25f) + Mathf.Sin(2f * Mathf.PI * (45f - 20f * t) * t) * Env(t, 0.002f, 0.35f) * 1.5f;
            }
            // Secondary impacts as the car rolls.
            foreach (float at in new[] { 0.45f, 0.9f, 1.4f })
            {
                int offset = (int)(at * Rate);
                var hit = WhiteNoise((int)(0.6f * Rate), rng.Next());
                LowPass(hit, 1200f);
                for (int i = 0; i < hit.Length; i++) hit[i] *= Env(i / (float)Rate, 0.002f, 0.12f);
                Mix(d, hit, 0.6f, offset);
            }
            // Metal ringing.
            float[] partials = { 523f, 787f, 1123f, 1677f };
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                float ring = 0f;
                foreach (float p in partials) ring += Mathf.Sin(2f * Mathf.PI * p * t);
                d[i] += ring * 0.04f * Env(t, 0.01f, 0.9f);
            }
            // Glass: sparse high tinkles after impact.
            for (int n = 0; n < 60; n++)
            {
                int start = (int)((0.05f + rng.NextDouble() * 1.6f) * Rate);
                float freq = 3000f + (float)rng.NextDouble() * 5000f;
                for (int i = 0; i < 2000 && start + i < d.Length; i++)
                {
                    float t = i / (float)Rate;
                    d[start + i] += Mathf.Sin(2f * Mathf.PI * freq * t) * 0.08f * Mathf.Exp(-t / 0.01f);
                }
            }
            Room(d, 0.4f, 1f);
        }

        private static void Heartbeat(float[] d)
        {
            // 60 bpm "lub-dub" felt more than heard.
            foreach (var (at, amp) in new[] { (0.0f, 1f), (0.28f, 0.7f), (1.0f, 1f), (1.28f, 0.7f) })
            {
                int offset = (int)(at * Rate);
                for (int i = 0; i < 0.2f * Rate && offset + i < d.Length; i++)
                {
                    float t = i / (float)Rate;
                    d[offset + i] += Mathf.Sin(2f * Mathf.PI * 48f * t) * amp * Env(t, 0.01f, 0.05f);
                }
            }
            LowPass(d, 180f);
        }

        private static void MonitorBeep(float[] d)
        {
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                float gate = t < 0.005f ? t / 0.005f : t > 0.16f ? Mathf.Max(0f, (0.18f - t) / 0.02f) : 1f;
                d[i] = Mathf.Sin(2f * Mathf.PI * 960f * t) * gate;
            }
        }

        private static void MonitorLoop(float[] d)
        {
            var beep = new float[(int)(0.18f * Rate)];
            MonitorBeep(beep);
            Mix(d, beep, 0.5f);
        }

        private static void Tinnitus(float[] d)
        {
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                float env = Mathf.Min(1f, t / 0.3f) * Mathf.Clamp01((5f - t) / 3.5f);
                d[i] = (Mathf.Sin(2f * Mathf.PI * 6200f * t) + 0.3f * Mathf.Sin(2f * Mathf.PI * 6237f * t)) * env;
            }
        }

        private static void NewsSting(float[] d)
        {
            // Serious minor chord stab with a decaying tail.
            float[] chord = { 146.83f, 174.61f, 220f, 293.66f, 349.23f };
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                float s = 0f;
                foreach (float f in chord) s += Mathf.Sin(2f * Mathf.PI * f * t) + 0.3f * Mathf.Sin(4f * Mathf.PI * f * t);
                d[i] = s * Env(t, 0.01f, 0.9f) * 0.2f;
                d[i] += Mathf.Sin(2f * Mathf.PI * 73.4f * t) * Env(t, 0.005f, 0.4f) * 0.6f;
            }
            Room(d, 0.6f, 2f);
        }

        private static void DoorCreak(float[] d)
        {
            var rng = new System.Random(81);
            float phase = 0f, jitter = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                if (i % 200 == 0) jitter = (float)rng.NextDouble() * 40f - 20f;
                float freq = 180f + 90f * Mathf.Sin(t * 2.3f) + jitter;
                phase += 2f * Mathf.PI * freq / Rate;
                float saw = Mathf.Repeat(phase / (2f * Mathf.PI), 1f) * 2f - 1f;
                float env = Mathf.Min(1f, t / 0.08f) * Mathf.Clamp01((1.6f - t) / 0.4f);
                d[i] = saw * env * (0.6f + 0.4f * Mathf.PerlinNoise(t * 30f, 0f));
            }
            LowPass(d, 2500f);
            HighPass(d, 120f);
            Room(d, 0.35f, 1f);
        }

        private static void DoorClose(float[] d)
        {
            var thump = WhiteNoise(d.Length, 91);
            LowPass(thump, 600f);
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                d[i] = thump[i] * Env(t, 0.002f, 0.06f) + Mathf.Sin(2f * Mathf.PI * 90f * t) * Env(t, 0.002f, 0.08f);
                // Latch click.
                float c = t - 0.04f;
                if (c > 0f) d[i] += Mathf.Sin(2f * Mathf.PI * 2400f * c) * Env(c, 0.0005f, 0.006f) * 0.4f;
            }
            Room(d, 0.4f, 1f);
        }

        private static void DoorLocked(float[] d)
        {
            // Handle rattling against a lock: three quick metallic knocks.
            foreach (float at in new[] { 0f, 0.11f, 0.2f })
            {
                int offset = (int)(at * Rate);
                for (int i = 0; i < 0.1f * Rate && offset + i < d.Length; i++)
                {
                    float t = i / (float)Rate;
                    d[offset + i] += (Mathf.Sin(2f * Mathf.PI * 1250f * t) * 0.5f + Mathf.Sin(2f * Mathf.PI * 410f * t)) * Env(t, 0.0005f, 0.015f);
                }
            }
        }

        private static void DistantThud(float[] d)
        {
            var noise = WhiteNoise(d.Length, 101);
            LowPass(noise, 250f);
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                d[i] = noise[i] * Env(t, 0.005f, 0.12f) * 2f + Mathf.Sin(2f * Mathf.PI * 60f * t) * Env(t, 0.004f, 0.15f);
            }
            Room(d, 0.7f, 2.5f);
            LowPass(d, 400f);
        }

        private static void FloorCreak(float[] d)
        {
            float phase = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                float freq = 95f + 35f * Mathf.Sin(t * 5f) + 10f * Mathf.PerlinNoise(t * 50f, 3f);
                phase += 2f * Mathf.PI * freq / Rate;
                float pulse = Mathf.Repeat(phase / (2f * Mathf.PI), 1f) < 0.12f ? 1f : -0.1f;
                float env = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 1.1f));
                d[i] = pulse * env;
            }
            LowPass(d, 900f);
            HighPass(d, 60f);
            Room(d, 0.5f, 1.5f);
        }

        private static void Click(float[] d)
        {
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                d[i] = (Mathf.Sin(2f * Mathf.PI * 3200f * t) * Env(t, 0.0003f, 0.004f))
                       + (Mathf.Sin(2f * Mathf.PI * 1800f * (t - 0.05f)) * Env(t - 0.05f, 0.0003f, 0.005f) * 0.6f);
            }
        }

        private static void Pickup(float[] d)
        {
            var cloth = WhiteNoise(d.Length, 111);
            LowPass(cloth, 3000f);
            HighPass(cloth, 500f);
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                d[i] = cloth[i] * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 0.4f)) * 0.6f;
            }
        }

        private static void Footstep(float[] d, int seed, float brightness, float decay, bool woodBody = false)
        {
            var rng = new System.Random(seed * 7919);
            var noise = WhiteNoise(d.Length, seed * 31);
            LowPass(noise, 800f + brightness * 9000f);
            float heelToe = 0.025f + (float)rng.NextDouble() * 0.02f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                float env = Env(t, 0.002f, decay) + 0.6f * Env(t - heelToe, 0.002f, decay * 0.8f);
                d[i] = noise[i] * env;
                if (woodBody) d[i] += Mathf.Sin(2f * Mathf.PI * (120f + seed) * t) * Env(t, 0.003f, 0.05f) * 0.5f;
            }
            HighPass(d, 70f);
        }
    }
}
