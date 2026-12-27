using UnityEngine;

namespace Lampara.FX
{
    /// <summary>
    /// Short feedback sounds made in code (no audio files needed): bell chime, plucked-string stings, a low thud,
    /// a heartbeat, a quill tick, a soft click, a whoosh and a seal stamp. Each is built once and cached.
    /// Real recordings can replace any of them later without touching the callers.
    /// </summary>
    public static class JuiceSfx
    {
        private const int Rate = 44100;
        private static uint seed = 1664525u;
        private static AudioClip chime, quill, completion, discovery, thud, heartbeat, click, whoosh, stamp, landing, shimmer;

        /// <summary>A gentle, endless glimmer of small bells (loops seamlessly): where a hidden artifact is.</summary>
        public static AudioClip SearchShimmerLoop()
        {
            if (shimmer != null) return shimmer;
            { var file = SfxFiles.Get("Sfx_SearchShimmer_LOOP"); if (file != null) return shimmer = file; }   // Fix_EK: the real file first
            int n = (int)(3.2f * Rate);
            var d = new float[n];
            float[] notes = { 1567.98f, 2093.00f, 1760.00f, 2349.32f, 1975.53f, 2637.02f };
            var ring = new float[n * 2];
            for (int k = 0; k < 9; k++)
            {
                var tmp = new float[n];
                Bell(tmp, 0, notes[k % notes.Length], k % 3 == 0 ? 0.35f : 0.22f);
                int start = (int)((k * 0.36f + 0.05f * (k % 2)) * Rate);
                for (int i = 0; i < n; i++) ring[start + i] += tmp[i];   // may run past the end: folded back below
            }
            for (int i = 0; i < n; i++) d[i] = ring[i] + ring[i + n];   // fold the tail onto the start: a seamless loop
            var clip = MakeLoop("SFX_SearchShimmer", d, 0.4f);
            return shimmer = clip;
        }

        private static AudioClip MakeLoop(string name, float[] data, float peak)
        {
            float max = 0.0001f;
            foreach (var v in data) max = Mathf.Max(max, Mathf.Abs(v));
            float g = peak / max;
            for (int i = 0; i < data.Length; i++) data[i] *= g;
            var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static float Noise()
        {
            seed ^= seed << 13; seed ^= seed >> 17; seed ^= seed << 5;
            return (seed / 4294967295f) * 2f - 1f;
        }

        /// <summary>A small bright bell, two notes rising: the streak reward.</summary>
        public static AudioClip Chime()
        {
            if (chime != null) return chime;
            { var file = SfxFiles.Get("Sfx_StreakChime"); if (file != null) return chime = file; }   // Fix_EK: the real file first
            var d = new float[(int)(0.9f * Rate)];
            Bell(d, 0, 1318.5f, 0.8f);                    // E6
            Bell(d, (int)(0.11f * Rate), 1975.5f, 0.7f); // B6
            return chime = Make("SFX_StreakChime", d, 0.6f);
        }

        /// <summary>True for the quill tick (the real file or the code-made one): the typewriter then asks for a fresh variation each time.</summary>
        public static bool IsQuill(AudioClip c) => c != null && (c.name.StartsWith("Sfx_QuillTick") || c.name == "SFX_QuillTick");

        /// <summary>A very soft quill scratch, for the typewriter (played many times, so it stays quiet).</summary>
        public static AudioClip QuillTick()
        {
            { var v = SfxFiles.Pick("Sfx_QuillTick_1", "Sfx_QuillTick_2", "Sfx_QuillTick_3"); if (v != null) return v; }   // Fix_EK: three variations
            if (quill != null) return quill;
            var d = new float[(int)(0.035f * Rate)];
            float hp = 0f, prev = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Rate;
                float n = Noise();
                hp = 0.85f * (hp + n - prev);   // high-pass: a dry scratch, not a hiss
                prev = n;
                d[i] = hp * Mathf.Exp(-t * 140f);
            }
            return quill = Make("SFX_QuillTick", d, 0.35f);
        }

