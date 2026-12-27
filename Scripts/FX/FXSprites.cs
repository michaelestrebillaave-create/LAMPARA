using UnityEngine;

namespace Lampara.FX
{
    /// <summary>Small textures made in code for the effects: a soft dot (sparks, embers) and a vignette (screen edges).</summary>
    public static class FXSprites
    {
        private static Sprite softDot, vignette, arrow;

        /// <summary>A soft-edged arrow head pointing right (rotate it to point anywhere).</summary>
        public static Sprite Arrow
        {
            get
            {
                if (arrow != null) return arrow;
                const int n = 96;
                var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "FX_Arrow" };
                var px = new Color32[n * n];
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        // a chevron: two thick strokes meeting at the tip on the right
                        float u = (x + 0.5f) / n, v = (y + 0.5f) / n - 0.5f;
                        float tipX = 0.82f;
                        float along = tipX - u;                       // distance back from the tip
                        float edge = Mathf.Abs(Mathf.Abs(v) - along * 0.85f);
                        float a = along < 0f || along > 0.55f ? 0f : Mathf.Clamp01(1f - edge / 0.09f);
                        a *= Mathf.Clamp01((0.55f - along) / 0.08f);
                        px[y * n + x] = new Color32(255, 255, 255, (byte)(Mathf.SmoothStep(0f, 1f, a) * 255f));
                    }
                tex.SetPixels32(px);
                tex.Apply(false, true);
                return arrow = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
            }
        }

        /// <summary>A round dot, bright in the middle and fading to nothing at the rim.</summary>
        public static Sprite SoftDot
        {
            get
            {
                if (softDot != null) return softDot;
                const int n = 64;
                var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "FX_SoftDot" };
                var px = new Color32[n * n];
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                        float r = Mathf.Sqrt(dx * dx + dy * dy);
                        float a = Mathf.Clamp01(1f - r);
                        a = a * a * (3f - 2f * a);
                        px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                    }
                tex.SetPixels32(px);
                tex.Apply(false, true);
                return softDot = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
            }
        }

        /// <summary>Clear in the middle, darkening towards the edges and corners of the screen.</summary>
        public static Sprite Vignette
        {
            get
            {
                if (vignette != null) return vignette;
                const int w = 128, h = 72;
                var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "FX_Vignette" };
                var px = new Color32[w * h];
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        float dx = (x + 0.5f) / w * 2f - 1f, dy = (y + 0.5f) / h * 2f - 1f;
                        float r = Mathf.Sqrt(dx * dx * 0.8f + dy * dy * 1.1f);
                        float a = Mathf.Clamp01((r - 0.55f) / 0.7f);
                        a = a * a;
                        px[y * w + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                    }
                tex.SetPixels32(px);
                tex.Apply(false, true);
                return vignette = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
            }
        }
    }
}
