using TMPro;
using UnityEngine;
using Lampara.Settings;

namespace Lampara.UI
{
    /// <summary>
    /// Keeps a text at the player's "Text Size" (Options > Gameplay, Fix_CD): its authored size times
    /// <see cref="GameSettings.TextScale"/>. It remembers the authored size (and the auto-size range), so changing the
    /// setting in the pause menu takes effect on the next frame, and going back to Normal restores the original.
    /// Used on the dialogue line in the quests and in the Tutorial.
    /// </summary>
    [RequireComponent(typeof(TMP_Text))]
    public class TextScaleFollower : MonoBehaviour
    {
        private TMP_Text text;
        private float baseSize, baseMin, baseMax, applied = -1f;
        private bool auto;

        private void Awake()
        {
            text = GetComponent<TMP_Text>();
            auto = text.enableAutoSizing;
            baseSize = text.fontSize;
            baseMin = text.fontSizeMin;
            baseMax = auto ? text.fontSizeMax : text.fontSize;
        }

        private void Update()
        {
            float scale = GameSettings.TextScale;
            if (Mathf.Approximately(scale, applied)) return;
            applied = scale;
            if (auto) { text.fontSizeMin = baseMin * scale; text.fontSizeMax = baseMax * scale; }
            else text.fontSize = baseSize * scale;
        }

        /// <summary>Adds the follower to a text once.</summary>
        public static void Attach(TMP_Text t)
        {
            if (t != null && t.GetComponent<TextScaleFollower>() == null) t.gameObject.AddComponent<TextScaleFollower>();
        }
    }
}
