// Entrance Harbor map - low poly mesh builder with build-time baked vertex lighting.
// Editor-only build tooling for [MAP_ENTRANCE_HarborDesk].
using System.Collections.Generic;
using UnityEngine;

namespace LamparaEH
{
    public class EHLamp
    {
        public Vector3 pos;
        public Color color;
        public float intensity;
        public float range;
        public EHLamp(Vector3 p, Color c, float i, float r) { pos = p; color = c; intensity = i; range = r; }
    }

    // Build-time lighting model. Everything is baked into vertex colours so the
    // finished map needs zero real-time lights (no conflict with other maps in the scene).
    public static class EHLight
    {
        public static Vector3 MoonDir = new Vector3(-0.42f, 0.74f, -0.53f).normalized;
        public static Color MoonColor = new Color(0.58f, 0.70f, 1.00f);
        public static float MoonInt = 0.36f;
        public static Color Ambient = new Color(0.048f, 0.066f, 0.112f);
        public static Color SkyBounce = new Color(0.046f, 0.070f, 0.128f);
        public static Color GroundBounce = new Color(0.010f, 0.012f, 0.019f);
        public static List<EHLamp> Lamps = new List<EHLamp>();

        public static Vector3 CamPos = new Vector3(0f, 3.0f, 0f);
        public static Color FogColor = new Color(0.135f, 0.190f, 0.305f);
        public static float FogStart = 30f;
        public static float FogEnd = 205f;
        public static float FogMax = 0.94f;

        public static Color Shade(Color b, Vector3 n, Vector3 p, float lampScale)
        {
            float nd = Vector3.Dot(n, MoonDir);
            float moon = Mathf.Max(0f, nd);
            moon = moon * moon * 0.55f + moon * 0.45f;
            float up = Mathf.Clamp01(n.y * 0.5f + 0.5f);

            Color l = Ambient + MoonColor * (MoonInt * moon) + SkyBounce * up + GroundBounce * (1f - up);
            Color c = new Color(b.r * l.r, b.g * l.g, b.b * l.b);

            if (lampScale > 0f)
            {
                for (int i = 0; i < Lamps.Count; i++)
                {
                    EHLamp L = Lamps[i];
                    Vector3 d = L.pos - p;
                    float dist = d.magnitude;
                    if (dist >= L.range) continue;
                    float att = 1f - dist / L.range;
                    att = att * att;
                    float ndl = Mathf.Max(0f, Vector3.Dot(n, d / Mathf.Max(dist, 1e-4f)));
                    float k = L.intensity * att * (0.28f + 0.72f * ndl) * lampScale;
                    c.r += b.r * L.color.r * k;
                    c.g += b.g * L.color.g * k;
                    c.b += b.b * L.color.b * k;
                }
            }

            float dcam = Vector3.Distance(p, CamPos);
            float f = Mathf.Clamp01((dcam - FogStart) / (FogEnd - FogStart)) * FogMax;
            c = Color.Lerp(c, FogColor, f);
            c.a = 1f;
            return c;
        }

        public static float FogAmount(Vector3 p)
        {
            float dcam = Vector3.Distance(p, CamPos);
            return Mathf.Clamp01((dcam - FogStart) / (FogEnd - FogStart)) * FogMax;
        }
    }

    // Flat-shaded mesh accumulator. Every triangle owns its vertices so the
    // faceting stays crisp, exactly like the reference art.
    public class MB
    {
        public List<Vector3> V = new List<Vector3>();
        public List<int> T = new List<int>();
        public List<Color> C = new List<Color>();
        public List<Vector2> UV = new List<Vector2>();

        public float Jitter = 0.05f;
        public float LampScale = 1f;
        public bool Emissive = false;
        System.Random rnd;

        public MB(int seed) { rnd = new System.Random(seed); }
        public MB() : this(9137) { }

        public float Rand01() { return (float)rnd.NextDouble(); }
        public float Rng(float a, float b) { return a + (float)rnd.NextDouble() * (b - a); }
        float J() { return 1f + (float)(rnd.NextDouble() * 2.0 - 1.0) * Jitter; }

