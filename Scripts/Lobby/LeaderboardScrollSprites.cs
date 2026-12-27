using UnityEngine;

namespace Lampara.Lobby
{
    /// <summary>
    /// Textures for the Lobby leaderboard scroll, drawn in code once: the rolled parchment (repeats sideways, so
    /// shifting it makes the roll turn), the cylinder shading laid over it, the dark wooden rod ends, the gold knobs
    /// and the soft shadow where the sheet curls into a roll.
    /// </summary>
    public static class LeaderboardScrollSprites
    {
        private static Texture2D rollPaper;
        private static Sprite rollShade, rodEnd, knob, curlShadow;

        /// <summary>Rolled parchment, meant for a RawImage (wrap Repeat): paper tone with the edges of the wound
        /// layers as faint vertical lines.</summary>
        public static Texture2D RollPaper
        {
            get
            {
                if (rollPaper != null) return rollPaper;
                const int w = 128, h = 32;
                var tex = new Texture2D(w, h, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, name = "Scroll_RollPaper", filterMode = FilterMode.Bilinear };
                var px = new Color[w * h];
                var rng = new System.Random(7);
                var lines = new float[9];
                for (int i = 0; i < lines.Length; i++) lines[i] = (float)rng.NextDouble();
                for (int x = 0; x < w; x++)
                {
                    float u = (x + 0.5f) / w;
                    float dark = 0f;
                    foreach (var l in lines)
                    {
                        float d = Mathf.Abs(Mathf.DeltaAngle(u * 360f, l * 360f)) / 360f * w;   // wraps round
                        dark = Mathf.Max(dark, Mathf.Clamp01(1f - d / 1.2f) * 0.35f);
                    }
                    float grain = Mathf.PerlinNoise(u * 12f, 0.3f) * 0.06f;
                    Color c = new Color(0.90f, 0.81f, 0.62f) * (1f - dark - grain);   // a shade warmer than the sheet
                    c.a = 1f;
                    for (int y = 0; y < h; y++) px[y * w + x] = c;
                }
                tex.SetPixels(px);
                tex.Apply(true, true);
                return rollPaper = tex;
            }
        }

        private static Sprite Horizontal(string name, int w, System.Func<float, Color> paint)
        {
            const int h = 4;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = name };
            var px = new Color[w * h];
            for (int x = 0; x < w; x++)
            {
                var c = paint((x + 0.5f) / w);
                for (int y = 0; y < h; y++) px[y * w + x] = c;
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }

        /// <summary>Cylinder light across a roll: dark at both sides, a highlight a little left of the middle.</summary>
        public static Sprite RollShade => rollShade != null ? rollShade : rollShade = Horizontal("Scroll_RollShade", 64, u =>
        {
            float edge = Mathf.Pow(Mathf.Abs(u - 0.5f) * 2f, 1.5f);                 // 0 middle .. 1 sides
            float hi = Mathf.Clamp01(1f - Mathf.Abs(u - 0.34f) / 0.1f);            // highlight band
            // dark ink for the sides, light for the highlight: alpha carries the strength
            if (hi > edge) return new Color(1f, 0.98f, 0.92f, hi * 0.55f);
            return new Color(0.16f, 0.08f, 0.03f, Mathf.Clamp01(edge * 0.95f));
        });

        /// <summary>A short dark-wood rod end (the part of the rod that sticks out of the roll).</summary>
        public static Sprite RodEnd => rodEnd != null ? rodEnd : rodEnd = Horizontal("Scroll_RodEnd", 32, u =>
        {
            float s = 1f - Mathf.Pow(Mathf.Abs(u - 0.4f) * 2f, 2f) * 0.8f;
            return new Color(0.32f * s, 0.18f * s, 0.08f * s, 1f);
        });

        /// <summary>A gold finial: a rounded knob lit from the upper left.</summary>
        public static Sprite Knob
        {
            get
            {
                if (knob != null) return knob;
                const int w = 96, h = 64;
                var tex = new Texture2D(w, h, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, name = "Scroll_Knob" };
                var px = new Color[w * h];
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        float dx = ((x + 0.5f) / w - 0.5f) * 2f, dy = ((y + 0.5f) / h - 0.5f) * 2f;
                        float r = Mathf.Sqrt(dx * dx + dy * dy);
                        float a = Mathf.Clamp01((1f - r) / 0.06f);
                        float light = Mathf.Clamp01(0.55f + 0.45f * (-dx * 0.6f + dy * 0.8f) * (1f - r * 0.4f));
                        float spec = Mathf.Clamp01(1f - Vector2.Distance(new Vector2(dx, dy), new Vector2(-0.35f, 0.4f)) / 0.3f);
                        Color c = Color.Lerp(new Color(0.45f, 0.28f, 0.07f), new Color(1f, 0.84f, 0.45f), light);
                        c = Color.Lerp(c, new Color(1f, 0.97f, 0.85f), spec * 0.8f);
                        c.a = a;
                        px[y * w + x] = c;
                    }
                tex.SetPixels(px);
                tex.Apply(true, true);
                return knob = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
            }
        }

        private static Sprite band, age;

        /// <summary>A brass band round a roll (horizontal cylinder light across its width).</summary>
        public static Sprite Band => band != null ? band : band = Horizontal("Scroll_Band", 64, u =>
        {
            float edge = Mathf.Pow(Mathf.Abs(u - 0.5f) * 2f, 1.6f);
            float hi = Mathf.Clamp01(1f - Mathf.Abs(u - 0.34f) / 0.1f);
            Color c = Color.Lerp(new Color(0.85f, 0.64f, 0.26f), new Color(0.38f, 0.23f, 0.06f), edge);
            return Color.Lerp(c, new Color(1f, 0.93f, 0.7f), hi * 0.7f);
        });

        /// <summary>Aged parchment: clear in the middle, browning towards every edge (laid over the sheet).</summary>
        public static Sprite Age
        {
            get
            {
                if (age != null) return age;
                const int w = 128, h = 128;
                var tex = new Texture2D(w, h, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, name = "Scroll_Age" };
                var px = new Color[w * h];
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        float u = (x + 0.5f) / w, v = (y + 0.5f) / h;
                        float dx = Mathf.Min(u, 1f - u), dy = Mathf.Min(v, 1f - v);
                        float d = Mathf.Min(dx * 1.6f, dy);                                  // distance to the nearest edge
                        float a = Mathf.Pow(Mathf.Clamp01(1f - d / 0.22f), 2f) * 0.75f;
                        a += (Mathf.PerlinNoise(u * 7f, v * 7f) - 0.5f) * 0.12f;             // blotches
                        px[y * w + x] = new Color(0.42f, 0.24f, 0.08f, Mathf.Clamp01(a));
                    }
                tex.SetPixels(px);
                tex.Apply(true, true);
                return age = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
            }
        }

        /// <summary>The shadow where the sheet curls into a roll: strong at the left end, gone at the right.</summary>
        public static Sprite CurlShadow => curlShadow != null ? curlShadow : curlShadow = Horizontal("Scroll_CurlShadow", 64, u =>
        {
            float a = Mathf.Pow(1f - u, 1.8f) * 0.62f;
            return new Color(0.2f, 0.11f, 0.04f, a);
        });
    }
}
