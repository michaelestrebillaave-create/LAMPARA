using UnityEngine;

namespace Lampara.Achievements
{
    /// <summary>
    /// Placeholder sounds generated at runtime, so notifications are timed with sound before real clips
    /// exist. Put real clips in the AchievementArt sound slots to replace them.
    /// </summary>
    public static class AchievementSfx
    {
        private const int RATE = 44100;
        private static AudioClip chime, fanfare;

        /// <summary>A small bright bell: an achievement earned.</summary>
        public static AudioClip Chime()
        {
            if (chime != null) return chime;
            { var file = Lampara.FX.SfxFiles.Get("Sfx_AchievementChime"); if (file != null) return chime = file; }   // Fix_EK
            var d = new float[(int)(1.1f * RATE)];
            Bell(d, 0f, 1318.5f, 0.8f, 3.2f);   // E6
            Bell(d, 0.09f, 1975.5f, 0.55f, 3.6f); // B6
            return chime = Make("Placeholder_AchievementChime", d, 0.5f);
        }

        /// <summary>A rising four-note bell arpeggio: a gold medal.</summary>
        public static AudioClip Fanfare()
        {
            if (fanfare != null) return fanfare;
            { var file = Lampara.FX.SfxFiles.Get("Sfx_GoldFanfare"); if (file != null) return fanfare = file; }   // Fix_EK
            var d = new float[(int)(1.9f * RATE)];
            float[] notes = { 783.99f, 987.77f, 1174.66f, 1567.98f };   // G5 B5 D6 G6
            for (int i = 0; i < notes.Length; i++) Bell(d, i * 0.12f, notes[i], i == 3 ? 0.9f : 0.6f, i == 3 ? 2.2f : 4f);
            Bell(d, 0.36f, 3135.96f, 0.18f, 3f);
            return fanfare = Make("Placeholder_AchievementFanfare", d, 0.55f);
        }

        private static void Bell(float[] d, float start, float freq, float amp, float decay)
        {
            int s = (int)(start * RATE);
            for (int i = 0; s + i < d.Length; i++)
            {
                float t = (float)i / RATE;
                float env = Mathf.Exp(-t * decay) * Mathf.Min(1f, t * 400f);
                float v = Mathf.Sin(2f * Mathf.PI * freq * t)
                        + 0.5f * Mathf.Sin(2f * Mathf.PI * freq * 2.01f * t) * Mathf.Exp(-t * 3f)
                        + 0.25f * Mathf.Sin(2f * Mathf.PI * freq * 3.0f * t) * Mathf.Exp(-t * 6f);
                d[s + i] += amp * env * v;
            }
        }

        private static AudioClip Make(string name, float[] data, float peak)
        {
            float max = 0.0001f;
            foreach (var v in data) max = Mathf.Max(max, Mathf.Abs(v));
            float g = peak / max;
            int fade = Mathf.Min(512, data.Length / 4);
            for (int i = 0; i < data.Length; i++)
            {
                data[i] *= g;
                if (i > data.Length - fade) data[i] *= (float)(data.Length - i) / fade;
            }
            var clip = AudioClip.Create(name, data.Length, 1, RATE, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