        public void TriUV(Vector3 a, Vector3 b, Vector3 c, Color col, Vector2 ua, Vector2 ub, Vector2 uc)
        {
            Vector3 n = Vector3.Cross(b - a, c - a);
            float m = n.magnitude;
            if (m < 1e-9f) return;
            n /= m;
            Vector3 mid = (a + b + c) * (1f / 3f);
            Color sc = Emissive ? col : EHLight.Shade(col, n, mid, LampScale);
            float j = J();
            sc.r *= j; sc.g *= j; sc.b *= j; sc.a = 1f;
            int i0 = V.Count;
            V.Add(a); V.Add(b); V.Add(c);
            UV.Add(ua); UV.Add(ub); UV.Add(uc);
            C.Add(sc); C.Add(sc); C.Add(sc);
            T.Add(i0); T.Add(i0 + 1); T.Add(i0 + 2);
        }

        public void Tri(Vector3 a, Vector3 b, Vector3 c, Color col)
        {
            TriUV(a, b, c, col, Vector2.zero, Vector2.zero, Vector2.zero);
        }

        // Per-vertex coloured triangle, emitted raw. Used for additive glows, where a
        // bright centre vertex fading to black rim vertices gives a smooth radial falloff.
        public void TriGrad(Vector3 a, Vector3 b, Vector3 c, Color ca, Color cb, Color cc)
        {
            int i0 = V.Count;
            V.Add(a); V.Add(b); V.Add(c);
            UV.Add(Vector2.zero); UV.Add(Vector2.zero); UV.Add(Vector2.zero);
            ca.a = 1f; cb.a = 1f; cc.a = 1f;
            C.Add(ca); C.Add(cb); C.Add(cc);
            T.Add(i0); T.Add(i0 + 1); T.Add(i0 + 2);
        }

        // Additive glow disc lying in a plane, e.g. a lamp pool on a deck.
        public void GlowOriented(Vector3 center, Vector3 normal, float rx, float rz, Color col, int seg)
        {
            Vector3 n = normal.normalized;
            Vector3 u = Vector3.Normalize(Vector3.Cross(Mathf.Abs(n.y) > 0.9f ? Vector3.forward : Vector3.up, n));
            Vector3 v = Vector3.Cross(n, u);
            Vector3 c0 = center + n * 0.0008f;
            for (int i = 0; i < seg; i++)
            {
                float a0 = i / (float)seg * Mathf.PI * 2f, a1 = (i + 1) / (float)seg * Mathf.PI * 2f;
                TriGrad(c0,
                    c0 + u * (Mathf.Cos(a0) * rx) + v * (Mathf.Sin(a0) * rz),
                    c0 + u * (Mathf.Cos(a1) * rx) + v * (Mathf.Sin(a1) * rz),
                    col, Color.black, Color.black);
            }
        }

        // Camera facing additive glow disc.
        public void Glow(Vector3 center, Vector3 viewer, float radius, Color col, int seg)
        {
            Vector3 n = (viewer - center).normalized;
            Vector3 u = Vector3.Normalize(Vector3.Cross(Vector3.up, n));
            if (u.sqrMagnitude < 0.5f) u = Vector3.right;
            Vector3 v = Vector3.Cross(n, u);
            Vector3 c0 = center + n * (radius * 0.02f);
            for (int i = 0; i < seg; i++)
            {
                float a0 = i / (float)seg * Mathf.PI * 2f, a1 = (i + 1) / (float)seg * Mathf.PI * 2f;
                TriGrad(c0,
                    c0 + u * (Mathf.Cos(a0) * radius) + v * (Mathf.Sin(a0) * radius),
                    c0 + u * (Mathf.Cos(a1) * radius) + v * (Mathf.Sin(a1) * radius),
                    col, Color.black, Color.black);
            }
        }

        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color col)
        {
            Tri(a, b, c, col); Tri(a, c, d, col);
        }

