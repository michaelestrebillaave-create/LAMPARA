using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Lampara.Achievements;

namespace Lampara.UI
{
    /// <summary>
    /// The game's button plates (Fix_DD, 7 Oct 2026): the dark-card style Mico picked. A Kenney long-button shape (CC0)
    /// in muted bronze with the dark login card's faint facet texture; the main action of a screen gets the warmer face
    /// (primary), every other button the dark one (secondary). Each has its own pressed picture (the face sinks) and the
    /// greyed plate shows while a button is switched off. Pictures: Game UI/Buttons/Button_*.png (760 x 196, 9-sliced),
    /// linked in AchievementArt. Scene buttons carry the sprites themselves; buttons built in code call Style.
    /// </summary>
    public static class ButtonPlate
    {
        public static readonly Color PrimaryText = new Color32(0x3A, 0x28, 0x1A, 0xFF);     // dark ink on the gold plate (Fix_DQ)
        public static readonly Color SecondaryText = new Color32(0xF3, 0xE8, 0xCF, 0xFF);   // light cream on the brown plate (Fix_DQ)

        /// <summary>The plate pictures' height in pixels; the 9-slice borders scale with the button's height.</summary>
        public const float SpriteHeight = 196f;
        /// <summary>How far the pressed face sits lower, as a share of the plate's height (4 px of 49 in Kenney's art).</summary>
        public const float DropFraction = 4f / 49f;

        public static bool Ready
        {
            get
            {
                var art = AchievementArt.Instance;
                return art != null && art.buttonPrimary != null && art.buttonSecondary != null;
            }
        }

        /// <summary>True for any of the plate pictures (normal, pressed, disabled).</summary>
        public static bool IsPlate(Sprite s)
        {
            var art = AchievementArt.Instance;
            return art != null && s != null && (s == art.buttonPrimary || s == art.buttonSecondary ||
                   s == art.buttonPrimaryPressed || s == art.buttonSecondaryPressed || s == art.buttonDisabled ||
                   (s != null && (s == art.buttonSecondaryAuth || s == art.buttonSecondaryAuthPressed)));
        }

        public static bool IsPrimary(Sprite s)
        {
            var art = AchievementArt.Instance;
            return art != null && s != null && (s == art.buttonPrimary || s == art.buttonPrimaryPressed);
        }

        /// <summary>
        /// A button built in code: the plate fills its rect (the old plaque art needed negative insets for its clear margins),
        /// sliced, with the pressed / greyed pictures and the label in the matching light colour. The Button sits on the
        /// plate's GameObject; the label may be a child or a sibling. Without the art the button is left as it was.
        /// </summary>
        public static void Style(Image plate, TMP_Text label, bool primary)
        {
            if (plate == null || !Ready) return;
            plate.type = Image.Type.Sliced;
            plate.fillCenter = true;
            plate.preserveAspect = false;
            plate.color = Color.white;
            var press = plate.GetComponent<ButtonPlatePress>();
            if (press == null) press = plate.gameObject.AddComponent<ButtonPlatePress>();
            press.label = label;
            SetVariant(plate, label, primary);
        }

        /// <summary>Primary (warm face) or secondary (dark face): sprites, pressed picture and label colour. Tabs use it for "selected".</summary>
        public static void SetVariant(Image plate, TMP_Text label, bool primary)
        {
            var art = AchievementArt.Instance;
            if (plate == null || !Ready) return;
            var normal = primary ? art.buttonPrimary : art.buttonSecondary;
            var button = plate.GetComponent<Button>();
            if (button != null)
            {
                button.transition = Selectable.Transition.SpriteSwap;
                button.targetGraphic = plate;
                // no disabled sprite here: a CanvasGroup fading a card in or out counts as "disabled" and would flash it grey;
                // ButtonPlatePress shows the greyed plate only when the button itself is switched off
                button.spriteState = new SpriteState { pressedSprite = primary ? art.buttonPrimaryPressed : art.buttonSecondaryPressed };
            }
            var press = plate.GetComponent<ButtonPlatePress>();
            if (press != null) press.SetNormal(normal);
            else plate.sprite = normal;
            if (label != null) label.color = primary ? PrimaryText : SecondaryText;
        }
    }
}
