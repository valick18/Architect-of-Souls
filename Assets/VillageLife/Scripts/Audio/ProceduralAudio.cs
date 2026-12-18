using UnityEngine;

namespace VillageLife.Audio
{
    /// <summary>
    /// Synthesizes every sound of the game in code (the project ships no audio assets).
    /// All generators are deterministic (seeded System.Random), mono, and normalized to a gentle peak.
    /// Loops are generated slightly longer than needed and the tail is equal-power crossfaded into the
    /// start, so they repeat without clicks. Call only from the main thread (AudioClip API).
    /// </summary>
    public static class ProceduralAudio
    {
        public const int AmbientRate = 22050;
        public const int SfxRate = 44100;
        public const float PeakTarget = 0.6f;
        public const float LoopCrossfadeSeconds = 0.2f;
        public const int ChordCount = 4;
        public const float ChordSeconds = 8f;
        /// <summary>Length of the baked fade-out at the end of each chord (the manager overlaps chords by this much).</summary>
        public const float ChordReleaseSeconds = 2.5f;

        const float TwoPi = Mathf.PI * 2f;

        // MIDI notes, lowest first. Day: C major (Cadd9, Am(add9), Fmaj7, G(add9)). Night: A minor, darker voicings.
        static readonly int[][] DayChords =
        {
            new[] { 48, 55, 64, 67, 74 },
            new[] { 45, 52, 60, 64, 71 },
            new[] { 41, 53, 57, 64, 69 },
            new[] { 43, 50, 59, 62, 69 }
        };
        static readonly int[][] NightChords =
        {
            new[] { 45, 52, 60, 67, 71 },
            new[] { 41, 48, 57, 64, 67 },
            new[] { 38, 45, 53, 57, 64 },
            new[] { 40, 47, 55, 62, 67 }
        };

        // ================= helpers =================

        static float Noise(System.Random r) => (float)(r.NextDouble() * 2.0 - 1.0);
        static float Rand(System.Random r, float min, float max) => min + (float)r.NextDouble() * (max - min);

        /// <summary>One-pole low-pass coefficient for a cutoff in Hz.</summary>
        static float Coef(float cutoff, int rate) => 1f - Mathf.Exp(-TwoPi * cutoff / rate);

        static float Smooth01(float x)
        {
            x = Mathf.Clamp01(x);
            return x * x * (3f - 2f * x);
        }

        static float MidiToHz(int note) => 440f * Mathf.Pow(2f, (note - 69) / 12f);

        /// <summary>Removes NaN/Inf, then scales so the absolute peak equals <paramref name="peak"/>.</summary>
        static void Normalize(float[] d, float peak)
        {
            float max = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float v = d[i];
                if (float.IsNaN(v) || float.IsInfinity(v)) { d[i] = 0f; continue; }
                float a = v < 0f ? -v : v;
                if (a > max) max = a;
            }
            if (max < 1e-6f) return;
            float k = peak / max;
            for (int i = 0; i < d.Length; i++) d[i] *= k;
        }

        /// <summary>Linear fade-in and fade-out (seconds) so one-shots start and end at exactly zero.</summary>
        static void FadeEdges(float[] d, int rate, float fadeIn, float fadeOut)
        {
            int a = Mathf.Min(d.Length, Mathf.Max(1, (int)(fadeIn * rate)));
            for (int i = 0; i < a; i++) d[i] *= i / (float)a;
            int b = Mathf.Min(d.Length, Mathf.Max(1, (int)(fadeOut * rate)));
            for (int i = 0; i < b; i++) d[d.Length - 1 - i] *= i / (float)b;
        }

        /// <summary>
        /// src holds loopLength + crossfade samples. The extra tail is equal-power crossfaded into the start:
        /// out[0] ~= src[loopLength], which continues src[loopLength - 1] = out[loopLength - 1] (seamless wrap).
        /// </summary>
        static float[] MakeLoop(float[] src, int loopLength, int crossfade)
        {
            var dst = new float[loopLength];
            System.Array.Copy(src, dst, loopLength);
            for (int i = 0; i < crossfade; i++)
            {
                float u = (i + 0.5f) / crossfade;
                float fadeIn = Mathf.Sin(u * Mathf.PI * 0.5f);
                float fadeOut = Mathf.Cos(u * Mathf.PI * 0.5f);
                dst[i] = src[i] * fadeIn + src[loopLength + i] * fadeOut;
            }
            return dst;
        }

