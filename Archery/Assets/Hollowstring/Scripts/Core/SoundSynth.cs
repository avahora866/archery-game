using System;
using UnityEngine;

namespace Hollowstring
{
    /// <summary>
    /// Placeholder sounds built from sample arrays, so the prototype has audio without any files.
    /// Each one is a rough sketch of the real sound; drop a file into Resources/Audio with the same
    /// name to replace it (see <see cref="GameAudio"/>).
    /// </summary>
    public static class SoundSynth
    {
        const int Rate = 44100;

        public static AudioClip Make(string name)
        {
            float[] s;
            switch (name)
            {
                case "bow_draw": s = BowDraw(); break;
                case "bow_release": s = BowRelease(); break;
                case "arrow_whoosh": s = Whoosh(); break;
                case "impact_wood": s = Thunk(0.25f, 180f, 90f, 0.35f, 2500f); break;
                case "impact_stone": s = Stone(); break;
                case "impact_flesh": s = Thunk(0.2f, 95f, 60f, 0.5f, 900f); break;
                case "impact_ground": s = Ground(); break;
                case "headshot": s = Headshot(); break;
                case "detect_tension": s = Tension(); break;
                case "spotted_sting": s = Sting(); break;
                default: return null;
            }

            Normalize(s, 0.8f);
            var clip = AudioClip.Create(name, s.Length, 1, Rate, false);
            clip.SetData(s, 0);
            return clip;
        }

        // ------------------------------------------------------------------ recipes

