using UnityEngine;
using UnityEngine.UI;

namespace Lampara.Achievements
{
    /// <summary>
    /// Fix_EM: the Trophy Cabinet's new opening. Two dark-wood cabinet doors with brass trim stand shut over the shelves, then swing open to the
    /// sides while the niches light up one by one. . The doors are drawn in code (a small wood-and-brass
    /// texture, no new art files) and never take a tap.
    /// </summary>
    internal class CabinetDoors
    {
        private RectTransform left, right;
        private Image leftImage, rightImage;
        private const float Hold = 0.16f, OpenLength = 0.55f;

        /// <summary>Seconds from the start of the opening until the doors have cleared the shelves.</summary>
        public const float Total = Hold + OpenLength;

        public static CabinetDoors Build(RectTransform board, float x, float y, float w, float h)
        {
            var doors = new CabinetDoors();
            float half = w * 0.5f;
            doors.left = Make("DoorLeft", board, x, y, half, h, hingeLeft: true, out doors.leftImage);
            doors.right = Make("DoorRight", board, x + half, y, half, h, hingeLeft: false, out doors.rightImage);
            doors.Apply(0f);
            return doors;
        }

        private static RectTransform Make(string name, RectTransform parent, float x, float y, float w, float h, bool hingeLeft, out Image image)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.layer = parent.gameObject.layer;
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(hingeLeft ? 0f : 1f, 1f);   // swings on its outer edge
            rt.sizeDelta = new Vector2(w, h);
            rt.anchoredPosition = new Vector2(hingeLeft ? x : x + w, -y);
            image = go.GetComponent<Image>();
            image.sprite = CabinetSprites.Door(hingeLeft);
            image.raycastTarget = false;
            return rt;
        }

        /// <summary>Poses the doors <paramref name="t"/> seconds into the opening (negative or past the end = gone).</summary>
        public void Apply(float t)
        {
            bool gone = t >= Total;
            if (left == null) return;
            left.gameObject.SetActive(!gone);
            right.gameObject.SetActive(!gone);
            if (gone) return;
            float p = Mathf.Clamp01((t - Hold) / OpenLength);
            float e = p * p * (3f - 2f * p);
            float sx = Mathf.Max(0.001f, 1f - e);
            float sy = 1f + 0.07f * Mathf.Sin(e * Mathf.PI);   // the free edge comes towards the viewer on the way
            left.localScale = right.localScale = new Vector3(sx, sy, 1f);
            float shade = 1f - 0.55f * e;
            var c = new Color(shade, shade, shade, 1f - 0.4f * Mathf.Clamp01((e - 0.6f) / 0.4f));
            leftImage.color = rightImage.color = c;
        }

        public void Hide() { if (left != null) { left.gameObject.SetActive(false); right.gameObject.SetActive(false); } }
    }

    /// <summary>Code-made pictures for the cabinet effects (built once).</summary>
    internal static class CabinetSprites
    {
        private static Sprite doorLeft, doorRight;

        public static Sprite Door(bool hingeLeft)
        {
            if (hingeLeft ? doorLeft != null : doorRight != null) return hingeLeft ? doorLeft : doorRight;
            const int W = 256, H = 224;
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "Cabinet_Door" };
            var px = new Color32[W * H];
            var wood = new Color(0.20f, 0.135f, 0.085f);
            var brass = new Color(0.80f, 0.62f, 0.28f);
            var brassDark = new Color(0.45f, 0.32f, 0.13f);
            for (int yy = 0; yy < H; yy++)
                for (int xx = 0; xx < W; xx++)
                {
                    // u runs from the hinge (0) to the free edge (1); v from the top (0) to the bottom (1)
                    float u = (xx + 0.5f) / W, v = 1f - (yy + 0.5f) / H;
                    if (!hingeLeft) u = 1f - u;
                    float grain = Mathf.PerlinNoise(u * 14f + 3f, v * 1.6f) * 0.55f + Mathf.PerlinNoise(u * 60f, v * 5f) * 0.25f;
                    Color col = wood * (0.78f + grain * 0.55f);

                    float dx = Mathf.Min(u, 1f - u), dy = Mathf.Min(v, 1f - v);
                    float edge = Mathf.Min(dx * 1.0f, dy * 1.18f);   // distance to the nearest outside edge (door is wider than tall)
                    // outer dark edge, then a brass line
                    if (edge < 0.012f) col = Color.Lerp(col, Color.black, 0.45f);
                    float line = Mathf.Abs(edge - 0.03f);
                    if (line < 0.0045f) col = Color.Lerp(col, brass, 1f - line / 0.0045f);

                    // recessed panel with a bevel: dark at the top and the hinge side, lit at the bottom and the free side
                    float px0 = 0.10f, px1 = 0.90f, py0 = 0.12f, py1 = 0.88f;
                    if (u > px0 && u < px1 && v > py0 && v < py1)
                    {
                        col *= 0.72f;
                        float bevel = 0.014f;
                        if (u < px0 + bevel || v > py1 - bevel) col = Color.Lerp(col, Color.black, 0.35f);
                        else if (u > px1 - bevel || v < py0 + bevel) col = Color.Lerp(col, brass, 0.28f);
                        // a thin brass inlay inside the panel
                        float inset = Mathf.Min(u - px0, px1 - u, (v - py0) * 0.75f, (py1 - v) * 0.75f);
                        if (Mathf.Abs(inset - 0.045f) < 0.003f) col = Color.Lerp(col, brass, 0.75f);
                    }

                    // a brass knob near the free edge, at the middle of the door
                    float kx = (u - 0.9f) * 1.0f, ky = (v - 0.5f) * 0.88f;
                    float kr = Mathf.Sqrt(kx * kx + ky * ky);
                    if (kr < 0.034f)
                    {
                        float shade = 0.65f + 0.5f * Mathf.Clamp01(0.5f - (kx * 0.7f - ky * 0.7f) / 0.07f);
                        col = Color.Lerp(brassDark, brass, shade);
                        if (kr > 0.029f) col = Color.Lerp(col, Color.black, 0.5f);
                    }
                    else if (kr < 0.05f) col = Color.Lerp(col, Color.black, 0.35f * (1f - (kr - 0.034f) / 0.016f));

                    // two hinge plates on the hinge edge
                    if (u < 0.045f && (Mathf.Abs(v - 0.2f) < 0.045f || Mathf.Abs(v - 0.8f) < 0.045f)) col = Color.Lerp(col, brass, 0.85f);

                    px[yy * W + xx] = col;
                }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            var sprite = Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(0.5f, 0.5f), 100f);
            if (hingeLeft) doorLeft = sprite; else doorRight = sprite;
            return sprite;
        }
    }
}
