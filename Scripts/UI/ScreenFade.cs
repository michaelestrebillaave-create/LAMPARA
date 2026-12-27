using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Lampara.Achievements;

namespace Lampara.UI
{
    /// <summary>
    /// A short fade to black, with an optional place name, for when the story moves to another room or place
    /// (the upper deck to the lower deck, the street to the mansion). Callers say what to do while the screen is
    /// black (cut the camera) and can wait on <see cref="IsBusy"/>.
    ///
    /// The caption is "Where · Which part", e.g. "The Steamer Tabo · Lower Deck": the first part is drawn small
    /// above, the second large. A caption with no "·" is drawn large.
    ///
    /// Fades run one after another on this object's own coroutine with unscaled time, so a caller that stops
    /// never leaves the screen black, and a scene load clears whatever is left.
    /// </summary>
    public class ScreenFade : MonoBehaviour
    {
        public const float OutTime = 0.25f, HoldTime = 0.15f, InTime = 0.35f;
        private const float CaptionIn = 0.3f, CaptionHold = 1.3f, CaptionOut = 0.25f;

        private static ScreenFade instance;

        /// <summary>True while a fade is running or waiting to run.</summary>
        public static bool IsBusy => instance != null && (instance.running || instance.queue.Count > 0);

        /// <summary>Fix_FY: how much of the screen the black cover hides (0 clear .. 1 black); a place name on it counts as covered.</summary>
        public static float Cover => instance == null ? 0f : instance.captionGroup.alpha > 0.01f ? 1f : instance.group.alpha;

        private struct Request
        {
            public string place;
            public Action atBlack, done;
            public Color color;
        }

        private readonly Queue<Request> queue = new Queue<Request>();
        private bool running;
        private CanvasGroup group;
        private Image cover;
        private CanvasGroup captionGroup;
        private TextMeshProUGUI kicker, title;
        private RectTransform placePlate;   // Fix_DW: the brass-edged plaque behind the place name

        /// <summary>
        /// Fades to black, runs <paramref name="atBlack"/>, shows the place name if there is one, fades back in and
        /// runs <paramref name="done"/>. Requests made while one is running wait their turn.
        /// </summary>
        public static void Play(string place, Action atBlack = null, Action done = null, Color? color = null)
        {
            Ensure();
            instance.queue.Enqueue(new Request { place = place, atBlack = atBlack, done = done, color = color ?? Color.black });
            if (!instance.running) instance.StartCoroutine(instance.RunQueue());
        }

        // ── Fix_FH: hold the screen black until the next fade takes over ──
        private Coroutine holdRoutine;

        /// <summary>Fades to plain black over <paramref name="fadeSeconds"/> and stays black until the next
        /// <see cref="Play"/> starts (which then begins already black, so nothing shows in between). If no fade comes
        /// within <paramref name="maxSeconds"/>, the screen fades back in by itself.</summary>
        public static void HoldBlack(float fadeSeconds, float maxSeconds = 4f)
        {
            Ensure();
            if (instance.holdRoutine != null) instance.StopCoroutine(instance.holdRoutine);
            instance.holdRoutine = instance.StartCoroutine(instance.Hold(fadeSeconds, maxSeconds));
        }

