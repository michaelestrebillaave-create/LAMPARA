using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Lampara.UI
{
    /// <summary>
    /// Fix_EL: on the quests' pause menu panel. While the menu is up the three answer cards are hidden (they showed through the dim, under the
    /// centred round buttons); when the menu closes they come back exactly as they were. Added by <see cref="QuestHudSkin"/>, and by
    /// <see cref="TutorialPause"/> for the Tutorial's round menu (Fix_GI).
    /// </summary>
    public class QuestHudPauseVeil : MonoBehaviour
    {
        private struct Held { public CanvasGroup group; public float alpha; public bool blocks; }
        private readonly List<Held> held = new List<Held>();

        private void OnEnable() => Hide();
        private void OnDisable() => Show();

        private void Hide()
        {
            Show();   // never hide twice
            // Fix_GI: the Tutorial's pause menu uses it too (its answers belong to the Tutorial's DialogueManager)
            Button[] answers = null;
            var dialogue = FindAnyObjectByType<MainQuestDialogueManager>();
            if (dialogue != null) answers = new[] { dialogue.optionAButton, dialogue.optionBButton, dialogue.optionCButton };
            else if (DialogueManager.Current != null)
                answers = new[] { DialogueManager.Current.optionAButton, DialogueManager.Current.optionBButton, DialogueManager.Current.optionCButton };
            if (answers == null) return;
            foreach (var b in answers)
            {
                if (b == null || !b.gameObject.activeInHierarchy) continue;
                var g = b.GetComponent<CanvasGroup>();
                if (g == null) g = b.gameObject.AddComponent<CanvasGroup>();
                held.Add(new Held { group = g, alpha = g.alpha, blocks = g.blocksRaycasts });
                g.alpha = 0f;
                g.blocksRaycasts = false;
            }
        }

        private void Show()
        {
            // Fix_EM: the answers come back one after another with a small rise (they used to snap back)
            int i = 0;
            foreach (var h in held)
            {
                if (h.group == null) continue;
                h.group.blocksRaycasts = h.blocks;
                if (h.alpha <= 0.99f || !h.group.gameObject.activeInHierarchy) { h.group.alpha = h.alpha; continue; }
                Lampara.FX.FXRunner.Run(ComeBack(h.group, h.alpha, 0.04f + i * 0.07f));
                i++;
            }
            held.Clear();
        }

        private static System.Collections.IEnumerator ComeBack(CanvasGroup group, float alpha, float delay)
        {
            var rt = group.transform as RectTransform;
            Vector2 rest = rt != null ? rt.anchoredPosition : Vector2.zero;
            float t = 0f;
            while (group != null && t < delay + 0.26f)
            {
                t += Lampara.FX.FXRunner.Dt;
                float k = Mathf.Clamp01((t - delay) / 0.26f);
                float e = 1f - (1f - k) * (1f - k) * (1f - k);
                group.alpha = alpha * e;
                if (rt != null) rt.anchoredPosition = rest + new Vector2(0f, -26f * (1f - e));
                yield return null;
            }
            if (group == null) yield break;
            group.alpha = alpha;
            if (rt != null) rt.anchoredPosition = rest;
        }
    }
}
