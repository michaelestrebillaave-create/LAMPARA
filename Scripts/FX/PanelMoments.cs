using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lampara.FX
{
    /// <summary>
    /// The two big panels of a sub-quest. Complete: the panel pops in, a gold shimmer runs across the title, gold
    /// dust, a plucked-string sting and a strong vibration. Game Over: a low thud and the failure vibration, the
    /// screen sinks into a deep red-black, then the panel drops in.
    /// </summary>
    public static class PanelMoments
    {
        public static void Completion(GameObject panel, TMP_Text title)
        {
            if (panel == null) return;
            UIJuice.PopIn(panel, 0.84f, 0.5f);
            JuiceAudio.Play(JuiceSfx.CompletionSting(), 0.9f);
            Haptics.Pulse(Haptics.Pattern.Heavy);
            FXRunner.Run(CompletionSparks(panel, title));
            if (title != null) FXRunner.Run(LampCeremony(panel, title));   // Fix_EM
        }

        /// <summary>
        /// Fix_EM: a warm lamp-light flare swells behind the title, then a gold seal is stamped above it (it thuds down from large, with a small
        /// burst of dust). The seal stays until the panel closes.
        /// </summary>
        private static IEnumerator LampCeremony(GameObject panel, TMP_Text title)
        {
            var parent = title.transform.parent as RectTransform;
            if (parent == null) yield break;
            foreach (var n in new[] { "FX_CompletionFlare", "FX_CompletionSeal" })
            {
                var old = parent.Find(n);
                if (old != null) Object.Destroy(old.gameObject);
            }
            float w = 0f;
            while (w < 0.2f) { w += FXRunner.Dt; yield return null; }
            if (panel == null || !panel.activeInHierarchy || title == null) yield break;

            // the flare
            var fgo = new GameObject("FX_CompletionFlare", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            fgo.layer = parent.gameObject.layer;
            var frt = (RectTransform)fgo.transform;
            frt.SetParent(parent, false);
            frt.SetSiblingIndex(title.transform.GetSiblingIndex());   // behind the title's words
            frt.anchorMin = frt.anchorMax = new Vector2(0.5f, 0.5f);
            frt.pivot = new Vector2(0.5f, 0.5f);
            frt.position = title.rectTransform.TransformPoint(title.rectTransform.rect.center);
            frt.sizeDelta = new Vector2(1100f, 430f);
            var fimg = fgo.GetComponent<UnityEngine.UI.Image>();
            fimg.sprite = FXSprites.SoftDot; fimg.raycastTarget = false;
            float t = 0f;
            while (t < 0.9f && fgo != null)
            {
                t += FXRunner.Dt;
                float k = Mathf.Clamp01(t / 0.9f);
                frt.localScale = Vector3.one * Mathf.Lerp(0.45f, 1.35f, 1f - (1f - k) * (1f - k));
                fimg.color = new Color(1f, 0.78f, 0.34f, 0.55f * Mathf.Sin(Mathf.Clamp01(k * 1.1f) * Mathf.PI));
                yield return null;
            }
            if (fgo != null) Object.Destroy(fgo);

            // the seal
            var art = Lampara.Achievements.AchievementArt.Instance;
            if (art == null || art.achCheck == null || panel == null || !panel.activeInHierarchy || title == null) yield break;
            var sgo = new GameObject("FX_CompletionSeal", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            sgo.layer = parent.gameObject.layer;
            var srt = (RectTransform)sgo.transform;
            srt.SetParent(parent, false);
            srt.anchorMin = srt.anchorMax = new Vector2(0.5f, 0.5f);
            srt.pivot = new Vector2(0.5f, 0.5f);
            srt.sizeDelta = new Vector2(120f, 120f);
            var simg = sgo.GetComponent<UnityEngine.UI.Image>();
            // the board may have its own canvas (it draws over its siblings): the seal gets one above it
            var seg = parent.GetComponentInParent<Canvas>();
            var scv = sgo.AddComponent<Canvas>();
            scv.overrideSorting = true;
            scv.sortingOrder = (seg != null ? seg.sortingOrder : 0) + 30;
            simg.sprite = art.achCheck; simg.preserveAspect = true; simg.raycastTarget = false;
            // the seal sits on the board's top-right corner: the corner is found from the words and buttons the board holds
            Vector3 min = new Vector3(float.MaxValue, float.MaxValue), max = new Vector3(float.MinValue, float.MinValue);
            var corners = new Vector3[4];
            foreach (var g in panel.GetComponentsInChildren<UnityEngine.UI.Graphic>(false))
            {
                if (!(g is TMP_Text) && g.GetComponentInParent<UnityEngine.UI.Button>() == null) continue;
                if (g.transform.IsChildOf(srt)) continue;
                g.rectTransform.GetWorldCorners(corners);
                foreach (var c in corners) { min = Vector3.Min(min, c); max = Vector3.Max(max, c); }
            }
            Vector3 world = title.rectTransform.position;
            if (max.x > min.x)
            {
                float unit = parent.lossyScale.x;   // world units per canvas unit
                world = new Vector3(max.x + 78f * unit, max.y + 52f * unit, 0f);
            }
            srt.position = world;
            t = 0f;
            bool landed = false;
            while (t < 0.5f && sgo != null)
            {
                t += FXRunner.Dt;
                float k = Mathf.Clamp01(t / 0.2f);
                float s = Mathf.Lerp(2.5f, 1f, k * k);
                if (t >= 0.2f) s = 1f + 0.12f * Mathf.Sin((t - 0.2f) / 0.3f * Mathf.PI) * (1f - (t - 0.2f) / 0.3f);
                srt.localScale = Vector3.one * s;
                srt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(-22f, -8f, k));
                simg.color = new Color(1f, 1f, 1f, Mathf.Clamp01(k * 2f));
                if (k >= 1f && !landed)
                {
                    landed = true;
                    JuiceAudio.Play(SfxFiles.Get("Sfx_WaxStamp") ?? JuiceSfx.Stamp(), 0.9f);
                    Haptics.Pulse(Haptics.Pattern.Medium);
                    UIBurst.Burst(srt, new Color(1f, 0.9f, 0.6f), 12, 300f, 0.5f, 14f);
                }
                yield return null;
            }
        }

        private static IEnumerator CompletionSparks(GameObject panel, TMP_Text title)
        {
            float w = 0f;
            while (w < 0.25f) { w += FXRunner.Dt; yield return null; }
            if (panel == null || !panel.activeInHierarchy) yield break;
            var at = title != null ? title.rectTransform : (RectTransform)panel.transform;
            UIBurst.Burst(at, UIBurst.Gold, 26, 700f, 1.1f, 26f);
            if (title != null) TextShimmer.Play(title, 0.1f, 1.0f);
            w = 0f;
            while (w < 0.35f) { w += FXRunner.Dt; yield return null; }
            if (panel != null && panel.activeInHierarchy) UIBurst.Burst(at, new Color(1f, 0.93f, 0.7f), 14, 420f, 0.9f, 18f);
        }

        private static readonly Color Dread = new Color(0.10f, 0.01f, 0.01f, 1f);

        public static void GameOver(GameObject panel)
        {
            if (panel == null || panel.transform.parent == null) return;
            // once per showing
            foreach (Transform sibling in panel.transform.parent)
                if (sibling.name == "FX_GameOverDarkness") return;

            JuiceAudio.Play(JuiceSfx.Thud(), 1f);
            Haptics.Pulse(Haptics.Pattern.Failure);
            EdgeVignette.Flash(new Color(0.8f, 0.05f, 0.05f), 0.7f, 1.2f);

            // the darkness sits just behind the panel, over everything else on its canvas
            var go = new GameObject("FX_GameOverDarkness", typeof(RectTransform));
            go.layer = 5;
            var img = go.AddComponent<Image>();
            img.transform.SetParent(panel.transform.parent, false);
            var rt = img.rectTransform;
            rt.anchorMin = new Vector2(-0.5f, -0.5f);
            rt.anchorMax = new Vector2(1.5f, 1.5f);   // oversized: covers any screen shape
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            img.color = new Color(Dread.r, Dread.g, Dread.b, 0f);
            img.raycastTarget = true;                  // nothing behind can be tapped
            go.transform.SetSiblingIndex(panel.transform.GetSiblingIndex());
            go.AddComponent<FollowPanelVisibility>().panel = panel;

            var group = panel.GetComponent<CanvasGroup>();
            if (group == null) group = panel.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            FXRunner.Run(GameOverRoutine(img, (RectTransform)panel.transform, group));
        }

        private static IEnumerator GameOverRoutine(Image darkness, RectTransform panel, CanvasGroup group)
        {
            Vector3 baseScale = panel.localScale;
            float t = 0f;
            while (t < 1.25f && darkness != null && panel != null)
            {
                t += FXRunner.Dt;
                darkness.color = new Color(Dread.r, Dread.g, Dread.b, 0.9f * UIJuice.EaseOutCubic(Mathf.Clamp01(t / 0.8f)));
                float p = Mathf.Clamp01((t - 0.6f) / 0.5f);   // the panel drops in once the screen has sunk
                group.alpha = p;
                panel.localScale = baseScale * Mathf.Lerp(1.12f, 1f, UIJuice.EaseOutCubic(p));
                yield return null;
            }
            if (panel != null) { panel.localScale = baseScale; group.alpha = 1f; }
        }
    }
}