        private IEnumerator Hold(float fadeSeconds, float maxSeconds)
        {
            if (!running)
            {
                cover.color = Color.black;
                SetCaption(null);
                group.blocksRaycasts = true;
                float from = group.alpha, t = 0f;
                if (fadeSeconds < 0f) { holdDriven = true; from = 0f; }   // the caller drives the alpha (SetHoldAlpha)
                while (!holdDriven && t < fadeSeconds && !running)
                {
                    t += Mathf.Min(Time.unscaledDeltaTime, 1f / 30f);
                    group.alpha = Mathf.Lerp(from, 1f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / Mathf.Max(0.01f, fadeSeconds))));
                    yield return null;
                }
                if (!running && !holdDriven) group.alpha = 1f;
            }
            float waited = 0f;
            while (waited < maxSeconds && !running && queue.Count == 0) { waited += Time.unscaledDeltaTime; yield return null; }
            if (!running && queue.Count == 0)   // nothing came: back to the scene
            {
                yield return Animate(a => { if (!running) group.alpha = a; }, group.alpha, 0f, InTime);
                if (!running) group.blocksRaycasts = false;
            }
            holdRoutine = null; holdDriven = false;
        }

        // Fix_FH: while a HoldBlack(-1) is waiting, the caller sets the black's alpha itself (in step with its own fade).
        public static void SetHoldAlpha(float a)
        {
            if (instance == null || instance.holdRoutine == null || instance.running) return;
            instance.group.alpha = Mathf.Clamp01(a);
        }
        private bool holdDriven;

        private static void Ensure()
        {
            if (instance != null) return;
            var go = new GameObject("ScreenFade", typeof(RectTransform));
            go.layer = 5;
            DontDestroyOnLoad(go);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 850;   // over the quest UI and the AR briefing (840), under Options (860) and achievements (900)
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 1f;
            go.AddComponent<GraphicRaycaster>();
            instance = go.AddComponent<ScreenFade>();
            instance.Build();
            SceneManager.sceneLoaded += instance.OnSceneLoaded;
        }

        private void Build()
        {
            group = gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.blocksRaycasts = false;

            var coverGo = new GameObject("Cover", typeof(RectTransform));
            coverGo.transform.SetParent(transform, false);
            var coverRect = (RectTransform)coverGo.transform;
            coverRect.anchorMin = Vector2.zero;
            coverRect.anchorMax = Vector2.one;
            coverRect.offsetMin = coverRect.offsetMax = Vector2.zero;
            cover = coverGo.AddComponent<Image>();
            cover.color = Color.black;
            cover.raycastTarget = true;   // no taps get through while the screen is black

            var captionGo = new GameObject("Caption", typeof(RectTransform));
            captionGo.transform.SetParent(transform, false);
            var captionRect = (RectTransform)captionGo.transform;
            captionRect.anchorMin = captionRect.anchorMax = new Vector2(0.5f, 0.5f);
            captionRect.sizeDelta = new Vector2(1500f, 260f);
            captionGroup = captionGo.AddComponent<CanvasGroup>();
            captionGroup.alpha = 0f;

            var art = AchievementArt.Instance;
            var gold = new Color(0.95f, 0.84f, 0.55f);
            if (art != null && art.hudPlacePlaque != null)
            {
                var plate = AchievementUI.NewSliced("Plaque", captionRect, art.hudPlacePlaque, Color.white, 2f);
                placePlate = plate.rectTransform;
                placePlate.sizeDelta = new Vector2(820f, 200f);
            }
            kicker = NewText(captionRect, "Kicker", 34f, new Color(gold.r, gold.g, gold.b, 0.75f), new Vector2(0f, 62f), art);
            kicker.characterSpacing = 6f;
            title = NewText(captionRect, "Title", 64f, gold, new Vector2(0f, -8f), art);
            if (placePlate == null)
            {
                NewRule(captionRect, new Vector2(0f, 26f), gold);
                NewRule(captionRect, new Vector2(0f, -62f), gold);
            }
        }

        private static TextMeshProUGUI NewText(RectTransform parent, string name, float size, Color color, Vector2 pos, AchievementArt art)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(1500f, size * 1.4f);
            rect.anchoredPosition = pos;
            var text = go.AddComponent<TextMeshProUGUI>();
            if (art != null && art.font != null) text.font = art.font;
            if (art != null && art.lightMaterial != null) text.fontSharedMaterial = art.lightMaterial;
            text.fontSize = size;
            text.color = color;
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Ellipsis;
            text.raycastTarget = false;
            return text;
        }

        private static void NewRule(RectTransform parent, Vector2 pos, Color color)
        {
            var go = new GameObject("Rule", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(420f, 2f);
            rect.anchoredPosition = pos;
            var image = go.AddComponent<Image>();
            image.color = new Color(color.r, color.g, color.b, 0.55f);
            image.raycastTarget = false;
        }

        private IEnumerator RunQueue()
        {
            running = true;
            while (queue.Count > 0)
            {
                var request = queue.Dequeue();
                cover.color = request.color;
                SetCaption(request.place);
                group.blocksRaycasts = true;

                yield return Animate(a => group.alpha = a, group.alpha, 1f, OutTime);
                Invoke(request.atBlack);

                if (!string.IsNullOrEmpty(request.place))
                {
                    yield return Animate(a => captionGroup.alpha = a, 0f, 1f, CaptionIn);
                    yield return Wait(CaptionHold);
                    yield return Animate(a => captionGroup.alpha = a, 1f, 0f, CaptionOut);
                }
                else
                {
                    yield return Wait(HoldTime);
                }

                // Another fade waiting right behind this one: stay black rather than flicker in and out.
                if (queue.Count == 0)
                {
                    yield return Animate(a => group.alpha = a, 1f, 0f, InTime);
                    group.blocksRaycasts = false;
                }
                Invoke(request.done);
            }
            running = false;
        }

        private void SetCaption(string place)
        {
            captionGroup.alpha = 0f;
            if (string.IsNullOrEmpty(place)) { kicker.text = title.text = ""; return; }
            int dot = place.IndexOf('·');
            if (dot > 0)
            {
                kicker.text = place.Substring(0, dot).Trim();
                title.text = place.Substring(dot + 1).Trim();
            }
            else
            {
                kicker.text = "";
                title.text = place.Trim();
            }
            if (placePlate != null)
            {
                title.ForceMeshUpdate(); kicker.ForceMeshUpdate();
                float w = Mathf.Clamp(Mathf.Max(title.preferredWidth, kicker.preferredWidth) + 260f, 600f, 1450f);
                placePlate.sizeDelta = new Vector2(w, kicker.text.Length > 0 ? 200f : 150f);
            }
        }

        private static void Invoke(Action action)
        {
            if (action == null) return;
            try { action(); }
            catch (Exception e) { Debug.LogException(e); }
        }

        private static IEnumerator Animate(Action<float> set, float from, float to, float duration)
        {
            float t = 0f;
            while (t < duration)
            {
                t += Mathf.Min(Time.unscaledDeltaTime, 1f / 30f);   // a slow first frame must not skip the fade
                set(Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / duration))));
                yield return null;
            }
            set(to);
        }

        private static IEnumerator Wait(float seconds)
        {
            float t = 0f;
            while (t < seconds)
            {
                t += Mathf.Min(Time.unscaledDeltaTime, 1f / 30f);
                yield return null;
            }
        }

        /// <summary>A new scene starts clear: nothing left black from the one before.</summary>
        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode != LoadSceneMode.Single) return;
            StopAllCoroutines();
            queue.Clear();
            running = false;
            group.alpha = 0f;
            group.blocksRaycasts = false;
            captionGroup.alpha = 0f;
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            if (instance == this) instance = null;
        }
    }
}
