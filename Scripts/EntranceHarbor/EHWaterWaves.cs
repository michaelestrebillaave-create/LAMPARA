// Faceted swell on the Entrance Harbor water.
using UnityEngine;

namespace LamparaEH
{
    [RequireComponent(typeof(MeshFilter))]
    public class EHWaterWaves : EHMeshAnim
    {
        public float waveHeight = 0.24f;
        public float waveSpeed = 0.42f;
        public float waveScaleA = 0.055f;
        public float waveScaleB = 0.155f;
        public Vector2 flow = new Vector2(1f, 0.35f);
        [Tooltip("Swell fades out past this distance so the horizon stays a clean line.")]
        public float falloffDistance = 150f;

        protected override void Step(float t)
        {
            for (int i = 0; i < verts.Length; i++)
            {
                Vector3 b = baseVerts[i];
                verts[i] = new Vector3(b.x, b.y + OffsetAt(b.x, b.z, t), b.z);
            }
        }

        /// <summary>
        /// How far the swell lifts the water at (x, z) at clock time t, in the water's local space (Fix_CV: the lamp glints
        /// ride the same swell, so the waves no longer rise through them and make them pop in and out).
        /// </summary>
        public float OffsetAt(float x, float z, float t)
        {
            float fade = 1f - Mathf.Clamp01(z / falloffDistance);
            fade *= fade;
            if (fade <= 0.002f) return 0f;
            float ph = t * waveSpeed;
            Vector2 f = flow.normalized;
            float a = Mathf.Sin((x * waveScaleA + z * waveScaleA * 0.8f) + ph * 1.7f + (f.x + f.y) * ph);
            float c = Mathf.Sin((x * waveScaleB * 0.7f - z * waveScaleB) - ph * 2.4f);
            float d = Mathf.Sin((x * 0.31f + z * 0.27f) + ph * 3.6f) * 0.35f;
            return (a * 0.55f + c * 0.30f + d * 0.15f) * waveHeight * fade;
        }
    }
}
