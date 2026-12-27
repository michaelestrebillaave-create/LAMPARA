using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lampara.UI
{
    /// <summary>
    /// Fix_DX: the dark wood plaque behind the AR scene's instruction line follows the words (as wide and as high as they need,
    /// within limits), and is hidden while the line is hidden or empty. Added by <see cref="ArHudSkin.Instruction"/>.
    /// </summary>
    public class ArInstructionPlate : MonoBehaviour
    {
        public TMP_Text text;
        private Image image;
        private string lastText;
        private float lastMaxW;

        private void LateUpdate()
        {
            if (text == null) return;
            if (image == null) image = GetComponent<Image>();
            bool has = text.gameObject.activeInHierarchy && !string.IsNullOrWhiteSpace(text.text);
            if (image.enabled != has) image.enabled = has;
            if (!has) return;

            var tr = text.rectTransform;
            var rt = (RectTransform)transform;
            // the plaque stays clear of the Book button (left) and the Rescan button (right): about 520 units each side of the screen's
            // edge, so on a 16:9 screen (1920 wide) it is at most 880 and a long line wraps inside it
            var canvas = text.canvas != null ? text.canvas.rootCanvas : null;
            float screenW = canvas != null ? ((RectTransform)canvas.transform).rect.width : 1920f;
            float maxW = Mathf.Clamp(screenW - 1040f, 640f, 1280f);
            if (!Mathf.Approximately(tr.sizeDelta.x, maxW - 150f)) tr.sizeDelta = new Vector2(maxW - 150f, tr.sizeDelta.y);
            // measure the words that are on screen now: TMP builds a new line's mesh after this LateUpdate, so without this the plaque
            // sized itself from the previous line for a frame (a short plaque with the words spilling over its edges)
            if (text.text != lastText || !Mathf.Approximately(maxW, lastMaxW))
            {
                lastText = text.text;
                lastMaxW = maxW;
                text.ForceMeshUpdate();
            }
            float w = Mathf.Clamp(text.renderedWidth + 190f, 560f, maxW);
            float h = Mathf.Clamp(text.renderedHeight + 52f, 104f, 190f);
            rt.sizeDelta = new Vector2(w, h);
            rt.anchoredPosition = tr.anchoredPosition;
            ArHudSkin.Plaque(image, h);
        }
    }
}
