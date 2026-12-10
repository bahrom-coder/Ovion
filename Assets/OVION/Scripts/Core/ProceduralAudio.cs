using System;
using UnityEngine;

namespace Ovion
{
    /// <summary>
    /// Synthesises all V1 sound effects at startup so the project ships without audio files.
    /// Each clip is generated once (~a few KB) and cached by the AudioService.
    /// Replace with authored clips by dropping AudioClips into the AudioService's override list.
    /// </summary>
    public static class ProceduralAudio
    {
        private const int SampleRate = 22050;

        public static AudioClip Create(string id)
        {
            switch (id)
            {
                case "hit_wood": return Build(id, 0.3f, (t, r) => Thump(t, 140f, 18f) * 0.75f + (Sine(t, 310f) * 0.5f + Sine(t, 523f) * 0.25f) * Mathf.Exp(-t * 22f) + Noise(r) * Env(t, 0.002f, 0.06f) * 0.45f);
                case "hit_stone": return Build(id, 0.16f, (t, r) => Noise(r) * Env(t, 0.001f, 0.05f) * 0.7f + Sine(t, 900f) * Env(t, 0.001f, 0.04f) * 0.35f);
                case "swing": return Build(id, 0.26f, (t, r) => (Noise(r) * 0.4f + Sine(t, 180f + t * 700f) * 0.12f) * Env(t, 0.06f, 0.24f) * (0.6f + 0.4f * Mathf.Sin(t * 45f)));
                case "pickup": return Build(id, 0.32f, (t, r) => (Bell(t, 1046f) + Bell(t - 0.06f, 1568f) * 0.8f + Bell(t - 0.12f, 2093f) * 0.5f) * 0.3f);
                case "craft": return Build(id, 0.8f, (t, r) => (Thump(t, 160f, 25f) * 0.4f + Bell(t - 0.08f, 784f) * 0.35f + Bell(t - 0.2f, 1175f) * 0.3f + Noise(r) * Env(t, 0.001f, 0.05f) * 0.3f));
                case "cast": return Build(id, 0.4f, (t, r) => (Sine(t, 300f + t * 900f) * 0.4f + Noise(r) * 0.25f) * Env(t, 0.02f, 0.35f));
                case "cast_fail": return Build(id, 0.2f, (t, r) => Square(t, 140f) * Env(t, 0.005f, 0.18f) * 0.2f);
                case "explode": return Build(id, 0.5f, (t, r) => (Noise(r) * 0.7f + Thump(t, 70f, 8f)) * Env(t, 0.002f, 0.45f) * 0.8f);
                case "zap": return Build(id, 0.3f, (t, r) => (Square(t, 80f + 40f * Mathf.Sin(t * 120f)) * 0.3f + Noise(r) * 0.4f) * Env(t, 0.001f, 0.28f));
                case "heal": return Build(id, 0.9f, (t, r) => ((Sine(t, 660f) + Sine(t, 990f) * 0.5f + Sine(t, 1320f) * 0.3f * (0.5f + 0.5f * Sine(t, 6f))) * Env(t, 0.08f, 0.85f) * 0.22f + Noise(r) * Env(t, 0.1f, 0.6f) * 0.03f));
                case "hurt": return Build(id, 0.2f, (t, r) => (Sine(t, 220f - t * 400f) * 0.5f + Noise(r) * 0.25f) * Env(t, 0.003f, 0.18f));
                case "enemy_hurt": return Build(id, 0.18f, (t, r) => (Square(t, 180f - t * 300f) * 0.25f + Noise(r) * 0.2f) * Env(t, 0.003f, 0.16f));
                case "death": return Build(id, 0.8f, (t, r) => Sine(t, 300f - t * 250f) * Env(t, 0.01f, 0.75f) * 0.4f);
                case "footstep": return Build(id, 0.08f, (t, r) => Noise(r) * Env(t, 0.002f, 0.06f) * 0.25f);
                case "splash": return Build(id, 0.35f, (t, r) => Noise(r) * Env(t, 0.01f, 0.3f) * 0.4f);
                case "ui_click": return Build(id, 0.05f, (t, r) => Sine(t, 1200f) * Env(t, 0.001f, 0.045f) * 0.3f);
                case "levelup": return Build(id, 1.4f, (t, r) => (Bell(t, 523f) + Bell(t - 0.12f, 659f) + Bell(t - 0.24f, 784f) + Bell(t - 0.36f, 1046f) * 1.2f + Bell(t - 0.36f, 1318f) * 0.6f) * 0.2f);
                case "build": return Build(id, 0.25f, (t, r) => Thump(t, 110f, 14f) * 0.7f + Noise(r) * Env(t, 0.001f, 0.04f) * 0.4f);
                case "door": return Build(id, 0.35f, (t, r) => Square(t, 90f + t * 40f) * Env(t, 0.02f, 0.3f) * 0.12f);
                case "eat": return Build(id, 0.3f, (t, r) => Noise(r) * Env(t % 0.1f, 0.003f, 0.06f) * 0.3f);
                case "rain_loop": return Build(id, 2f, (t, r) => Noise(r) * 0.18f, true);
                case "birds_loop": return Birds(id);
                case "crickets_loop": return Crickets(id);
                case "waves_loop": return Waves(id);
                case "river_loop": return River(id);
                case "wind_loop": return Build(id, 3f, (t, r) => Noise(r) * 0.12f * (0.6f + 0.4f * Mathf.Sin(t * Mathf.PI * 2f / 3f)), true);
                default: return Build(id, 0.1f, (t, r) => Sine(t, 440f) * Env(t, 0.005f, 0.09f) * 0.2f);
            }
        }

