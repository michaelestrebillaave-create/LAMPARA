using UnityEngine;

namespace Lampara.Achievements
{
    /// <summary>
    /// The amber fill of a progress bar. Sized from its track each frame, so the rounded end keeps its
    /// shape at any value (never narrower than it is tall).
    /// </summary>
    [ExecuteAlways]
    public class AchievementBarFill : MonoBehaviour
    {
        [Range(0f, 1f)] public float fraction;

        private RectTransform rt, track;

        private void LateUpdate() => Apply();

        public void Apply()
        {
            if (rt == null) rt = (RectTransform)transform;
            if (track == null) track = rt.parent as RectTransform;
            if (track == null) return;
            float width = track.rect.width * Mathf.Clamp01(fraction);
            width = Mathf.Max(width, track.rect.height);
            rt.sizeDelta = new Vector2(width, rt.sizeDelta.y);
        }
    }
}
