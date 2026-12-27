using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Lampara.Achievements;
using Lampara.Glossary;
using static Lampara.Achievements.AchievementUI;

namespace Lampara.Lobby
{
    /// <summary>
    /// The parchment card that lists what changed in an update (Fix_CN): the same window as the notice cards
    /// (ARNoticeCard: kicker, title, gold rule, one plaque button) but taller, with a scrolling text area so a long
    /// list never gets cut off. Built in code on the game's card art. Options > Text Size makes the text larger.
    /// </summary>
    public class PatchNotesCard : MonoBehaviour
    {
        private const float W = 1240f, H = 820f, ButtonH = 104f;

        private AchievementArt art;
        private CanvasGroup group;
        private RectTransform window;
        private AudioSource audioSource;
        private Action chosen, closeAction;
        private float time = -1f;
        private bool closing;

        /// <summary>Fix_GR: how many letter / What's New cards are on screen right now.</summary>
        public static int OpenCount { get; private set; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void ResetOpenCount() { OpenCount = 0; }
        private void OnEnable() { OpenCount++; }
        private void OnDisable() { OpenCount = Mathf.Max(0, OpenCount - 1); }

        public static PatchNotesCard Show(string kicker, string title, string body, string buttonLabel, Action onClose)
        {
            if (AchievementArt.Instance == null) { onClose?.Invoke(); return null; }
            var go = new GameObject("PatchNotesCard", typeof(RectTransform));
            go.layer = 5;
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 880;   // like the other notice cards: over the Lobby, under the connection card
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 1f;
            go.AddComponent<GraphicRaycaster>();
            var card = go.AddComponent<PatchNotesCard>();
            card.Build(kicker, title, body, buttonLabel, onClose);
            card.Open();
            return card;
        }

        private void Build(string kickerText, string titleText, string bodyText, string buttonLabel, Action onClose)
        {
            art = AchievementArt.Instance;
            group = gameObject.AddComponent<CanvasGroup>();
            audioSource = NewAudio(gameObject);

            var dim = NewImage("Dim", transform, null, new Color(0.05f, 0.03f, 0.02f, 0.86f));
            Stretch(dim.rectTransform);
            dim.raycastTarget = true;

            var windowImage = NewImage("Window", transform, null, new Color(0f, 0f, 0f, 0f));
            window = windowImage.rectTransform;
            window.sizeDelta = new Vector2(W, H);
            windowImage.raycastTarget = true;
            Lampara.UI.UiCard.Back(window);   // Fix_DQ: the universal card

            var kicker = NewText("Kicker", window, Lampara.UI.LamparaUI.Title(kickerText), 28f, Lampara.UI.UiCard.SoftInk, light: Lampara.UI.UiCard.LightText);
            TopLeft(kicker.rectTransform, 80f, 56f, W - 160f, 40f);
            kicker.characterSpacing = 6f;
            Fit(kicker, 22f, 28f, wrap: false);

            var title = NewText("Title", window, Lampara.UI.LamparaUI.Title(titleText), 58f, Lampara.UI.UiCard.TitleInk, light: Lampara.UI.UiCard.LightText);
            TopLeft(title.rectTransform, 80f, 96f, W - 160f, 80f);
            Fit(title, 38f, 58f, wrap: false);

            var rule = NewImage("Rule", window, null, art.goldRule);
            TopLeft(rule.rectTransform, W / 2f - 280f, 184f, 560f, 3f);

            // the notes, scrolling when they do not fit
            var view = NewRect("Notes", window);
            TopLeft(view, 100f, 204f, W - 200f, H - 204f - 160f);
            var scroll = view.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Elastic;
            scroll.scrollSensitivity = 40f;
            var viewport = NewRect("Viewport", view);
            Stretch(viewport);
            viewport.gameObject.AddComponent<RectMask2D>().softness = new Vector2Int(0, 20);
            var hit = viewport.gameObject.AddComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0f);
            scroll.viewport = viewport;
            var content = NewRect("Content", viewport);
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.sizeDelta = Vector2.zero;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var vlg = content.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.childControlWidth = vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            vlg.padding = new RectOffset(16, 16, 6, 20);
            scroll.content = content;
            float scale = Mathf.Clamp(Lampara.Settings.GameSettings.TextScale, 1f, 1.3f);
            var body = NewText("Text", content, bodyText, 34f * scale, Lampara.UI.UiCard.Ink, light: Lampara.UI.UiCard.LightText);
            body.alignment = TextAlignmentOptions.TopLeft;
            body.textWrappingMode = TextWrappingModes.Normal;
            body.lineSpacing = 6f;
            body.paragraphSpacing = 10f;

            closeAction = onClose;
            Plaque("Button_Continue", buttonLabel, (W - 460f) / 2f, H - 150f, 460f, onClose);
        }

        private void Plaque(string name, string label, float x, float y, float w, Action action)
        {
            var button = NewRect(name, window);
            TopLeft(button, x, y, w, ButtonH);
            var plaque = NewImage("Plaque", button, art.plaque, Color.white);
            Stretch(plaque.rectTransform);   // the button plate fills the button (Fix_DD; the old plaque art had clear margins)
            plaque.raycastTarget = true;
            var btn = plaque.gameObject.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() => Choose(action));
            plaque.gameObject.AddComponent<GlossaryPressScale>().target = button;
            var text = NewText("Label", button, label, 40f, art.ink, light: false);
            Stretch(text.rectTransform, new Vector4(36f, 2f, 36f, 10f));
            Fit(text, 26f, 40f, wrap: false);
            Lampara.UI.ButtonPlate.Style(plaque, text, primary: true);
        }

        /// <summary>Android back: closes the card as its button does (Fix_EY).</summary>
        public void CloseByBack() => Choose(closeAction);

        private void Open()
        {
            time = 0f;
            Apply(0f);
            group.blocksRaycasts = group.interactable = true;
            var rustle = GlossarySfx.Rustle(0.3f);
            if (rustle != null) audioSource.PlayOneShot(rustle, 0.7f);
        }

        private void Choose(Action action)
        {
            if (closing || time < 0.35f) return;
            chosen = action;
            closing = true;
            group.blocksRaycasts = group.interactable = false;
            Haptics.Pulse(Haptics.Pattern.Light);
            time = 0f;
        }

        private void Update()
        {
            if (time < 0f) return;
            time += Mathf.Min(Time.unscaledDeltaTime, 1f / 30f);
            if (!closing) { Apply(Mathf.Clamp01(time / 0.4f)); return; }

            float p = Mathf.Clamp01(time / 0.25f);
            group.alpha = 1f - p;
            float s = Mathf.Lerp(1f, 0.95f, p);
            window.localScale = new Vector3(s, s, 1f);
            if (p < 1f) return;
            time = -1f;
            var action = chosen;
            Destroy(gameObject);
            action?.Invoke();
        }

        private void Apply(float p)
        {
            group.alpha = Mathf.Clamp01(p * 2f);
            float s = Mathf.LerpUnclamped(0.9f, 1f, EaseOutBack(p));
            window.localScale = new Vector3(s, s, 1f);
        }
    }
}
