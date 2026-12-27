using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace Lampara.FX
{
    /// <summary>
    /// The leaderboard comes alive: rows pop in one after another, each progress bar fills and the points count up,
    /// the top three names catch a gold shimmer, and the player's own row is scrolled into view and glints.
    /// Rows sit in a layout group, so only their scale and transparency are animated, never their position.
    /// </summary>
    public static class LeaderboardJuice
    {
        public static void Row(GameObject row, LeaderboardEntryUI ui, int rank, int points)
        {
            if (row == null) return;
            float delay = Mathf.Min(rank - 1, 12) * 0.05f;
            UIJuice.PopIn(row, 0.92f, 0.32f, delay);
            if (ui == null) return;
            if (ui.progressBar != null) FXRunner.Run(Fill(ui.progressBar, ui.progressBar.fillAmount, delay + 0.1f));
            if (ui.pointsText != null) UIJuice.CountUp(ui.pointsText, points, "{0:N0} pts", 0.8f, delay + 0.1f);
            if (rank <= 3 && ui.playerNameText != null) FXRunner.Run(ShimmerLater(ui.playerNameText, delay + 0.35f));
        }

        private static IEnumerator Fill(Image bar, float target, float delay)
        {
            bar.fillAmount = 0f;
            float w = 0f;
            while (w < delay && bar != null) { w += FXRunner.Dt; yield return null; }
            float t = 0f;
            while (t < 0.7f && bar != null)
            {
                t += FXRunner.Dt;
                bar.fillAmount = target * UIJuice.EaseOutCubic(Mathf.Clamp01(t / 0.7f));
                yield return null;
            }
            if (bar != null) bar.fillAmount = target;
        }

        private static IEnumerator ShimmerLater(TMPro.TMP_Text text, float delay)
        {
            float w = 0f;
            while (w < delay && text != null) { w += FXRunner.Dt; yield return null; }
            if (text != null) TextShimmer.Play(text, 0f, 0.9f);
        }

        /// <summary>Scrolls the player's own row into view and makes it glint.</summary>
        public static void Highlight(Transform container, int rank)
        {
            if (container == null || rank < 1 || rank > container.childCount) return;
            FXRunner.Run(HighlightRoutine(container, rank));
        }

        private static IEnumerator HighlightRoutine(Transform container, int rank)
        {
            yield return null;   // let the layout place the rows first
            if (container == null) yield break;
            Canvas.ForceUpdateCanvases();
            var scroll = container.GetComponentInParent<ScrollRect>();
            int count = container.childCount;
            if (scroll != null && count > 1)
            {
                float target = 1f - (rank - 1) / (float)(count - 1);
                float start = scroll.verticalNormalizedPosition, t = 0f;
                while (t < 0.6f && scroll != null)
                {
                    t += FXRunner.Dt;
                    scroll.verticalNormalizedPosition = Mathf.Lerp(start, target, UIJuice.EaseOutCubic(Mathf.Clamp01(t / 0.6f)));
                    yield return null;
                }
            }
            if (container == null || rank > container.childCount) yield break;
            var row = container.GetChild(rank - 1) as RectTransform;
            if (row == null) yield break;
            UIJuice.Punch(row, 1.04f, 0.4f);
            UIBurst.Burst(row, UIBurst.Gold, 12, 380f, 0.7f, 16f);
            var ui = row.GetComponent<LeaderboardEntryUI>();
            if (ui != null && ui.playerNameText != null) TextShimmer.Play(ui.playerNameText, 0.1f, 0.9f);
        }
    }
}
