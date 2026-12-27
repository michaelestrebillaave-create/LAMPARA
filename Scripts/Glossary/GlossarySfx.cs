using UnityEngine;

namespace Lampara.Glossary
{
    /// <summary>
    /// Placeholder sounds for the book, generated at runtime so the animation is timed with sound
    /// before real clips exist. Drop real clips into the GlossaryBook sound slots to replace them.
    /// </summary>
    public static class GlossarySfx
    {
        private const int RATE = 44100;
        private static uint seed = 2246822519u;

        private static float Noise()
        {
            seed ^= seed << 13; seed ^= seed >> 17; seed ^= seed << 5;
            return (seed / 4294967295f) * 2f - 1f;
        }

        /// <summary>A small brass clasp unlatching: two bright metallic ticks.</summary>
        public static AudioClip Clasp()
        {
            { var file = Lampara.FX.SfxFiles.Get("Sfx_BookClasp"); if (file != null) return file; }   // Fix_EK
            int n = (int)(0.16f * RATE);
            var d = new float[n];
            AddTick(d, 0, 2900f, 1f);
            AddTick(d, (int)(0.045f * RATE), 2100f, 0.7f);
            return Make("Placeholder_BookClasp", d, 0.55f);
        }

        private static void AddTick(float[] d, int start, float freq, float amp)
        {
            int len = (int)(0.07f * RATE);
            for (int i = 0; i < len && start + i < d.Length; i++)
            {
                float t = (float)i / RATE;
                float env = Mathf.Exp(-t * 70f);
                d[start + i] += amp * env * (Mathf.Sin(2f * Mathf.PI * freq * t) * 0.6f + Mathf.Sin(2f * Mathf.PI * freq * 1.73f * t) * 0.3f + Noise() * 0.35f * Mathf.Exp(-t * 220f));
            }
        }

        /// <summary>Old leather and a stiff spine bending: a slow train of low, rough grains.</summary>
        public static AudioClip Creak(float seconds = 0.5f)
        {
            { var file = Lampara.FX.SfxFiles.Get("Sfx_BookCreak"); if (file != null) return file; }   // Fix_EK
            int n = (int)(seconds * RATE);
            var d = new float[n];
            int pos = 0;
            while (pos < n)
            {
                float progress = (float)pos / n;
                float freq = Mathf.Lerp(420f, 260f, progress) * (0.9f + 0.2f * (Noise() * 0.5f + 0.5f));
                float amp = Mathf.Sin(Mathf.PI * progress) * (0.5f + 0.5f * (Noise() * 0.5f + 0.5f));
                int len = (int)(0.018f * RATE);
                for (int i = 0; i < len && pos + i < n; i++)
                {
                    float t = (float)i / RATE;
                    d[pos + i] += amp * Mathf.Exp(-t * 180f) * (Mathf.Sin(2f * Mathf.PI * freq * t) + 0.3f * Noise());
                }
                pos += (int)((0.022f + 0.02f * (Noise() * 0.5f + 0.5f)) * RATE);
            }
            float lp = 0f;
            for (int i = 0; i < n; i++) { lp += 0.35f * (d[i] - lp); d[i] = lp; }
            return Make("Placeholder_BookCreak", d, 0.45f);
        }

        /// <summary>Pages settling: a soft, airy rustle.</summary>
        public static AudioClip Rustle(float seconds = 0.38f)
        {
            { var file = Lampara.FX.SfxFiles.Get("Sfx_PagesRustle"); if (file != null) return file; }   // Fix_EK
            int n = (int)(seconds * RATE);
            var d = new float[n];
            float hp = 0f, prev = 0f, flutter = 1f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / n;
                if (i % 900 == 0) flutter = 0.35f + 0.65f * (Noise() * 0.5f + 0.5f);
                float s = Noise();
                hp = 0.82f * (hp + s - prev); prev = s;
                float env = Mathf.Sin(Mathf.PI * Mathf.Pow(t, 0.6f));
                d[i] = hp * env * flutter;
            }
            return Make("Placeholder_BookRustle", d, 0.35f);
        }

        private static AudioClip Make(string name, float[] data, float peak)
        {
            float max = 0.0001f;
            foreach (var v in data) max = Mathf.Max(max, Mathf.Abs(v));
            float g = peak / max;
            int fade = Mathf.Min(128, data.Length / 4);
            for (int i = 0; i < data.Length; i++)
            {
                data[i] *= g;
                if (i < fade) data[i] *= (float)i / fade;
                if (i > data.Length - fade) data[i] *= (float)(data.Length - i) / fade;
            }
            var clip = AudioClip.Create(name, data.Length, 1, RATE, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