        static float[] BowDraw()
        {
            // Creaking string: band-passed noise broken into grains whose rate rises with the draw.
            var s = Buffer(0.8f, out int n);
            var rng = new System.Random(1);
            var filter = new BandPass(900f, 4f);
            float grainPhase = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)n;
                grainPhase += (2f + 5f * t) / Rate * 2f * Mathf.PI;
                float grain = Mathf.Pow(0.5f + 0.5f * Mathf.Sin(grainPhase * 6f), 6f);
                filter.SetCenter(700f + 600f * t);
                float x = filter.Process(Noise(rng));
                s[i] = x * (0.3f + 0.7f * grain) * Envelope(t, 0.1f, 0.05f) * (0.5f + 0.5f * t);
            }
            return s;
        }

        static float[] BowRelease()
        {
            // String pluck (decaying harmonics) plus a low body thump.
            var s = Buffer(0.35f, out int n);
            var rng = new System.Random(2);
            var low = new LowPass(400f);
            for (int i = 0; i < n; i++)
            {
                float time = i / (float)Rate;
                float pluck = 0f;
                for (int h = 1; h <= 5; h++)
                    pluck += Mathf.Sin(2f * Mathf.PI * 110f * h * time) * Mathf.Exp(-time * (12f + 6f * h)) / h;
                float thump = low.Process(Noise(rng)) * Mathf.Exp(-time * 40f) * 3f;
                thump += Mathf.Sin(2f * Mathf.PI * 70f * time) * Mathf.Exp(-time * 30f);
                s[i] = pluck * 0.7f + thump;
            }
            return s;
        }

        static float[] Whoosh()
        {
            var s = Buffer(0.35f, out int n);
            var rng = new System.Random(3);
            var filter = new BandPass(1200f, 2f);
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)n;
                filter.SetCenter(Mathf.Lerp(1800f, 500f, t));
                s[i] = filter.Process(Noise(rng)) * Mathf.Sin(Mathf.PI * t);
            }
            return s;
        }

        static float[] Thunk(float length, float startHz, float endHz, float noiseAmount, float clickHz)
        {
            // A pitch-dropping body tone with a short filtered click on top: wood, flesh.
            var s = Buffer(length, out int n);
            var rng = new System.Random(4);
            var click = new LowPass(clickHz);
            float phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float time = i / (float)Rate;
                float t = i / (float)n;
                phase += Mathf.Lerp(startHz, endHz, Mathf.Sqrt(t)) / Rate * 2f * Mathf.PI;
                float body = Mathf.Sin(phase) * Mathf.Exp(-time * 18f);
                float c = click.Process(Noise(rng)) * Mathf.Exp(-time * 90f) * noiseAmount * 4f;
                s[i] = body + c;
            }
            return s;
        }

        static float[] Stone()
        {
            // Bright clatter: high-passed noise burst and a short metallic ring.
            var s = Buffer(0.2f, out int n);
            var rng = new System.Random(5);
            var high = new HighPass(2000f);
            for (int i = 0; i < n; i++)
            {
                float time = i / (float)Rate;
                float burst = high.Process(Noise(rng)) * Mathf.Exp(-time * 60f);
                float ring = (Mathf.Sin(2f * Mathf.PI * 2200f * time) + 0.5f * Mathf.Sin(2f * Mathf.PI * 3170f * time)) * Mathf.Exp(-time * 35f) * 0.4f;
                s[i] = burst + ring;
            }
            return s;
        }

        static float[] Ground()
        {
            var s = Buffer(0.2f, out int n);
            var rng = new System.Random(6);
            var low = new LowPass(500f);
            for (int i = 0; i < n; i++)
            {
                float time = i / (float)Rate;
                s[i] = low.Process(Noise(rng)) * Mathf.Exp(-time * 30f) + Mathf.Sin(2f * Mathf.PI * 60f * time) * Mathf.Exp(-time * 25f) * 0.3f;
            }
            return s;
        }

        static float[] Headshot()
        {
            // A bright two-note bell over a deep thud.
            var s = Buffer(0.5f, out int n);
            for (int i = 0; i < n; i++)
            {
                float time = i / (float)Rate;
                float bell = (Mathf.Sin(2f * Mathf.PI * 880f * time) + 0.7f * Mathf.Sin(2f * Mathf.PI * 1320f * time)) * Mathf.Exp(-time * 7f) * 0.5f;
                float thud = Mathf.Sin(2f * Mathf.PI * 65f * time) * Mathf.Exp(-time * 20f);
                s[i] = bell + thud;
            }
            return s;
        }

        static float[] Tension()
        {
            // Low drone for a seamless loop: exactly 2 s, and every frequency fits whole cycles in it.
            var s = Buffer(2f, out int n);
            for (int i = 0; i < n; i++)
            {
                float time = i / (float)Rate;
                float beat = 0.75f + 0.25f * Mathf.Sin(2f * Mathf.PI * 1f * time);
                s[i] = (Mathf.Sin(2f * Mathf.PI * 55f * time) + 0.6f * Mathf.Sin(2f * Mathf.PI * 82.5f * time)
                        + 0.25f * Mathf.Sin(2f * Mathf.PI * 110.5f * time)) * beat;
            }
            return s;
        }

        static float[] Sting()
        {
            // A rising, detuned saw chord: you've been seen.
            var s = Buffer(0.9f, out int n);
            float[] notes = { 220f, 277.2f, 329.6f };
            var phases = new float[notes.Length * 2];
            var low = new LowPass(2500f);
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)n;
                float bend = Mathf.Lerp(0.85f, 1f, Mathf.Min(1f, t * 4f));
                float x = 0f;
                for (int k = 0; k < phases.Length; k++)
                {
                    float hz = notes[k / 2] * bend * (k % 2 == 0 ? 1f : 1.007f);
                    phases[k] = (phases[k] + hz / Rate) % 1f;
                    x += phases[k] * 2f - 1f;
                }
                s[i] = low.Process(x) * Envelope(t, 0.02f, 0.6f);
            }
            return s;
        }

        // ------------------------------------------------------------------ helpers

        static float[] Buffer(float seconds, out int n)
        {
            n = Mathf.RoundToInt(seconds * Rate);
            return new float[n];
        }

        static float Noise(System.Random rng) => (float)(rng.NextDouble() * 2.0 - 1.0);

        /// <summary>Linear attack and release, as fractions of the sound's length.</summary>
        static float Envelope(float t, float attack, float release)
        {
            float a = attack > 0f ? Mathf.Clamp01(t / attack) : 1f;
            float r = release > 0f ? Mathf.Clamp01((1f - t) / release) : 1f;
            return a * r;
        }

        static void Normalize(float[] s, float peak)
        {
            float max = 0f;
            foreach (float x in s) max = Math.Max(max, Math.Abs(x));
            if (max <= 0f) return;
            float k = peak / max;
            for (int i = 0; i < s.Length; i++) s[i] *= k;
        }

        /// <summary>One-pole low-pass.</summary>
        class LowPass
        {
            readonly float a;
            float y;
            public LowPass(float hz) { a = 1f - Mathf.Exp(-2f * Mathf.PI * hz / Rate); }
            public float Process(float x) { y += a * (x - y); return y; }
        }

        /// <summary>One-pole high-pass.</summary>
        class HighPass
        {
            readonly LowPass low;
            public HighPass(float hz) { low = new LowPass(hz); }
            public float Process(float x) => x - low.Process(x);
        }

        /// <summary>Biquad band-pass (RBJ cookbook, constant peak gain).</summary>
        class BandPass
        {
            readonly float q;
            float b0, b2, a1, a2, x1, x2, y1, y2;
            public BandPass(float hz, float q) { this.q = q; SetCenter(hz); }

            public void SetCenter(float hz)
            {
                float w = 2f * Mathf.PI * hz / Rate;
                float alpha = Mathf.Sin(w) / (2f * q);
                float a0 = 1f + alpha;
                b0 = alpha / a0;
                b2 = -alpha / a0;
                a1 = -2f * Mathf.Cos(w) / a0;
                a2 = (1f - alpha) / a0;
            }

            public float Process(float x)
            {
                float y = b0 * x + b2 * x2 - a1 * y1 - a2 * y2;
                x2 = x1; x1 = x; y2 = y1; y1 = y;
                return y;
            }
        }
    }
}
