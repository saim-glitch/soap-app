using System;
using UnityEngine;

namespace SoapStudio
{
    /// <summary>
    /// Builds every placeholder sound in code, keyed by its final file name.
    /// Drop a real recording with the same name into Assets/Resources/Audio and
    /// AudioEngine uses that instead. See SOUNDS.md for the full list.
    /// </summary>
    public static class ProceduralAudio
    {
        public const int SampleRate = 44100;

        public static AudioClip Generate(string name)
        {
            int rate = SampleRate;
            float[] data = Synthesize(name, ref rate);
            var clip = AudioClip.Create(name, data.Length, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>Raw samples for a sound name. Public so tests can check them without an audio device.</summary>
        public static float[] Synthesize(string name, ref int rate)
        {
            var rng = new Rng(Rng.Hash(name));
            string family; string kind; int variant;
            if (SplitFamilyName(name, out family, out kind, out variant))
            {
                switch (kind)
                {
                    case "scrape": return ScrapeLoop(family, rng);
                    case "snap": return Snap(family, variant, rng);
                    case "drop": return Drop(family, variant, rng);
                    case "slide": return Slide(family, variant, rng);
                }
            }
            switch (name)
            {
                case "ui_tap": return Normalize(Chirp(0.07f, 720f, 520f, 28f), 0.5f);
                case "ui_coin_tick": return Normalize(Mix(Bell(0.14f, 1975f, 30f), Bell(0.14f, 2960f, 38f), 0.6f), 0.5f);
                case "ui_rollup_tick": return Normalize(Chirp(0.03f, 1250f, 1150f, 90f), 0.3f);
                case "ui_star_01": return Normalize(Bell(0.6f, 1046.5f, 7f), 0.6f);
                case "ui_star_02": return Normalize(Bell(0.6f, 1318.5f, 7f), 0.6f);
                case "ui_star_03": return Normalize(Bell(0.8f, 1568f, 5.5f), 0.65f);
                case "ui_whoosh": return Normalize(Sweep(0.32f, 400f, 2600f, 1.2f, rng), 0.4f);
                case "chime_perfect_layer": return Normalize(Arpeggio(new[] { 1318.5f, 1661.2f, 1975.5f }, 0.09f, 0.9f, 5f), 0.6f);
                case "flow_full": return Normalize(Arpeggio(new[] { 880f, 1108.7f, 1318.5f, 1760f, 2217.5f }, 0.06f, 1.0f, 4f), 0.55f);
                case "flow_shimmer_loop": return ShimmerLoop();
                case "final_cut_whoosh": return Normalize(Mix(Sweep(0.9f, 2200f, 180f, 0.9f, rng), Chirp(0.9f, 110f, 55f, 4f), 0.7f), 0.7f);
                case "prize_reveal_fanfare": return Normalize(Fanfare(), 0.7f);
                case "confetti_pop": return Normalize(Mix(Burst(0.18f, 2500f, 30f, rng), Chirp(0.18f, 900f, 300f, 18f), 0.8f), 0.6f);
            }
            if (name.StartsWith("amb_", StringComparison.Ordinal))
            {
                rate = 22050;
                return AmbienceLoop(rng, rate);
            }
            // Unknown name: a neutral soft click, so a typo in a data file is audible but harmless.
            return Normalize(Chirp(0.05f, 600f, 500f, 40f), 0.3f);
        }

        static bool SplitFamilyName(string name, out string family, out string kind, out int variant)
        {
            family = null; kind = null; variant = 1;
            string[] kinds = { "_scrape_loop", "_snap_", "_drop_", "_slide_" };
            string[] kindNames = { "scrape", "snap", "drop", "slide" };
            for (int i = 0; i < kinds.Length; i++)
            {
                int at = name.IndexOf(kinds[i], StringComparison.Ordinal);
                if (at <= 0) continue;
                family = name.Substring(0, at);
                kind = kindNames[i];
                if (i > 0) int.TryParse(name.Substring(at + kinds[i].Length), out variant);
                return true;
            }
            return false;
        }

        // ---- soap families ----------------------------------------------------

        static float[] ScrapeLoop(string family, Rng rng)
        {
            int n = SampleRate * 2;
            float[] d = Noise(n, ref rng);
            switch (family)
            {
                case "dry_crunchy":
                {
                    BandPass(d, 3400f, 0.8f, SampleRate);
                    float[] crackle = Impulses(n, 240f, ref rng);
                    BandPass(crackle, 5200f, 1.5f, SampleRate);
                    AddScaled(d, crackle, 6f);
                    break;
                }
                case "glassy":
                {
                    BandPass(d, 5200f, 4f, SampleRate);
                    for (int i = 0; i < n; i++)
                    {
                        float t = (float)i / SampleRate;
                        d[i] *= 0.7f + 0.3f * Mathf.Sin(2f * Mathf.PI * 3f * t);
                        d[i] += 0.02f * Mathf.Sin(2f * Mathf.PI * (2600f + 30f * Mathf.Sin(2f * Mathf.PI * 2f * t)) * t);
                    }
                    break;
                }
                case "foamy":
                {
                    float[] low = (float[])d.Clone();
                    LowPass(low, 700f, SampleRate);
                    HighPass(d, 3800f, SampleRate);
                    float[] bubbles = Impulses(n, 90f, ref rng);
                    LowPass(bubbles, 60f, SampleRate); // slow random swell
                    for (int i = 0; i < n; i++) d[i] = d[i] * (0.4f + Mathf.Abs(bubbles[i]) * 60f) + low[i] * 0.8f;
                    break;
                }
                default: // creamy
                {
                    LowPass(d, 1500f, SampleRate);
                    LowPass(d, 2400f, SampleRate);
                    for (int i = 0; i < n; i++)
                    {
                        float t = (float)i / SampleRate;
                        d[i] *= 0.8f + 0.2f * Mathf.Sin(2f * Mathf.PI * 1.5f * t);
                    }
                    break;
                }
            }
            d = MakeLoop(d, SampleRate / 8);
            return Normalize(d, 0.55f);
        }

        static float[] Snap(string family, int variant, Rng rng)
        {
            float v = 1f + (variant - 2.5f) * 0.07f; // each variant sits at its own pitch
            switch (family)
            {
                case "dry_crunchy":
                    return Normalize(Mix(Burst(0.05f, 3200f * v, 90f, rng), Chirp(0.05f, 950f * v, 700f * v, 70f), 0.5f), 0.7f);
                case "glassy":
                    return Normalize(Mix(Mix(Bell(0.16f, 2400f * v, 28f), Bell(0.16f, 3900f * v, 34f), 0.7f), Bell(0.16f, 6100f * v, 45f), 0.4f), 0.55f);
                case "foamy":
                    return Normalize(Mix(Chirp(0.06f, 480f * v, 1150f * v, 45f), Burst(0.04f, 5000f, 120f, rng), 0.25f), 0.55f);
                default:
                    return Normalize(Mix(Chirp(0.08f, 240f * v, 150f * v, 40f), LowBurst(0.05f, 1300f * v, 70f, rng), 0.6f), 0.6f);
            }
        }

        static float[] Drop(string family, int variant, Rng rng)
        {
            float v = 1f + (variant - 2f) * 0.1f;
            switch (family)
            {
                case "dry_crunchy":
                    return Normalize(Mix(Chirp(0.07f, 340f * v, 240f * v, 45f), Burst(0.04f, 2400f, 110f, rng), 0.5f), 0.6f);
                case "glassy":
                    return Normalize(Mix(Bell(0.12f, 1800f * v, 35f), Bell(0.12f, 2900f * v, 42f), 0.6f), 0.5f);
                case "foamy":
                    return Normalize(Mix(Chirp(0.1f, 300f * v, 170f * v, 28f), LowBurst(0.08f, 900f, 40f, rng), 0.5f), 0.55f);
                default:
                    return Normalize(Mix(Chirp(0.11f, 130f * v, 85f * v, 26f), LowBurst(0.06f, 700f, 60f, rng), 0.4f), 0.6f);
            }
        }

        static float[] Slide(string family, int variant, Rng rng)
        {
            float v = 1f + (variant - 1.5f) * 0.15f;
            float centre;
            switch (family)
            {
                case "dry_crunchy": centre = 2500f; break;
                case "glassy": centre = 6000f; break;
                case "foamy": centre = 1200f; break;
                default: centre = 900f; break;
            }
            int n = (int)(SampleRate * 0.28f);
            float[] d = Noise(n, ref rng);
            BandPass(d, centre * v, 0.9f, SampleRate);
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / n;
                d[i] *= Mathf.Sin(Mathf.PI * t) * Mathf.Sin(Mathf.PI * t);
            }
            return Normalize(d, 0.35f);
        }

        // ---- shared building blocks -------------------------------------------

        static float[] Noise(int n, ref Rng rng)
        {
            var d = new float[n];
            for (int i = 0; i < n; i++) d[i] = rng.NextSigned();
            return d;
        }

        static float[] Impulses(int n, float perSecond, ref Rng rng)
        {
            var d = new float[n];
            float chance = perSecond / SampleRate;
            for (int i = 0; i < n; i++) if (rng.Next01() < chance) d[i] = rng.NextSigned();
            return d;
        }

        static void LowPass(float[] d, float cutoff, int rate)
        {
            float a = 1f - Mathf.Exp(-2f * Mathf.PI * cutoff / rate);
            float y = 0f;
            for (int i = 0; i < d.Length; i++) { y += a * (d[i] - y); d[i] = y; }
        }

        static void HighPass(float[] d, float cutoff, int rate)
        {
            float a = 1f - Mathf.Exp(-2f * Mathf.PI * cutoff / rate);
            float y = 0f;
            for (int i = 0; i < d.Length; i++) { y += a * (d[i] - y); d[i] -= y; }
        }

        static void BandPass(float[] d, float centre, float q, int rate)
        {
            float w = 2f * Mathf.PI * Mathf.Min(centre, rate * 0.45f) / rate;
            float alpha = Mathf.Sin(w) / (2f * Mathf.Max(0.1f, q));
            float b0 = alpha, b2 = -alpha, a0 = 1f + alpha, a1 = -2f * Mathf.Cos(w), a2 = 1f - alpha;
            float x1 = 0, x2 = 0, y1 = 0, y2 = 0;
            for (int i = 0; i < d.Length; i++)
            {
                float x = d[i];
                float y = (b0 * x + b2 * x2 - a1 * y1 - a2 * y2) / a0;
                x2 = x1; x1 = x; y2 = y1; y1 = y;
                d[i] = y;
            }
        }

        static void AddScaled(float[] into, float[] from, float scale)
        {
            int n = Mathf.Min(into.Length, from.Length);
            for (int i = 0; i < n; i++) into[i] += from[i] * scale;
        }

        static float[] Mix(float[] a, float[] b, float bGain)
        {
            var d = new float[Mathf.Max(a.Length, b.Length)];
            for (int i = 0; i < a.Length; i++) d[i] = a[i];
            for (int i = 0; i < b.Length; i++) d[i] += b[i] * bGain;
            return d;
        }

        /// <summary>Sine that glides from one pitch to another with an exponential fade.</summary>
        static float[] Chirp(float seconds, float fromHz, float toHz, float decay)
        {
            int n = (int)(SampleRate * seconds);
            var d = new float[n];
            float phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / n;
                float hz = Mathf.Lerp(fromHz, toHz, t);
                phase += 2f * Mathf.PI * hz / SampleRate;
                float time = (float)i / SampleRate;
                d[i] = Mathf.Sin(phase) * Mathf.Exp(-decay * time) * Mathf.Min(1f, i / 40f);
            }
            return d;
        }