        static AudioClip ToClip(string name, float[] data, int rate)
        {
            var clip = AudioClip.Create(name, data.Length, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        static float[] LoopBuffer(float seconds, int rate, out int loopLength, out int crossfade)
        {
            loopLength = (int)(seconds * rate);
            crossfade = (int)(LoopCrossfadeSeconds * rate);
            return new float[loopLength + crossfade];
        }

        static AudioClip FinishLoop(string name, float[] buf, int loopLength, int crossfade, int rate, float peak)
        {
            var loop = MakeLoop(buf, loopLength, crossfade);
            Normalize(loop, peak);
            return ToClip(name, loop, rate);
        }

        static AudioClip FinishShot(string name, float[] buf, int rate, float peak, float fadeIn, float fadeOut)
        {
            Normalize(buf, peak);
            FadeEdges(buf, rate, fadeIn, fadeOut);
            return ToClip(name, buf, rate);
        }

        /// <summary>Adds a short sine sweep (with harmonics below Nyquist) shaped by a sin^2 window.</summary>
        static void AddChirp(float[] buf, int rate, float start, float length, float f0, float f1, float amp)
        {
            int s0 = (int)(start * rate);
            int count = Mathf.Max(2, (int)(length * rate));
            float nyq = rate * 0.45f;
            float phase = 0f;
            for (int j = 0; j < count; j++)
            {
                int idx = s0 + j;
                if (idx < 0) continue;
                if (idx >= buf.Length) break;
                float u = j / (float)count;
                float f = f0 * Mathf.Pow(f1 / f0, u);
                phase += TwoPi * f / rate;
                if (phase > TwoPi) phase -= TwoPi;
                float w = Mathf.Sin(Mathf.PI * u);
                float s = Mathf.Sin(phase);
                if (2f * f < nyq) s += 0.25f * Mathf.Sin(2f * phase);
                if (3f * f < nyq) s += 0.08f * Mathf.Sin(3f * phase);
                buf[idx] += amp * w * w * s;
            }
        }

        /// <summary>Adds an exponentially decaying sine (droplet, snap, bubble) with a tiny attack.</summary>
        static void AddPing(float[] buf, int rate, float start, float freq, float tau, float amp, float glide)
        {
            int s0 = (int)(start * rate);
            int count = (int)(tau * 5f * rate);
            int attack = Mathf.Max(1, rate / 1000);
            float phase = 0f;
            for (int j = 0; j < count; j++)
            {
                int idx = s0 + j;
                if (idx < 0) continue;
                if (idx >= buf.Length) break;
                float t = j / (float)rate;
                float f = freq * (1f + glide * (j / (float)count));
                phase += TwoPi * f / rate;
                if (phase > TwoPi) phase -= TwoPi;
                float env = Mathf.Exp(-t / tau) * Mathf.Min(1f, j / (float)attack);
                buf[idx] += amp * env * Mathf.Sin(phase);
            }
        }

        static float PolyBlep(float t, float dt)
        {
            if (t < dt) { t /= dt; return t + t - t * t - 1f; }
            if (t > 1f - dt) { t = (t - 1f) / dt; return t * t + t + t + 1f; }
            return 0f;
        }

        // ================= ambient loops =================

        /// <summary>Filtered noise whose brightness and level follow slow gusts. ~6 s loop.</summary>
        public static AudioClip Wind(int seed)
        {
            const int rate = AmbientRate;
            const float seconds = 6f;
            var r = new System.Random(seed);
            var buf = LoopBuffer(seconds, rate, out int n, out int x);
            float p1 = Rand(r, 0f, TwoPi), p2 = Rand(r, 0f, TwoPi), p3 = Rand(r, 0f, TwoPi);
            float lp1 = 0f, lp2 = 0f, low = 0f;
            float aLow = Coef(90f, rate);
            int pre = rate / 10;
            for (int i = -pre; i < buf.Length; i++)
            {
                float t = Mathf.Max(0, i) / (float)rate;
                float gust = 0.55f + 0.22f * Mathf.Sin(TwoPi * t / seconds + p1)
                                   + 0.15f * Mathf.Sin(TwoPi * t * 0.41f + p2)
                                   + 0.08f * Mathf.Sin(TwoPi * t * 1.3f + p3);
                float a = Coef(220f + 650f * gust, rate);
                lp1 += a * (Noise(r) - lp1);
                lp2 += a * (lp1 - lp2);
                low += aLow * (lp2 - low);
                if (i >= 0) buf[i] = (lp2 - low * 0.8f) * gust;
            }
            return FinishLoop("VL_Wind", buf, n, x, rate, PeakTarget);
        }

        /// <summary>Sparse, calm bird phrases: 2-4 short sine sweeps with generous quiet gaps. ~18 s loop.</summary>
        public static AudioClip Birds(int seed)
        {
            const int rate = AmbientRate;
            const float seconds = 18f;
            var r = new System.Random(seed);
            var buf = LoopBuffer(seconds, rate, out int n, out int x);
            float total = buf.Length / (float)rate;
            float t0 = Rand(r, 1.2f, 3.0f);
            while (t0 < total - 0.6f)
            {
                int notes = 2 + r.Next(3);
                float baseF = Rand(r, 2300f, 3900f);
                float len = Rand(r, 0.05f, 0.12f);
                float gap = Rand(r, 0.04f, 0.09f);
                float amp = Rand(r, 0.30f, 0.85f);
                float step = r.NextDouble() < 0.5 ? 1.06f : 0.95f;
                bool rising = r.NextDouble() < 0.5;
                float f = baseF;
                float s = t0;
                for (int k = 0; k < notes; k++)
                {
                    float f1 = rising ? f * Rand(r, 1.14f, 1.32f) : f * Rand(r, 0.74f, 0.88f);
                    AddChirp(buf, rate, s, len * Rand(r, 0.8f, 1.2f), f, f1, amp * Rand(r, 0.7f, 1f));
                    s += len + gap;
                    f *= step;
                }
                t0 = s + Rand(r, 2.8f, 6.5f);
            }
            return FinishLoop("VL_Birds", buf, n, x, rate, PeakTarget);
        }

        /// <summary>Night crickets: trains of short pulses of a ~4.5 kHz sine, three insects. ~6 s loop.</summary>
        public static AudioClip Crickets(int seed)
        {
            const int rate = AmbientRate;
            const float seconds = 6f;
            var r = new System.Random(seed);
            var buf = LoopBuffer(seconds, rate, out int n, out int x);
            float total = buf.Length / (float)rate;
            float[] carrier = { 4500f, 4280f, 4760f };
            float[] chirpRate = { 2.3f, 2.9f, 1.7f };
            int[] pulses = { 3, 4, 3 };
            float[] amps = { 1f, 0.6f, 0.45f };
            const float pulseLen = 0.014f, pulseGap = 0.009f;
            int pulseSamples = (int)(pulseLen * rate);
            for (int c = 0; c < carrier.Length; c++)
            {
                float t = Rand(r, 0f, 0.5f);
                float phase = Rand(r, 0f, TwoPi);
                double w = 2.0 * System.Math.PI * carrier[c] / rate;
                while (t < total)
                {
                    float chirpAmp = amps[c] * Rand(r, 0.75f, 1f);
                    for (int p = 0; p < pulses[c]; p++)
                    {
                        int s0 = (int)((t + p * (pulseLen + pulseGap)) * rate);
                        for (int j = 0; j < pulseSamples; j++)
                        {
                            int idx = s0 + j;
                            if (idx >= buf.Length) break;
                            float u = Mathf.Sin(Mathf.PI * j / pulseSamples);
                            buf[idx] += chirpAmp * u * u * (float)System.Math.Sin(phase + w * (double)idx);   // double: no phase jitter at large idx
                        }
                    }
                    t += 1f / chirpRate[c] * Rand(r, 0.9f, 1.1f);
                    if (r.NextDouble() < 0.12) t += Rand(r, 0.4f, 1.2f); // occasional pause
                }
            }
            return FinishLoop("VL_Crickets", buf, n, x, rate, PeakTarget);
        }

        /// <summary>Dense band-limited noise with slow patter modulation plus sparse droplet pings. ~6 s loop.</summary>
        public static AudioClip Rain(int seed)
        {
            const int rate = AmbientRate;
            const float seconds = 6f;
            var r = new System.Random(seed);
            var buf = LoopBuffer(seconds, rate, out int n, out int x);
            float aHi = Coef(3200f, rate), aLo = Coef(450f, rate), aMod = Coef(3f, rate);
            float h1 = 0f, h2 = 0f, l1 = 0f, mod = 0f;
            int pre = rate / 10;
            for (int i = -pre; i < buf.Length; i++)
            {
                float w = Noise(r);
                h1 += aHi * (w - h1);
                h2 += aHi * (h1 - h2);
                l1 += aLo * (h2 - l1);
                mod += aMod * (Noise(r) - mod);
                if (i >= 0) buf[i] = (h2 - l1) * (1f + 12f * mod);
            }
            Normalize(buf, 0.5f);
            float total = buf.Length / (float)rate;
            int drops = (int)(total * 30f);
            for (int d = 0; d < drops; d++)
                AddPing(buf, rate, Rand(r, 0f, total), Rand(r, 1700f, 4200f), Rand(r, 0.006f, 0.018f), Rand(r, 0.05f, 0.16f), -0.25f);
            return FinishLoop("VL_Rain", buf, n, x, rate, PeakTarget);
        }

        /// <summary>Campfire: low breathing rumble, faint hiss and irregular crackle pops. ~6 s loop.</summary>
        public static AudioClip Fire(int seed)
        {
            const int rate = AmbientRate;
            const float seconds = 6f;
            var r = new System.Random(seed);
            var buf = LoopBuffer(seconds, rate, out int n, out int x);
            float aR = Coef(130f, rate), aMod = Coef(1.5f, rate), aHiss = Coef(5000f, rate), aHissLo = Coef(1800f, rate);
            float r1 = 0f, r2 = 0f, mod = 0f, hs = 0f, hsl = 0f;
            int pre = rate / 5;
            for (int i = -pre; i < buf.Length; i++)
            {
                float w = Noise(r);
                r1 += aR * (w - r1);
                r2 += aR * (r1 - r2);
                mod += aMod * (Noise(r) - mod);
                hs += aHiss * (Noise(r) - hs);
                hsl += aHissLo * (hs - hsl);
                if (i >= 0) buf[i] = r2 * 9f * (1f + 22f * mod) + (hs - hsl) * 0.05f;
            }
            Normalize(buf, 0.3f);

            // Crackles: noise bursts of a few ms, mostly small with occasional brighter pops and resonant snaps.
            float total = buf.Length / (float)rate;
            float t = 0f;
            while (t < total)
            {
                t += -Mathf.Log(Mathf.Max(1e-4f, (float)r.NextDouble())) / 14f;   // Poisson, ~14 per second
                float u = (float)r.NextDouble();
                float amp = 0.08f + 0.55f * u * u * u;
                float decay = Rand(r, 0.0015f, 0.006f);
                int s0 = (int)(t * rate);
                int count = (int)(decay * 5f * rate);
                float prev = 0f;
                for (int j = 0; j < count; j++)
                {
                    int idx = s0 + j;
                    if (idx >= buf.Length) break;
                    float nz = Noise(r);
                    float hp = nz - prev;   // first difference = bright high-pass
                    prev = nz;
                    float env = Mathf.Exp(-j / (decay * rate)) * Mathf.Min(1f, j / 6f);
                    buf[idx] += amp * 0.5f * hp * env;
                }
                if (r.NextDouble() < 0.15) AddPing(buf, rate, t, Rand(r, 900f, 2600f), Rand(r, 0.002f, 0.005f), amp * 0.6f, 0f);
            }
            return FinishLoop("VL_Fire", buf, n, x, rate, PeakTarget);
        }

        // ================= one-shots =================

        /// <summary>Axe into wood: low thud with a falling pitch, woody body resonances and a short noise burst.</summary>
        public static AudioClip Chop(int seed)
        {
            const int rate = SfxRate;
            var r = new System.Random(seed);
            var buf = new float[(int)(0.5f * rate)];
            float phase = 0f, lp = 0f, aLp = Coef(2400f, rate);
            for (int i = 0; i < buf.Length; i++)
            {
                float t = i / (float)rate;
                float f = 92f + 45f * Mathf.Exp(-t / 0.03f);
                phase += TwoPi * f / rate;
                if (phase > TwoPi) phase -= TwoPi;
                float thump = Mathf.Sin(phase) * Mathf.Exp(-t / 0.085f);
                float wood = 0.45f * Mathf.Sin(TwoPi * 430f * t) * Mathf.Exp(-t / 0.045f)
                           + 0.22f * Mathf.Sin(TwoPi * 715f * t) * Mathf.Exp(-t / 0.028f);
                lp += aLp * (Noise(r) - lp);
                float burst = 1.4f * lp * Mathf.Exp(-t / 0.018f);
                buf[i] = thump + wood + burst;
            }
            return FinishShot("VL_Chop", buf, rate, PeakTarget, 0.0015f, 0.03f);
        }

        /// <summary>Hammer knock on timber: two bright decaying partials, a low thump and a tiny click.</summary>
        public static AudioClip Hammer(int seed)
        {
            const int rate = SfxRate;
            var r = new System.Random(seed);
            var buf = new float[(int)(0.35f * rate)];
            float lp = 0f, aLp = Coef(5000f, rate);
            for (int i = 0; i < buf.Length; i++)
            {
                float t = i / (float)rate;
                float knock = Mathf.Sin(TwoPi * 520f * t) * Mathf.Exp(-t / 0.035f)
                            + 0.5f * Mathf.Sin(TwoPi * 1270f * t) * Mathf.Exp(-t / 0.018f)
                            + 0.2f * Mathf.Sin(TwoPi * 2380f * t) * Mathf.Exp(-t / 0.01f);
                float thump = 0.6f * Mathf.Sin(TwoPi * 150f * t) * Mathf.Exp(-t / 0.04f);
                lp += aLp * (Noise(r) - lp);
                float click = 0.8f * lp * Mathf.Exp(-t / 0.003f);
                buf[i] = knock + thump + click;
            }
            return FinishShot("VL_Hammer", buf, rate, 0.55f, 0.0008f, 0.03f);
        }

        /// <summary>Soft leafy rustle: a few overlapping grains of band-passed noise.</summary>
        public static AudioClip Gather(int seed)
        {
            const int rate = SfxRate;
            var r = new System.Random(seed);
            var buf = new float[(int)(0.6f * rate)];
            var env = new float[buf.Length];
            float total = buf.Length / (float)rate;
            int grains = 4 + r.Next(3);
            for (int g = 0; g < grains; g++)
            {
                float start = Rand(r, 0f, total * 0.7f);
                float len = Rand(r, 0.05f, 0.14f);
                float amp = Rand(r, 0.4f, 1f);
                int s0 = (int)(start * rate), count = (int)(len * rate);
                for (int j = 0; j < count && s0 + j < env.Length; j++)
                {
                    float u = Mathf.Sin(Mathf.PI * j / count);
                    env[s0 + j] += amp * u * u;
                }
            }
            float h1 = 0f, h2 = 0f, l1 = 0f, aHi = Coef(4500f, rate), aLo = Coef(1100f, rate);
            for (int i = 0; i < buf.Length; i++)
            {
                h1 += aHi * (Noise(r) - h1);
                h2 += aHi * (h1 - h2);
                l1 += aLo * (h2 - l1);
                buf[i] = (h2 - l1) * env[i];
            }
            return FinishShot("VL_Gather", buf, rate, 0.45f, 0.004f, 0.04f);
        }

        /// <summary>Water splash: noise with a falling low-pass sweep, a smaller second splash and bubble blips.</summary>
        public static AudioClip Splash(int seed)
        {
            const int rate = SfxRate;
            var r = new System.Random(seed);
            var buf = new float[(int)(0.9f * rate)];
            float l1 = 0f, l2 = 0f;
            for (int i = 0; i < buf.Length; i++)
            {
                float t = i / (float)rate;
                float a = Coef(500f + 4500f * Mathf.Exp(-t / 0.15f), rate);
                l1 += a * (Noise(r) - l1);
                l2 += a * (l1 - l2);
                float t2 = t - 0.12f;
                float env = Mathf.Min(1f, t / 0.006f) * Mathf.Exp(-t / 0.17f)
                          + (t2 > 0f ? 0.45f * Mathf.Min(1f, t2 / 0.01f) * Mathf.Exp(-t2 / 0.12f) : 0f);
                buf[i] = l2 * env;
            }
            Normalize(buf, 0.6f);
            int bubbles = 4 + r.Next(3);
            for (int b = 0; b < bubbles; b++)
                AddPing(buf, rate, Rand(r, 0.06f, 0.55f), Rand(r, 450f, 900f), Rand(r, 0.012f, 0.025f), Rand(r, 0.12f, 0.28f), 0.8f);
            return FinishShot("VL_Splash", buf, rate, PeakTarget, 0.002f, 0.08f);
        }

        /// <summary>Divine bell: inharmonic sine partials, higher ones decaying faster, gentle beating.</summary>
        public static AudioClip Chime(int seed)
        {
            const int rate = SfxRate;
            var r = new System.Random(seed);
            var buf = new float[(int)(1.45f * rate)];
            float baseF = 660f;
            float[] ratio = { 1f, 1.003f, 2f, 2.76f, 3.9f, 5.4f };
            float[] amp = { 1f, 0.35f, 0.55f, 0.4f, 0.22f, 0.12f };
            float[] tau = { 0.75f, 0.7f, 0.5f, 0.38f, 0.26f, 0.17f };
            float[] ph = new float[ratio.Length];
            for (int p = 0; p < ph.Length; p++) ph[p] = Rand(r, 0f, TwoPi);
            for (int i = 0; i < buf.Length; i++)
            {
                float t = i / (float)rate;
                float s = 0f;
                for (int p = 0; p < ratio.Length; p++)
                    s += amp[p] * Mathf.Exp(-t / tau[p]) * Mathf.Sin(TwoPi * baseF * ratio[p] * t + ph[p]);
                buf[i] = s;
            }
            return FinishShot("VL_Chime", buf, rate, PeakTarget, 0.002f, 0.25f);
        }

        /// <summary>Thunder: bright crack at the start followed by a long, slowly modulated low rumble.</summary>
        public static AudioClip Thunder(int seed)
        {
            const int rate = AmbientRate;
            var r = new System.Random(seed);
            int count = (int)(1.45f * rate);
            var crack = new float[count];
            var rumble = new float[count];
            float c1 = 0f, aC = Coef(1500f, rate);
            float r1 = 0f, r2 = 0f, mod = 0f, aR = Coef(95f, rate), aMod = Coef(4f, rate);
            float sub = Rand(r, 0.03f, 0.12f);
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)rate;
                float w = Noise(r);
                c1 += aC * (w - c1);
                float ts = t - sub;
                float cenv = Mathf.Min(1f, t / 0.002f) * Mathf.Exp(-t / 0.05f)
                           + (ts > 0f ? 0.6f * Mathf.Exp(-ts / 0.07f) : 0f);
                crack[i] = (w - c1) * cenv;
                r1 += aR * (Noise(r) - r1);
                r2 += aR * (r1 - r2);
                mod += aMod * (Noise(r) - mod);
                float renv = (1f - Mathf.Exp(-t / 0.08f)) * Mathf.Exp(-t / 0.55f);
                rumble[i] = r2 * renv * (1f + 15f * mod);
            }
            Normalize(crack, 0.45f);
            Normalize(rumble, 1f);
            for (int i = 0; i < count; i++) rumble[i] += crack[i];
            return FinishShot("VL_Thunder", rumble, rate, PeakTarget, 0.001f, 0.3f);
        }

