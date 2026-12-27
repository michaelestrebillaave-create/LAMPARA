using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lampara.Currency
{
    /// <summary>
    /// Fix_GQ: the jeweler in the shop. Simoun's silhouette stands in the left alcove of The Jeweler's Case and talks to the
    /// player on a parchment note: a greeting, a word on every purchase, why a purchase is refused, and a tip every few seconds
    /// (or when he or the note is tapped). He breathes, his lamp flickers, his spectacles glint, and he leans in when he speaks.
    /// The shop builds the pictures and hands them over; this component only moves them and types the words.
    /// </summary>
    public class JewelerSilhouette : MonoBehaviour
    {
        public RectTransform figure;     // pivot at the feet
        public Image lampGlow, glint;
        public RectTransform note;
        public TMP_Text words;
        public float idleSeconds = 9f;

        public static readonly string[] Tips =
        {
            "Every right answer pays. Three in a row pays more.",
            "Examine every clue. Each one adds to your purse.",
            "Record an artifact in the Codex and you are paid well.",
            "Keep your Suspicion low. A quiet finish pays a bonus.",
            "These tools never change your score. They only light the way.",
            "In a quest, a tool appears on the left when it can help. Tap it.",
            "Finish a Main Quest and the purse grows heavier still.",
        };

        private Coroutine typing, lean;
        private float nextIdle, seed;
        private int tip = -1;
        private Vector2 noteHome;
        private bool hasHome;

        private void Awake() { seed = Random.value * 10f; }

        /// <summary>Says a line now: the note pops, the words are typed, he leans in.</summary>
        public void Say(string english)
        {
            if (words == null || !isActiveAndEnabled) return;
            if (note != null && !hasHome) { noteHome = note.anchoredPosition; hasHome = true; }
            words.text = Lampara.Settings.Loc.T(english);
            words.maxVisibleCharacters = 0;
            if (typing != null) StopCoroutine(typing);
            typing = StartCoroutine(Type());
            if (lean != null) StopCoroutine(lean);
            lean = StartCoroutine(Lean());
            nextIdle = Time.unscaledTime + idleSeconds + words.text.Length / 28f;
        }

        /// <summary>The next tip in turn (a tap on him or on the note, or nothing happened for a while).</summary>
        public void NextTip()
        {
            tip = (tip + 1) % Tips.Length;
            Say(Tips[tip]);
        }

        private IEnumerator Type()
        {
            if (note != null)
            {
                note.localScale = Vector3.one * 0.94f;
                StartCoroutine(CurrencyFx.PopIn(note, 0.94f, 0.26f));
            }
            yield return null;   // TMP needs a frame to count the characters
            words.ForceMeshUpdate();
            int total = words.textInfo.characterCount;
            float shown = 0f;
            while (shown < total)
            {
                shown += 52f * CurrencyFx.Dt;
                words.maxVisibleCharacters = Mathf.Min(total, (int)shown);
                yield return null;
            }
            words.maxVisibleCharacters = 99999;
            typing = null;
        }

        private IEnumerator Lean()
        {
            for (float e = 0f; e < 0.5f; e += CurrencyFx.Dt)
            {
                if (figure == null) yield break;
                float k = Mathf.Sin(Mathf.Clamp01(e / 0.5f) * Mathf.PI);
                figure.localRotation = Quaternion.Euler(0f, 0f, -2.2f * k);
                yield return null;
            }
            if (figure != null) figure.localRotation = Quaternion.identity;
            lean = null;
        }

        private void Update()
        {
            float t = Time.unscaledTime + seed;
            if (figure != null)
            {
                // breathing: a slow rise from the feet
                float b = Mathf.Sin(t * 1.15f);
                figure.localScale = new Vector3(1f - 0.004f * b, 1f + 0.009f * b, 1f);
            }
            if (lampGlow != null)
            {
                float f = 0.80f + 0.12f * Mathf.Sin(t * 5.1f) + 0.08f * Mathf.Sin(t * 12.7f + 1.3f);
                var c = lampGlow.color; c.a = 0.55f * f; lampGlow.color = c;
                lampGlow.rectTransform.localScale = Vector3.one * (0.97f + 0.05f * f);
            }
            if (glint != null)
            {
                // a short flash every few seconds, as if the lamp caught his glasses
                float cycle = Mathf.Repeat(t, 4.6f);
                float a = cycle < 0.5f ? Mathf.Sin(cycle / 0.5f * Mathf.PI) : 0f;
                var c = glint.color; c.a = 0.22f + 0.7f * a; glint.color = c;
                glint.rectTransform.localScale = Vector3.one * (0.8f + 0.7f * a);
            }
            if (typing == null && Time.unscaledTime >= nextIdle && nextIdle > 0f) NextTip();
        }
    }
}
