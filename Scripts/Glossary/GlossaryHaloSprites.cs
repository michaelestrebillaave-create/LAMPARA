using UnityEngine;

namespace Lampara.Glossary
{
    /// <summary>
    /// The pieces of the book icon's astrolabe (GlossaryHudHalo), drawn in code once and kept: a gold ring, a ring of
    /// compass ticks, a ring of three arcs, a gleam (a comet tail along the ring), a thin ripple ring, a dark disk
    /// and a round seal. All square, centred, with the ring at the same radius so they line up at any size.
    /// </summary>
    public static class HaloSprites
    {
        private const int N = 256;
        private static Sprite ring, ticks, arcs, comet, thin, disk, dot;

        private static readonly Color DeepGold = new Color(0.55f, 0.36f, 0.10f);
        private static readonly Color BrightGold = new Color(1f, 0.88f, 0.55f);
        private static readonly Color Ink = new Color(0.20f, 0.11f, 0.04f);

        private delegate Color Painter(float r, float angle);   // r: 0 centre .. 1 edge; angle: radians, 0 = right, CCW

        private static Sprite Make(string name, Painter paint)
        {
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, name = name, filterMode = FilterMode.Trilinear };
            var px = new Color[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float dx = (x + 0.5f) / N * 2f - 1f, dy = (y + 0.5f) / N * 2f - 1f;
                    px[y * N + x] = paint(Mathf.Sqrt(dx * dx + dy * dy), Mathf.Atan2(dy, dx));
                }
            tex.SetPixels(px);
            tex.Apply(true, true);
            return Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), 100f);
        }

        // 1 inside [a, b] with a soft edge of `soft` (in r units)
        private static float Band(float r, float a, float b, float soft = 0.012f)
        {
            return Mathf.Clamp01((r - a) / soft + 0.5f) * Mathf.Clamp01((b - r) / soft + 0.5f);
        }

        /// <summary>Gold ring with a bevel: dark rim lines, bright middle.</summary>
        public static Sprite Ring => ring != null ? ring : ring = Make("Halo_Ring", (r, a) =>
        {
            float body = Band(r, 0.82f, 0.95f);
            if (body <= 0f) return Color.clear;
            float u = Mathf.InverseLerp(0.82f, 0.95f, r);                   // across the band
            float shine = 1f - Mathf.Abs(u - 0.42f) * 2.2f;                 // highlight a little inside the middle
            float light = 0.5f + 0.5f * Mathf.Sin(a + 2.2f);                // lit from the upper left
            Color c = Color.Lerp(DeepGold, BrightGold, Mathf.Clamp01(shine * 0.8f + light * 0.35f));
            float edge = Band(r, 0.84f, 0.93f, 0.006f);
            c = Color.Lerp(Ink, c, 0.35f + 0.65f * edge);                   // thin dark lines at both rims
            c.a = body;
            return c;
        });

        /// <summary>Thin outer ring with 24 ticks, long ones at the four quarters and a diamond at each quarter.</summary>
        public static Sprite Ticks => ticks != null ? ticks : ticks = Make("Halo_Ticks", (r, a) =>
        {
            float deg = (a * Mathf.Rad2Deg + 360f) % 360f;
            float line = Band(r, 0.885f, 0.9f, 0.008f);
            float step = deg % 15f; float d = Mathf.Min(step, 15f - step);            // degrees to the nearest tick
            bool quarter = Mathf.Abs(Mathf.DeltaAngle(deg, Mathf.Round(deg / 90f) * 90f)) < 7.5f;
            float tickLen = quarter ? 0.1f : 0.055f;
            float tick = Mathf.Clamp01(1f - d / (quarter ? 1.4f : 0.9f)) * Band(r, 0.9f - tickLen, 0.9f, 0.01f);
            // diamond at 45, 135, ...: a small rhombus outside the line
            float dq = Mathf.Abs(Mathf.DeltaAngle(deg, Mathf.Round((deg - 45f) / 90f) * 90f + 45f));
            float dia = Mathf.Clamp01((0.045f - (Mathf.Abs(r - 0.945f) + dq * Mathf.Deg2Rad * 0.9f)) / 0.01f);
            float alpha = Mathf.Max(line * 0.9f, Mathf.Max(tick, dia));
            if (alpha <= 0f) return Color.clear;
            Color c = Color.Lerp(DeepGold, BrightGold, 0.55f + 0.45f * Mathf.Sin(a + 2.2f));
            c.a = alpha;
            return c;
        });

        /// <summary>Three thin arcs of 70 degrees inside the ring, fading at their ends.</summary>
        public static Sprite Arcs => arcs != null ? arcs : arcs = Make("Halo_Arcs", (r, a) =>
        {
            float deg = (a * Mathf.Rad2Deg + 360f) % 360f;
            float within = deg % 120f;
            if (within > 70f) return Color.clear;
            float ends = Mathf.Sin(within / 70f * Mathf.PI);
            float band = Band(r, 0.86f, 0.885f, 0.008f);
            float alpha = band * ends;
            return alpha <= 0f ? Color.clear : new Color(1f, 1f, 1f, alpha);
        });

        /// <summary>A gleam along the ring: bright head at angle 0, tail fading back over 110 degrees.</summary>
        public static Sprite Comet => comet != null ? comet : comet = Make("Halo_Comet", (r, a) =>
        {
            float deg = a * Mathf.Rad2Deg;                          // head at 0, tail on the positive side (CCW)
            if (deg < 0f) deg += 360f;
            float head = deg > 350f ? (360f - deg) / 10f : 0f;      // a little glow just ahead of the head
            float tail = deg <= 110f ? 1f - deg / 110f : 0f;
            float along = Mathf.Max(tail * tail, head * 0.6f);
            float across = Mathf.Clamp01(1f - Mathf.Abs(r - 0.885f) / 0.06f);
            float alpha = along * across * across;
            return alpha <= 0f ? Color.clear : new Color(1f, 1f, 1f, alpha);
        });

        /// <summary>A thin soft ring at the gold ring's radius (the tap ripple).</summary>
        public static Sprite Thin => thin != null ? thin : thin = Make("Halo_Thin", (r, a) =>
        {
            float alpha = Mathf.Clamp01(1f - Mathf.Abs(r - 0.885f) / 0.035f);
            return alpha <= 0f ? Color.clear : new Color(1f, 1f, 1f, alpha * alpha);
        });

        /// <summary>A soft dark disk that gives the book contrast on bright scenes.</summary>
        public static Sprite Disk => disk != null ? disk : disk = Make("Halo_Disk", (r, a) =>
        {
            float alpha = Mathf.Clamp01((1f - r) / 0.35f);
            return new Color(1f, 1f, 1f, alpha * alpha * (3f - 2f * alpha));
        });

        /// <summary>A solid round dot with a crisp edge (the wax seal).</summary>
        public static Sprite Dot => dot != null ? dot : dot = Make("Halo_Dot", (r, a) =>
        {
            float alpha = Mathf.Clamp01((0.9f - r) / 0.04f);
            float shade = 0.75f + 0.25f * Mathf.Clamp01(1f - r) + 0.15f * Mathf.Sin(a + 2.2f) * r;
            return new Color(shade, shade, shade, alpha);
        });
    }
}