        /// <summary>Bell-like tone: a sine with two quieter overtones.</summary>
        static float[] Bell(float seconds, float hz, float decay)
        {
            int n = (int)(SampleRate * seconds);
            var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float time = (float)i / SampleRate;
                float env = Mathf.Exp(-decay * time) * Mathf.Min(1f, i / 30f);
                d[i] = (Mathf.Sin(2f * Mathf.PI * hz * time)
                        + 0.35f * Mathf.Sin(2f * Mathf.PI * hz * 2.76f * time) * Mathf.Exp(-decay * time)
                        + 0.15f * Mathf.Sin(2f * Mathf.PI * hz * 5.4f * time) * Mathf.Exp(-2f * decay * time)) * env;
            }
            return d;
        }

        /// <summary>Short bright noise burst.</summary>
        static float[] Burst(float seconds, float highPassHz, float decay, Rng rng)
        {
            int n = (int)(SampleRate * seconds);
            float[] d = Noise(n, ref rng);
            HighPass(d, highPassHz, SampleRate);
            for (int i = 0; i < n; i++) d[i] *= Mathf.Exp(-decay * i / SampleRate);
            return d;
        }

        /// <summary>Short soft noise burst.</summary>
        static float[] LowBurst(float seconds, float lowPassHz, float decay, Rng rng)
        {
            int n = (int)(SampleRate * seconds);
            float[] d = Noise(n, ref rng);
            LowPass(d, lowPassHz, SampleRate);
            for (int i = 0; i < n; i++) d[i] *= Mathf.Exp(-decay * i / SampleRate) * Mathf.Min(1f, i / 20f);
            return d;
        }

