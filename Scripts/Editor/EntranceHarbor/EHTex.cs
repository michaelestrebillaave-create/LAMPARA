// Procedural textures for the Entrance Harbor map: the pinned sea chart and the
// handwritten letter with its compass rose. Everything is generated - no imported art.
using System.Collections.Generic;
using UnityEngine;

namespace LamparaEH
{
    public static class EHTex
    {
        // ---------- tiny 5x7 bitmap font ----------
        static Dictionary<char, string[]> _font;
        static Dictionary<char, string[]> Font
        {
            get
            {
                if (_font != null) return _font;
                _font = new Dictionary<char, string[]>();
                string[] raw = new string[]
                {
                    "A,01110,10001,10001,11111,10001,10001,10001",
                    "B,11110,10001,10001,11110,10001,10001,11110",
                    "C,01111,10000,10000,10000,10000,10000,01111",
                    "D,11110,10001,10001,10001,10001,10001,11110",
                    "E,11111,10000,10000,11110,10000,10000,11111",
                    "F,11111,10000,10000,11110,10000,10000,10000",
                    "G,01110,10001,10000,10111,10001,10001,01111",
                    "H,10001,10001,10001,11111,10001,10001,10001",
                    "I,11111,00100,00100,00100,00100,00100,11111",
                    "J,00111,00010,00010,00010,00010,10010,01100",
                    "K,10001,10010,10100,11000,10100,10010,10001",
                    "L,10000,10000,10000,10000,10000,10000,11111",
                    "M,10001,11011,10101,10101,10001,10001,10001",
                    "N,10001,11001,10101,10011,10001,10001,10001",
                    "O,01110,10001,10001,10001,10001,10001,01110",
                    "P,11110,10001,10001,11110,10000,10000,10000",
                    "Q,01110,10001,10001,10001,10101,10010,01101",
                    "R,11110,10001,10001,11110,10100,10010,10001",
                    "S,01111,10000,10000,01110,00001,00001,11110",
                    "T,11111,00100,00100,00100,00100,00100,00100",
                    "U,10001,10001,10001,10001,10001,10001,01110",
                    "V,10001,10001,10001,10001,10001,01010,00100",
                    "W,10001,10001,10001,10101,10101,11011,10001",
                    "X,10001,10001,01010,00100,01010,10001,10001",
                    "Y,10001,10001,01010,00100,00100,00100,00100",
                    "Z,11111,00001,00010,00100,01000,10000,11111",
                    "0,01110,10001,10011,10101,11001,10001,01110",
                    "1,00100,01100,00100,00100,00100,00100,01110",
                    "2,01110,10001,00001,00010,00100,01000,11111",
                    "3,11111,00010,00100,00010,00001,10001,01110",
                    "4,00010,00110,01010,10010,11111,00010,00010",
                    "5,11111,10000,11110,00001,00001,10001,01110",
                    "6,00110,01000,10000,11110,10001,10001,01110",
                    "7,11111,00001,00010,00100,01000,01000,01000",
                    "8,01110,10001,10001,01110,10001,10001,01110",
                    "9,01110,10001,10001,01111,00001,00010,01100",
                    " ,00000,00000,00000,00000,00000,00000,00000",
                    ".,00000,00000,00000,00000,00000,01100,01100",
                    "-,00000,00000,00000,01110,00000,00000,00000",
                };
                for (int i = 0; i < raw.Length; i++)
                {
                    string[] parts = raw[i].Split(',');
                    string[] rows = new string[7];
                    for (int r = 0; r < 7; r++) rows[r] = parts[r + 1];
                    _font[parts[0][0]] = rows;
                }
                return _font;
            }
        }

        static void Px(Color[] buf, int w, int h, int x, int y, Color c, float a)
        {
            if (x < 0 || y < 0 || x >= w || y >= h) return;
            int i = y * w + x;
            buf[i] = Color.Lerp(buf[i], c, Mathf.Clamp01(a));
        }

