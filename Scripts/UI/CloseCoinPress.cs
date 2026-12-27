using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Lampara.Achievements;

namespace Lampara.UI
{
    /// <summary>
    /// Fix_EA: the round close coin (Mico's pick, concept A "Brass Coin") shows its pressed picture while a finger is on it.
    /// Added by <see cref="Lampara.FX.PressJuice"/>'s scan to every button whose picture is the close button, so the Options, Achievements,
    /// Quest Map, Book, Book 3D view and the small notice cards all get it with no scene change.
    /// </summary>
    public class CloseCoinPress : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        private Image image;
        private Sprite normal, pressed;

        public static void AttachIfCoin(Button button)
        {
            var art = AchievementArt.Instance;
            if (button == null || art == null || art.closeButton == null || art.closeButtonPressed == null) return;
            var img = button.targetGraphic as Image;
            if (img == null) img = button.GetComponent<Image>();
            if (img == null || img.sprite != art.closeButton || button.GetComponent<CloseCoinPress>() != null) return;
            var press = button.gameObject.AddComponent<CloseCoinPress>();
            press.image = img;
            press.normal = art.closeButton;
            press.pressed = art.closeButtonPressed;
        }

        public void OnPointerDown(PointerEventData e) { if (image != null) image.sprite = pressed; }
        public void OnPointerUp(PointerEventData e) { if (image != null) image.sprite = normal; }
        public void OnPointerExit(PointerEventData e) { if (image != null) image.sprite = normal; }
        private void OnDisable() { if (image != null) image.sprite = normal; }
    }
}
