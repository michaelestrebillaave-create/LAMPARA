using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Lampara.Achievements;
using Lampara.Settings;
using static Lampara.Achievements.AchievementUI;

namespace Lampara.UI
{
    /// <summary>
    /// A small "Voice  Español | English" switch on the Tutorial's dialogue screen (Fix_CO), under the suspicion meter.
    /// It changes the same setting as Options > Voice Language (the whole game follows it), and the Tutorial reads that
    /// setting when each line plays, so the next line is spoken in the language picked, whenever it is picked. The line
    /// being spoken carries on in its own language. The on-screen text stays English in both languages, as everywhere.
    /// Shown only while a dialogue is on screen (the supplied test says so); the pause card, the coach tips and the notice
    /// cards draw over it. Built in code like the other runtime UI, on the game's pill and parchment art.
    /// </summary>
    public class TutorialVoiceSwitch : MonoBehaviour
    {
        private const float W = 590f, H = 84f;   // Fix_HB: three languages (was 440 for two)

        private static TutorialVoiceSwitch instance;

        private Func<bool> visible;
        private CanvasGroup group;
        private AchievementArt art;
        private readonly Segment[] segments = new Segment[3];   // 0 = Español, 1 = English, 2 = Filipino (the GameSettings values)
        private int shownLanguage = -1;

        private class Segment
        {
            public Image fill;
            public GameObject inkLabel, lightLabel;
        }

        /// <summary>Builds the switch once for this scene. <paramref name="isVisible"/> says when a dialogue is on screen.</summary>
        public static TutorialVoiceSwitch Create(Func<bool> isVisible)
        {
            if (instance != null) { instance.visible = isVisible; return instance; }
            if (AchievementArt.Instance == null) return null;
            var go = new GameObject("TutorialVoiceSwitch", typeof(RectTransform));
            go.layer = 5;
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 45;   // over the HUD and the pause plaque (40); under the dialogue cards, coach (900) and notice cards (880)
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 1f;
            go.AddComponent<GraphicRaycaster>();
            instance = go.AddComponent<TutorialVoiceSwitch>();
            instance.visible = isVisible;
            instance.Build();
            return instance;
        }

        private void Build()
        {
            art = AchievementArt.Instance;
            group = gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.blocksRaycasts = group.interactable = false;

            var root = NewRect("Chip", transform);
            root.anchorMin = root.anchorMax = new Vector2(1f, 1f);
            root.pivot = new Vector2(1f, 0.5f);
            root.sizeDelta = new Vector2(W, H);
            root.anchoredPosition = new Vector2(-Lampara.Glossary.GlossaryHudButton.CornerGap, -250f);   // Fix_FI: right edge on the corner line (74 in, like the meter's tip), below the meter

            var pill = NewSliced("Pill", root, art.pill, Color.white, 1.2f);
            Stretch(pill.rectTransform);
            pill.raycastTarget = true;   // taps on the pill itself do not reach the scene behind

            var caption = NewText("Caption", root, "Voice", 28f, new Color(art.gold.r, art.gold.g, art.gold.b, 0.85f), light: true);
            TopLeft(caption.rectTransform, 22f, 0f, 112f, H);
            Fit(caption, 20f, 28f, wrap: false);

            segments[0] = BuildSegment(root, "Español", 134f, 0);
            segments[1] = BuildSegment(root, "English", 284f, 1);
            segments[2] = BuildSegment(root, "Filipino", 434f, 2);
            Refresh(force: true);
        }

        private Segment BuildSegment(RectTransform root, string label, float x, int language)
        {
            const float SegW = 146f;
            var seg = NewRect("Seg_" + label, root);
            TopLeft(seg, x, 0f, SegW, H);   // the whole height is the tap area (32 dp on a phone)
            var hit = seg.gameObject.AddComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0f);
            hit.raycastTarget = true;
            HitAreaMin.On(hit, 0f, 105f, 14f, left: false, right: false);   // Fix_ED: 40 dp tall (it was 32)
            var button = seg.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.targetGraphic = hit;
            button.onClick.AddListener(() => Pick(language));

            var s = new Segment();
            s.fill = NewSliced("Fill", seg, art.cardFill, new Color(1f, 0.98f, 0.92f, 0.98f), 1.6f);
            Stretch(s.fill.rectTransform, new Vector4(2f, 12f, 2f, 12f));
            s.fill.raycastTarget = false;
            // one label in dark ink for the picked (parchment) segment, one in light gold for the other (dark pill)
            var ink = NewText("LabelInk", seg, label, 32f, art.ink, light: false);
            Stretch(ink.rectTransform, new Vector4(6f, 4f, 6f, 8f));
            Fit(ink, 22f, 32f, wrap: false);
            var light = NewText("LabelLight", seg, label, 32f, art.parchmentText, light: true);
            Stretch(light.rectTransform, new Vector4(6f, 4f, 6f, 8f));
            Fit(light, 22f, 32f, wrap: false);
            s.inkLabel = ink.gameObject;
            s.lightLabel = light.gameObject;
            return s;
        }

        /// <summary>Picks the voice language (0 Español, 1 English, 2 Filipino): the setting the whole game uses.</summary>
        public void Pick(int language)
        {
            if (language == GameSettings.VoiceLanguage) return;
            GameSettings.VoiceLanguage = language;
            Haptics.Pulse(Haptics.Pattern.Light);
            var click = Lampara.FX.JuiceSfx.Click();
            if (click != null) Lampara.FX.JuiceAudio.Play(click, 0.6f);
            Refresh(force: false);
        }

        private void Refresh(bool force)
        {
            int language = GameSettings.VoiceLanguage;
            if (!force && language == shownLanguage) return;
            shownLanguage = language;
            for (int i = 0; i < segments.Length; i++)
            {
                bool picked = i == language;
                segments[i].fill.enabled = picked;
                segments[i].inkLabel.SetActive(picked);
                segments[i].lightLabel.SetActive(!picked);
            }
        }

        private void Update()
        {
            Refresh(force: false);   // also follows a change made in Options
            bool show = visible != null && visible();
            float target = show ? 1f : 0f;
            group.alpha = Mathf.MoveTowards(group.alpha, target, Time.unscaledDeltaTime * 5f);
            group.blocksRaycasts = group.interactable = show && group.alpha > 0.5f;
        }

        private void OnDestroy()
        {
            if (instance == this) instance = null;
        }
    }
}