        private static float Sine(float t, float f) => Mathf.Sin(2f * Mathf.PI * f * t);

        /// <summary>Struck-bell tone starting at t = 0 (silent before): fundamental plus a decaying octave.</summary>
        private static float Bell(float t, float f)
        {
            if (t < 0f) return 0f;
            float env = Mathf.Min(1f, t / 0.003f) * Mathf.Exp(-t * 4.5f);
            return (Sine(t, f) + Sine(t, f * 2f) * 0.3f * Mathf.Exp(-t * 10f)) * env;
        }

        // ---------------------------------------------------------------- Ambience loops
        // Each is generated once and looped by AmbientAudio. Event times come from a fixed seed, so the
        // loops are identical every run.

        /// <summary>Daytime birdsong: scattered chirp phrases (rising and falling whistles with trills).</summary>
        private static AudioClip Birds(string id)
        {
            const float len = 11f;
            var rng = new System.Random(4111);
            var events = new System.Collections.Generic.List<(float start, float f0, float f1, int notes, float gap, float amp)>();
            float tt = 0.3f;
            while (tt < len - 1.2f)
            {
                float f0 = 2200f + (float)rng.NextDouble() * 1800f;
                float f1 = f0 * (0.7f + (float)rng.NextDouble() * 0.7f);
                int notes = 2 + rng.Next(5);
                float gap = 0.07f + (float)rng.NextDouble() * 0.08f;
                float amp = 0.25f + (float)rng.NextDouble() * 0.35f;
                events.Add((tt, f0, f1, notes, gap, amp));
                tt += notes * gap + 0.4f + (float)rng.NextDouble() * 1.4f;
            }
            return Build(id, len, (t, r) =>
            {
                float v = 0f;
                foreach (var e in events)
                {
                    float local = t - e.start;
                    if (local < 0f || local > e.notes * e.gap) continue;
                    float within = local % e.gap;
                    float noteLen = e.gap * 0.75f;
                    if (within > noteLen) continue;
                    float k = within / noteLen;
                    // Phase is the integral of a linear frequency sweep (clean whistle), plus a fast trill.
                    float phase = 2f * Mathf.PI * (e.f0 * within + (e.f1 - e.f0) * within * within / (2f * noteLen));
                    float trill = 0.8f * Mathf.Sin(2f * Mathf.PI * 38f * within);
                    v += Mathf.Sin(phase + trill) * Mathf.Sin(k * Mathf.PI) * e.amp;
                }
                return v;
            }, true, 0.85f);
        }

        /// <summary>Night crickets: two insects trilling in pulse groups at slightly different pitches.</summary>
        private static AudioClip Crickets(string id)
        {
            return Build(id, 4f, (t, r) =>
            {
                float a = CricketVoice(t, 4300f, 3.1f, 0f) * 0.4f;
                float b = CricketVoice(t, 4750f, 2.6f, 0.37f) * 0.25f;
                return a + b;
            }, true, 0.9f);
        }

