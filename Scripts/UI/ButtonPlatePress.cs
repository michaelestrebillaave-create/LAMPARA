using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Lampara.UI
{
    /// <summary>
    /// On a button with a plate (ButtonPlate, Fix_DD): the word sinks with the pressed face, the 9-slice borders follow the
    /// button's height, and the greyed plate shows while the button itself is switched off (not while a card's CanvasGroup
    /// fades it). Added by ButtonPlate.Style for code-built buttons and by the PressJuice scan for scene buttons.
    /// </summary>
    [DisallowMultipleComponent]
    public class ButtonPlatePress : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerEnterHandler, IPointerExitHandler
    {
        public TMP_Text label;            // the word that sinks with the face (a child, or a sibling in code-built buttons)

        private Image plate;
        private Selectable selectable;
        private Sprite normal;
        private bool down, inside, sunk, greyed;
        private Vector2 rest;

        /// <summary>Gives a scene button (one whose Image already shows a plate) its press behaviour. Called by the PressJuice scan.</summary>
        public static void AttachIfPlate(Selectable s)
        {
            if (s == null || s.GetComponent<ButtonPlatePress>() != null) return;
            var img = s.targetGraphic as Image ?? s.GetComponent<Image>();
            if (img == null || img.gameObject != s.gameObject || !ButtonPlate.IsPlate(img.sprite)) return;
            s.gameObject.AddComponent<ButtonPlatePress>();
        }

        private void Awake()
        {
            plate = GetComponent<Image>();
            selectable = GetComponent<Selectable>();
            if (label == null) label = GetComponentInChildren<TMP_Text>(true);
            if (normal == null && plate != null && ButtonPlate.IsPlate(plate.sprite)) normal = plate.sprite;
            // Fix_DQ: scene buttons keep the label colour they were saved with; the plates changed (gold primary = dark ink, brown secondary = cream),
            // so the word takes the colour of the plate it sits on
            var art = Lampara.Achievements.AchievementArt.Instance;
            if (label != null && art != null && plate != null)
            {
                var s = plate.sprite;
                Color? c = null;
                if (s != null && (s == art.buttonPrimary || s == art.buttonPrimaryPressed)) c = ButtonPlate.PrimaryText;
                else if (s != null && (s == art.buttonSecondary || s == art.buttonSecondaryPressed)) c = ButtonPlate.SecondaryText;
                if (c.HasValue) label.color = new Color(c.Value.r, c.Value.g, c.Value.b, label.color.a);
            }
        }

        private void OnEnable() => FitBorders();
        private void OnRectTransformDimensionsChange() => FitBorders();

        public void SetNormal(Sprite sprite)
        {
            if (plate == null) plate = GetComponent<Image>();
            normal = sprite;
            greyed = false;
            if (plate != null) plate.sprite = sprite;
            FitBorders();
            UpdateGrey();
        }

        private void FitBorders()
        {
            if (plate == null) return;
            float h = ((RectTransform)transform).rect.height;
            if (h > 1f) plate.pixelsPerUnitMultiplier = ButtonPlate.SpriteHeight / h;
        }

        private void LateUpdate()
        {
            UpdateGrey();
            // the word follows the plate's own pressed state (Selectable: pointer down + inside + interactable), so a
            // press that starts while a card is still fading in sinks once the plate shows pressed
            Sink(down && inside && (selectable == null || selectable.IsInteractable()));
        }

        private void UpdateGrey()
        {
            if (plate == null || selectable == null || normal == null) return;
            bool off = !selectable.interactable;          // the button's own switch, not a fading CanvasGroup
            if (off == greyed) return;
            greyed = off;
            var art = Lampara.Achievements.AchievementArt.Instance;
            plate.sprite = off && art != null && art.buttonDisabled != null ? art.buttonDisabled : normal;
            if (off) Sink(false);
        }

        public void OnPointerDown(PointerEventData e)
        {
            if (e.button != PointerEventData.InputButton.Left) return;
            down = inside = true;
            if (selectable == null || selectable.IsInteractable()) Sink(true);
        }

        public void OnPointerUp(PointerEventData e) { down = false; Sink(false); }
        public void OnPointerEnter(PointerEventData e) { inside = true; if (down && (selectable == null || selectable.IsInteractable())) Sink(true); }
        public void OnPointerExit(PointerEventData e) { inside = false; Sink(false); }

        private void Sink(bool on)
        {
            if (label == null || on == sunk) return;
            var rt = label.rectTransform;
            if (on)
            {
                rest = rt.anchoredPosition;
                rt.anchoredPosition = rest - new Vector2(0f, ((RectTransform)transform).rect.height * ButtonPlate.DropFraction);
            }
            else rt.anchoredPosition = rest;
            sunk = on;
        }

        private void OnDisable()
        {
            down = inside = false;
            Sink(false);
        }
    }
}