        /// <summary>Stage 19: a spade biting into soil: a dull scrape of low noise, a soft thud and crumbling earth.</summary>
        public static AudioClip Dig(int seed)
        {
            const int rate = SfxRate;
            var r = new System.Random(seed);
            var buf = new float[(int)(0.55f * rate)];
            float lp = 0f, lp2 = 0f, a1 = Coef(900f, rate), a2 = Coef(300f, rate);
            for (int i = 0; i < buf.Length; i++)
            {
                float t = i / (float)rate;
                float n = Noise(r);
                lp += a1 * (n - lp);
                lp2 += a2 * (n - lp2);
                float scrape = lp * Mathf.Exp(-t / 0.12f) * Mathf.Min(1f, t / 0.01f);
                float thud = 0.7f * Mathf.Sin(TwoPi * 85f * t) * Mathf.Exp(-t / 0.06f);
                float crumble = 0.5f * lp2 * (t > 0.18f ? Mathf.Exp(-(t - 0.18f) / 0.15f) * (0.5f + 0.5f * Mathf.Sin(t * 140f)) : 0f);
                buf[i] = scrape + thud + crumble;
            }
            return FinishShot("VL_Dig", buf, rate, 0.5f, 0.002f, 0.05f);
        }

        /// <summary>Stage 19: a stone set on stone: a hard click and two short rocky partials.</summary>
        public static AudioClip StoneKnock(int seed)
        {
            const int rate = SfxRate;
            var r = new System.Random(seed);
            var buf = new float[(int)(0.3f * rate)];
            float lp = 0f, a = Coef(3500f, rate);
            for (int i = 0; i < buf.Length; i++)
            {
                float t = i / (float)rate;
                lp += a * (Noise(r) - lp);
                float knock = Mathf.Sin(TwoPi * 760f * t) * Mathf.Exp(-t / 0.02f) + 0.6f * Mathf.Sin(TwoPi * 1830f * t) * Mathf.Exp(-t / 0.012f);
                buf[i] = knock + 1.2f * lp * Mathf.Exp(-t / 0.006f) + 0.4f * Mathf.Sin(TwoPi * 210f * t) * Mathf.Exp(-t / 0.03f);
            }
            return FinishShot("VL_Stone", buf, rate, 0.5f, 0.0006f, 0.03f);
        }

