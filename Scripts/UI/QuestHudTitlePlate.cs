using UnityEngine;

namespace Lampara.UI
{
    /// <summary>
    /// Fix_DW: the sub-quest title card's wood plaque covers the big title and, while it is shown, the small main-quest line above it
    /// (that line is made at run time, so the plaque looks for it each frame). Added by <see cref="QuestHudSkin"/>.
    /// </summary>
    public class QuestHudTitlePlate : MonoBehaviour
    {
        public RectTransform title, mainLine;

        private void LateUpdate()
        {
            if (title == null) return;
            if (mainLine == null && transform.parent != null) mainLine = transform.parent.Find("MainQuestLine") as RectTransform;
            bool line = mainLine != null && mainLine.gameObject.activeSelf;
            var rt = (RectTransform)transform;
            float top = line ? mainLine.anchoredPosition.y + mainLine.rect.height * 0.5f : title.anchoredPosition.y + 80f;
            float bottom = title.anchoredPosition.y - 80f;
            float h = Mathf.Max(200f, top - bottom + 90f);
            float w = 1040f;
            var tt = title.GetComponent<TMPro.TMP_Text>();
            if (tt != null) w = Mathf.Clamp(tt.preferredWidth * title.localScale.x + 330f, 1040f, 1750f);   // clear of the diamonds at the ends
            rt.sizeDelta = new Vector2(w, h);
            rt.anchoredPosition = new Vector2(title.anchoredPosition.x, (top + bottom) * 0.5f);
        }
    }
}
