using System.Collections.Generic;
using UnityEngine;

namespace OceanExplorer
{
    /// <summary>Synthesises every sound effect of the simulator at runtime (no audio assets needed).</summary>
    public static class ProceduralAudio
    {
        const int SR = 44100;
        static readonly Dictionary<string, AudioClip> Cache = new Dictionary<string, AudioClip>();

        static AudioClip Make(string name, float[] data)
        {
            var clip = AudioClip.Create(name, data.Length, 1, SR, false);
            clip.SetData(data, 0);
            Cache[name] = clip;
            return clip;
        }

        static bool TryGet(string name, out AudioClip clip) => Cache.TryGetValue(name, out clip) && clip != null;

        /// <summary>Generates <paramref name="seconds"/> of audio plus a tail that is cross-faded into the head for seamless looping.</summary>
        static float[] Loopable(float seconds, float fadeSeconds, System.Func<int, float> sample)
        {
            int n = Mathf.RoundToInt(seconds * SR);
            int f = Mathf.RoundToInt(fadeSeconds * SR);
            var buf = new float[n + f];
            for (int i = 0; i < buf.Length; i++) buf[i] = sample(i);
            var outp = new float[n];
            for (int i = 0; i < n; i++) outp[i] = buf[i];
            for (int i = 0; i < f; i++)
            {
                float w = (float)i / f;
                outp[i] = buf[i] * w + buf[n + i] * (1f - w);
            }
            return outp;
        }

        static void Normalize(float[] d, float peak)
        {
            float m = 0.0001f;
            foreach (var v in d) m = Mathf.Max(m, Mathf.Abs(v));
            float k = peak / m;
            for (int i = 0; i < d.Length; i++) d[i] *= k;
        }

        public static AudioClip EngineLoop()
        {
            if (TryGet("Engine", out var c)) return c;
            var rnd = new System.Random(7);
            const float f0 = 36f;
            var phases = new float[12];
            for (int h = 0; h < phases.Length; h++) phases[h] = (float)rnd.NextDouble() * Mathf.PI * 2f;
            float lp = 0f, lp2 = 0f;
            var data = Loopable(2f, 0.25f, i =>
            {
                float t = (float)i / SR;
                float s = 0f;
                for (int h = 1; h <= 12; h++)
                {
                    float amp = 1f / Mathf.Pow(h, 0.85f) * (h % 2 == 0 ? 0.65f : 1f);
                    s += amp * Mathf.Sin(2f * Mathf.PI * h * f0 * t + phases[h - 1]);
                }
                float pulse = Mathf.Pow(0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * f0 * 0.5f * t), 6f);
                float white = (float)rnd.NextDouble() * 2f - 1f;
                lp += (white - lp) * 0.09f;
                lp2 += (lp - lp2) * 0.2f;
                return s * 0.5f * (0.72f + 0.28f * pulse) + lp2 * 1.6f * (0.45f + 0.55f * pulse);
            });
            Normalize(data, 0.85f);
            return Make("Engine", data);
        }

        public static AudioClip EngineHigh()
        {
            if (TryGet("EngineHigh", out var c)) return c;
            var rnd = new System.Random(3);
            float bp = 0f, bp2 = 0f;
            var data = Loopable(2f, 0.25f, i =>
            {
                float t = (float)i / SR;
                float white = (float)rnd.NextDouble() * 2f - 1f;
                bp += (white - bp) * 0.35f;
                bp2 += (bp - bp2) * 0.35f;
                float hiss = bp - bp2;
                float whine = Mathf.Sin(2f * Mathf.PI * 220f * t) * 0.25f + Mathf.Sin(2f * Mathf.PI * 330f * t) * 0.12f;
                return hiss * 0.8f + whine;
            });
            Normalize(data, 0.6f);
            return Make("EngineHigh", data);
        }

        public static AudioClip WaterRush()
        {
            if (TryGet("Water", out var c)) return c;
            var rnd = new System.Random(11);
            float lp = 0f, hp = 0f;
            var data = Loopable(4f, 0.6f, i =>
            {
                float t = (float)i / SR;
                float white = (float)rnd.NextDouble() * 2f - 1f;
                lp += (white - lp) * 0.18f;
                hp += (lp - hp) * 0.02f;
                float swell = 0.65f + 0.35f * Mathf.Sin(2f * Mathf.PI * 0.5f * t) * Mathf.Sin(2f * Mathf.PI * 0.75f * t + 1f);
                return (lp - hp) * swell;
            });
            Normalize(data, 0.7f);
            return Make("Water", data);
        }