        /// <summary>Stage 19: the howl of a falling comet: band-passed roaring noise that rises and swells.</summary>
        public static AudioClip Whoosh(int seed)
        {
            const int rate = AmbientRate;
            var r = new System.Random(seed);
            var buf = new float[(int)(2.2f * rate)];
            float lp = 0f, lp2 = 0f;
            for (int i = 0; i < buf.Length; i++)
            {
                float t = i / (float)rate, k = t / 2.2f;
                float cut = Mathf.Lerp(300f, 2600f, k * k);
                lp += Coef(cut, rate) * (Noise(r) - lp);
                lp2 += Coef(cut * 0.4f, rate) * (lp - lp2);
                float env = Mathf.Pow(k, 1.6f) * (k < 0.95f ? 1f : (1f - k) / 0.05f);
                buf[i] = (lp - lp2) * env * (1f + 0.3f * Mathf.Sin(t * 35f));
            }
            return FinishShot("VL_Whoosh", buf, rate, 0.55f, 0.05f, 0.05f);
        }

        /// <summary>Stage 19: crackling flames: random sharp ticks over a soft hiss.</summary>
        public static AudioClip Crackle(int seed)
        {
            const int rate = SfxRate;
            var r = new System.Random(seed);
            var buf = new float[(int)(0.9f * rate)];
            float hiss = 0f, a = Coef(2500f, rate), tick = 0f;
            for (int i = 0; i < buf.Length; i++)
            {
                float t = i / (float)rate;
                hiss += a * (Noise(r) - hiss);
                if (r.NextDouble() < 0.0015) tick = 1f;
                tick *= 0.93f;
                buf[i] = 0.25f * hiss * Mathf.Exp(-t / 0.6f) + tick * Noise(r);
            }
            return FinishShot("VL_Crackle", buf, rate, 0.45f, 0.002f, 0.1f);
        }

