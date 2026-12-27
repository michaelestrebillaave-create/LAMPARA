using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lampara.UI
{
    /// <summary>
    /// One look for every text field (Fix_AT): the brown pill with parchment text, and a thin gold outline while the
    /// field is being typed in. Sits next to a TMP_InputField; the outline goes on the field's own image.
    /// </summary>
    [RequireComponent(typeof(TMP_InputField))]
    public class InputFocusOutline : MonoBehaviour
    {
        public Color outlineColor = new Color(0.86f, 0.68f, 0.3f, 0.95f);
        public Vector2 thickness = new Vector2(2.5f, -2.5f);

        private TMP_InputField field;
        private Outline outline;

        private void Awake()
        {
            field = GetComponent<TMP_InputField>();
            var graphic = field.targetGraphic != null ? field.targetGraphic : GetComponent<Graphic>();
            if (graphic == null) { enabled = false; return; }
            outline = graphic.GetComponent<Outline>();
            if (outline == null) outline = graphic.gameObject.AddComponent<Outline>();
            outline.effectColor = outlineColor;
            outline.effectDistance = thickness;
            outline.useGraphicAlpha = true;
            outline.enabled = false;
        }

        private void Update()
        {
            bool on = field.isFocused;
            if (outline.enabled != on) outline.enabled = on;
        }
    }
}
