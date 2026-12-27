using UnityEngine;
using UnityEngine.EventSystems;

namespace Lampara.Glossary
{
    /// <summary>Press feedback for book buttons: shrinks slightly while held. Works while the game is paused.</summary>
    public class GlossaryPressScale : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        [Tooltip("What shrinks; defaults to this object.")]
        public RectTransform target;
        public float pressedScale = 0.95f;

        private bool pressed;
        private Vector3 baseScale = Vector3.one;
        private float current = 1f;

        private void Awake()
        {
            if (target == null) target = (RectTransform)transform;
            baseScale = target.localScale;
        }

        public void OnPointerDown(PointerEventData eventData) => pressed = true;
        public void OnPointerUp(PointerEventData eventData) => pressed = false;
        public void OnPointerExit(PointerEventData eventData) => pressed = false;

        private void Update()
        {
            float goal = pressed ? pressedScale : 1f;
            if (Mathf.Approximately(current, goal)) return;
            current = Mathf.MoveTowards(current, goal, Mathf.Min(Time.unscaledDeltaTime, 1f / 15f) * 1.2f);
            target.localScale = new Vector3(baseScale.x * current, baseScale.y * current, baseScale.z);
        }

        private void OnDisable()
        {
            pressed = false;
            current = 1f;
            if (target != null) target.localScale = baseScale;
        }
    }
}
