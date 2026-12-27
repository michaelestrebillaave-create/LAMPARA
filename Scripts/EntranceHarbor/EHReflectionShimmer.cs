// Lamp glints sliding and winking on the Entrance Harbor water.
//
// Fix_CV (players found it awkward and buggy): the glints were flat shards at a fixed height while the swell (and the
// baked water itself, which is up to ~0.3 m higher or lower in places) moved through them, so whole shards popped in
// and out of the water; they also slid up to ~4 m and blinked down to 15 % brightness. Now every glint vertex sits on
// the water surface under it (the same triangle of the water mesh, read each step, plus a small lift), the drift is a
// gentle sway and the twinkle a soft breathing, and the glints update every frame.
using UnityEngine;

namespace LamparaEH
{
    [RequireComponent(typeof(MeshFilter))]
    public class EHReflectionShimmer : EHMeshAnim
    {
        public float driftSpeed = 0.35f;
        public float driftAmount = 0.35f;
        public float twinkleSpeed = 1.2f;
        public float twinkleDepth = 0.22f;
        [Tooltip("Never darker than this share of the glint's own colour.")]
        public float twinkleFloor = 0.6f;

        [Header("Riding the water (Fix_CV)")]
        [Tooltip("The animated water these glints lie on. Found as the sibling \"Water\" when empty.")]
        public EHWaterWaves water;
        [Tooltip("Height above the water surface, so the facets of the water never cut through a glint.")]
        public float lift = 0.05f;

        protected override bool NeedsColors { get { return true; } }

        // per glint vertex: the water triangle under it and its barycentric weights (-1 = not over the water)
        int[] waterTri;
        Vector3[] waterW;
        Matrix4x4 toWater, fromWater;

        protected override void Awake()
        {
            base.Awake();
            if (!enabled || baseVerts == null) return;
            if (water == null && transform.parent != null)
            {
                var w = transform.parent.Find("Water");
                if (w != null) water = w.GetComponent<EHWaterWaves>();
            }
            if (water != null) Bind();
        }

        /// <summary>Finds, once, the water triangle under every glint vertex (a coarse grid over the water's triangles).</summary>
        void Bind()
        {
            var wm = water.GetComponent<MeshFilter>().sharedMesh;   // the water's own clone or its source: same layout
            if (wm == null) return;
            Vector3[] wv = wm.vertices;
            int[] tris = wm.triangles;
            toWater = water.transform.worldToLocalMatrix * transform.localToWorldMatrix;
            fromWater = transform.worldToLocalMatrix * water.transform.localToWorldMatrix;

            Bounds b = wm.bounds;
            const int G = 64;
            float cx = Mathf.Max(0.001f, b.size.x / G), cz = Mathf.Max(0.001f, b.size.z / G);
            var cells = new System.Collections.Generic.List<int>[G * G];
            for (int t = 0; t < tris.Length; t += 3)
            {
                Vector3 a = wv[tris[t]], c1 = wv[tris[t + 1]], c2 = wv[tris[t + 2]];
                int x0 = Mathf.Clamp((int)((Mathf.Min(a.x, Mathf.Min(c1.x, c2.x)) - b.min.x) / cx), 0, G - 1);
                int x1 = Mathf.Clamp((int)((Mathf.Max(a.x, Mathf.Max(c1.x, c2.x)) - b.min.x) / cx), 0, G - 1);
                int z0 = Mathf.Clamp((int)((Mathf.Min(a.z, Mathf.Min(c1.z, c2.z)) - b.min.z) / cz), 0, G - 1);
                int z1 = Mathf.Clamp((int)((Mathf.Max(a.z, Mathf.Max(c1.z, c2.z)) - b.min.z) / cz), 0, G - 1);
                for (int ix = x0; ix <= x1; ix++)
                    for (int iz = z0; iz <= z1; iz++)
                        (cells[ix * G + iz] ?? (cells[ix * G + iz] = new System.Collections.Generic.List<int>())).Add(t);
            }

            waterTri = new int[baseVerts.Length];
            waterW = new Vector3[baseVerts.Length];
            for (int i = 0; i < baseVerts.Length; i++)
            {
                waterTri[i] = -1;
                Vector3 p = toWater.MultiplyPoint3x4(baseVerts[i]);
                int ix = (int)((p.x - b.min.x) / cx), iz = (int)((p.z - b.min.z) / cz);
                if (ix < 0 || iz < 0 || ix >= G || iz >= G || cells[ix * G + iz] == null) continue;
                foreach (int t in cells[ix * G + iz])
                {
                    if (!Bary(p, wv[tris[t]], wv[tris[t + 1]], wv[tris[t + 2]], out Vector3 w)) continue;
                    waterTri[i] = t;
                    waterW[i] = w;
                    break;
                }
            }
            waterTris = tris;
        }

        int[] waterTris;

        static bool Bary(Vector3 p, Vector3 a, Vector3 b, Vector3 c, out Vector3 w)
        {
            float d = (b.z - c.z) * (a.x - c.x) + (c.x - b.x) * (a.z - c.z);
            w = Vector3.zero;
            if (Mathf.Abs(d) < 1e-6f) return false;
            float u = ((b.z - c.z) * (p.x - c.x) + (c.x - b.x) * (p.z - c.z)) / d;
            float v = ((c.z - a.z) * (p.x - c.x) + (a.x - c.x) * (p.z - c.z)) / d;
            float s = 1f - u - v;
            const float e = -1e-4f;
            if (u < e || v < e || s < e) return false;
            w = new Vector3(u, v, s);
            return true;
        }

        protected override void Step(float t)
        {
            Vector3[] wv = water != null ? water.CurrentVertices : null;
            bool ride = wv != null && waterTri != null && waterTris != null;

            for (int i = 0; i < verts.Length; i += 3)
            {
                Vector3 b = baseVerts[i];
                // one phase per triangle so shards wink independently
                float seed = b.x * 12.9898f + b.z * 78.233f;
                float phase = (seed - Mathf.Floor(seed)) * 6.2831853f;
                float scale = Mathf.Clamp01(b.z / 60f);
                float dx = Mathf.Sin(t * driftSpeed + phase) * driftAmount * (0.35f + scale);
                float dz = Mathf.Cos(t * driftSpeed * 0.73f + phase) * driftAmount * (0.7f + scale * 2.2f);
                for (int k = 0; k < 3 && i + k < verts.Length; k++)
                {
                    int n = i + k;
                    Vector3 v = baseVerts[n] + new Vector3(dx, 0f, dz);
                    if (ride && waterTri[n] >= 0)
                    {
                        int tri = waterTri[n];
                        Vector3 w = waterW[n];
                        // the surface point under the glint (water space), back into the glints' space, then lifted
                        Vector3 sp = wv[waterTris[tri]] * w.x + wv[waterTris[tri + 1]] * w.y + wv[waterTris[tri + 2]] * w.z;
                        v.y = fromWater.MultiplyPoint3x4(sp).y + lift;
                    }
                    verts[n] = v;
                }

                if (colors != null)
                {
                    float tw = Mathf.Max(twinkleFloor, 1f + Mathf.Sin(t * twinkleSpeed + phase * 1.7f) * twinkleDepth);
                    for (int k = 0; k < 3 && i + k < colors.Length; k++)
                    {
                        Color c = baseColors[i + k];
                        colors[i + k] = new Color(c.r * tw, c.g * tw, c.b * tw, 1f);
                    }
                }
            }
        }
    }
}
