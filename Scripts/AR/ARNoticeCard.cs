using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Lampara.Achievements;
using Lampara.Glossary;
using static Lampara.Achievements.AchievementUI;

/// <summary>
/// The parchment card the AR scene shows when AR cannot start (no AR on the phone, AR support not installed,
/// camera denied): a title, a short explanation and one or two plaque buttons. Built in code on the game's
/// card art, like the privacy notice. The card closes itself before running the chosen action.
/// </summary>
public class ARNoticeCard : MonoBehaviour
{
    private const float W = 1180f, H = 600f, ButtonH = 112f;   // Fix_ED: was 104 (a button was 39 dp tall)

    private AchievementArt art;
    private CanvasGroup group;
    private RectTransform window;
    private AudioSource audioSource;
    private Action chosen;
    private float time = -1f;
    private bool closing;

    /// <summary>Fix_GR: how many notice cards are on screen right now (the Lobby's demo purse hides while any is).</summary>
    public static int OpenCount { get; private set; }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void ResetOpenCount() { OpenCount = 0; }
    private void OnEnable() { OpenCount++; }
    private void OnDisable() { OpenCount = Mathf.Max(0, OpenCount - 1); }

    /// <summary>Shows the card. <paramref name="secondaryLabel"/> may be null for a single button.</summary>
    public static ARNoticeCard Show(string kicker, string title, string body,
                                    string primaryLabel, Action primary, string secondaryLabel = null, Action secondary = null)
    {
        if (AchievementArt.Instance == null) { primary?.Invoke(); return null; }   // no art: just carry on
        return Create(kicker, title, body, primaryLabel, primary, secondaryLabel, secondary, busy: false);
    }

    /// <summary>Fix_GT: a card with three buttons in a row (left, middle, right); the right one is the main (gold) plate.</summary>
    public static ARNoticeCard ShowThree(string kicker, string title, string body,
                                         string leftLabel, Action left, string middleLabel, Action middle, string rightLabel, Action right)
    {
        if (AchievementArt.Instance == null) { right?.Invoke(); return null; }
        pendingThird = new ThirdButton { leftLabel = leftLabel, left = left, middleLabel = middleLabel, middle = middle };
        try { return Create(kicker, title, body, rightLabel, right, null, null, busy: false); }
        finally { pendingThird = null; }
    }

    private class ThirdButton { public string leftLabel, middleLabel; public Action left, middle; }
    private static ThirdButton pendingThird;

    /// <summary>
    /// Fix_EB: a card with no buttons for work in progress (the "Verifying Account…" card while a sign-up is sent): three brass diamonds
    /// pulse under the words. It stays until <see cref="Dismiss"/> is called. Returns null without the card art (the caller keeps its old panel).
    /// </summary>
    public static ARNoticeCard ShowBusy(string kicker, string title, string body)
    {
        if (AchievementArt.Instance == null) return null;
        return Create(kicker, title, body, null, null, null, null, busy: true);
    }

    private static ARNoticeCard Create(string kicker, string title, string body,
                                       string primaryLabel, Action primary, string secondaryLabel, Action secondary, bool busy)
    {
        var go = new GameObject("ARNoticeCard", typeof(RectTransform));
        go.layer = 5;
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 880;   // over the AR and inspection UI, under the connection card
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 1f;
        go.AddComponent<GraphicRaycaster>();
        var card = go.AddComponent<ARNoticeCard>();
        card.Build(kicker, title, body, primaryLabel, primary, secondaryLabel, secondary, busy);
        card.Open();
        return card;
    }

    /// <summary>
    /// Adds a text field under the card's message (Fix_CA: the Forgot Password card). It is a copy of a field already
    /// on screen, so it has the game's look; only its text area is kept. The message above it is fitted into one or two lines.
    /// </summary>
    public TMP_InputField AddField(TMP_InputField template, string placeholder, string value)
    {
        if (template == null || window == null) return null;
        var body = window.Find("Text") as RectTransform;
        if (body != null) body.sizeDelta = new Vector2(body.sizeDelta.x, 64f);   // shrinks to fit above the field
        var go = Instantiate(template.gameObject, window, false);
        go.name = "Field";
        go.SetActive(true);
        foreach (Transform child in go.transform) if (child.name != "Text Area") child.gameObject.SetActive(false);
        var cg = go.GetComponent<CanvasGroup>();
        if (cg != null) { cg.alpha = 1f; cg.interactable = cg.blocksRaycasts = true; }
        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.localScale = Vector3.one;
        rt.anchoredPosition = new Vector2(0f, -340f);
        rt.sizeDelta = new Vector2(680f, 78f);
        var field = go.GetComponent<TMP_InputField>();
        field.contentType = TMP_InputField.ContentType.EmailAddress;
        field.characterLimit = 120;
        field.text = value ?? "";
        if (field.placeholder is TMP_Text ph) ph.text = placeholder;
        field.ForceLabelUpdate();
        return field;
    }

    /// <summary>
    /// Fix_GH: a crest on the card's top edge in place of its small gold diamond (the guest card's lantern). <paramref name="edgeY"/> is the
    /// height in the picture (0 = bottom, 1 = top) that sits on the card's edge. It is a child of the card, so it opens and closes with it.
    /// </summary>
    public void SetCrest(Sprite crest, float width, float edgeY)
    {
        if (crest == null || window == null) return;
        foreach (Transform child in window)
            if (child.name == "CardDiamond" && ((RectTransform)child).anchorMin.y > 0.5f) child.gameObject.SetActive(false);
        var img = NewImage("Crest", window, crest, Color.white);
        img.preserveAspect = true;
        img.raycastTarget = false;
        var rt = img.rectTransform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
        rt.pivot = new Vector2(0.5f, edgeY);
        rt.sizeDelta = new Vector2(width, width * crest.rect.height / crest.rect.width);
        rt.anchoredPosition = Vector2.zero;   // rises above the top edge, its faded base over the frame, clear of the kicker below
    }

