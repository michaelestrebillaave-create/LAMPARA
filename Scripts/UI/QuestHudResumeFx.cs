using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Lampara.FX;

namespace Lampara.UI
{
    /// <summary>
    /// Fix_EM: the animation of the Resume button in the quests' pause menu. The Resume button presses in, swells and flares gold with a few
    /// sparks, the other three buttons sink and fade away, then the menu dims out and the game goes on (the answers come back one by one, see
    /// <see cref="QuestHudPauseVeil"/>). Runs on unscaled time (the game is paused). Added to the pause panel by <see cref="QuestHudSkin"/>;
    /// <see cref="Begin"/> returns false when it cannot play, and the caller then resumes at once as before.
    /// </summary>
    public class QuestHudResumeFx : MonoBehaviour
    {
        private const float Length = 0.5f;
        private static readonly string[] Names = { "Resume", "Save", "Setting", "Quit", "Options" };

        /// <summary>Where the buttons are, when not directly under this object (the Tutorial's menu keeps them in a Row).</summary>
        public Transform buttonsRoot;

        private class Part { public RectTransform rt; public CanvasGroup group; public Vector2 pos; public Vector3 scale; }
        private readonly List<Part> parts = new List<Part>();
        private RectTransform flare, ring;
        private Image flareImage, ringImage;
        private CanvasGroup panelGroup;
        private float panelAlpha = 1f;
        private float time;
        private bool running, burst;
        private Action done;

        public bool IsRunning => running;

        /// <summary>Starts the effect; <paramref name="onFinished"/> runs when it ends. False = not possible, nothing started.</summary>
        public bool Begin(Action onFinished)
        {
            if (running) return true;   // a second tap while it plays does nothing
            if (!isActiveAndEnabled) return false;
            Gather();
            if (parts.Count == 0 || parts[0].rt.name != "Resume") { Restore(); return false; }
            done = onFinished;
            running = true;
            burst = false;
            time = 0f;
            panelGroup = GetComponent<CanvasGroup>();
            if (panelGroup == null) panelGroup = gameObject.AddComponent<CanvasGroup>();
            panelAlpha = panelGroup.alpha;
            panelGroup.interactable = false;
            // Fix_EO (Mico): no glow, no sparks and no sound on Resume; the button only presses in and the others sink away
            return true;
        }

        private void Gather()
        {
            Restore();
            foreach (var n in Names)
            {
                var rt = (buttonsRoot != null ? buttonsRoot : transform).Find(n) as RectTransform;
                if (rt == null) continue;
                var g = rt.GetComponent<CanvasGroup>();
                if (g == null) g = rt.gameObject.AddComponent<CanvasGroup>();
                parts.Add(new Part { rt = rt, group = g, pos = rt.anchoredPosition, scale = rt.localScale });
            }
        }

        private void BuildFlare(RectTransform resume)
        {
            flare = NewGlow("ResumeFlare", resume, new Color(1f, 0.78f, 0.34f, 0f), 430f);
            ring = NewGlow("ResumeRing", resume, new Color(1f, 0.9f, 0.6f, 0f), 340f);
            flareImage = flare.GetComponent<Image>();
            ringImage = ring.GetComponent<Image>();
        }

        private RectTransform NewGlow(string name, RectTransform near, Color color, float size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.layer = gameObject.layer;
            var rt = (RectTransform)go.transform;
            rt.SetParent(near.parent, false);
            rt.SetSiblingIndex(near.GetSiblingIndex());   // behind the round button, over the dim
            rt.anchorMin = near.anchorMin; rt.anchorMax = near.anchorMax; rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = near.anchoredPosition;
            rt.sizeDelta = new Vector2(size, size);
            var img = go.GetComponent<Image>();
            img.sprite = FXSprites.SoftDot; img.color = color; img.raycastTarget = false;
            return rt;
        }

        private void Update()
        {
            if (!running) return;
            time += FXRunner.Dt;
            float t = time;

            // Resume: presses in (0 - 0.1 s), then swells and lets go of its light
            var r = parts[0];
            float press = Mathf.Clamp01(t / 0.1f);
            float swell = Ease(Mathf.Clamp01((t - 0.1f) / 0.24f));
            float s = t < 0.1f ? Mathf.Lerp(1f, 0.9f, press) : Mathf.Lerp(0.9f, 1.16f, swell);
            r.rt.localScale = r.scale * s;
            r.group.alpha = 1f - Ease(Mathf.Clamp01((t - 0.3f) / 0.2f));

            if (flareImage != null)
            {
                float f = Mathf.Clamp01((t - 0.08f) / 0.4f);
                flare.localScale = Vector3.one * Mathf.Lerp(0.5f, 2.3f, Ease(f));
                flareImage.color = new Color(1f, 0.78f, 0.34f, 0.7f * Mathf.Sin(Mathf.Clamp01(f) * Mathf.PI) * (1f - f * 0.3f));
                float g = Mathf.Clamp01((t - 0.1f) / 0.38f);
                ring.localScale = Vector3.one * Mathf.Lerp(0.7f, 3.4f, Ease(g));
                ringImage.color = new Color(1f, 0.92f, 0.65f, 0.42f * (1f - g));
            }

            // the other three sink and fade, one after another
            for (int i = 1; i < parts.Count; i++)
            {
                var p = parts[i];
                float k = Ease(Mathf.Clamp01((t - 0.03f - (i - 1) * 0.035f) / 0.24f));
                p.rt.anchoredPosition = p.pos + new Vector2(0f, -34f * k);
                p.rt.localScale = p.scale * Mathf.Lerp(1f, 0.86f, k);
                p.group.alpha = 1f - k;
            }

            // the menu's dim lets go at the end
            panelGroup.alpha = panelAlpha * (1f - Ease(Mathf.Clamp01((t - 0.26f) / (Length - 0.26f))));

            if (t >= Length) Finish();
        }

        private void Finish()
        {
            running = false;
            var finished = done;
            done = null;
            Restore();   // the panel is switched off by the resume; a later pause shows the menu at rest
            if (panelGroup != null) { panelGroup.alpha = panelAlpha; panelGroup.interactable = true; }
            finished?.Invoke();
        }

        private void Restore()
        {
            foreach (var p in parts)
            {
                if (p.rt == null) continue;
                p.rt.anchoredPosition = p.pos;
                p.rt.localScale = p.scale;
                if (p.group != null) p.group.alpha = 1f;
            }
            parts.Clear();
            if (flare != null) Destroy(flare.gameObject);
            if (ring != null) Destroy(ring.gameObject);
            flare = ring = null; flareImage = ringImage = null;
        }

        private void OnDisable()
        {
            // switched off mid-effect (a scene change, the Quit button): leave everything at rest
            if (running) { running = false; done = null; }
            Restore();
            if (panelGroup != null) { panelGroup.alpha = panelAlpha; panelGroup.interactable = true; }
        }

        private static float Ease(float x) { float y = 1f - x; return 1f - y * y * y; }
    }
}