        private static float CricketVoice(float t, float carrier, float chirpRate, float offset)
        {
            float chirp = ((t + offset) * chirpRate) % 1f;  // position inside one chirp cycle
            if (chirp > 0.32f) return 0f;                     // silent part of the cycle
            float pulse = (chirp * 4f / 0.32f) % 1f;           // four pulses per chirp
            float env = Mathf.Sin(Mathf.Clamp01(pulse / 0.7f) * Mathf.PI);
            return Sine(t, carrier) * env;
        }

        /// <summary>Sea: slow swells of deep rumble and a hissing wash as each wave breaks.</summary>
        private static AudioClip Waves(string id)
        {
            float low = 0f, low2 = 0f, hiss = 0f;
            return Build(id, 12f, (t, r) =>
            {
                float n = Noise(r);
                low += (n - low) * 0.02f;
                low2 += (low - low2) * 0.05f;
                hiss += (n - hiss) * 0.3f;
                // Two overlapping swells per 12 s loop, each building and then washing out.
                float s1 = Mathf.Pow(Mathf.Clamp01(Mathf.Sin(t / 6f * Mathf.PI * 2f) * 0.5f + 0.5f), 2f);
                float s2 = Mathf.Pow(Mathf.Clamp01(Mathf.Sin((t + 2.3f) / 4f * Mathf.PI * 2f) * 0.5f + 0.5f), 3f);
                float swell = 0.35f + 0.65f * Mathf.Max(s1, s2 * 0.7f);
                return low2 * 9f * swell + hiss * 0.12f * swell * swell;
            }, true, 0.95f);
        }

        /// <summary>River: steady low rush plus scattered bubbling blips.</summary>
        private static AudioClip River(string id)
        {
            const float len = 5f;
            var rng = new System.Random(2203);
            int count = 140;
            var blips = new (float start, float f, float amp)[count];
            for (int i = 0; i < count; i++)
                blips[i] = ((float)rng.NextDouble() * len, 280f + (float)rng.NextDouble() * 700f, 0.05f + (float)rng.NextDouble() * 0.1f);
            float rush = 0f;
            return Build(id, len, (t, r) =>
            {
                float n = Noise(r);
                rush += (n - rush) * 0.12f;
                float v = rush * 0.9f;
                foreach (var b in blips)
                {
                    float local = t - b.start;
                    if (local < 0f || local > 0.06f) continue;
                    v += Mathf.Sin(2f * Mathf.PI * b.f * (1f + local * 6f) * local) * Mathf.Exp(-local * 60f) * b.amp;
                }
                return v;
            }, true, 0.8f);
        }
        private static float Square(float t, float f) => Mathf.Sign(Mathf.Sin(2f * Mathf.PI * f * t));
        private static float Noise(System.Random r) => (float)(r.NextDouble() * 2.0 - 1.0);
        private static float Thump(float t, float f, float decay) => Mathf.Sin(2f * Mathf.PI * f * t * (1f - t * 2f)) * Mathf.Exp(-t * decay);

        /// <summary>Attack/decay envelope.</summary>
        private static float Env(float t, float attack, float length)
        {
            if (t < attack) return t / Mathf.Max(attack, 0.0001f);
            float d = 1f - (t - attack) / Mathf.Max(length - attack, 0.0001f);
            return Mathf.Clamp01(d) * Mathf.Clamp01(d);
        }

        private static AudioClip Build(string name, float seconds, Func<float, System.Random, float> fn, bool loop = false, float lowPass = 0.45f)
        {
            int count = Mathf.CeilToInt(seconds * SampleRate);
            var data = new float[count];
            var rng = new System.Random(name.GetHashCode());
            float lp = 0f;
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float v = fn(t, rng);
                // Gentle one-pole low-pass to soften harsh synthesized noise.
                lp += (v - lp) * lowPass;
                data[i] = Mathf.Clamp(lp, -1f, 1f);
            }
            if (loop)
            {
                // Crossfade ends so the loop is seamless.
                int fade = Mathf.Min(count / 4, SampleRate / 4);
                for (int i = 0; i < fade; i++)
                {
                    float a = i / (float)fade;
                    data[i] = data[i] * a + data[count - fade + i] * (1f - a);
                }
                Array.Resize(ref data, count - fade);
                count = data.Length;
            }
            var clip = AudioClip.Create(name, count, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