        /// <summary>Noise whose colour sweeps from one frequency to another.</summary>
        static float[] Sweep(float seconds, float fromHz, float toHz, float q, Rng rng)
        {
            int n = (int)(SampleRate * seconds);
            float[] d = Noise(n, ref rng);
            float x1 = 0, x2 = 0, y1 = 0, y2 = 0;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / n;
                float w = 2f * Mathf.PI * Mathf.Lerp(fromHz, toHz, t) / SampleRate;
                float alpha = Mathf.Sin(w) / (2f * q);
                float a0 = 1f + alpha;
                float x = d[i];
                float y = (alpha * x - alpha * x2 + 2f * Mathf.Cos(w) * y1 - (1f - alpha) * y2) / a0;
                x2 = x1; x1 = x; y2 = y1; y1 = y;
                d[i] = y * Mathf.Sin(Mathf.PI * t);
            }
            return d;
        }

        static float[] Arpeggio(float[] notes, float gap, float seconds, float decay)
        {
            int n = (int)(SampleRate * seconds);
            var d = new float[n];
            for (int k = 0; k < notes.Length; k++)
            {
                int start = (int)(k * gap * SampleRate);
                float[] bell = Bell(seconds - k * gap, notes[k], decay);
                for (int i = 0; i < bell.Length && start + i < n; i++) d[start + i] += bell[i];
            }
            return d;
        }

        static float[] Fanfare()
        {
            float[] rise = Arpeggio(new[] { 523.25f, 659.25f, 783.99f, 1046.5f }, 0.11f, 1.7f, 3f);
            float[] chord = Arpeggio(new[] { 1046.5f, 1318.5f, 1568f }, 0.0f, 1.2f, 2.5f);
            var d = new float[rise.Length];
            Array.Copy(rise, d, rise.Length);
            int start = (int)(0.44f * SampleRate);
            for (int i = 0; i < chord.Length && start + i < d.Length; i++) d[start + i] += chord[i] * 0.7f;
            return d;
        }

        static float[] ShimmerLoop()
        {
            // Whole numbers of cycles fit in the loop, so it repeats without a click.
            const float seconds = 3f;
            int n = (int)(SampleRate * seconds);
            var d = new float[n];
            float[] hz = { 880f, 1320f, 1760f, 2640f, 3520f };
            float[] tremolo = { 1f / 3f, 2f / 3f, 1f, 4f / 3f, 5f / 3f };
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;
                float s = 0f;
                for (int k = 0; k < hz.Length; k++)
                    s += Mathf.Sin(2f * Mathf.PI * hz[k] * t) * (0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * tremolo[k] * t + k)) / (k + 1f);
                d[i] = s;
            }
            return Normalize(d, 0.35f);
        }

        static float[] AmbienceLoop(Rng rng, int rate)
        {
            int n = rate * 6;
            float[] d = Noise(n, ref rng);
            float cutoff = rng.Range(350f, 700f);
            float a = 1f - Mathf.Exp(-2f * Mathf.PI * cutoff / rate);
            float y = 0f, y2 = 0f;
            for (int i = 0; i < n; i++)
            {
                y += a * (d[i] - y); y2 += a * (y - y2);
                float t = (float)i / n;
                d[i] = y2 * (0.75f + 0.25f * Mathf.Sin(2f * Mathf.PI * 2f * t)); // two slow swells per loop
            }
            // A few soft drips at fixed places.
            int drips = rng.Range(4, 8);
            for (int k = 0; k < drips; k++)
            {
                int start = rng.Range(rate / 2, n - rate);
                float hz = rng.Range(900f, 1800f);
                int len = rate / 8;
                for (int i = 0; i < len; i++)
                {
                    float time = (float)i / rate;
                    d[start + i] += 0.05f * Mathf.Sin(2f * Mathf.PI * (hz + 900f * time) * time) * Mathf.Exp(-40f * time);
                }
            }
            d = MakeLoop(d, rate / 2);
            return Normalize(d, 0.4f);
        }

        /// <summary>
        /// Crossfades the end of the buffer into its start and trims the tail, so the
        /// result loops without a click. The loop is "fade" samples shorter than the input.
        /// </summary>
        static float[] MakeLoop(float[] d, int fade)
        {
            int n = d.Length;
            fade = Mathf.Clamp(fade, 1, n / 2);
            var loop = new float[n - fade];
            Array.Copy(d, loop, loop.Length);
            for (int i = 0; i < fade; i++)
            {
                float t = (float)i / fade;
                loop[i] = d[i] * t + d[n - fade + i] * (1f - t);
            }
            return loop;
        }

        static float[] Normalize(float[] d, float peak)
        {
            float max = 1e-6f;
            for (int i = 0; i < d.Length; i++) { float a = Mathf.Abs(d[i]); if (a > max) max = a; }
            float g = peak / max;
            for (int i = 0; i < d.Length; i++) d[i] *= g;
            return d;
        }
    }
}
