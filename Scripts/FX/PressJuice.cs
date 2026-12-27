using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Lampara.Glossary;

namespace Lampara.FX
{
    /// <summary>
    /// The same press feel on every button: it sinks a little while held and springs back with a small bounce.
    /// Added automatically to every button in every scene (also ones built later from code), except buttons
    /// that already have their own press effect or an animated transition.
    /// </summary>
    public class PressJuice : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        private const float Pressed = 0.94f;

        private Vector3 rest = Vector3.one;
        private bool pressed, animating, captured;
        private float value = 1f, velocity;

        /// <summary>The scale an element returns to (its resting scale if it has a PressJuice), for other effects.</summary>
        public static Vector3 RestScaleOf(Transform t)
        {
            var p = t != null ? t.GetComponent<PressJuice>() : null;
            return p != null && p.captured && p.animating ? p.rest : (t != null ? t.localScale : Vector3.one);
        }

        public void OnPointerDown(PointerEventData e)
        {
            var sel = GetComponent<Selectable>();
            if (sel != null && !sel.IsInteractable()) return;
            if (!animating) { rest = transform.localScale; captured = true; value = 1f; velocity = 0f; }
            pressed = true;
            animating = true;
        }

        public void OnPointerUp(PointerEventData e) => pressed = false;
        public void OnPointerExit(PointerEventData e) => pressed = false;

        private void Update()
        {
            if (!animating) return;
            float dt = FXRunner.Dt;
            float goal = pressed ? Pressed : 1f;
            // a stiff spring: quick to sink, a small overshoot on release
            float stiffness = pressed ? 900f : 520f, damping = pressed ? 55f : 18f;
            velocity += ((goal - value) * stiffness - velocity * damping) * dt;
            value += velocity * dt;
            transform.localScale = rest * value;
            if (!pressed && Mathf.Abs(value - 1f) < 0.002f && Mathf.Abs(velocity) < 0.02f)
            {
                transform.localScale = rest;
                animating = false;
            }
        }

        private void OnDisable()
        {
            if (animating && captured) transform.localScale = rest;
            animating = pressed = false;
            value = 1f;
            velocity = 0f;
        }

        // ── installer ──

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            SceneManager.sceneLoaded += (s, m) => Scan();
            FXRunner.Run(ScanLoop());
            Scan();
        }

        private static System.Collections.IEnumerator ScanLoop()
        {
            while (true)
            {
                float w = 0f;
                while (w < 1.5f) { w += Time.unscaledDeltaTime; yield return null; }
                Scan();
            }
        }

        private static readonly HashSet<int> seen = new HashSet<int>();

        private static void Scan()
        {
            foreach (var b in Object.FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (b == null || !seen.Add(b.GetInstanceID())) continue;
                Lampara.UI.ButtonPlatePress.AttachIfPlate(b);   // scene buttons with a plate: the word sinks with the face (Fix_DD)
                Lampara.UI.CloseCoinPress.AttachIfCoin(b);      // the close coin shows its pressed picture while held (Fix_EA)
                if (b.transition == Selectable.Transition.Animation || b.GetComponent<Animator>() != null) continue;
                if (b.GetComponent<GlossaryPressScale>() != null || b.GetComponentInChildren<GlossaryPressScale>(true) != null) continue;
                if (b.GetComponent<PressJuice>() != null) continue;
                b.gameObject.AddComponent<PressJuice>();
            }
        }
    }
}