        // Quad that always ends up facing 'outward'. Winding drives both culling AND the
        // baked shading normal, so getting it wrong shades a lit face as if it were in shadow.
        public void QuadOut(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward, Color col)
        {
            Vector3 n = Vector3.Cross(b - a, c - a);
            if (Vector3.Dot(n, outward) < 0f) Quad(d, c, b, a, col);
            else Quad(a, b, c, d, col);
        }

        public void TriOut(Vector3 a, Vector3 b, Vector3 c, Vector3 outward, Color col)
        {
            Vector3 n = Vector3.Cross(b - a, c - a);
            if (Vector3.Dot(n, outward) < 0f) Tri(c, b, a, col);
            else Tri(a, b, c, col);
        }

        // Quad with a full 0..1 UV mapping (a=00, b=10, c=11, d=01).
        public void QuadTex(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color col)
        {
            Vector2 u00 = new Vector2(0, 0), u10 = new Vector2(1, 0), u11 = new Vector2(1, 1), u01 = new Vector2(0, 1);
            TriUV(a, b, c, col, u00, u10, u11);
            TriUV(a, c, d, col, u00, u11, u01);
        }

        public void Box(Vector3 center, Vector3 size, Quaternion rot, Color col)
        {
            Vector3 h = size * 0.5f;
            Vector3[] p = new Vector3[8];
            for (int i = 0; i < 8; i++)
            {
                Vector3 s = new Vector3((i & 1) == 0 ? -h.x : h.x, (i & 2) == 0 ? -h.y : h.y, (i & 4) == 0 ? -h.z : h.z);
                p[i] = center + rot * s;
            }
            Quad(p[0], p[2], p[3], p[1], col); // -Z
            Quad(p[4], p[5], p[7], p[6], col); // +Z
            Quad(p[0], p[4], p[6], p[2], col); // -X
            Quad(p[1], p[3], p[7], p[5], col); // +X
            Quad(p[0], p[1], p[5], p[4], col); // -Y
            Quad(p[2], p[6], p[7], p[3], col); // +Y
        }

        public void Box(Vector3 center, Vector3 size, Color col) { Box(center, size, Quaternion.identity, col); }

        static void Basis(Vector3 axis, out Vector3 u, out Vector3 v)
        {
            Vector3 a = axis.normalized;
            Vector3 t = Mathf.Abs(a.y) > 0.95f ? Vector3.right : Vector3.up;
            u = Vector3.Normalize(Vector3.Cross(t, a));
            v = Vector3.Cross(a, u);
        }

        // Faceted tapered prism between two points.
        public void Prism(Vector3 a, Vector3 b, float ra, float rb, int sides, Color side, Color cap, bool capA, bool capB, float twist)
        {
            Vector3 axis = b - a;
            if (axis.sqrMagnitude < 1e-10f) return;
            Vector3 u, v; Basis(axis, out u, out v);
            Vector3[] pa = new Vector3[sides];
            Vector3[] pb = new Vector3[sides];
            for (int i = 0; i < sides; i++)
            {
                float t = (i / (float)sides) * Mathf.PI * 2f + twist;
                Vector3 dir = u * Mathf.Cos(t) + v * Mathf.Sin(t);
                pa[i] = a + dir * ra;
                pb[i] = b + dir * rb;
            }
            for (int i = 0; i < sides; i++)
            {
                int k = (i + 1) % sides;
                Quad(pa[i], pa[k], pb[k], pb[i], side);
            }
            if (capB) for (int i = 1; i < sides - 1; i++) Tri(pb[0], pb[i], pb[i + 1], cap);
            if (capA) for (int i = 1; i < sides - 1; i++) Tri(pa[0], pa[i + 1], pa[i], cap);
        }

        public void Prism(Vector3 a, Vector3 b, float r, int sides, Color col)
        {
            Prism(a, b, r, r, sides, col, col, true, true, 0f);
        }