        /// <summary>Birth: gentle rising C-major-pentatonic arpeggio (C5 E5 G5 C6).</summary>
        public static AudioClip Birth(int seed)
        {
            const int rate = SfxRate;
            var buf = new float[(int)(1.2f * rate)];
            int[] notes = { 72, 76, 79, 84 };
            float[] amps = { 0.8f, 0.75f, 0.7f, 0.75f };
            for (int k = 0; k < notes.Length; k++)
            {
                float f = MidiToHz(notes[k]);
                int s0 = (int)(k * 0.13f * rate);
                for (int i = s0; i < buf.Length; i++)
                {
                    float t = (i - s0) / (float)rate;
                    float env = Mathf.Min(1f, t / 0.006f) * Mathf.Exp(-t / 0.32f);
                    float ph = TwoPi * f * t;
                    buf[i] += amps[k] * env * (Mathf.Sin(ph) + 0.25f * Mathf.Sin(2f * ph) + 0.08f * Mathf.Sin(3f * ph));
                }
            }
            return FinishShot("VL_Birth", buf, rate, 0.55f, 0.002f, 0.15f);
        }

        /// <summary>Death: soft low tone gliding down from C4 to G3 with a sub octave and slow vibrato.</summary>
        public static AudioClip Death(int seed)
        {
            const int rate = AmbientRate;
            const float seconds = 1.4f;
            var buf = new float[(int)(seconds * rate)];
            float f0 = MidiToHz(60), f1 = MidiToHz(55);
            float phase = 0f, lp = 0f, aLp = Coef(900f, rate);
            for (int i = 0; i < buf.Length; i++)
            {
                float t = i / (float)rate;
                float u = t / seconds;
                float f = f0 * Mathf.Pow(f1 / f0, Smooth01(u * 1.4f)) * (1f + 0.004f * Mathf.Sin(TwoPi * 4.5f * t));
                phase += TwoPi * f / rate;
                if (phase > TwoPi * 2f) phase -= TwoPi * 2f;   // wrap on 4*pi so the 0.5*phase sub stays continuous
                float s = Mathf.Sin(phase) + 0.15f * Mathf.Sin(2f * phase) + 0.35f * Mathf.Sin(0.5f * phase);
                float env = Smooth01(t / 0.12f) * Mathf.Pow(1f - u, 1.5f);
                lp += aLp * (s * env - lp);
                buf[i] = lp;
            }
            return FinishShot("VL_Death", buf, rate, 0.5f, 0.005f, 0.1f);
        }

