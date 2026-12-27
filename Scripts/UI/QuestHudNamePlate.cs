using TMPro;
using UnityEngine;

namespace Lampara.UI
{
    /// <summary>
    /// Fix_DW: the speaker's brass name plate follows the name text (which slides in on a new speaker), is as wide as the name needs
    /// and is hidden while there is no name (narration). Added by <see cref="QuestHudSkin"/>.
    /// </summary>
    public class QuestHudNamePlate : MonoBehaviour
    {
        public TMP_Text text;
        public float unit = 1f;   // canvas units per unit of the panel's own space

        private void LateUpdate()
        {
            if (text == null) return;
            bool has = text.gameObject.activeInHierarchy && !string.IsNullOrWhiteSpace(text.text);
            var rt = (RectTransform)transform;
            var image = GetComponent<UnityEngine.UI.Image>();
            if (image != null && image.enabled != has) image.enabled = has;
            if (!has) return;
            var tr = text.rectTransform;
            float w = Mathf.Clamp(text.preferredWidth * tr.localScale.x + 190f / unit, 420f / unit, 780f / unit);
            rt.sizeDelta = new Vector2(w, 84f / unit);
            rt.anchoredPosition = tr.anchoredPosition;
        }
    }
}