        // Faceted torus (spectacle lenses, rope coils, anchor ring).
        public void Torus(Vector3 center, Vector3 normal, float R, float r, int majorSeg, int minorSeg, Color col)
        {
            Vector3 u, v; Basis(normal, out u, out v);
            Vector3 n = normal.normalized;
            Vector3[,] p = new Vector3[majorSeg, minorSeg];
            for (int i = 0; i < majorSeg; i++)
            {
                float a = i / (float)majorSeg * Mathf.PI * 2f;
                Vector3 ring = u * Mathf.Cos(a) + v * Mathf.Sin(a);
                Vector3 c = center + ring * R;
                for (int j = 0; j < minorSeg; j++)
                {
                    float b = j / (float)minorSeg * Mathf.PI * 2f;
                    p[i, j] = c + ring * (Mathf.Cos(b) * r) + n * (Mathf.Sin(b) * r);
                }
            }
            for (int i = 0; i < majorSeg; i++)
            {
                int i2 = (i + 1) % majorSeg;
                for (int j = 0; j < minorSeg; j++)
                {
                    int j2 = (j + 1) % minorSeg;
                    Quad(p[i, j], p[i2, j], p[i2, j2], p[i, j2], col);
                }
            }
        }

        // Partial torus arc (anchor arms, handles).
        public void TorusArc(Vector3 center, Vector3 normal, float R, float r, float a0, float a1, int majorSeg, int minorSeg, Color col)
        {
            Vector3 u, v; Basis(normal, out u, out v);
            Vector3 n = normal.normalized;
            Vector3[,] p = new Vector3[majorSeg + 1, minorSeg];
            for (int i = 0; i <= majorSeg; i++)
            {
                float a = Mathf.Lerp(a0, a1, i / (float)majorSeg);
                Vector3 ring = u * Mathf.Cos(a) + v * Mathf.Sin(a);
                Vector3 c = center + ring * R;
                for (int j = 0; j < minorSeg; j++)
                {
                    float b = j / (float)minorSeg * Mathf.PI * 2f;
                    p[i, j] = c + ring * (Mathf.Cos(b) * r) + n * (Mathf.Sin(b) * r);
                }
            }
            for (int i = 0; i < majorSeg; i++)
                for (int j = 0; j < minorSeg; j++)
                {
                    int j2 = (j + 1) % minorSeg;
                    Quad(p[i, j], p[i + 1, j], p[i + 1, j2], p[i, j2], col);
                }
        }

        // Low-poly faceted blob (rocks, smoke puffs, hills).
        public void Blob(Vector3 center, Vector3 radius, int seg, int rings, float rough, Color col, int seed)
        {
            System.Random r2 = new System.Random(seed);
            Vector3[,] p = new Vector3[rings + 1, seg];
            for (int i = 0; i <= rings; i++)
            {
                float phi = Mathf.PI * i / rings;
                float sy = Mathf.Cos(phi), sr = Mathf.Sin(phi);
                for (int j = 0; j < seg; j++)
                {
                    float th = Mathf.PI * 2f * j / seg;
                    float k = 1f + ((float)r2.NextDouble() * 2f - 1f) * rough;
                    p[i, j] = center + new Vector3(Mathf.Cos(th) * sr * radius.x * k, sy * radius.y * k, Mathf.Sin(th) * sr * radius.z * k);
                }
            }
            for (int i = 0; i < rings; i++)
                for (int j = 0; j < seg; j++)
                {
                    int j2 = (j + 1) % seg;
                    if (i == 0) Tri(p[0, 0], p[1, j2], p[1, j], col);
                    else if (i == rings - 1) Tri(p[rings, 0], p[rings - 1, j], p[rings - 1, j2], col);
                    else Quad(p[i, j], p[i, j2], p[i + 1, j2], p[i + 1, j], col);
                }
        }

        public Mesh Build(string name)
        {
            Mesh m = new Mesh();
            m.name = name;
            if (V.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(V);
            m.SetUVs(0, UV);
            m.SetColors(C);
            m.SetTriangles(T, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        public int TriCount { get { return T.Count / 3; } }
    }
}