        /// <summary>Tiny UI tick.</summary>
        public static AudioClip UiClick(int seed)
        {
            const int rate = SfxRate;
            var r = new System.Random(seed);
            var buf = new float[(int)(0.035f * rate)];
            for (int i = 0; i < buf.Length; i++)
            {
                float t = i / (float)rate;
                buf[i] = Mathf.Sin(TwoPi * 1900f * t) * Mathf.Exp(-t / 0.0045f) + 0.15f * Noise(r) * Mathf.Exp(-t / 0.0015f);
            }
            return FinishShot("VL_UiClick", buf, rate, 0.4f, 0.0003f, 0.008f);
        }

        // ================= music =================

        /// <summary>
        /// One warm pad chord (~8 s): detuned band-limited saws plus sines through a two-pole low-pass whose cutoff
        /// opens slowly, a soft sine bass, slow attack and a baked release (<see cref="ChordReleaseSeconds"/>).
        /// index 0..ChordCount-1; night = softer minor variant. Starts and ends at silence.
        /// </summary>
        public static AudioClip MusicChord(int index, bool night, int seed)
        {
            const int rate = AmbientRate;
            const float seconds = ChordSeconds;
            var notes = (night ? NightChords : DayChords)[Mathf.Clamp(index, 0, ChordCount - 1)];
            var r = new System.Random(seed + index * 31 + (night ? 1000 : 0));
            var buf = new float[(int)(seconds * rate)];
            int voices = notes.Length;
            float sawMix = night ? 0.35f : 0.55f;
            float baseCut = night ? 650f : 1050f;

            // Per voice: two saw phases (detuned), one sine phase, increments.
            var sawA = new float[voices];
            var sawB = new float[voices];
            var incA = new float[voices];
            var incB = new float[voices];
            var sinPh = new float[voices];
            var sinInc = new float[voices];
            var gain = new float[voices];
            for (int v = 0; v < voices; v++)
            {
                float f = MidiToHz(notes[v]);
                float cents = Rand(r, 3f, 7f);
                incA[v] = f * Mathf.Pow(2f, cents / 1200f) / rate;
                incB[v] = f * Mathf.Pow(2f, -cents / 1200f) / rate;
                sawA[v] = (float)r.NextDouble();
                sawB[v] = (float)r.NextDouble();
                sinPh[v] = Rand(r, 0f, TwoPi);
                sinInc[v] = TwoPi * f / rate;
                gain[v] = v == 0 ? 0.9f : 0.55f - 0.04f * v;   // bass a bit stronger, top voices softer
            }
            float l1 = 0f, l2 = 0f;
            float lfoPh = Rand(r, 0f, TwoPi);
            for (int i = 0; i < buf.Length; i++)
            {
                float t = i / (float)rate;
                float s = 0f;
                for (int v = 0; v < voices; v++)
                {
                    float sine = Mathf.Sin(sinPh[v]);
                    sinPh[v] += sinInc[v];
                    if (sinPh[v] > TwoPi) sinPh[v] -= TwoPi;
                    if (v == 0)
                    {
                        s += gain[v] * (sine + 0.12f * Mathf.Sin(2f * sinPh[v]));   // bass: pure, no saw
                        continue;
                    }
                    float a = sawA[v], b = sawB[v];
                    float saw = (2f * a - 1f - PolyBlep(a, incA[v])) + (2f * b - 1f - PolyBlep(b, incB[v]));
                    a += incA[v]; if (a >= 1f) a -= 1f;
                    b += incB[v]; if (b >= 1f) b -= 1f;
                    sawA[v] = a; sawB[v] = b;
                    s += gain[v] * (sawMix * 0.5f * saw + (1f - sawMix) * sine);
                }
                float cutoff = baseCut * (0.65f + 0.45f * Mathf.Sin(Mathf.PI * t / seconds) + 0.06f * Mathf.Sin(TwoPi * 0.23f * t + lfoPh));
                float c = Coef(cutoff, rate);
                l1 += c * (s - l1);
                l2 += c * (l1 - l2);
                float env = Smooth01(t / 1.8f) * Smooth01((seconds - t) / ChordReleaseSeconds);
                buf[i] = l2 * env;
            }
            Normalize(buf, night ? 0.45f : PeakTarget);
            FadeEdges(buf, rate, 0.01f, 0.01f);
            return ToClip((night ? "VL_MusicNight_" : "VL_MusicDay_") + index, buf, rate);
        }

