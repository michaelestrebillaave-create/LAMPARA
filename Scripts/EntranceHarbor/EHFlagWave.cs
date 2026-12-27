// Ensign snapping at the masthead.
using UnityEngine;

namespace LamparaEH
{
    [RequireComponent(typeof(MeshFilter))]
    public class EHFlagWave : EHMeshAnim
    {
        public float amplitude = 0.22f;
        public float speed = 4.2f;
        public float wavelength = 2.6f;
        [Tooltip("Local X of the hoist (the fixed edge). Displacement grows away from it.")]
        public float hoistX = 0f;
        public float span = 2f;

        protected override void Awake()
        {
            base.Awake();
            updatesPerSecond = 30f;
        }

        protected override void Step(float t)
        {
            for (int i = 0; i < verts.Length; i++)
            {
                Vector3 b = baseVerts[i];
                float k = Mathf.Clamp01(Mathf.Abs(b.x - hoistX) / Mathf.Max(0.001f, span));
                float s = Mathf.Sin(t * speed - k * wavelength);
                verts[i] = b + new Vector3(0f, s * amplitude * 0.35f * k, s * amplitude * k);
            }
        }
    }
}