        /// <summary>A warm plucked-string arpeggio and chord (about 2.4 s): sub-quest complete.</summary>
        public static AudioClip CompletionSting()
        {
            if (completion != null) return completion;
            { var file = SfxFiles.Get("Sfx_CompletionSting"); if (file != null) return completion = file; }   // Fix_EK: the real file first
            var d = new float[(int)(2.6f * Rate)];
            float[] notes = { 261.63f, 329.63f, 392.00f, 523.25f };   // C4 E4 G4 C5
            for (int i = 0; i < notes.Length; i++) Pluck(d, (int)(i * 0.13f * Rate), notes[i], 0.8f, 2.2f);
            int chord = (int)(0.75f * Rate);
            Pluck(d, chord, 196.00f, 0.5f, 1.8f);   // G3
            Pluck(d, chord + 300, 329.63f, 0.45f, 1.8f);
            Pluck(d, chord + 600, 523.25f, 0.45f, 1.8f);
            Bell(d, chord, 1046.5f, 0.25f);
            return completion = Make("SFX_CompletionSting", d, 0.75f);
        }

        /// <summary>A lighter cousin of the completion sting (about 1 s): an artifact found, a clue revealed.</summary>
        public static AudioClip DiscoverySting()
        {
            if (discovery != null) return discovery;
            { var file = SfxFiles.Get("Sfx_DiscoverySting"); if (file != null) return discovery = file; }   // Fix_EK: the real file first
            var d = new float[(int)(1.3f * Rate)];
            Pluck(d, 0, 392.00f, 0.7f, 1.1f);                   // G4
            Pluck(d, (int)(0.09f * Rate), 587.33f, 0.7f, 1.1f); // D5
            Bell(d, (int)(0.18f * Rate), 1567.98f, 0.35f);      // G6 shimmer
            return discovery = Make("SFX_DiscoverySting", d, 0.65f);
        }

        /// <summary>A low drum hit with a short tail: Game Over.</summary>
        public static AudioClip Thud()
        {
            if (thud != null) return thud;
            { var file = SfxFiles.Get("Sfx_GameOverThud"); if (file != null) return thud = file; }   // Fix_EK: the real file first
            var d = new float[(int)(1.1f * Rate)];
            float phase = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Rate;
                float f = Mathf.Lerp(95f, 42f, Mathf.Clamp01(t / 0.35f));
                phase += 2f * Mathf.PI * f / Rate;
                d[i] = Mathf.Sin(phase) * Mathf.Exp(-t * 4.2f) + Noise() * 0.35f * Mathf.Exp(-t * 60f);
            }
            LowPass(d, 0.2f);
            return thud = Make("SFX_GameOverThud", d, 0.9f);
        }

        /// <summary>One heartbeat, "lub-dub", quiet and dull.</summary>
        public static AudioClip Heartbeat()
        {
            if (heartbeat != null) return heartbeat;
            { var file = SfxFiles.Get("Sfx_Heartbeat"); if (file != null) return heartbeat = file; }   // Fix_EK: the real file first
            var d = new float[(int)(0.55f * Rate)];
            Beat(d, 0, 1f);
            Beat(d, (int)(0.2f * Rate), 0.7f);
            LowPass(d, 0.12f);
            return heartbeat = Make("SFX_Heartbeat", d, 0.7f);
        }

