using UnityEngine;
using UnityEngine.UI;

namespace Lampara.UI
{
    /// <summary>
    /// Fix_ED: grows the TAP area of a control without changing how it looks, so small controls stay easy to hit on a phone. It sets the Graphic's
    /// <see cref="Graphic.raycastPadding"/> (a negative number makes the area bigger) to reach a minimum size measured in canvas units: one unit is
    /// 1/1080 of the screen height, so about 0.38 dp on a typical 411-dp-tall phone; 84 units = 32 dp, 105 units = 40 dp, 126 units = 48 dp.
    /// Each side may grow by at most <see cref="maxGrow"/>, and a side can be switched off, so a button does not reach into its neighbour.
    /// It follows the control when its size or its screen's scale changes (the Options window is scaled to fit).
    /// </summary>
    [DisallowMultipleComponent]
    public class HitAreaMin : MonoBehaviour
    {
        public float minWidth = 105f, minHeight = 105f;
        public float maxGrow = 16f;
        public bool growLeft = true, growRight = true, growUp = true, growDown = true;

        private Graphic graphic;
        private Vector2 lastSize;
        private float lastScale = -1f;

        /// <summary>Adds (or updates) the component on the Graphic's object and applies it at once.</summary>
        public static HitAreaMin On(Graphic g, float minW, float minH, float maxGrow = 16f, bool left = true, bool right = true, bool up = true, bool down = true)
        {
            if (g == null) return null;
            var h = g.GetComponent<HitAreaMin>();
            if (h == null) h = g.gameObject.AddComponent<HitAreaMin>();
            h.minWidth = minW; h.minHeight = minH; h.maxGrow = maxGrow;
            h.growLeft = left; h.growRight = right; h.growUp = up; h.growDown = down;
            h.graphic = g;
            h.lastScale = -1f;
            h.Apply();
            return h;
        }

        private void OnEnable() { lastScale = -1f; Apply(); }

        private void LateUpdate()
        {
            if (graphic == null) { graphic = GetComponent<Graphic>(); if (graphic == null) return; }
            var rt = graphic.rectTransform;
            float s = rt.lossyScale.x;
            if (Mathf.Abs(s - lastScale) > 0.0005f || (rt.rect.size - lastSize).sqrMagnitude > 0.01f) Apply();
        }

        private void Apply()
        {
            if (graphic == null) graphic = GetComponent<Graphic>();
            if (graphic == null || graphic.canvas == null) return;
            var rt = graphic.rectTransform;
            var root = graphic.canvas.rootCanvas;
            float rootScale = root.transform.lossyScale.x;
            if (rootScale < 0.0001f) return;
            float k = Mathf.Abs(rt.lossyScale.x) / rootScale;   // local units -> canvas units (a mirrored arrow has a negative scale)
            if (k < 0.0001f) return;
            lastScale = rt.lossyScale.x;
            lastSize = rt.rect.size;

            float needW = Mathf.Max(0f, minWidth - rt.rect.width * k);
            float needH = Mathf.Max(0f, minHeight - rt.rect.height * k);
            int sidesW = (growLeft ? 1 : 0) + (growRight ? 1 : 0);
            int sidesH = (growUp ? 1 : 0) + (growDown ? 1 : 0);
            float eachW = sidesW == 0 ? 0f : Mathf.Min(needW / sidesW, maxGrow);
            float eachH = sidesH == 0 ? 0f : Mathf.Min(needH / sidesH, maxGrow);
            // raycastPadding is (left, bottom, right, top) in LOCAL units; negative = bigger
            graphic.raycastPadding = new Vector4(growLeft ? -eachW / k : 0f, growDown ? -eachH / k : 0f, growRight ? -eachW / k : 0f, growUp ? -eachH / k : 0f);
        }

        private void OnDisable()
        {
            if (graphic != null) graphic.raycastPadding = Vector4.zero;
        }
    }
}
