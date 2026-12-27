// One rising, expanding, fading puff of funnel smoke.
// Drawn with the additive map material, so fading toward black genuinely dissolves
// the puff into the night sky rather than turning it into a dark blob.
using UnityEngine;

namespace LamparaEH
{
    public class EHSmokePuff : MonoBehaviour
    {
        public Vector3 origin;
        public Vector3 drift = new Vector3(-0.75f, 1.25f, -0.24f);
        public float lifetime = 9f;
        public float startScale = 0.35f;
        public float endScale = 2.4f;
        public float spin = 8f;
        public float offset;

        MeshRenderer mr;
        MaterialPropertyBlock mpb;
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        void Awake()
        {
            mr = GetComponent<MeshRenderer>();
            mpb = new MaterialPropertyBlock();
        }

        void Update()
        {
            float t = ((Time.time + offset) % lifetime) / lifetime;
            transform.localPosition = origin + drift * (t * lifetime);
            float s = Mathf.Lerp(startScale, endScale, t);
            transform.localScale = new Vector3(s, s * 0.82f, s);
            transform.localRotation = Quaternion.Euler(0f, (Time.time + offset) * spin, 0f);
            if (mr != null)
            {
                // fade in fast, hold, then dissolve over the last third
                float a = Mathf.Min(1f, t / 0.09f) * (1f - Mathf.SmoothStep(0.62f, 1f, t));
                mr.GetPropertyBlock(mpb);
                mpb.SetColor(BaseColorId, new Color(a, a, a, 1f));
                mr.SetPropertyBlock(mpb);
            }
        }
    }
}
