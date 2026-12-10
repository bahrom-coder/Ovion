using System;

namespace Ovion
{
    /// <summary>
    /// Synthesises OVION's background music: soft, looping anime-fantasy pieces built from warm pads, a
    /// gentle bass and a music-box melody over a pentatonic scale, with a feedback echo. Pure arithmetic
    /// on float arrays (no Unity API), so it runs on a worker thread; the caller wraps the result in an
    /// AudioClip on the main thread. Each track is a whole number of bars and its echo tail is wrapped
    /// round to the start, so it loops without a seam.
    /// </summary>
    public static class ProceduralMusic
    {
        public const int SampleRate = 22050;

        public enum Track { Day, Night }

        private struct Style
        {
            public float bpm;
            public int[][] chords;      // MIDI notes per chord, one chord per 2 bars
            public int[] scale;         // melody notes (MIDI)
            public float melodyDensity; // chance of a note on each eighth
            public float bassLevel;
            public float padLevel;
            public float bellLevel;
            public float echoMix;
            public int seed;
        }

        private static Style StyleFor(Track t)
        {
            if (t == Track.Night)
            {
                // A minor, slow and sparse: Am9 – Fmaj7 – Cmaj7 – Em7.
                return new Style
                {
                    bpm = 58f,
                    chords = new[]
                    {
                        new[] { 45, 52, 55, 59, 60 }, new[] { 41, 48, 52, 55, 57 },
                        new[] { 48, 52, 55, 59, 62 }, new[] { 40, 47, 50, 55, 59 },
                    },
                    scale = new[] { 69, 72, 74, 76, 79, 81, 84 },
                    melodyDensity = 0.22f, bassLevel = 0.1f, padLevel = 0.2f, bellLevel = 0.22f, echoMix = 0.5f, seed = 711,
                };
            }
            // D major, bright and flowing: Dmaj7 – Bm7 – Gmaj7 – A6sus.
            return new Style
            {
                bpm = 76f,
                chords = new[]
                {
                    new[] { 38, 50, 54, 57, 61 }, new[] { 35, 50, 54, 57, 59 },
                    new[] { 43, 50, 55, 59, 62 }, new[] { 45, 52, 54, 57, 62 },
                },
                scale = new[] { 74, 76, 78, 81, 83, 86, 88 },
                melodyDensity = 0.42f, bassLevel = 0.16f, padLevel = 0.17f, bellLevel = 0.26f, echoMix = 0.38f, seed = 1907,
            };
        }

        private static float Midi(int note) => 440f * (float)Math.Pow(2.0, (note - 69) / 12.0);

        /// <summary>Renders one full loop of the track (mono, <see cref="SampleRate"/> Hz, peak about 0.8).</summary>
        public static float[] Render(Track track)
        {
            var st = StyleFor(track);
            float beat = 60f / st.bpm;
            int bars = st.chords.Length * 2;
            float length = bars * 4 * beat;
            int n = (int)(length * SampleRate);
            var dry = new float[n];
            var rng = new Random(st.seed);
            const double Tau = Math.PI * 2.0;

            // Pads: each chord tone as two slightly detuned sines with a slow swell; chords overlap a little.
            float chordLen = 8 * beat;
            for (int c = 0; c < st.chords.Length; c++)
            {
                float start = c * chordLen;
                foreach (int note in st.chords[c])
                {
                    if (note < 48) continue; // low roots belong to the bass
                    float f = Midi(note);
                    AddTone(dry, start, chordLen + beat, (t, local) =>
                    {
                        float env = Smooth(local / (beat * 1.5f)) * Smooth((chordLen + beat - local) / (beat * 1.5f));
                        double ph = Tau * f * t;
                        float v = (float)(Math.Sin(ph) + Math.Sin(ph * 1.003) * 0.8 + Math.Sin(ph * 2.0) * 0.12);
                        return v * env * st.padLevel * 0.28f;
                    });
                }
                // Bass: root on beats 1 and 3 (night: one long note per bar).
                float rootF = Midi(st.chords[c][0]);
                int hitsPerBar = track == Track.Night ? 1 : 2;
                for (int bar = 0; bar < 2; bar++)
                for (int h = 0; h < hitsPerBar; h++)
                {
                    float hs = start + bar * 4 * beat + h * 2 * beat;
                    float dur = 4f * beat / hitsPerBar;
                    AddTone(dry, hs, dur, (t, local) =>
                    {
                        float env = Math.Min(1f, local / 0.02f) * (float)Math.Exp(-local * (track == Track.Night ? 0.9 : 1.8));
                        double ph = Tau * rootF * t;
                        return (float)(Math.Sin(ph) + Math.Sin(ph * 2.0) * 0.25) * env * st.bassLevel;
                    });
                }
            }

            // Melody: music-box plucks on eighths, a stepwise walk over the pentatonic scale with rests.
            int eighths = bars * 8;
            int idx = st.scale.Length / 2;
            for (int e = 0; e < eighths; e++)
            {
                bool downbeat = e % 8 == 0;
                if (!downbeat && rng.NextDouble() > st.melodyDensity) continue;
                int step = rng.Next(-2, 3);
                idx = Math.Max(0, Math.Min(st.scale.Length - 1, idx + step));
                float f = Midi(st.scale[idx]);
                float vel = (downbeat ? 1f : 0.65f + (float)rng.NextDouble() * 0.3f) * st.bellLevel;
                float ns = e * beat * 0.5f;
                AddTone(dry, ns, 2.2f, (t, local) =>
                {
                    float env = Math.Min(1f, local / 0.004f) * (float)Math.Exp(-local * 2.6);
                    double ph = Tau * f * t;
                    // Bell partials: fundamental, octave and a soft inharmonic shimmer.
                    float v = (float)(Math.Sin(ph) + Math.Sin(ph * 2.0) * 0.35 * Math.Exp(-local * 6.0) + Math.Sin(ph * 4.2) * 0.12 * Math.Exp(-local * 9.0));
                    return v * env * vel;
                });
            }

            // Feedback echo (dotted eighth), wrapped round the loop so the tail continues into the start.
            int delay = (int)(beat * 0.75f * SampleRate);
            var wet = new float[n];
            float lp = 0f;
            for (int pass = 0; pass < 2; pass++)
            for (int i = 0; i < n; i++)
            {
                int j = i - delay;
                if (j < 0) j += n;
                float input = dry[j] + wet[j] * 0.45f;
                lp += (input - lp) * 0.35f; // darken each repeat
                wet[i] = lp;
            }
            var mix = new float[n];
            float peak = 1e-4f;
            for (int i = 0; i < n; i++)
            {
                mix[i] = dry[i] + wet[i] * st.echoMix;
                peak = Math.Max(peak, Math.Abs(mix[i]));
            }
            float gain = 0.8f / peak;
            for (int i = 0; i < n; i++) mix[i] *= gain;
            return mix;
        }

        private static float Smooth(float x)
        {
            x = Math.Max(0f, Math.Min(1f, x));
            return x * x * (3f - 2f * x);
        }

        /// <summary>Adds a tone into <paramref name="buffer"/>, wrapping past the end back to the start (seamless loop).</summary>
        private static void AddTone(float[] buffer, float start, float duration, Func<float, float, float> fn)
        {
            int n = buffer.Length;
            int s0 = (int)(start * SampleRate);
            int count = (int)(duration * SampleRate);
            for (int k = 0; k < count; k++)
            {
                int i = s0 + k;
                float t = i / (float)SampleRate;
                float local = k / (float)SampleRate;
                buffer[((i % n) + n) % n] += fn(t, local);
            }
        }
    }
}
