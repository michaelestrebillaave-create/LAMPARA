using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lampara.Currency
{
    /// <summary>
    /// Fix_GO: the small animations of the Reales screens (shop, wallet badge, reward toast, hint buttons, completion line,
    /// Insight mark). All of them use unscaled time (the pause menu and the shop stop the game clock), cap one frame at 1/20 s
    /// (the first frame of Play reports seconds), and stop quietly when the object they move has been destroyed.
    /// Every target is left at scale 1 / its final colour when its animation ends.
    /// </summary>
    public static class CurrencyFx
    {
        public static float Dt => Mathf.Min(Time.unscaledDeltaTime, 0.05f);

        public static float OutCubic(float t) { t = Mathf.Clamp01(t); float u = 1f - t; return 1f - u * u * u; }

        /// <summary>Ease out with a small overshoot (s = how much).</summary>
        public static float OutBack(float t, float s = 1.6f) { t = Mathf.Clamp01(t) - 1f; return 1f + t * t * ((s + 1f) * t + s); }

        public static CanvasGroup Group(GameObject go)
        {
            var g = go.GetComponent<CanvasGroup>();
            return g != null ? g : go.AddComponent<CanvasGroup>();
        }

        /// <summary>Moves the pivot without moving the picture (anchored position follows), so a scale animation grows from there.</summary>
        public static void Pivot(RectTransform rt, Vector2 pivot)
        {
            if (rt == null) return;
            Vector2 size = rt.rect.size;
            Vector2 delta = new Vector2((pivot.x - rt.pivot.x) * size.x, (pivot.y - rt.pivot.y) * size.y);
            rt.pivot = pivot;
            rt.anchoredPosition += delta;
        }

        /// <summary>Scale from <paramref name="from"/> up to 1 with a small overshoot.</summary>
        public static IEnumerator PopIn(Transform t, float from, float seconds)
        {
            for (float e = 0f; e < seconds; e += Dt)
            {
                if (t == null) yield break;
                t.localScale = Vector3.one * Mathf.LerpUnclamped(from, 1f, OutBack(e / seconds));
                yield return null;
            }
            if (t != null) t.localScale = Vector3.one;
        }

        /// <summary>Swells to <paramref name="peak"/> and settles back to 1.</summary>
        public static IEnumerator Punch(Transform t, float peak, float seconds)
        {
            for (float e = 0f; e < seconds; e += Dt)
            {
                if (t == null) yield break;
                float s = Mathf.Sin(Mathf.Clamp01(e / seconds) * Mathf.PI);
                t.localScale = Vector3.one * (1f + (peak - 1f) * s);
                yield return null;
            }
            if (t != null) t.localScale = Vector3.one;
        }

        /// <summary>A coin turning on its edge: the width runs 1 -> thin -> 1.</summary>
        public static IEnumerator Spin(Transform t, float seconds)
        {
            for (float e = 0f; e < seconds; e += Dt)
            {
                if (t == null) yield break;
                float x = Mathf.Max(0.06f, Mathf.Abs(Mathf.Cos(Mathf.Clamp01(e / seconds) * Mathf.PI)));
                t.localScale = new Vector3(x, 1f, 1f);
                yield return null;
            }
            if (t != null) t.localScale = Vector3.one;
        }

        public static IEnumerator FadeAlpha(Graphic g, float from, float to, float seconds)
        {
            for (float e = 0f; e < seconds; e += Dt)
            {
                if (g == null) yield break;
                var c = g.color; c.a = Mathf.Lerp(from, to, OutCubic(e / seconds)); g.color = c;
                yield return null;
            }
            if (g != null) { var c = g.color; c.a = to; g.color = c; }
        }

        /// <summary>A number counting from one value to another; <paramref name="shown"/> hears every step.</summary>
        public static IEnumerator Count(TMP_Text text, int from, int to, float seconds, Func<int, string> format, Action<int> shown = null)
        {
            for (float e = 0f; e < seconds; e += Dt)
            {
                if (text == null) yield break;
                int v = Mathf.RoundToInt(Mathf.Lerp(from, to, OutCubic(e / seconds)));
                text.text = format(v);
                shown?.Invoke(v);
                yield return null;
            }
            if (text != null) { text.text = format(to); shown?.Invoke(to); }
        }

        /// <summary>The text starts in <paramref name="from"/> and eases back to <paramref name="to"/>.</summary>
        public static IEnumerator ColorBack(TMP_Text text, Color from, Color to, float seconds)
        {
            for (float e = 0f; e < seconds; e += Dt)
            {
                if (text == null) yield break;
                text.color = Color.Lerp(from, to, OutCubic(e / seconds));
                yield return null;
            }
            if (text != null) text.color = to;
        }

        /// <summary>An echo of a round button that swells and fades behind it (a hint was used).</summary>
        public static IEnumerator Ring(RectTransform around, Sprite sprite, float seconds)
        {
            if (around == null || sprite == null || around.parent == null) yield break;
            var go = new GameObject("HintRing", typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(around.parent, false);
            rt.anchorMin = around.anchorMin; rt.anchorMax = around.anchorMax; rt.pivot = around.pivot;
            rt.anchoredPosition = around.anchoredPosition; rt.sizeDelta = around.sizeDelta;
            rt.SetSiblingIndex(around.GetSiblingIndex());
            var img = go.AddComponent<Image>();
            img.sprite = sprite; img.raycastTarget = false;
            for (float e = 0f; e < seconds; e += Dt)
            {
                if (go == null || around == null) break;
                float k = OutCubic(e / seconds);
                rt.localScale = Vector3.one * (1f + 0.75f * k);
                img.color = new Color(1f, 0.86f, 0.5f, 0.75f * (1f - k));
                yield return null;
            }
            if (go != null) UnityEngine.Object.Destroy(go);
        }

        /// <summary>Insight's mark: the dim fades onto the card and the red seal pops on.</summary>
        public static void AppearDanger(Image overlay, Image seal)
        {
            if (overlay != null)
            {
                float a = overlay.color.a;
                var c = overlay.color; c.a = 0f; overlay.color = c;
                CurrencyFxHost.Run(FadeAlpha(overlay, 0f, a, 0.25f));
            }
            if (seal != null)
            {
                seal.transform.localScale = Vector3.one * 0.3f;
                CurrencyFxHost.Run(PopIn(seal.transform, 0.3f, 0.34f));
            }
        }
    }
}