    private void Build(string kickerText, string titleText, string bodyText,
                       string primaryLabel, Action primary, string secondaryLabel, Action secondary, bool busy)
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

        var kicker = NewText("Kicker", window, Lampara.UI.LamparaUI.Title(kickerText), 30f, Lampara.UI.UiCard.SoftInk, light: Lampara.UI.UiCard.LightText);
        TopLeft(kicker.rectTransform, 80f, 56f, W - 160f, 40f);
        kicker.characterSpacing = 6f;
        Fit(kicker, 27f, 30f, wrap: false);   // Fix_ED: min 27 (was 22): the heading is about 10-11 sp

        var title = NewText("Title", window, Lampara.UI.LamparaUI.Title(titleText), 58f, Lampara.UI.UiCard.TitleInk, light: Lampara.UI.UiCard.LightText);
        TopLeft(title.rectTransform, 80f, 96f, W - 160f, 80f);
        Fit(title, 38f, 58f, wrap: false);

        var rule = NewImage("Rule", window, null, art.goldRule);
        TopLeft(rule.rectTransform, W / 2f - 280f, 184f, 560f, 3f);

        var body = NewText("Text", window, bodyText, 34f, Lampara.UI.UiCard.Ink, light: Lampara.UI.UiCard.LightText);
        TopLeft(body.rectTransform, 110f, 210f, W - 220f, 200f);
        body.lineSpacing = 8f;
        Fit(body, 24f, 34f, wrap: true);

        float top = H - 150f;
        if (busy) { BuildBusyDots(top); return; }
        if (pendingThird != null)
        {
            float bw3 = 330f, gap3 = 30f, left3 = (W - bw3 * 3f - gap3 * 2f) / 2f;
            Plaque("Button_Secondary", pendingThird.leftLabel, left3, top, bw3, pendingThird.left);
            Plaque("Button_Secondary", pendingThird.middleLabel, left3 + bw3 + gap3, top, bw3, pendingThird.middle);
            Plaque("Button_Primary", primaryLabel, left3 + (bw3 + gap3) * 2f, top, bw3, primary);
            return;
        }
        if (string.IsNullOrEmpty(secondaryLabel))
        {
            Plaque("Button_Primary", primaryLabel, (W - 460f) / 2f, top, 460f, primary);
        }
        else
        {
            float bw = 440f, gap = 50f, left = (W - bw * 2f - gap) / 2f;
            Plaque("Button_Primary", primaryLabel, left, top, bw, primary);
            Plaque("Button_Secondary", secondaryLabel, left + bw + gap, top, bw, secondary);
        }
    }

    // Fix_EB: three brass diamonds (the AR clue marker) that light up one after the other where the buttons would be
    private RectTransform[] busyDots;
    private Image[] busyImages;

    private void BuildBusyDots(float top)
    {
        busyDots = new RectTransform[3];
        busyImages = new Image[3];
        for (int i = 0; i < 3; i++)
        {
            var dot = art.arMarker != null ? NewImage("Dot" + i, window, art.arMarker, Color.white)
                                           : NewImage("Dot" + i, window, null, art.goldRule);
            dot.preserveAspect = true;
            dot.raycastTarget = false;
            TopLeft(dot.rectTransform, W / 2f - 36f + (i - 1) * 96f, top + 6f, 72f, 72f);
            if (art.arMarker == null) dot.rectTransform.localEulerAngles = new Vector3(0f, 0f, 45f);
            busyDots[i] = dot.rectTransform;
            busyImages[i] = dot;
        }
    }

    private void AnimateBusyDots()
    {
        for (int i = 0; i < busyDots.Length; i++)
        {
            float phase = Mathf.Repeat(Time.unscaledTime * 1.3f - i * 0.22f, 1f);   // one soft pulse per second, each dot a little later
            float pulse = Mathf.Sin(phase * Mathf.PI);                               // 0 -> 1 -> 0
            float s = Mathf.Lerp(0.78f, 1.08f, pulse);
            busyDots[i].localScale = new Vector3(s, s, 1f);
            var c = busyImages[i].color; c.a = Mathf.Lerp(0.4f, 1f, pulse); busyImages[i].color = c;
        }
    }

    /// <summary>Closes the card without running any action (a busy card, or any card the caller is done with). Safe to call twice.</summary>
    public void Dismiss()
    {
        if (closing) return;
        chosen = null;
        closing = true;
        if (group != null) group.blocksRaycasts = group.interactable = false;
        time = 0f;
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
        Lampara.UI.ButtonPlate.Style(plaque, text, primary: name == "Button_Primary");
    }

    private void Open()
    {
        time = 0f;
        Apply(0f);
        group.blocksRaycasts = group.interactable = true;
        var rustle = GlossarySfx.Rustle(0.3f);
        if (rustle != null) audioSource.PlayOneShot(rustle, 0.7f);
        Lampara.UI.LocRunner.Refresh();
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
        if (busyDots != null) AnimateBusyDots();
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
