using UnityEngine;
using UnityEngine.UI;

namespace Lampara.FX
{
    /// <summary>
    /// What an answer feels like. Right: the button swells with a gold glow and gold dust, a light tap. A slip
    /// (soft wrong): amber glow, the screen shakes a little, a medium tap. A blunder (reckless): red glow, a hard
    /// shake with a red flash at the screen edges, the failure vibration. The sounds stay with the dialogue managers.
    /// </summary>
    public static class ChoiceFeedback
    {
        public enum Kind { Right, Slip, Blunder }

        private static readonly Color Gold = new Color(1f, 0.80f, 0.32f);
        private static readonly Color Amber = new Color(1f, 0.55f, 0.12f);
        private static readonly Color Blood = new Color(0.9f, 0.1f, 0.08f);

        /// <param name="button">The chosen answer (may be null, e.g. the Tutorial's own buttons).</param>
        /// <param name="shakeUi">The dialogue box, jostled along with the camera on a wrong answer.</param>
        public static void Play(Button button, Kind kind, RectTransform shakeUi)
        {
            var rt = button != null ? (RectTransform)button.transform : null;
            Lampara.UI.QuestHudSkin.OnChosen(button, kind);   // Fix_DW: the chosen card turns gold / warm / red
            switch (kind)
            {
                case Kind.Right:
                    UIJuice.Punch(rt, 1.07f, 0.32f);
                    UIJuice.Glow(button, Gold, 0.75f);
                    if (rt != null) UIBurst.Burst(rt, UIBurst.Gold, 14, 480f, 0.75f, 20f);
                    Haptics.Pulse(Haptics.Pattern.Light);
                    break;
                case Kind.Slip:
                    UIJuice.Punch(rt, 0.96f, 0.28f);
                    UIJuice.Glow(button, Amber, 0.7f);
                    ScreenShake.Shake(0.45f, 0.35f, shakeUi);
                    Haptics.Pulse(Haptics.Pattern.Medium);
                    break;
                default:
                    UIJuice.Punch(rt, 0.94f, 0.3f);
                    UIJuice.Glow(button, Blood, 0.8f);
                    ScreenShake.Shake(0.9f, 0.5f, shakeUi);
                    EdgeVignette.Flash(Blood, 0.6f, 0.65f);
                    Haptics.Pulse(Haptics.Pattern.Failure);
                    break;
            }
        }

        /// <summary>The kind for a dialogue answer: reckless answers carry the "C" label.</summary>
        public static Kind KindOf(bool correct, string label) => correct ? Kind.Right : label == "C" ? Kind.Blunder : Kind.Slip;
    }
}