        public static AudioClip AmbientSea()
        {
            if (TryGet("Ambient", out var c)) return c;
            var rnd = new System.Random(23);
            float lp = 0f, lp2 = 0f, wind = 0f;
            var data = Loopable(8f, 1.5f, i =>
            {
                float t = (float)i / SR;
                float white = (float)rnd.NextDouble() * 2f - 1f;
                lp += (white - lp) * 0.05f;
                lp2 += (lp - lp2) * 0.05f;
                wind += (white - wind) * 0.01f;
                float waves = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(2f * Mathf.PI * t / 4f)), 3f) * 0.8f + 0.2f;
                float gust = 0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * t / 8f + 2f);
                return lp2 * 2.5f * waves + wind * 3f * gust;
            });
            Normalize(data, 0.5f);
            return Make("Ambient", data);
        }

        public static AudioClip Horn()
        {
            if (TryGet("Horn", out var c)) return c;
            var data = new float[SR];
            for (int i = 0; i < data.Length; i++)
            {
                float t = (float)i / SR;
                float s = 0f;
                for (int h = 1; h <= 8; h++)
                {
                    s += Mathf.Sin(2f * Mathf.PI * 180f * h * t) / h;
                    s += Mathf.Sin(2f * Mathf.PI * 226f * h * t) / h * 0.8f;
                }
                data[i] = (float)System.Math.Tanh(s * 0.9f);
            }
            Normalize(data, 0.7f);
            return Make("Horn", data);
        }

        public static AudioClip Impact()
        {
            if (TryGet("Impact", out var c)) return c;
            var rnd = new System.Random(5);
            int n = (int)(SR * 1.1f);
            var data = new float[n];
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SR;
                float white = (float)rnd.NextDouble() * 2f - 1f;
                lp += (white - lp) * 0.12f;
                float thump = Mathf.Sin(2f * Mathf.PI * (55f - 20f * t) * t) * Mathf.Exp(-t * 6f);
                float crack = white * Mathf.Exp(-t * 28f) * 0.6f;
                float rumble = lp * Mathf.Exp(-t * 3.5f) * 2.5f;
                float knock = Mathf.Sin(2f * Mathf.PI * 140f * t) * Mathf.Exp(-t * 18f) * 0.5f;
                data[i] = thump * 1.2f + crack + rumble + knock;
            }
            Normalize(data, 0.95f);
            return Make("Impact", data);
        }

        public static AudioClip Scrape()
        {
            if (TryGet("Scrape", out var c)) return c;
            var rnd = new System.Random(9);
            int n = (int)(SR * 0.7f);
            var data = new float[n];
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SR;
                float white = (float)rnd.NextDouble() * 2f - 1f;
                lp += (white - lp) * 0.3f;
                float env = Mathf.Sin(Mathf.PI * t / 0.7f);
                data[i] = lp * env * (0.6f + 0.4f * Mathf.Sin(2f * Mathf.PI * 23f * t));
            }
            Normalize(data, 0.5f);
            return Make("Scrape", data);
        }

        public static AudioClip Click()
        {
            if (TryGet("Click", out var c)) return c;
            int n = (int)(SR * 0.06f);
            var data = new float[n];
            var rnd = new System.Random(1);
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SR;
                data[i] = (Mathf.Sin(2f * Mathf.PI * 2400f * t) * 0.5f + ((float)rnd.NextDouble() * 2f - 1f) * 0.5f) * Mathf.Exp(-t * 160f);
            }
            Normalize(data, 0.6f);
            return Make("Click", data);
        }

        public static AudioClip Starter()
        {
            if (TryGet("Starter", out var c)) return c;
            var rnd = new System.Random(2);
            int n = (int)(SR * 1.5f);
            var data = new float[n];
            float lp = 0f, phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SR;
                float white = (float)rnd.NextDouble() * 2f - 1f;
                lp += (white - lp) * 0.2f;
                float crank = 0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * (7f + t * 5f) * t);
                phase += 2f * Mathf.PI * (180f + t * 120f) / SR;
                float motor = Mathf.Sin(phase) * 0.3f;
                float catchUp = t > 1.1f ? Mathf.Sin(2f * Mathf.PI * 40f * t) * (t - 1.1f) * 2f : 0f;
                data[i] = (lp * crank * 0.9f + motor) * Mathf.Clamp01(t * 10f) + catchUp;
            }
            Normalize(data, 0.7f);
            return Make("Starter", data);
        }

        public static AudioClip Beep(float frequency = 1650f, float duration = 0.12f)
        {
            string key = $"Beep{frequency}_{duration}";
            if (TryGet(key, out var c)) return c;
            int n = (int)(SR * duration);
            var data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SR;
                float env = Mathf.Clamp01(t * 200f) * Mathf.Clamp01((duration - t) * 200f);
                data[i] = Mathf.Sin(2f * Mathf.PI * frequency * t) * env * 0.5f;
            }
            return Make(key, data);
        }

        public static AudioClip Chime()
        {
            if (TryGet("Chime", out var c)) return c;
            int n = (int)(SR * 0.9f);
            var data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SR;
                float a = Mathf.Sin(2f * Mathf.PI * 880f * t) * Mathf.Exp(-t * 5f);
                float b = t > 0.13f ? Mathf.Sin(2f * Mathf.PI * 1318.5f * (t - 0.13f)) * Mathf.Exp(-(t - 0.13f) * 4f) : 0f;
                data[i] = (a + b) * 0.4f;
            }
            return Make("Chime", data);
        }
    }
}
