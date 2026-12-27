using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Lampara.Quests
{
    /// <summary>Touch-and-hold with release on cancellation, focus loss and HUD suspension.</summary>
    public sealed class ARHuntHoldButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public bool Pressed { get; private set; }
        int pointer = int.MinValue;
        public void OnPointerDown(PointerEventData data)
        {
            var button = GetComponent<Button>();
            if (pointer != int.MinValue || button == null || !button.IsInteractable()) return;
            pointer = data.pointerId; Pressed = true;
        }
        public void OnPointerUp(PointerEventData data) { if (data.pointerId == pointer) Release(); }
        public void OnPointerExit(PointerEventData data) { if (data.pointerId == pointer) Release(); }
        public void Release() { pointer = int.MinValue; Pressed = false; }
        void OnDisable() => Release();
        void OnApplicationFocus(bool focused) { if (!focused) Release(); }
        void OnApplicationPause(bool paused) { if (paused) Release(); }
    }
}
