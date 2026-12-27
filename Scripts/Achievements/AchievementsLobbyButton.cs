using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lampara.Achievements
{
    /// <summary>
    /// Opens the Achievements screen from the Lobby button, and shows a red wax-seal badge with the
    /// number of achievements earned since the screen was last opened.
    /// On arrival it silently checks the achievements that follow from quest progress (new phone, old save).
    /// </summary>
    [RequireComponent(typeof(Button))]
    public class AchievementsLobbyButton : MonoBehaviour
    {
        [Tooltip("Badge size in the button's units.")]
        public float badgeSize = 78f;
        public Vector2 badgeOffset = new Vector2(-10f, -8f);

        private RectTransform badge;
        private TextMeshProUGUI badgeText;
        private int shownVersion = -1;

        private void Awake()
        {
            GetComponent<Button>().onClick.AddListener(AchievementService.OpenPanel);
            BuildBadge();
        }

        private void Start()
        {
            AchievementService.CheckProgress(announce: false);
            Refresh();
        }

        private void BuildBadge()
        {
            var art = AchievementArt.Instance;
            if (art == null) return;
            var img = AchievementUI.NewImage("AchievementBadge", transform, art.badgeSeal, Color.white);
            badge = img.rectTransform;
            badge.anchorMin = badge.anchorMax = new Vector2(1f, 1f);
            badge.sizeDelta = new Vector2(badgeSize, badgeSize);
            badge.anchoredPosition = badgeOffset;
            badgeText = AchievementUI.NewText("Count", badge, "", 36f, Color.white, light: true);
            AchievementUI.Stretch(badgeText.rectTransform, new Vector4(4f, 4f, 4f, 10f));
            AchievementUI.Fit(badgeText, 24f, 36f, wrap: false);
            badge.gameObject.SetActive(false);
        }

        private void LateUpdate()
        {
            if (shownVersion != AchievementService.Version) Refresh();
            if (badge != null && badge.gameObject.activeSelf)
            {
                float s = 1f + 0.06f * Mathf.Sin(Time.unscaledTime * 3f);
                badge.localScale = new Vector3(s, s, 1f);
            }
        }

        private void Refresh()
        {
            shownVersion = AchievementService.Version;
            if (badge == null) return;
            int count = AchievementService.UnseenCount;
            badge.gameObject.SetActive(count > 0);
            badgeText.text = count > 9 ? "9+" : count.ToString();
        }
    }
}