        /// <summary>Stage 54: serene celestial/cosmic soundscape for Universe Creation &amp; Main Menu (replaces earthly birds/water).</summary>
        public static AudioClip CosmicAmbience54(int seed)
        {
            const int rate = 22050;
            const float seconds = 16f;
            int n = (int)(rate * seconds);
            var buf = new float[n];
            // Deep cosmic D-major9 shimmer pad (D2, A2, D3, F#3, A3, E4) with slow breathing swell & gentle star chimes
            float[] freqs = { 73.42f, 110.00f, 146.83f, 185.00f, 220.00f, 329.63f };
            float[] amps = { 0.34f, 0.24f, 0.22f, 0.14f, 0.12f, 0.08f };
            float[] chimeTimes = { 1.8f, 5.2f, 8.9f, 12.4f };
            float[] chimeFreqs = { 587.33f, 880.00f, 659.25f, 1174.66f };
            var rng = new System.Random(seed);
            float[] phases = new float[freqs.Length];
            for (int v = 0; v < freqs.Length; v++) phases[v] = (float)rng.NextDouble() * TwoPi;

            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                float pad = 0f;
                for (int v = 0; v < freqs.Length; v++)
                {
                    float swell = 0.65f + 0.35f * Mathf.Sin(TwoPi * (0.0625f * (v % 3 + 1)) * t + phases[v]);
                    float detune = 1f + 0.0022f * Mathf.Sin(TwoPi * 0.125f * t + v);
                    pad += amps[v] * swell * Mathf.Sin(TwoPi * freqs[v] * detune * t + phases[v]);
                }
                // Soft shimmering star bells
                float chimes = 0f;
                for (int c = 0; c < chimeTimes.Length; c++)
                {
                    float dt = t - chimeTimes[c];
                    if (dt > 0f && dt < 3.6f)
                    {
                        float env = Mathf.Exp(-dt * 1.15f) * Smooth01(dt / 0.08f);
                        chimes += 0.14f * env * (Mathf.Sin(TwoPi * chimeFreqs[c] * dt) + 0.35f * Mathf.Sin(TwoPi * chimeFreqs[c] * 2.002f * dt));
                    }
                }
                buf[i] = pad + chimes;
            }
            Normalize(buf, 0.55f);
            FadeEdges(buf, rate, 0.18f, 0.18f);
            return ToClip("VL_CosmicAmbience54", buf, rate);
        }

        /// <summary>Stage 74 (report 004651): Authentic firework shell explosion — deep punchy airburst boom + cascading high-frequency sparkle crackle!</summary>
        public static AudioClip Firework(int seed)
        {
            const int rate = 22050;
            int n = (int)(1.35f * rate);
            var buf = new float[n];
            var rng = new System.Random(seed);
            float lp = 0f, lp2 = 0f;
            float cLow = Coef(180f, rate), cMid = Coef(950f, rate);

            // Pre-generate 22 crisp crackle pop times in the tail (0.18s..1.15s)
            float[] pops = new float[22];
            for (int k = 0; k < pops.Length; k++) pops[k] = Rand(rng, 0.14f, 1.15f);

            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                float nz = Noise(rng);
                lp += (nz - lp) * cLow;
                lp2 += (nz - lp2) * cMid;

                // 1. Punchy airburst thump (0..0.38s) with falling sub-bass pitch
                float boomEnv = Mathf.Exp(-t * 9.5f) * Smooth01(t / 0.006f);
                float thump = Mathf.Sin(TwoPi * (78f * Mathf.Exp(-t * 4.5f) + 28f) * t) * boomEnv * 1.15f;
                float blast = (lp * 0.9f + lp2 * 0.55f) * Mathf.Exp(-t * 5.2f) * Smooth01(t / 0.008f);

                // 2. Sparkling high-frequency sizzle & crackle pops
                float sizzle = (nz - lp2) * 0.32f * Mathf.Exp(-Mathf.Max(0f, t - 0.08f) * 2.8f) * Smooth01(t / 0.06f);
                float crackle = 0f;
                for (int k = 0; k < pops.Length; k++)
                {
                    float dt = t - pops[k];
                    if (dt > 0f && dt < 0.022f)
                        crackle += nz * Mathf.Exp(-dt * 180f) * 0.65f;
                }
                buf[i] = thump + blast + sizzle + crackle;
            }
            Normalize(buf, 0.92f);
            FadeEdges(buf, rate, 0.003f, 0.08f);
            return ToClip("VL_Firework74", buf, rate);
        }

        /// <summary>Stage 82: Crisp, punchy firearm gunshot — instant muzzle crack + tight barrel thump + short outdoor tail.</summary>
        public static AudioClip Gunshot(int seed)
        {
            const int rate = 22050;
            int n = (int)(0.24f * rate);
            var buf = new float[n];
            var rng = new System.Random(seed);
            float lpLow = 0f, lpMid = 0f, lpHi = 0f;
            float cLow = Coef(260f, rate), cMid = Coef(1500f, rate), cHi = Coef(4800f, rate);

            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                float nz = Noise(rng);
                lpLow += (nz - lpLow) * cLow;
                lpMid += (nz - lpMid) * cMid;
                lpHi += (nz - lpHi) * cHi;

                // 1. Instant supersonic muzzle crack (0..18ms)
                float attack = Smooth01(t / 0.0007f);
                float crack = (lpHi - lpLow) * Mathf.Exp(-t * 135f) * attack * 1.55f;

                // 2. Tight low-mid barrel pressure punch (0..55ms)
                float punchFreq = 58f + 140f * Mathf.Exp(-t * 55f);
                float punch = Mathf.Sin(TwoPi * punchFreq * t) * Mathf.Exp(-t * 44f) * attack * 0.95f;
                float blast = lpLow * Mathf.Exp(-t * 32f) * attack * 0.85f;

                // 3. Brief outdoor gunpowder tail + subtle early slapback
                float tail = (lpMid - lpLow * 0.45f) * Mathf.Exp(-t * 17f) * Smooth01(t / 0.004f) * 0.52f;
                float dtRefl = t - 0.038f;
                float refl = dtRefl > 0f ? (lpMid - lpLow * 0.5f) * Mathf.Exp(-dtRefl * 24f) * 0.18f : 0f;

                float sample = crack + punch + blast + tail + refl;
                buf[i] = (float)System.Math.Tanh(sample * 1.35f);
            }
            Normalize(buf, 0.94f);
            FadeEdges(buf, rate, 0.0005f, 0.035f);
            return ToClip("VL_Gunshot82", buf, rate);
        }

        /// <summary>Stage 88: Warm wooden folk flute (сопілка) pentatonic phrase.</summary>
        public static AudioClip MusicFlute88(int seed)
        {
            const int rate = 22050;
            float[] notes = { 587.33f, 659.25f, 783.99f, 880f, 783.99f, 659.25f }; // D5 E5 G5 A5 G5 E5
            int n = (int)(2.1f * rate);
            var buf = new float[n];
            var rng = new System.Random(seed);
            float noteDur = 0.34f;
            for (int k = 0; k < notes.Length; k++)
            {
                int s0 = (int)(k * noteDur * rate);
                int len = (int)(noteDur * 0.96f * rate);
                float f = notes[k];
                for (int j = 0; j < len && s0 + j < n; j++)
                {
                    float t = j / (float)rate;
                    float env = Smooth01(t / 0.045f) * Smooth01((len - j) / (0.07f * rate));
                    float vib = 1f + 0.008f * Mathf.Sin(TwoPi * 5.2f * t);
                    float tone = Mathf.Sin(TwoPi * f * vib * t) * 0.72f + Mathf.Sin(TwoPi * f * 2f * vib * t) * 0.20f + Noise(rng) * 0.035f;
                    buf[s0 + j] += tone * env * 0.55f;
                }
            }
            Normalize(buf, 0.65f);
            FadeEdges(buf, rate, 0.02f, 0.12f);
            return ToClip("VL_MusicFlute88", buf, rate);
        }

        /// <summary>Stage 88: Hand frame-drum (бубен/барабан) folk rhythm phrase.</summary>
        public static AudioClip MusicDrum88(int seed)
        {
            const int rate = 22050;
            float[] beats = { 0f, 0.35f, 0.55f, 0.90f, 1.25f, 1.45f };
            float[] accents = { 1.0f, 0.6f, 0.85f, 0.95f, 0.6f, 0.8f };
            int n = (int)(1.85f * rate);
            var buf = new float[n];
            var rng = new System.Random(seed);
            for (int k = 0; k < beats.Length; k++)
            {
                int s0 = (int)(beats[k] * rate);
                int len = (int)(0.28f * rate);
                float baseF = (k % 3 == 0) ? 112f : 165f;
                for (int j = 0; j < len && s0 + j < n; j++)
                {
                    float t = j / (float)rate;
                    float env = Smooth01(t / 0.003f) * Mathf.Exp(-t * 14f);
                    float freq = baseF * (1f + 0.45f * Mathf.Exp(-t * 35f));
                    float skin = Mathf.Sin(TwoPi * freq * t) + 0.25f * Mathf.Sin(TwoPi * freq * 1.58f * t) + Noise(rng) * 0.12f * Mathf.Exp(-t * 40f);
                    buf[s0 + j] += skin * env * accents[k] * 0.65f;
                }
            }
            Normalize(buf, 0.68f);
            FadeEdges(buf, rate, 0.003f, 0.08f);
            return ToClip("VL_MusicDrum88", buf, rate);
        }

        /// <summary>Stage 88: Plucked lute / kobza (лютня/кобза) arpeggio phrase.</summary>
        public static AudioClip MusicLute88(int seed)
        {
            const int rate = 22050;
            float[] notes = { 293.66f, 349.23f, 440f, 523.25f, 440f, 349.23f, 587.33f }; // D4 F4 A4 C5 A4 F4 D5
            int n = (int)(2.2f * rate);
            var buf = new float[n];
            float step = 0.26f;
            for (int k = 0; k < notes.Length; k++)
            {
                int s0 = (int)(k * step * rate);
                int len = (int)(0.75f * rate);
                float f = notes[k];
                for (int j = 0; j < len && s0 + j < n; j++)
                {
                    float t = j / (float)rate;
                    float env = Smooth01(t / 0.004f) * Mathf.Exp(-t * 4.8f);
                    float pluck = Mathf.Sin(TwoPi * f * t) * 0.65f + Mathf.Sin(TwoPi * f * 2f * t) * 0.26f * Mathf.Exp(-t * 3f) + Mathf.Sin(TwoPi * f * 3f * t) * 0.12f * Mathf.Exp(-t * 7f);
                    buf[s0 + j] += pluck * env * 0.55f;
                }
            }
            Normalize(buf, 0.66f);
            FadeEdges(buf, rate, 0.004f, 0.12f);
            return ToClip("VL_MusicLute88", buf, rate);
        }

        /// <summary>Stage 88: Expressive folk violin (скрипка) bowed melody phrase.</summary>
        public static AudioClip MusicViolin88(int seed)
        {
            const int rate = 22050;
            float[] notes = { 440f, 493.88f, 587.33f, 659.25f, 587.33f }; // A4 B4 D5 E5 D5
            int n = (int)(2.25f * rate);
            var buf = new float[n];
            float noteDur = 0.42f;
            for (int k = 0; k < notes.Length; k++)
            {
                int s0 = (int)(k * noteDur * rate);
                int len = (int)(noteDur * 0.98f * rate);
                float f = notes[k];
                for (int j = 0; j < len && s0 + j < n; j++)
                {
                    float t = j / (float)rate;
                    float env = Smooth01(t / 0.065f) * Smooth01((len - j) / (0.08f * rate));
                    float vib = 1f + 0.011f * Mathf.Sin(TwoPi * 5.8f * t);
                    float bow = Mathf.Sin(TwoPi * f * vib * t) * 0.58f
                              + Mathf.Sin(TwoPi * f * 2f * vib * t) * 0.28f
                              + Mathf.Sin(TwoPi * f * 3f * vib * t) * 0.14f;
                    buf[s0 + j] += bow * env * 0.48f;
                }
            }
            Normalize(buf, 0.62f);
            FadeEdges(buf, rate, 0.02f, 0.14f);
            return ToClip("VL_MusicViolin88", buf, rate);
        }
    }
}
