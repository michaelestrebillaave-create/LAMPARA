using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Lampara.Achievements;
using Lampara.Glossary;
using static Lampara.Achievements.AchievementUI;

namespace Lampara.Quests
{
    /// <summary>
    /// The objective card shown before the AR step: which artifact, where, and what to do, on the game's parchment
    /// window with a Begin button (the same look as the Options confirm window). Built from code; one per scene.
    /// </summary>
    public class ARBriefingCard : MonoBehaviour
    {
        private static ARBriefingCard current;

        private AchievementArt art;
        private CanvasGroup group;
        private Image dim;
        private RectTransform window;
        private TextMeshProUGUI kicker, title, objective, hint;
        private Action onBegin;
        private float time = -1f;
        private bool closing;
        private AudioSource audioSource;

        /// <summary>Shows the card; <paramref name="begin"/> runs once the player taps Begin and the card has closed.</summary>
        public static void Show(string kickerText, string titleText, string objectiveText, string hintText, Action begin)
        {
            if (AchievementArt.Instance == null) { begin?.Invoke(); return; }   // no art to build it with: go straight on
            if (current == null) Create();
            current.Open(kickerText, titleText, objectiveText, hintText, begin);
        }

        private static void Create()
        {
            var go = new GameObject("ARBriefingCard", typeof(RectTransform));
            go.layer = 5;
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 840;   // over the quest UI, under the screen fade (850)
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 1f;
            go.AddComponent<GraphicRaycaster>();
            current = go.AddComponent<ARBriefingCard>();
            current.Build();
        }

        private void Build()
        {
            art = AchievementArt.Instance;
            group = gameObject.AddComponent<CanvasGroup>();
            audioSource = NewAudio(gameObject);

            dim = NewImage("Dim", transform, null, new Color(0f, 0f, 0f, 0.55f));
            Stretch(dim.rectTransform);
            dim.raycastTarget = true;

            var windowImage = NewImage("Window", transform, null, new Color(0f, 0f, 0f, 0f));
            window = windowImage.rectTransform;
            window.sizeDelta = new Vector2(1080f, 600f);
            window.anchoredPosition = new Vector2(0f, -20f);
            windowImage.raycastTarget = true;
            Lampara.UI.UiCard.Back(window);   // Fix_DQ: the universal card

            kicker = NewText("Kicker", window, "", 30f, Lampara.UI.UiCard.SoftInk, light: Lampara.UI.UiCard.LightText);
            TopLeft(kicker.rectTransform, 80f, 56f, 920f, 44f);
            kicker.characterSpacing = 4f;
            Fit(kicker, 22f, 30f, wrap: false);

            title = NewText("Title", window, "", 58f, Lampara.UI.UiCard.TitleInk, light: Lampara.UI.UiCard.LightText);
            TopLeft(title.rectTransform, 70f, 100f, 940f, 84f);
            Fit(title, 40f, 58f, wrap: false);

            var rule = NewImage("Rule", window, null, art.goldRule);
            TopLeft(rule.rectTransform, 270f, 192f, 540f, 3f);

            objective = NewText("Objective", window, "", 38f, Lampara.UI.UiCard.Ink, light: Lampara.UI.UiCard.LightText);
            TopLeft(objective.rectTransform, 90f, 214f, 900f, 170f);
            Fit(objective, 28f, 38f, wrap: true);

            hint = NewText("Hint", window, "", 30f, Lampara.UI.UiCard.SoftInk, light: Lampara.UI.UiCard.LightText);
            TopLeft(hint.rectTransform, 90f, 392f, 900f, 50f);
            hint.fontStyle = FontStyles.Italic;
            Fit(hint, 24f, 30f, wrap: false);

            var button = NewRect("Button_Begin", window);
            TopLeft(button, 540f - 170f, 466f, 340f, 82f);
            var plaque = NewImage("Plaque", button, art.plaque, Color.white);
            Stretch(plaque.rectTransform);   // the button plate fills the button (Fix_DD; the old plaque art had clear margins)
            plaque.raycastTarget = true;
            Lampara.UI.HitAreaMin.On(plaque, 0f, 105f, 14f, left: false, right: false);   // Fix_ED: a 40 dp tap area
            var btn = plaque.gameObject.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(Begin);
            plaque.gameObject.AddComponent<GlossaryPressScale>().target = button;
            var label = NewText("Label", button, "Begin", 40f, art.ink, light: false);
            Stretch(label.rectTransform, new Vector4(40f, 2f, 40f, 8f));
            Fit(label, 28f, 40f, wrap: false);
            Lampara.UI.ButtonPlate.Style(plaque, label, primary: true);

            gameObject.SetActive(false);
        }

        private void Open(string kickerText, string titleText, string objectiveText, string hintText, Action begin)
        {
            kicker.text = Lampara.UI.LamparaUI.Title(kickerText ?? "");
            title.text = titleText ?? "";
            objective.text = objectiveText ?? "";
            hint.text = hintText ?? "";
            onBegin = begin;
            closing = false;
            time = 0f;
            gameObject.SetActive(true);
            Apply(0f);
            var rustle = GlossarySfx.Rustle(0.3f);
            if (rustle != null) audioSource.PlayOneShot(rustle, 0.7f);
        }

        private void Begin()
        {
            if (closing || time < 0.25f) return;   // the tap that closed the dialogue must not also press Begin
            closing = true;
            time = 0f;
            Haptics.Pulse(Haptics.Pattern.Light);
        }

        private void Update()
        {
            if (time < 0f) return;
            time += Mathf.Min(Time.unscaledDeltaTime, 1f / 30f);
            if (!closing)
            {
                Apply(Mathf.Clamp01(time / 0.32f));
                return;
            }
            float p = Mathf.Clamp01(time / 0.18f);
            group.alpha = 1f - p;
            float s = Mathf.Lerp(1f, 0.96f, p);
            window.localScale = new Vector3(s, s, 1f);
            if (p >= 1f)
            {
                time = -1f;
                gameObject.SetActive(false);
                var action = onBegin;
                onBegin = null;
                action?.Invoke();
            }
        }

        private void Apply(float p)
        {
            group.alpha = Mathf.Clamp01(p * 2f);
            float s = Mathf.LerpUnclamped(0.88f, 1f, EaseOutBack(p));
            window.localScale = new Vector3(s, s, 1f);
        }

        private void OnDestroy()
        {
            if (current == this) current = null;
        }
    }
}
