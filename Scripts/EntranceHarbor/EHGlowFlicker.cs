// Oil-lamp flicker across every additive glow in the map.
using UnityEngine;

namespace LamparaEH
{
    public class EHGlowFlicker : MonoBehaviour
    {
        public float baseIntensity = 1f;
        public float flickerDepth = 0.16f;
        public float flickerSpeed = 3.1f;

        MeshRenderer mr;
        MaterialPropertyBlock mpb;
        static readonly int IntensityId = Shader.PropertyToID("_Intensity");

        void Awake()
        {
            mr = GetComponent<MeshRenderer>();
            mpb = new MaterialPropertyBlock();
        }

        void Update()
        {
            if (mr == null) return;
            float t = Time.time;
            // three detuned sines read as an irregular flame without any random() cost
            float n = Mathf.Sin(t * flickerSpeed) * 0.5f
                    + Mathf.Sin(t * flickerSpeed * 2.37f + 1.7f) * 0.33f
                    + Mathf.Sin(t * flickerSpeed * 5.11f + 4.1f) * 0.17f;
            mr.GetPropertyBlock(mpb);
            mpb.SetFloat(IntensityId, baseIntensity * (1f + n * flickerDepth));
            mr.SetPropertyBlock(mpb);
        }
    }
}
