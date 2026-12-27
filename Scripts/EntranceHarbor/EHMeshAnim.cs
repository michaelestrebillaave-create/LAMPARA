// Base class for the Entrance Harbor throttled mesh writers.
//
// Design notes:
//  * The map's shader is unlit and ignores normals, so animated meshes never need
//    RecalculateNormals - by far the most expensive part of CPU vertex animation.
//  * Mesh writers run on a throttled clock (updatesPerSecond) instead of every frame.
//    Gentle water at 15 Hz is indistinguishable from 60 Hz and costs a quarter as much.
//  * Meshes are cloned on Awake and the originals restored on disable, so the baked
//    .mesh assets on disk are never touched.
//  * Play mode only. Nothing here runs (or can dirty the scene) in the editor.
using UnityEngine;

namespace LamparaEH
{
    public abstract class EHMeshAnim : MonoBehaviour
    {
        [Tooltip("Mesh rewrites per second at the High graphics level (Medium x0.75, Low x0.5). Lower is cheaper; 12-20 looks smooth for slow motion.")]
        public float updatesPerSecond = 15f;

        protected Mesh source;
        protected Mesh work;
        protected Vector3[] baseVerts;
        protected Color[] baseColors;
        protected Vector3[] verts;
        protected Color[] colors;
        MeshFilter mf;
        float nextUpdate;

        /// <summary>The clock value of the last mesh write (Fix_CV: the glints read the water's, so both show the same moment).</summary>
        public float LastStepTime { get; private set; }

        /// <summary>The mesh as last written (local space), or null before Awake. Read-only use (Fix_CV: the glints sit on it).</summary>
        public Vector3[] CurrentVertices { get { return verts; } }
        /// <summary>The baked mesh (local space) the animation starts from.</summary>
        public Vector3[] BaseVertices { get { return baseVerts; } }

        protected virtual bool NeedsColors { get { return false; } }

        protected virtual void Awake()
        {
            mf = GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) { enabled = false; return; }
            source = mf.sharedMesh;
            work = Instantiate(source);
            work.name = source.name + "_anim";
            work.MarkDynamic();
            baseVerts = source.vertices;
            verts = new Vector3[baseVerts.Length];
            System.Array.Copy(baseVerts, verts, baseVerts.Length);
            if (NeedsColors)
            {
                baseColors = source.colors;
                if (baseColors == null || baseColors.Length != baseVerts.Length) baseColors = null;
                else
                {
                    colors = new Color[baseColors.Length];
                    System.Array.Copy(baseColors, colors, baseColors.Length);
                }
            }
            mf.sharedMesh = work;
        }

        void OnDisable()
        {
            if (mf != null && source != null) mf.sharedMesh = source;
        }

        void OnDestroy()
        {
            if (work != null) Destroy(work);
        }

        void Update()
        {
            if (work == null) return;
            if (Time.time < nextUpdate) return;
            // Fix_CW: lower graphics levels rewrite less often (Low x0.5, Medium x0.75)
            nextUpdate = Time.time + 1f / Mathf.Max(1f, updatesPerSecond * Lampara.Settings.GraphicsQuality.UpdateRateScale);
            LastStepTime = Time.time;
            Step(Time.time);
            work.vertices = verts;
            if (colors != null) work.colors = colors;
            // bounds only, never normals - the map shader is unlit
            work.RecalculateBounds();
        }

        protected abstract void Step(float t);
    }
}