        /// <summary>A soft wooden click: sliders, checkboxes, small taps.</summary>
        public static AudioClip Click()
        {
            if (click != null) return click;
            { var file = SfxFiles.Get("Sfx_Click"); if (file != null) return click = file; }   // Fix_EK: the real file first
            var d = new float[(int)(0.06f * Rate)];
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Rate;
                d[i] = (Mathf.Sin(2f * Mathf.PI * 1400f * t) * 0.6f + Noise() * 0.4f) * Mathf.Exp(-t * 120f);
            }
            LowPass(d, 0.45f);
            return click = Make("SFX_Click", d, 0.5f);
        }

        /// <summary>A soft rush of air: panels opening, the camera moving fast.</summary>
        public static AudioClip Whoosh()
        {
            if (whoosh != null) return whoosh;
            { var file = SfxFiles.Get("Sfx_Whoosh"); if (file != null) return whoosh = file; }   // Fix_EK: the real file first
            var d = new float[(int)(0.45f * Rate)];
            float lp = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float p = (float)i / d.Length;
                float cutoff = Mathf.Lerp(0.03f, 0.25f, Mathf.Sin(p * Mathf.PI));
                lp += cutoff * (Noise() - lp);
                d[i] = lp * Mathf.Sin(p * Mathf.PI);
            }
            return whoosh = Make("SFX_Whoosh", d, 0.45f);
        }

        /// <summary>A wax seal pressed down: a dull thump with a papery edge.</summary>
        public static AudioClip Stamp()
        {
            if (stamp != null) return stamp;
            { var file = SfxFiles.Get("Sfx_WaxStamp"); if (file != null) return stamp = file; }   // Fix_EK: the real file first
            var d = new float[(int)(0.4f * Rate)];
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Rate;
                d[i] = Mathf.Sin(2f * Mathf.PI * 120f * t) * Mathf.Exp(-t * 18f) + Noise() * 0.5f * Mathf.Exp(-t * 45f);
            }
            LowPass(d, 0.3f);
            return stamp = Make("SFX_SealStamp", d, 0.7f);
        }

        /// <summary>Something set down on a table: a soft low thump.</summary>
        public static AudioClip Landing()
        {
            if (landing != null) return landing;
            { var file = SfxFiles.Get("Sfx_Landing"); if (file != null) return landing = file; }   // Fix_EK: the real file first
            var d = new float[(int)(0.35f * Rate)];
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Rate;
                d[i] = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(150f, 70f, t / 0.35f) * t) * Mathf.Exp(-t * 14f) + Noise() * 0.2f * Mathf.Exp(-t * 80f);
            }
            LowPass(d, 0.25f);
            return landing = Make("SFX_Landing", d, 0.6f);
        }

        // ── building blocks ──

        private static void Bell(float[] d, int start, float freq, float amp)
        {
            float[] ratio = { 1f, 2.76f, 5.40f, 8.93f };
            float[] level = { 1f, 0.45f, 0.22f, 0.1f };
            for (int i = start; i < d.Length; i++)
            {
                float t = (float)(i - start) / Rate;
                float s = 0f;
                for (int k = 0; k < ratio.Length; k++) s += level[k] * Mathf.Sin(2f * Mathf.PI * freq * ratio[k] * t) * Mathf.Exp(-t * (3f + k * 2.5f));
                d[i] += amp * s * Mathf.Min(1f, t * 400f);
            }
        }

        /// <summary>Karplus-Strong plucked string: a guitar/harp-like note.</summary>
        private static void Pluck(float[] d, int start, float freq, float amp, float seconds)
        {
            int period = Mathf.Max(2, Mathf.RoundToInt(Rate / freq));
            var buf = new float[period];
            for (int i = 0; i < period; i++) buf[i] = Noise();
            int n = Mathf.Min(d.Length - start, (int)(seconds * Rate));
            int idx = 0;
            for (int i = 0; i < n; i++)
            {
                int nextIdx = (idx + 1) % period;
                float v = buf[idx];
                buf[idx] = 0.4985f * (buf[idx] + buf[nextIdx]);
                idx = nextIdx;
                float fadeOut = i > n - 2000 ? (n - i) / 2000f : 1f;
                d[start + i] += amp * v * fadeOut;
            }
        }

        private static void Beat(float[] d, int start, float amp)
        {
            for (int i = start; i < d.Length; i++)
            {
                float t = (float)(i - start) / Rate;
                if (t > 0.18f) break;
                d[i] += amp * Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(70f, 45f, t / 0.18f) * t) * Mathf.Sin(Mathf.PI * Mathf.Min(1f, t / 0.18f));
            }
        }

        private static void LowPass(float[] d, float k)
        {
            float lp = 0f;
            for (int i = 0; i < d.Length; i++) { lp += k * (d[i] - lp); d[i] = lp; }
        }

        private static AudioClip Make(string name, float[] data, float peak)
        {
            float max = 0.0001f;
            foreach (var v in data) max = Mathf.Max(max, Mathf.Abs(v));
            float g = peak / max;
            int fade = Mathf.Min(64, data.Length / 4);
            for (int i = 0; i < data.Length; i++)
            {
                data[i] *= g;
                if (i < fade) data[i] *= (float)i / fade;
                if (i > data.Length - fade) data[i] *= (float)(data.Length - i) / fade;
            }
            var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
