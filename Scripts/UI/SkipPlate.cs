using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using TMPro;
using Lampara.Achievements;
using Lampara.Glossary;
using static Lampara.Achievements.AchievementUI;

namespace Lampara.UI
{
    /// <summary>
    /// The Skip button of the full-screen films (the main-quest cutscenes and the prologue), top right inside the border's corner.
    /// Fix_EB: one place for it, so both look the same. With the art slots set it is the dark wood plate with its brass edge and diamonds,
    /// "Skip" in cream and a brass double chevron (Mico's pick of Fix_EA, concept A); without them it is the older button plate.
    /// The caller adds the CanvasGroup, switches it off until it should show, and wires the rest.
    /// </summary>
    public static class SkipPlate
    {
        /// <summary>Builds the button under <paramref name="parent"/> and returns it (its root RectTransform). <paramref name="onClick"/> runs when it is pressed.</summary>
        public static RectTransform Build(Transform parent, UnityAction onClick)
        {
            var art = AchievementArt.Instance;
            bool brass = art != null && art.ArHud && art.csChevrons != null;
            var button = NewRect("SkipButton", parent);
            button.anchorMin = button.anchorMax = new Vector2(1f, 1f);
            button.pivot = new Vector2(1f, 1f);
            button.sizeDelta = new Vector2(brass ? 290f : 250f, brass ? 72f : 76f);
            button.anchoredPosition = new Vector2(-150f, brass ? -40f : -44f);   // inside the frame's corner ornament

            Image plaque;
            if (brass)
            {
                plaque = NewImage("Plaque", button, art.arPlaque, Color.white);
                ArHudSkin.Plaque(plaque, 72f);
            }
            else plaque = NewImage("Plaque", button, art != null ? art.plaque : null, art != null ? Color.white : new Color(0f, 0f, 0f, 0.6f));
            Stretch(plaque.rectTransform);   // the plate fills the button (Fix_DD; the old plaque art had clear margins)
            plaque.raycastTarget = true;
            HitAreaMin.On(plaque, 0f, 105f, 18f, left: false, right: false);   // Fix_ED: a 72-unit plate gets a 40 dp tap area (it was 27 dp)
            var btn = plaque.gameObject.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(onClick);
            plaque.gameObject.AddComponent<GlossaryPressScale>().target = button;

            if (brass)
            {
                var label = NewText("Label", button, "Skip", 38f, new Color32(0xF3, 0xE8, 0xCF, 0xFF), light: true);
                Stretch(label.rectTransform, new Vector4(46f, 2f, 96f, 6f));
                label.alignment = TextAlignmentOptions.Center;
                Fit(label, 24f, 38f, wrap: false);
                var chevrons = NewImage("Chevrons", button, art.csChevrons, Color.white);
                chevrons.preserveAspect = true;
                chevrons.raycastTarget = false;
                var crt = chevrons.rectTransform;
                crt.anchorMin = crt.anchorMax = new Vector2(1f, 0.5f);
                crt.pivot = new Vector2(1f, 0.5f);
                crt.sizeDelta = new Vector2(48f, 34f);
                crt.anchoredPosition = new Vector2(-52f, 0f);
            }
            else
            {
                var label = NewText("Label", button, "Skip", 36f, art != null ? art.ink : Color.white, light: false);
                Stretch(label.rectTransform, new Vector4(30f, 2f, 30f, 8f));
                Fit(label, 24f, 36f, wrap: false);
                ButtonPlate.Style(plaque, label, primary: false);
            }
            return button;
        }
    }
}
