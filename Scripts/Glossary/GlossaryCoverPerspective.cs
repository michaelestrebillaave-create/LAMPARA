using UnityEngine;
using UnityEngine.UI;

namespace Lampara.Glossary
{
    /// <summary>
    /// Fakes perspective on the book cover while it turns: the edge away from the hinge grows taller,
    /// as if that edge were lifting toward the viewer. The image is re-meshed as a strip of columns so
    /// the texture bends smoothly instead of kinking along a single diagonal.
    /// </summary>
    [RequireComponent(typeof(Graphic))]
    public class GlossaryCoverPerspective : BaseMeshEffect
    {
        [Tooltip("The hinge (spine) is on this image's left edge; off = right edge.")]
        public bool hingeOnLeft = true;
        [Tooltip("How much taller the free edge gets at full lift.")]
        public float maxStretch = 0.09f;
        [Range(2, 24)] public int columns = 12;

        private float lift;

        /// <summary>0 = lying flat, 1 = standing on its hinge.</summary>
        public void SetLift(float value)
        {
            value = Mathf.Clamp01(value);
            if (Mathf.Approximately(value, lift)) return;
            lift = value;
            if (graphic != null) graphic.SetVerticesDirty();
        }

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive() || vh.currentVertCount < 4) return;

            // A Simple image is one quad: bottom-left, top-left, top-right, bottom-right.
            UIVertex bl = default, tl = default, tr = default, br = default;
            vh.PopulateUIVertex(ref bl, 0);
            vh.PopulateUIVertex(ref tl, 1);
            vh.PopulateUIVertex(ref tr, 2);
            vh.PopulateUIVertex(ref br, 3);
            float centerY = (bl.position.y + tl.position.y) * 0.5f;

            vh.Clear();
            for (int c = 0; c <= columns; c++)
            {
                float u = (float)c / columns;
                float fromHinge = hingeOnLeft ? u : 1f - u;
                float stretch = 1f + maxStretch * lift * fromHinge;

                UIVertex bottom = Lerp(bl, br, u), top = Lerp(tl, tr, u);
                bottom.position.y = centerY + (bottom.position.y - centerY) * stretch;
                top.position.y = centerY + (top.position.y - centerY) * stretch;
                vh.AddVert(bottom);
                vh.AddVert(top);

                if (c > 0)
                {
                    int i = c * 2;
                    vh.AddTriangle(i - 2, i - 1, i + 1);
                    vh.AddTriangle(i + 1, i, i - 2);
                }
            }
        }

        private static UIVertex Lerp(UIVertex a, UIVertex b, float t)
        {
            var v = a;
            v.position = Vector3.Lerp(a.position, b.position, t);
            v.uv0 = Vector4.Lerp(a.uv0, b.uv0, t);
            v.color = Color32.Lerp(a.color, b.color, t);
            return v;
        }
    }
}
