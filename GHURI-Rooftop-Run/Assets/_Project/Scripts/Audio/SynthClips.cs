using UnityEngine;

namespace Ghuri
{
    /// <summary>
    /// Every sound in the game is synthesised at boot, so there are no audio files to download or license.
    /// The music is an original loop, a plucked-string melody over a drone and a hand-drum pattern.
    /// </summary>
    public static class SynthClips
    {
        public const int Rate = 22050;
        static System.Random _rng = new System.Random(7);   // fixed seed so the sounds come out the same every launch

        static float Noise() => (float)(_rng.NextDouble() * 2.0 - 1.0);

        static AudioClip Make(string name, float[] data)
        {
            var c = AudioClip.Create(name, data.Length, 1, Rate, false);
            c.SetData(data, 0);
            return c;
        }

        static float[] Buf(float seconds) => new float[Mathf.CeilToInt(seconds * Rate)];

        public static AudioClip Jump()
        {
            var d = Buf(0.18f);
            float ph = 0;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate, u = t / 0.18f;
                float f = Mathf.Lerp(320f, 760f, u * u);
                ph += f / Rate;
                d[i] = Mathf.Sin(ph * Mathf.PI * 2f) * (1f - u) * 0.5f;
            }
            return Make("jump", d);
        }

        public static AudioClip Land()
        {
            var d = Buf(0.14f);
            float lp = 0, ph = 0;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate, u = t / 0.14f;
                lp += (Noise() - lp) * 0.15f;
                ph += Mathf.Lerp(120f, 50f, u) / Rate;
                d[i] = (lp * 0.8f + Mathf.Sin(ph * Mathf.PI * 2f) * 0.7f) * Mathf.Pow(1f - u, 2f) * 0.7f;
            }
            return Make("land", d);
        }

        public static AudioClip Step()
        {
            var d = Buf(0.05f);
            float lp = 0;
            for (int i = 0; i < d.Length; i++)
            {
                float u = i / (float)d.Length;
                lp += (Noise() - lp) * 0.35f;
                d[i] = lp * Mathf.Pow(1f - u, 3f) * 0.6f;
            }
            return Make("step", d);
        }

        // filtered noise whose cutoff sweeps from one value to the other; reused for slide, whoosh and lane change
        public static AudioClip Swish(float seconds, float from, float to, string name)
        {
            var d = Buf(seconds);
            float lp = 0;
            for (int i = 0; i < d.Length; i++)
            {
                float u = i / (float)d.Length;
                float k = Mathf.Lerp(from, to, u);
                lp += (Noise() - lp) * k;
                d[i] = lp * Mathf.Sin(u * Mathf.PI) * 0.8f;
            }
            return Make(name, d);
        }

        public static AudioClip Token()
        {
            var d = Buf(0.16f);
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate, u = t / 0.16f;
                float f = 1318.5f; // E6
                float tri = Mathf.PingPong(t * f * 2f, 1f) * 2f - 1f;
                float sine = Mathf.Sin(t * f * 2f * 2f * Mathf.PI) * 0.4f;
                d[i] = (tri * 0.5f + sine) * Mathf.Exp(-u * 6f) * 0.45f;
            }
            return Make("token", d);
        }

        public static AudioClip Crash()
        {
            var d = Buf(0.7f);
            float lp = 0, ph = 0;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate, u = t / 0.7f;
                lp += (Noise() - lp) * Mathf.Lerp(0.6f, 0.05f, u);
                ph += Mathf.Lerp(160f, 40f, u) / Rate;
                d[i] = (lp + Mathf.Sin(ph * Mathf.PI * 2f) * 0.8f) * Mathf.Exp(-u * 4f) * 0.75f;
            }
            return Make("crash", d);
        }

        public static AudioClip Click()
        {
            var d = Buf(0.06f);
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate, u = t / 0.06f;
                d[i] = Mathf.Sin(t * 880f * 2f * Mathf.PI) * Mathf.Exp(-u * 8f) * 0.35f;
            }
            return Make("click", d);
        }

        public static AudioClip KiteWind()
        {
            var d = Buf(0.6f);
            float ph = 0;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate, u = t / 0.6f;
                ph += Mathf.Lerp(440f, 1320f, u) / Rate;
                float s = Mathf.Sin(ph * Mathf.PI * 2f) + Mathf.Sin(ph * Mathf.PI * 3f) * 0.3f;
                d[i] = s * Mathf.Sin(u * Mathf.PI) * 0.35f;
            }
            return Make("kitewind", d);
        }

        public static AudioClip Flutter()
        {
            var d = Buf(0.7f);
            float lp = 0;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate, u = t / 0.7f;
                lp += (Noise() - lp) * 0.3f;
                float am = Mathf.Max(0, Mathf.Sin(t * 2f * Mathf.PI * 14f));
                d[i] = lp * am * (1f - u) * 0.6f;
            }
            return Make("pigeons", d);
        }

        /// <summary>Four-second wind and city bed that loops without a click.</summary>
        public static AudioClip WindLoop()
        {
            var d = Buf(4f);
            float lp = 0, lp2 = 0;
            for (int i = 0; i < d.Length; i++)
            {
                float u = i / (float)d.Length;
                lp += (Noise() - lp) * 0.03f;
                lp2 += (lp - lp2) * 0.2f;
                float swell = 0.6f + 0.4f * Mathf.Sin(u * Mathf.PI * 2f * 2f);
                d[i] = lp2 * 3f * swell;
            }
            // fold the last quarter second over the start and trim it off, so the loop point is smooth
            int fade = Rate / 4;
            for (int i = 0; i < fade; i++)
            {
                float k = i / (float)fade;
                d[i] = d[i] * k + d[d.Length - fade + i] * (1f - k);
            }
            var trimmed = new float[d.Length - fade];
            System.Array.Copy(d, trimmed, trimmed.Length);
            return Make("wind", trimmed);
        }

        // ---------------------------------------------------------------- music

        /// <summary>Original 8-bar loop at 104 bpm, in a pentatonic mode (Sa Re Ga Pa Dha).</summary>
        public static AudioClip Music()
        {
            const float bpm = 104f;
            const int bars = 8;
            float beat = 60f / bpm;
            float len = bars * 4 * beat;
            var d = Buf(len);

            // scale degrees in semitones above the tonic (D)
            int[] scale = { 0, 2, 4, 7, 9, 12, 14, 16, 19 };
            // melody as scale indices, one per eighth note, -1 for a rest
            int[] mel =
            {
                4, -1, 3, 2, 3, -1, 4, 5,   6, -1, 5, 4, 3, -1, -1, -1,
                2, -1, 3, 4, 3, 2, 1, -1,   2, -1, 1, 0, 1, -1, -1, -1,
                4, -1, 5, 6, 7, -1, 6, 5,   6, -1, 5, 4, 5, -1, 3, -1,
                4, 3, 2, -1, 3, 2, 1, -1,   0, -1, 1, 2, 0, -1, -1, -1,
            };
            float tonic = 293.66f; // D4
            float step = beat * 0.5f;
            for (int n = 0; n < mel.Length; n++)
            {
                if (mel[n] < 0) continue;
                float f = tonic * Mathf.Pow(2f, scale[mel[n]] / 12f);
                Pluck(d, n * step, f, 0.9f, 0.32f);
                // soft octave-down doubling on the first note of every two bars
                if (n % 16 == 0) Pluck(d, n * step, f * 0.5f, 1.2f, 0.18f);
            }

            // tanpura-ish drone on D3, A3 and a slightly detuned D4, with a slow wobble for shimmer
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                float dr = Mathf.Sin(t * 146.83f * 2f * Mathf.PI) * 0.5f
                         + Mathf.Sin(t * 220.0f * 2f * Mathf.PI + Mathf.Sin(t * 0.5f) * 0.3f) * 0.3f
                         + Mathf.Sin(t * 293.66f * 2f * Mathf.PI * 1.002f) * 0.2f;
                d[i] += dr * 0.07f * (0.85f + 0.15f * Mathf.Sin(t * 2f * Mathf.PI / beat * 0.25f));
            }

            // hand drums, 2 is the low "dha" and 1 the high "na", one 8-step pattern per bar
            int[] pat = { 2, 0, 1, 1, 2, 0, 1, 0 };
            for (int b = 0; b < bars * 8; b++)
            {
                float t0 = b * step;
                int p = pat[b % 8];
                if (p == 2) Drum(d, t0, 110f, 55f, 0.35f, 0.5f);
                else if (p == 1) Drum(d, t0, 420f, 380f, 0.08f, 0.22f);
                if (b % 2 == 1) Shaker(d, t0, 0.05f);
            }

            // normalise, then a gentle soft clip so stacked plucks and drums don't distort
            float peak = 0.001f;
            for (int i = 0; i < d.Length; i++) peak = Mathf.Max(peak, Mathf.Abs(d[i]));
            float g = 0.8f / peak;
            for (int i = 0; i < d.Length; i++) { float x = d[i] * g; d[i] = x / (1f + Mathf.Abs(x) * 0.3f); }
            return Make("music", d);
        }

        static void Pluck(float[] d, float start, float freq, float dur, float amp)
        {
            // Karplus-Strong: a noise burst in a delay line, averaged each pass, rings like a plucked string
            int s0 = (int)(start * Rate);
            int period = Mathf.Max(2, (int)(Rate / freq));
            var ring = new float[period];
            for (int i = 0; i < period; i++) ring[i] = Noise();
            int n = (int)(dur * Rate);
            int idx = 0;
            for (int i = 0; i < n; i++)
            {
                int next = (idx + 1) % period;
                float v = ring[idx];
                ring[idx] = (v + ring[next]) * 0.498f;
                idx = next;
                float env = i < 40 ? i / 40f : 1f;
                d[(s0 + i) % d.Length] += v * amp * env;   // tails wrap to the start, so the loop point doesn't click
            }
        }

        static void Drum(float[] d, float start, float f0, float f1, float dur, float amp)
        {
            int s0 = (int)(start * Rate);
            int n = (int)(dur * Rate);
            float ph = 0;
            for (int i = 0; i < n; i++)
            {
                float u = i / (float)n;
                ph += Mathf.Lerp(f0, f1, Mathf.Sqrt(u)) / Rate;
                d[(s0 + i) % d.Length] += Mathf.Sin(ph * Mathf.PI * 2f) * Mathf.Exp(-u * 5f) * amp;
            }
        }

        static void Shaker(float[] d, float start, float amp)
        {
            int s0 = (int)(start * Rate);
            int n = (int)(0.04f * Rate);
            float prev = 0;
            for (int i = 0; i < n; i++)
            {
                float u = i / (float)n;
                float x = Noise();
                float hp = x - prev; prev = x;
                d[(s0 + i) % d.Length] += hp * (1f - u) * amp;
            }
        }
    }
}
