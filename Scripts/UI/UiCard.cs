using UnityEngine;
using UnityEngine.UI;
using Lampara.Achievements;

namespace Lampara.UI
{
    /// <summary>
    /// Fix_DQ: the one card every notice, prompt and picker is drawn on (Leave the Game?, No Connection, Account Created, the privacy card,
    /// What's New, the AR briefing, the language card, the replay and birthdate pickers, the Tutorial coach). With the dark art set
    /// (<see cref="AchievementArt.uiCard"/>: the Options row panel) it is the dark brass-edged panel with a gold diamond on its top and
    /// bottom edge and light text, like the new Quest Map, Achievements and Options; without it, the old parchment and dark ink.
    /// </summary>
    public static class UiCard
    {
        private static AchievementArt Art => AchievementArt.Instance;

        /// <summary>True when the dark card art is set.</summary>
        public static bool Dark => Art != null && Art.uiCard != null;

        /// <summary>The card face is a warm tan (semi-light), so text is dark ink on it: same inks as the old parchment card.</summary>
        public static bool LightText => false;
        /// <summary>Titles.</summary>
        public static Color TitleInk => Art.ink;
        /// <summary>Body text.</summary>
        public static Color Ink => Art.ink;
        /// <summary>Kickers, hints, captions.</summary>
        public static Color SoftInk => Art.inkSoft;

        /// <summary>Draws the card's background into <paramref name="window"/> (behind whatever is added after).</summary>
        public static void Back(RectTransform window, bool ornaments = true)
        {
            var art = Art;
            if (Dark)
            {
                var panel = AchievementUI.NewSliced("Panel", window, art.uiCard, Color.white, 1.2f);
                AchievementUI.Stretch(panel.rectTransform);
                if (!ornaments || art.diamond == null) return;
                foreach (float y in new[] { 1f, 0f })
                {
                    var d = AchievementUI.NewImage("CardDiamond", window, art.diamond, Color.white);
                    d.preserveAspect = true;
                    var rt = d.rectTransform;
                    rt.anchorMin = rt.anchorMax = new Vector2(0.5f, y);
                    rt.sizeDelta = new Vector2(44f, 38f);
                    rt.anchoredPosition = new Vector2(0f, y > 0.5f ? -3f : 3f);   // sits on the gold edge
                }
                return;
            }
            var fill = AchievementUI.NewSliced("Parchment", window, art.cardFill, Color.white, 0.8f);
            AchievementUI.Stretch(fill.rectTransform, new Vector4(16f, 16f, 16f, 16f));
            var frame = AchievementUI.NewSliced("Frame", window, art.cardFrame, Color.white, 1.9f);
            AchievementUI.Stretch(frame.rectTransform, new Vector4(-6f, -6f, -6f, -6f));
        }
    }
}
