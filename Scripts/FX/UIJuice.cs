using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace Lampara.FX
{
    /// <summary>
    /// Small reusable UI motions, all on unscaled time: a punch (quick grow and settle), a coloured glow laid over
    /// a button, a panel popping in, a row of children rising in one after another, a slide from one side.
    /// Each puts the element back exactly where it was, so layout and later animations are not disturbed.
    /// </summary>
    public static class UIJuice
    {
        // Where each moved element rests, taken the first time it is moved, so a motion started while another is
        // still running on the same element never leaves it displaced.
        private static readonly System.Collections.Generic.Dictionary<RectTransform, Vector2> homes =
            new System.Collections.Generic.Dictionary<RectTransform, Vector2>();

        private static Vector2 HomeOf(RectTransform rt)
        {
            if (!homes.TryGetValue(rt, out var home))
            {
                if (homes.Count > 200)
                {
                    var dead = new System.Collections.Generic.List<RectTransform>();
                    foreach (var k in homes.Keys) if (k == null) dead.Add(k);
                    foreach (var k in dead) homes.Remove(k);
                }
                homes[rt] = home = rt.anchoredPosition;
            }
            return home;
        }

        /// <summary>Fades a whole panel up from transparent. Adds a CanvasGroup if needed.</summary>
        public static void FadeIn(GameObject panel, float duration = 0.2f)
        {
            if (panel == null) return;
            var group = panel.GetComponent<CanvasGroup>();
            if (group == null) group = panel.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            FXRunner.Run(FadeRoutine(group, duration));
        }

        private static IEnumerator FadeRoutine(CanvasGroup group, float duration)
        {
            float t = 0f;
            while (t < duration && group != null)
            {
                t += FXRunner.Dt;
                group.alpha = Mathf.Clamp01(t / duration);
                yield return null;
            }
            if (group != null) group.alpha = 1f;
        }
        public static float EaseOutBack(float t, float overshoot = 1.7f)
        {
            t -= 1f;
            return 1f + t * t * ((overshoot + 1f) * t + overshoot);
        }

        public static float EaseOutCubic(float t) { t = 1f - t; return 1f - t * t * t; }

        /// <summary>Grows to <paramref name="amount"/> and springs back to the original scale.</summary>
        public static void Punch(RectTransform rt, float amount = 1.08f, float duration = 0.3f)
        {
            if (rt == null) return;
            FXRunner.Run(PunchRoutine(rt, amount, duration));
        }

        private static IEnumerator PunchRoutine(RectTransform rt, float amount, float duration)
        {
            Vector3 baseScale = PressJuice.RestScaleOf(rt);   // not the half-pressed scale of a button just tapped
            float t = 0f;
            while (t < duration && rt != null)
            {
                t += FXRunner.Dt;
                float p = Mathf.Clamp01(t / duration);
                // up fast, then a damped wobble (a slight dip below 1) back to rest
                float q = (p - 0.3f) / 0.7f;
                float curve = p < 0.3f ? EaseOutCubic(p / 0.3f) : Mathf.Cos(q * Mathf.PI * 1.5f) * (1f - q);
                rt.localScale = baseScale * (1f + (amount - 1f) * curve);
                yield return null;
            }
            if (rt != null) rt.localScale = baseScale;
        }

        /// <summary>
        /// Lays a tinted copy of the button's own picture over it (same shape) and a soft halo behind it, then fades
        /// both out: gold for right, amber for a slip, red for a blunder.
        /// </summary>
        public static void Glow(Button button, Color color, float duration = 0.7f)
        {
            if (button == null) return;
            var source = button.targetGraphic as Image;
            if (source == null) source = button.GetComponent<Image>();
            if (source == null) return;
            var rt = (RectTransform)button.transform;

            var tint = NewOverlay("GlowTint", rt, source, color);
            tint.transform.SetAsLastSibling();
            var halo = NewOverlay("GlowHalo", rt, null, color);
            halo.sprite = FXSprites.SoftDot;
            halo.type = Image.Type.Simple;
            halo.rectTransform.sizeDelta = new Vector2(rt.rect.width * 0.25f, rt.rect.height * 0.6f);
            halo.transform.SetAsFirstSibling();
            FXRunner.Run(GlowRoutine(tint, halo, color, duration));
        }

        private static Image NewOverlay(string name, RectTransform parent, Image copyFrom, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = 5;
            var img = go.AddComponent<Image>();
            img.transform.SetParent(parent, false);
            var r = img.rectTransform;
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.offsetMin = r.offsetMax = Vector2.zero;
            if (copyFrom != null)
            {
                img.sprite = copyFrom.sprite;
                img.type = copyFrom.type;
                img.preserveAspect = copyFrom.preserveAspect;
                img.pixelsPerUnitMultiplier = copyFrom.pixelsPerUnitMultiplier;
            }
            img.raycastTarget = false;
            img.color = new Color(color.r, color.g, color.b, 0f);
            var le = go.AddComponent<LayoutElement>();
            le.ignoreLayout = true;
            return img;
        }

        private static IEnumerator GlowRoutine(Image tint, Image halo, Color color, float duration)
        {
            float t = 0f;
            while (t < duration && tint != null)
            {
                t += FXRunner.Dt;
                float p = Mathf.Clamp01(t / duration);
                float a = p < 0.12f ? p / 0.12f : 1f - (p - 0.12f) / 0.88f;
                tint.color = new Color(color.r, color.g, color.b, 0.55f * a);
                if (halo != null)
                {
                    halo.color = new Color(color.r, color.g, color.b, 0.8f * a);
                    halo.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.8f, 1.15f, EaseOutCubic(p));
                }
                yield return null;
            }
            if (tint != null) Object.Destroy(tint.gameObject);
            if (halo != null) Object.Destroy(halo.gameObject);
        }

        /// <summary>Fades a panel in from slightly small, with a small overshoot. Adds a CanvasGroup if needed.</summary>
        public static void PopIn(GameObject panel, float from = 0.86f, float duration = 0.42f, float delay = 0f)
        {
            if (panel == null) return;
            var group = panel.GetComponent<CanvasGroup>();
            if (group == null) group = panel.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            FXRunner.Run(PopInRoutine((RectTransform)panel.transform, group, from, duration, delay));
        }

        private static IEnumerator PopInRoutine(RectTransform rt, CanvasGroup group, float from, float duration, float delay)
        {
            Vector3 baseScale = rt.localScale;
            rt.localScale = baseScale * from;
            float w = 0f;
            while (w < delay && rt != null) { w += FXRunner.Dt; yield return null; }
            float t = 0f;
            while (t < duration && rt != null)
            {
                t += FXRunner.Dt;
                float p = Mathf.Clamp01(t / duration);
                group.alpha = Mathf.Clamp01(p * 2.5f);
                rt.localScale = baseScale * Mathf.LerpUnclamped(from, 1f, EaseOutBack(p));
                yield return null;
            }
            if (rt != null) { rt.localScale = baseScale; group.alpha = 1f; }
        }

        /// <summary>Each active child with a Button rises in and fades up, one after another.</summary>
        public static void StaggerIn(Transform parent, float rise = 60f, float step = 0.06f, float duration = 0.34f)
        {
            if (parent == null) return;
            int i = 0;
            foreach (Transform child in parent)
            {
                if (!child.gameObject.activeSelf || child.GetComponent<Selectable>() == null) continue;
                RiseIn((RectTransform)child, rise, i * step, duration);
                i++;
            }
        }

        /// <summary>One element rises <paramref name="rise"/> units into place and fades up, after <paramref name="delay"/>.</summary>
        public static void RiseIn(RectTransform rt, float rise, float delay, float duration = 0.34f)
        {
            if (rt == null) return;
            var group = rt.GetComponent<CanvasGroup>();
            if (group == null) group = rt.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            FXRunner.Run(MoveInRoutine(rt, group, new Vector2(0f, -rise), delay, duration));
        }

        /// <summary>Slides in from <paramref name="offset"/> (canvas units) and fades up.</summary>
        public static void SlideIn(RectTransform rt, Vector2 offset, float delay = 0f, float duration = 0.3f)
        {
            if (rt == null) return;
            var group = rt.GetComponent<CanvasGroup>();
            if (group == null) group = rt.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            FXRunner.Run(MoveInRoutine(rt, group, offset, delay, duration));
        }

        private static IEnumerator MoveInRoutine(RectTransform rt, CanvasGroup group, Vector2 offset, float delay, float duration)
        {
            Vector2 home = HomeOf(rt);
            rt.anchoredPosition = home + offset;
            float w = 0f;
            while (w < delay && rt != null) { w += FXRunner.Dt; yield return null; }
            float t = 0f;
            while (t < duration && rt != null)
            {
                t += FXRunner.Dt;
                float p = Mathf.Clamp01(t / duration);
                group.alpha = Mathf.Clamp01(p * 1.8f);
                rt.anchoredPosition = home + offset * (1f - EaseOutBack(p, 1.2f));
                yield return null;
            }
            if (rt != null) { rt.anchoredPosition = home; group.alpha = 1f; }
        }

        /// <summary>Counts a number up in a text, keeping the words around it ("{0} XP").</summary>
        public static void CountUp(TMPro.TMP_Text text, int to, string format = "{0}", float duration = 0.9f, float delay = 0f)
        {
            if (text == null) return;
            FXRunner.Run(CountRoutine(text, to, format, duration, delay));
        }

        private static IEnumerator CountRoutine(TMPro.TMP_Text text, int to, string format, float duration, float delay)
        {
            text.text = string.Format(format, 0);
            float w = 0f;
            while (w < delay && text != null) { w += FXRunner.Dt; yield return null; }
            float t = 0f;
            int shown = -1;
            while (t < duration && text != null)
            {
                t += FXRunner.Dt;
                int v = Mathf.RoundToInt(to * EaseOutCubic(Mathf.Clamp01(t / duration)));
                if (v != shown) { shown = v; text.text = string.Format(format, v); }
                yield return null;
            }
            if (text != null) text.text = string.Format(format, to);
        }
    }
}
