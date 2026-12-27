using UnityEngine;
using UnityEngine.UI;
using Lampara.Achievements;

namespace Lampara.Currency
{
    /// <summary>
    /// Fix_GS: Simoun's Insight mark on an answer card. The card itself is tinted red (so the red follows the card's own shape,
    /// pointed ends included), and a soft red glow, the same 9-sliced glow as the gold one behind the Lobby's Start button,
    /// sits behind the card and pulses. The glow is a sibling placed just before the card and follows it every frame (the answer
    /// row can be laid out again); it removes itself and gives the card its colour back when <see cref="Clear"/> is called or
    /// the card goes away.
    /// </summary>
    public class DangerGlow : MonoBehaviour
    {
        public static readonly Color CardTint = new Color(1f, 0.38f, 0.34f, 1f);   // multiplies the dark-wood card: a deep red
        private static readonly Color GlowColor = new Color(1f, 0.12f, 0.08f, 1f);

        private RectTransform card;
        private Image cardImage, glow;
        private Color cardColorBefore;
        private float born;

        /// <summary>Marks <paramref name="button"/>; returns the glow object (destroy it, or call Clear, to take the mark off).</summary>
        public static DangerGlow Mark(Button button)
        {
            var art = AchievementArt.Instance;
            if (button == null || art == null) return null;
            var card = (RectTransform)button.transform;
            var go = new GameObject("DemoDangerGlow", typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(card.parent, false);
            rt.SetSiblingIndex(card.GetSiblingIndex());   // just behind the card
            go.layer = card.gameObject.layer;
            go.AddComponent<LayoutElement>().ignoreLayout = true;
            var g = go.AddComponent<DangerGlow>();
            g.card = card;
            g.glow = go.AddComponent<Image>();
            g.glow.sprite = art.glow;
            g.glow.type = Image.Type.Sliced;
            g.glow.pixelsPerUnitMultiplier = 2.4f;
            g.glow.raycastTarget = false;
            g.glow.color = new Color(GlowColor.r, GlowColor.g, GlowColor.b, 0f);
            g.cardImage = button.GetComponent<Image>();
            if (g.cardImage != null) { g.cardColorBefore = g.cardImage.color; g.cardImage.color = CardTint; }
            g.born = Time.unscaledTime;
            g.Follow();
            return g;
        }

        public void Clear() { if (this != null) Destroy(gameObject); }

        private void Follow()
        {
            var rt = (RectTransform)transform;
            rt.anchorMin = card.anchorMin;
            rt.anchorMax = card.anchorMax;
            rt.pivot = card.pivot;
            rt.localScale = card.localScale;
            rt.localRotation = card.localRotation;
            rt.anchoredPosition = card.anchoredPosition;
            // the glow spills about 30 units past the card on every side, in screen terms (the card may be scaled)
            float s = Mathf.Max(0.01f, Mathf.Abs(card.localScale.x));
            rt.sizeDelta = card.sizeDelta + new Vector2(64f, 60f) / s;
            if (transform.GetSiblingIndex() != card.GetSiblingIndex() - 1 && card.parent == transform.parent)
                transform.SetSiblingIndex(Mathf.Max(0, card.GetSiblingIndex()));
        }

        private void LateUpdate()
        {
            if (card == null || !card.gameObject.activeInHierarchy) { Destroy(gameObject); return; }
            Follow();
            float t = Time.unscaledTime - born;
            float fadeIn = Mathf.Clamp01(t / 0.3f);
            float pulse = 0.72f + 0.28f * Mathf.Sin(t * 4.2f);
            glow.color = new Color(GlowColor.r, GlowColor.g, GlowColor.b, 0.95f * fadeIn * pulse);
        }

        private void OnDestroy()
        {
            // give the card its colour back only if it still carries our red (a chosen answer recolours it itself)
            if (cardImage != null && cardImage.color == CardTint) cardImage.color = cardColorBefore;
        }
    }
}
