using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Lampara.Achievements;
using Lampara.Glossary;
using static Lampara.Achievements.AchievementUI;

/// <summary>
/// The parchment card before the prologue: "English", "Español" or "Filipino" (Fix_HB). The pick is saved as the game's voice
/// language (Options > Voice Language, <see cref="Lampara.Settings.GameSettings.VoiceLanguage"/>) and handed
/// back to <see cref="StoryManager"/>, which plays the prologue's voice and subtitles in it.
/// Built in code on the game's card art, like the privacy notice.
/// </summary>
public class PrologueLanguagePicker : MonoBehaviour
{
    private const float W = 1240f, H = 720f, ButtonW = 330f, ButtonH = 118f;   // Fix_HB: three buttons (was 1180 x 660, 420-wide buttons)

    private AchievementArt art;
    private CanvasGroup group;
    private RectTransform window;
    private Image glow;
    private AudioSource audioSource;
    private Action<int> onPicked;
    private float time = -1f;
    private bool closing;
    private int picked = -1;

    /// <summary>Builds the card under <paramref name="parent"/> and opens it. <paramref name="picked"/> gets
    /// 1 for English, 0 for Español or 2 for Filipino (the GameSettings values) once the card has closed.</summary>
    public static PrologueLanguagePicker Show(RectTransform parent, Action<int> picked)
    {
        var root = NewRect("LanguagePicker", parent);
        Stretch(root);
        var picker = root.gameObject.AddComponent<PrologueLanguagePicker>();
        picker.onPicked = picked;
        picker.Build();
        picker.Open();
        return picker;
    }

    private void Build()
    {
        art = AchievementArt.Instance;
        group = gameObject.AddComponent<CanvasGroup>();
        audioSource = NewAudio(gameObject);

        // a warm lamp glow behind the card
        glow = NewSliced("Glow", transform, art.glow, new Color(1f, 0.72f, 0.36f, 0.22f), 0.35f);
        glow.rectTransform.sizeDelta = new Vector2(W + 520f, H + 420f);

        var windowImage = NewImage("Window", transform, null, new Color(0f, 0f, 0f, 0f));
        window = windowImage.rectTransform;
        window.sizeDelta = new Vector2(W, H);
        windowImage.raycastTarget = true;
        Lampara.UI.UiCard.Back(window);   // Fix_DQ: the universal card

        var kicker = NewText("Kicker", window, "Prologue", 28f, Lampara.UI.UiCard.SoftInk, light: Lampara.UI.UiCard.LightText);
        TopLeft(kicker.rectTransform, 80f, 58f, W - 160f, 40f);
        kicker.characterSpacing = 6f;
        Fit(kicker, 22f, 28f, wrap: false);

        var title = NewText("Title", window, "Choose Your Language", 62f, Lampara.UI.UiCard.TitleInk, light: Lampara.UI.UiCard.LightText);
        TopLeft(title.rectTransform, 80f, 98f, W - 160f, 84f);
        Fit(title, 40f, 62f, wrap: false);

        var rule = NewImage("Rule", window, null, art.goldRule);
        TopLeft(rule.rectTransform, W / 2f - 280f, 190f, 560f, 3f);

        var body = NewText("Text", window, "The story of Simoun begins here.\nPick the language of the narration and subtitles.", 34f, Lampara.UI.UiCard.Ink, light: Lampara.UI.UiCard.LightText);
        TopLeft(body.rectTransform, 110f, 218f, W - 220f, 110f);
        body.lineSpacing = 8f;
        Fit(body, 24f, 34f, wrap: true);

        float gap = 44f, left = (W - ButtonW * 3f - gap * 2f) / 2f, top = 366f;
        LanguageButton("Button_English", "English", "English voice", left, top, 1);
        LanguageButton("Button_Spanish", "Español", "Voz en español", left + ButtonW + gap, top, 0);
        LanguageButton("Button_Filipino", "Filipino", "Boses sa Filipino", left + (ButtonW + gap) * 2f, top, 2);

        var note = NewText("Note", window, "You can change the voice language later in Options.", 32f, Lampara.UI.UiCard.SoftInk, light: Lampara.UI.UiCard.LightText);
        TopLeft(note.rectTransform, 80f, H - 96f, W - 160f, 40f);
        note.fontStyle = FontStyles.Italic;
        Fit(note, 27f, 30f, wrap: false);   // Fix_ED: was 20-26 (9.9 sp on a phone)
    }

    private void LanguageButton(string name, string label, string caption, float x, float y, int language)
    {
        var button = NewRect(name, window);
        TopLeft(button, x, y, ButtonW, ButtonH);
        var plaque = NewImage("Plaque", button, art.plaque, Color.white);
        Stretch(plaque.rectTransform);   // the button plate fills the button (Fix_DD; the old plaque art had clear margins)
        plaque.raycastTarget = true;
        var btn = plaque.gameObject.AddComponent<Button>();
        btn.transition = Selectable.Transition.None;
        btn.onClick.AddListener(() => Pick(language));
        plaque.gameObject.AddComponent<GlossaryPressScale>().target = button;
        var text = NewText("Label", button, label, 50f, art.ink, light: false);
        Stretch(text.rectTransform, new Vector4(36f, 2f, 36f, 10f));
        Fit(text, 30f, 50f, wrap: false);
        Lampara.UI.ButtonPlate.Style(plaque, text, primary: false);   // two equal choices

        var sub = NewText("Caption", window, caption, 30f, Lampara.UI.UiCard.SoftInk, light: Lampara.UI.UiCard.LightText);
        TopLeft(sub.rectTransform, x - 16f, y + ButtonH + 14f, ButtonW + 32f, 48f);   // Fix_ED: 48 high (a 27-unit line needs about 35; it was cut in a box of 36); Fix_HB: narrower for three
        Fit(sub, 27f, 30f, wrap: false);   // Fix_ED: was 18-26
    }

    private void Open()
    {
        time = 0f;
        Apply(0f);
        group.blocksRaycasts = group.interactable = true;
        var rustle = GlossarySfx.Rustle(0.3f);
        if (rustle != null) audioSource.PlayOneShot(rustle, 0.7f);
    }

    private void Pick(int language)
    {
        if (closing || time < 0.35f) return;
        picked = language;
        Lampara.Settings.GameSettings.VoiceLanguage = language;
        PlayerPrefs.Save();
        Haptics.Pulse(Haptics.Pattern.Light);
        closing = true;
        group.blocksRaycasts = group.interactable = false;
        time = 0f;
    }

    private void Update()
    {
        if (time < 0f) return;
        time += Mathf.Min(Time.unscaledDeltaTime, 1f / 30f);
        if (!closing) { Apply(Mathf.Clamp01(time / 0.45f)); return; }

        float p = Mathf.Clamp01(time / 0.3f);
        group.alpha = 1f - p;
        float s = Mathf.Lerp(1f, 0.95f, p);
        window.localScale = new Vector3(s, s, 1f);
        if (p < 1f) return;
        time = -1f;
        var done = onPicked;
        Destroy(gameObject);
        done?.Invoke(picked);
    }

    private void Apply(float p)
    {
        group.alpha = Mathf.Clamp01(p * 2f);
        float s = Mathf.LerpUnclamped(0.9f, 1f, EaseOutBack(p));
        window.localScale = new Vector3(s, s, 1f);
        glow.color = new Color(1f, 0.72f, 0.36f, 0.22f * EaseOut(p));
    }
}