        public static void Text(Color[] buf, int w, int h, string s, int x, int y, int scale, Color c, float a)
        {
            s = s.ToUpperInvariant();
            int cx = x;
            for (int k = 0; k < s.Length; k++)
            {
                string[] g;
                if (!Font.TryGetValue(s[k], out g)) { cx += 6 * scale; continue; }
                for (int r = 0; r < 7; r++)
                    for (int col = 0; col < 5; col++)
                        if (g[r][col] == '1')
                            for (int sy = 0; sy < scale; sy++)
                                for (int sx = 0; sx < scale; sx++)
                                    Px(buf, w, h, cx + col * scale + sx, y + (6 - r) * scale + sy, c, a);
                cx += 6 * scale;
            }
        }

        public static void Line(Color[] buf, int w, int h, float x0, float y0, float x1, float y1, float thick, Color c, float a)
        {
            float dx = x1 - x0, dy = y1 - y0;
            int steps = Mathf.CeilToInt(Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy)) * 1.6f) + 1;
            int ti = Mathf.Max(0, Mathf.CeilToInt(thick * 0.5f));
            for (int s = 0; s <= steps; s++)
            {
                float t = s / (float)steps;
                int px = Mathf.RoundToInt(x0 + dx * t);
                int py = Mathf.RoundToInt(y0 + dy * t);
                for (int oy = -ti; oy <= ti; oy++)
                    for (int ox = -ti; ox <= ti; ox++)
                    {
                        float d = Mathf.Sqrt(ox * ox + oy * oy);
                        if (d > thick * 0.5f + 0.35f) continue;
                        Px(buf, w, h, px + ox, py + oy, c, a);
                    }
            }
        }

        public static void DashedLine(Color[] buf, int w, int h, float x0, float y0, float x1, float y1, float dash, float gap, float thick, Color c, float a)
        {
            float len = Mathf.Sqrt((x1 - x0) * (x1 - x0) + (y1 - y0) * (y1 - y0));
            if (len < 1f) return;
            float ux = (x1 - x0) / len, uy = (y1 - y0) / len;
            float pos = 0f;
            while (pos < len)
            {
                float e = Mathf.Min(pos + dash, len);
                Line(buf, w, h, x0 + ux * pos, y0 + uy * pos, x0 + ux * e, y0 + uy * e, thick, c, a);
                pos = e + gap;
            }
        }

        public static void FillPoly(Color[] buf, int w, int h, List<Vector2> pts, Color c, float a)
        {
            float miny = float.MaxValue, maxy = float.MinValue;
            for (int i = 0; i < pts.Count; i++) { miny = Mathf.Min(miny, pts[i].y); maxy = Mathf.Max(maxy, pts[i].y); }
            int y0 = Mathf.Max(0, Mathf.FloorToInt(miny)), y1 = Mathf.Min(h - 1, Mathf.CeilToInt(maxy));
            List<float> xs = new List<float>();
            for (int y = y0; y <= y1; y++)
            {
                xs.Clear();
                for (int i = 0; i < pts.Count; i++)
                {
                    Vector2 p = pts[i], q = pts[(i + 1) % pts.Count];
                    if ((p.y <= y && q.y > y) || (q.y <= y && p.y > y))
                        xs.Add(p.x + (y - p.y) / (q.y - p.y) * (q.x - p.x));
                }
                xs.Sort();
                for (int i = 0; i + 1 < xs.Count; i += 2)
                {
                    int a0 = Mathf.Max(0, Mathf.CeilToInt(xs[i])), a1 = Mathf.Min(w - 1, Mathf.FloorToInt(xs[i + 1]));
                    for (int x = a0; x <= a1; x++) Px(buf, w, h, x, y, c, a);
                }
            }
        }

        public static void Outline(Color[] buf, int w, int h, List<Vector2> pts, float thick, Color c, float a)
        {
            for (int i = 0; i < pts.Count; i++)
            {
                Vector2 p = pts[i], q = pts[(i + 1) % pts.Count];
                Line(buf, w, h, p.x, p.y, q.x, q.y, thick, c, a);
            }
        }

        static float Noise(float x, float y, float f, int seed)
        {
            return Mathf.PerlinNoise(x * f + seed * 13.7f, y * f + seed * 7.3f);
        }

        static Texture2D Finish(Color[] buf, int w, int h, string name)
        {
            Texture2D t = new Texture2D(w, h, TextureFormat.RGBA32, true);
            t.name = name;
            t.SetPixels(buf);
            t.Apply(true);
            return t;
        }

        // ---------------------------------------------------------------- CHART
        // Aged nautical sea chart: coastline, depth soundings, dashed rhumb lines, labels.
        public static Texture2D Chart(int w, int h, int seed)
        {
            System.Random r = new System.Random(seed);
            Color[] buf = new Color[w * h];

            // Deliberately dark and olive: this chart hangs in shadow and only the lamp
            // side of it should lift. A bright parchment here blows out the whole left half.
            Color paperA = new Color(0.540f, 0.482f, 0.360f);
            Color paperB = new Color(0.412f, 0.358f, 0.253f);
            Color ink = new Color(0.110f, 0.082f, 0.052f);
            Color inkSoft = new Color(0.196f, 0.152f, 0.100f);
            Color land = new Color(0.474f, 0.416f, 0.298f);

            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float fx = x / (float)w, fy = y / (float)h;
                    float n = Noise(fx, fy, 5f, seed) * 0.55f + Noise(fx, fy, 17f, seed + 3) * 0.30f + Noise(fx, fy, 41f, seed + 9) * 0.15f;
                    Color c = Color.Lerp(paperB, paperA, Mathf.Clamp01(n * 1.25f));
                    // aged, darker toward the edges
                    float ex = Mathf.Min(fx, 1f - fx), ey = Mathf.Min(fy, 1f - fy);
                    float edge = Mathf.Clamp01(Mathf.Min(ex, ey) / 0.16f);
                    c = Color.Lerp(c * 0.62f, c, 0.30f + 0.70f * edge);
                    buf[y * w + x] = c;
                }

            // foxing / water stains
            for (int i = 0; i < 26; i++)
            {
                float cx = (float)r.NextDouble() * w, cy = (float)r.NextDouble() * h;
                float rad = 10f + (float)r.NextDouble() * 55f;
                for (int y = (int)(cy - rad); y <= (int)(cy + rad); y++)
                    for (int x = (int)(cx - rad); x <= (int)(cx + rad); x++)
                    {
                        float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
                        if (d > rad) continue;
                        Px(buf, w, h, x, y, new Color(0.55f, 0.45f, 0.30f), (1f - d / rad) * 0.16f);
                    }
            }

            // landmass: a wandering coastline down the left of the chart
            List<Vector2> coast = new List<Vector2>();
            coast.Add(new Vector2(-20, -20));
            int nPts = 26;
            for (int i = 0; i <= nPts; i++)
            {
                float t = i / (float)nPts;
                float y = -10f + t * (h + 20f);
                float baseX = w * (0.30f + 0.26f * Mathf.Sin(t * 3.1f + 0.6f) + 0.10f * Mathf.Sin(t * 8.4f + 2.2f));
                baseX += (float)(r.NextDouble() - 0.5) * w * 0.075f;
                coast.Add(new Vector2(baseX, y));
            }
            coast.Add(new Vector2(-20, h + 20));
            FillPoly(buf, w, h, coast, land, 0.85f);
            Outline(buf, w, h, coast, 2.6f, ink, 0.80f);

            // inner shore hatching
            for (int i = 1; i < coast.Count - 2; i++)
            {
                Vector2 p = coast[i];
                Line(buf, w, h, p.x - 7f, p.y, p.x - 22f - (float)r.NextDouble() * 14f, p.y + 5f, 1.4f, inkSoft, 0.35f);
            }

            // a small island + a bay inlet
            List<Vector2> isle = new List<Vector2>();
            float ix = w * 0.60f, iy = h * 0.30f;
            for (int i = 0; i < 11; i++)
            {
                float a = i / 11f * Mathf.PI * 2f;
                float rad = w * (0.035f + 0.022f * (float)r.NextDouble());
                isle.Add(new Vector2(ix + Mathf.Cos(a) * rad, iy + Mathf.Sin(a) * rad * 0.72f));
            }
            FillPoly(buf, w, h, isle, land, 0.85f);
            Outline(buf, w, h, isle, 2.2f, ink, 0.80f);

            // depth contour lines following the coast
            for (int k = 1; k <= 3; k++)
            {
                List<Vector2> cl = new List<Vector2>();
                for (int i = 1; i < coast.Count - 1; i++) cl.Add(coast[i] + new Vector2(k * w * 0.055f, 0f));
                for (int i = 0; i + 1 < cl.Count; i++)
                    DashedLine(buf, w, h, cl[i].x, cl[i].y, cl[i + 1].x, cl[i + 1].y, 9f, 7f, 1.3f, inkSoft, 0.42f);
            }

            // rhumb lines radiating from a compass node
            float rx = w * 0.66f, ry = h * 0.66f;
            for (int i = 0; i < 8; i++)
            {
                float a = i / 8f * Mathf.PI * 2f + 0.22f;
                DashedLine(buf, w, h, rx, ry, rx + Mathf.Cos(a) * w * 1.4f, ry + Mathf.Sin(a) * h * 1.4f, 14f, 10f, 1.2f, inkSoft, 0.34f);
            }
            for (int i = 0; i < 3; i++)
            {
                float yy = h * (0.18f + 0.30f * i);
                DashedLine(buf, w, h, -20, yy, w + 20, yy + w * 0.22f, 16f, 12f, 1.1f, inkSoft, 0.26f);
            }

            // depth soundings scattered over the sea
            string[] nums = { "20", "14", "19", "13", "36", "15", "10", "29", "13", "33", "23", "16", "21", "15", "11", "26", "9", "18", "24", "12", "31", "17", "22", "28" };
            for (int i = 0; i < 46; i++)
            {
                int x = (int)(w * (0.30f + (float)r.NextDouble() * 0.68f));
                int y = (int)(h * (0.03f + (float)r.NextDouble() * 0.94f));
                Text(buf, w, h, nums[r.Next(nums.Length)], x, y, Mathf.Max(1, w / 256), ink, 0.62f);
            }

            // place names
            int sc = Mathf.Max(1, w / 200);
            Text(buf, w, h, "STROOM", (int)(w * 0.36f), (int)(h * 0.725f), sc, ink, 0.74f);
            Text(buf, w, h, "E W L", (int)(w * 0.10f), (int)(h * 0.315f), sc * 2, ink, 0.66f);
            Text(buf, w, h, "AMBON LE VAAGE", (int)(w * 0.08f), (int)(h * 0.205f), sc, ink, 0.70f);
            Text(buf, w, h, "ALBION", (int)(w * 0.66f), (int)(h * 0.215f), sc, ink, 0.70f);
            Text(buf, w, h, "GOLFO DE MANILA", (int)(w * 0.40f), (int)(h * 0.790f), sc, ink, 0.58f);
            Text(buf, w, h, "N 14.35", (int)(w * 0.66f), (int)(h * 0.862f), sc, inkSoft, 0.50f);

            // graticule tick marks around the border
            for (int i = 0; i < 14; i++)
            {
                float t = i / 13f;
                Line(buf, w, h, t * w, 0, t * w, 9, 1.6f, ink, 0.45f);
                Line(buf, w, h, t * w, h - 1, t * w, h - 10, 1.6f, ink, 0.45f);
                Line(buf, w, h, 0, t * h, 9, t * h, 1.6f, ink, 0.45f);
                Line(buf, w, h, w - 1, t * h, w - 10, t * h, 1.6f, ink, 0.45f);
            }
            Line(buf, w, h, 4, 4, w - 5, 4, 2.2f, ink, 0.55f);
            Line(buf, w, h, 4, h - 5, w - 5, h - 5, 2.2f, ink, 0.55f);
            Line(buf, w, h, 4, 4, 4, h - 5, 2.2f, ink, 0.55f);
            Line(buf, w, h, w - 5, 4, w - 5, h - 5, 2.2f, ink, 0.55f);

            return Finish(buf, w, h, "EH_SeaChart");
        }

        // --------------------------------------------------------------- LETTER
        // Parchment leaf: illegible cursive script plus a compass rose bottom-right.
        public static Texture2D Letter(int w, int h, int seed)
        {
            System.Random r = new System.Random(seed);
            Color[] buf = new Color[w * h];

            Color paperA = new Color(0.760f, 0.684f, 0.530f);
            Color paperB = new Color(0.648f, 0.568f, 0.420f);
            Color ink = new Color(0.140f, 0.100f, 0.062f);

            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float fx = x / (float)w, fy = y / (float)h;
                    float n = Noise(fx, fy, 4f, seed) * 0.6f + Noise(fx, fy, 19f, seed + 5) * 0.4f;
                    Color c = Color.Lerp(paperB, paperA, Mathf.Clamp01(n * 1.3f));
                    float ex = Mathf.Min(fx, 1f - fx), ey = Mathf.Min(fy, 1f - fy);
                    float edge = Mathf.Clamp01(Mathf.Min(ex, ey) / 0.10f);
                    c = Color.Lerp(c * 0.70f, c, 0.25f + 0.75f * edge);
                    buf[y * w + x] = c;
                }

            for (int i = 0; i < 14; i++)
            {
                float cx = (float)r.NextDouble() * w, cy = (float)r.NextDouble() * h;
                float rad = 8f + (float)r.NextDouble() * 40f;
                for (int y = (int)(cy - rad); y <= (int)(cy + rad); y++)
                    for (int x = (int)(cx - rad); x <= (int)(cx + rad); x++)
                    {
                        float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
                        if (d > rad) continue;
                        Px(buf, w, h, x, y, new Color(0.60f, 0.50f, 0.34f), (1f - d / rad) * 0.14f);
                    }
            }

            // Cursive: a continuous pen walking a baseline in connected arches, with
            // ascenders, descenders and loops. Reads as real script rather than as zigzag.
            int lines = 9;
            float top = h * 0.905f, lineGap = h * 0.086f;
            float xh = h * 0.0175f;          // x-height
            float slant = 0.28f;             // italic lean
            for (int li = 0; li < lines; li++)
            {
                float ly = top - li * lineGap;
                float x = w * (0.095f + (float)r.NextDouble() * 0.025f);
                float xEnd = w * (li == lines - 1 ? 0.46f : (0.74f + (float)r.NextDouble() * 0.16f));
                // the bottom-right quarter is reserved for the compass rose
                if (ly < h * 0.345f) xEnd = Mathf.Min(xEnd, w * 0.545f);
                // first line is indented like a salutation, drawn a little larger
                float scale = (li == 0) ? 1.25f : 1f;

                while (x < xEnd)
                {
                    int letters = 2 + r.Next(6);
                    float px = x, py = ly;
                    for (int L = 0; L < letters && x < xEnd; L++)
                    {
                        float adv = w * (0.0125f + (float)r.NextDouble() * 0.0075f) * scale;
                        float kind = (float)r.NextDouble();
                        float up = xh * scale, dn = 0f;
                        if (kind < 0.16f) up = xh * 2.7f * scale;        // ascender: l, b, h
                        else if (kind < 0.28f) { up = xh * 0.55f * scale; dn = xh * 1.6f * scale; }  // descender: g, y, p
                        int steps = 8;
                        for (int s = 1; s <= steps; s++)
                        {
                            float t = s / (float)steps;
                            float arc = Mathf.Sin(t * Mathf.PI);
                            float ny = ly + arc * up - Mathf.Max(0f, Mathf.Sin((t - 0.55f) * 2.2f)) * dn;
                            float nx = x + adv * t + (ny - ly) * slant;
                            Line(buf, w, h, px, py, nx, ny, 1.75f * scale, ink, 0.80f);
                            px = nx; py = ny;
                        }
                        // a closed loop on the taller letters
                        if (kind < 0.16f)
                        {
                            float lx = x + adv * 0.5f, lyy = ly + up * 0.80f;
                            for (int s = 0; s < 8; s++)
                            {
                                float a0 = s / 8f * Mathf.PI * 2f, a1 = (s + 1) / 8f * Mathf.PI * 2f;
                                float rx = adv * 0.26f, ry = up * 0.24f;
                                Line(buf, w, h, lx + Mathf.Cos(a0) * rx, lyy + Mathf.Sin(a0) * ry,
                                                lx + Mathf.Cos(a1) * rx, lyy + Mathf.Sin(a1) * ry, 1.5f, ink, 0.72f);
                            }
                        }
                        x += adv;
                    }
                    // cross a t / dot an i now and then
                    if (r.NextDouble() < 0.5f)
                    {
                        float tx = x - w * 0.02f;
                        Line(buf, w, h, tx - w * 0.012f, ly + xh * 1.7f, tx + w * 0.010f, ly + xh * 1.85f, 1.5f, ink, 0.70f);
                    }
                    x += w * (0.013f + (float)r.NextDouble() * 0.020f);
                }
            }
            // a signature flourish under the last line
            {
                float sy = top - lines * lineGap + h * 0.012f;
                float sx = w * 0.12f, px = sx, py = sy;
                for (int s = 1; s <= 46; s++)
                {
                    float t = s / 46f;
                    float nx = sx + t * w * 0.26f;
                    float ny = sy + Mathf.Sin(t * 7.4f) * xh * 1.5f * (1f - t * 0.45f);
                    Line(buf, w, h, px, py, nx, ny, 2.1f, ink, 0.84f);
                    px = nx; py = ny;
                }
            }

            CompassRose(buf, w, h, w * 0.755f, h * 0.185f, w * 0.145f, ink, r);
            return Finish(buf, w, h, "EH_Letter");
        }

        public static void CompassRose(Color[] buf, int w, int h, float cx, float cy, float R, Color ink, System.Random r)
        {
            Color light = new Color(0.92f, 0.86f, 0.70f);
            // outer + inner rings
            for (int i = 0; i < 96; i++)
            {
                float a = i / 96f * Mathf.PI * 2f, a2 = (i + 1) / 96f * Mathf.PI * 2f;
                Line(buf, w, h, cx + Mathf.Cos(a) * R, cy + Mathf.Sin(a) * R, cx + Mathf.Cos(a2) * R, cy + Mathf.Sin(a2) * R, 1.8f, ink, 0.80f);
                Line(buf, w, h, cx + Mathf.Cos(a) * R * 0.86f, cy + Mathf.Sin(a) * R * 0.86f, cx + Mathf.Cos(a2) * R * 0.86f, cy + Mathf.Sin(a2) * R * 0.86f, 1.2f, ink, 0.62f);
            }
            // tick marks
            for (int i = 0; i < 32; i++)
            {
                float a = i / 32f * Mathf.PI * 2f;
                float inner = (i % 4 == 0) ? 0.74f : 0.80f;
                Line(buf, w, h, cx + Mathf.Cos(a) * R * inner, cy + Mathf.Sin(a) * R * inner, cx + Mathf.Cos(a) * R * 0.86f, cy + Mathf.Sin(a) * R * 0.86f, 1.3f, ink, 0.70f);
            }
            // 8-point star, alternating filled / hollow blades
            for (int i = 0; i < 8; i++)
            {
                float a = i / 8f * Mathf.PI * 2f - Mathf.PI * 0.5f;
                float len = (i % 2 == 0) ? R * 0.74f : R * 0.44f;
                float wdt = (i % 2 == 0) ? R * 0.16f : R * 0.11f;
                Vector2 tip = new Vector2(cx + Mathf.Cos(a) * len, cy + Mathf.Sin(a) * len);
                Vector2 l = new Vector2(cx + Mathf.Cos(a + Mathf.PI * 0.5f) * wdt, cy + Mathf.Sin(a + Mathf.PI * 0.5f) * wdt);
                Vector2 rr = new Vector2(cx + Mathf.Cos(a - Mathf.PI * 0.5f) * wdt, cy + Mathf.Sin(a - Mathf.PI * 0.5f) * wdt);
                Vector2 ctr = new Vector2(cx, cy);
                List<Vector2> half1 = new List<Vector2> { ctr, l, tip };
                List<Vector2> half2 = new List<Vector2> { ctr, tip, rr };
                FillPoly(buf, w, h, half1, ink, 0.85f);
                FillPoly(buf, w, h, half2, light, 0.55f);
                Outline(buf, w, h, half1, 1.3f, ink, 0.85f);
                Outline(buf, w, h, half2, 1.3f, ink, 0.85f);
            }
            // hub
            for (int i = 0; i < 24; i++)
            {
                float a = i / 24f * Mathf.PI * 2f, a2 = (i + 1) / 24f * Mathf.PI * 2f;
                Line(buf, w, h, cx + Mathf.Cos(a) * R * 0.12f, cy + Mathf.Sin(a) * R * 0.12f, cx + Mathf.Cos(a2) * R * 0.12f, cy + Mathf.Sin(a2) * R * 0.12f, 1.6f, ink, 0.85f);
            }
            // fleur-de-lis style north marker
            Text(buf, w, h, "N", (int)(cx - R * 0.075f), (int)(cy + R * 0.80f), Mathf.Max(1, (int)(R / 14f)), ink, 0.85f);
        }
    }
}
