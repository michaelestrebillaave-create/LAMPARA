using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// "Light the Lamp" — the LAMPARA brand intro shown after the Unity logo.
///
/// Credit cards first (showCredits; names from Resources/Settings/credits.txt, as in Options > Credits):
///  0.3  "A Capstone Project" · the school and program.        2.5  "Developed by" · the team · "Capstone Adviser".
/// The warm glow behind the cards never drops to black between them; the lamp rises out of it (Fix_BF).
/// Then the lamp (times below are after the 5.45 s of cards):
///  0.0  The Pomegranate Lampara (rendered from its 3D model) surfaces as a black silhouette, backlit, a thin
///       light on its upper edges.
///  0.35 An ember sparks in the lamp's heart (crackle) and the ruby glass begins to glow behind the gold cage.
///  0.95 The flame catches: the glass blazes and warm light blooms outward (whoosh).
///  1.35 REVEAL — a burst of light, shockwave ring, screen shake, haptic and a deep hit. The dark body goes first,
///       so the lamp dissolves as light, and the logo is forged in its place: white-hot gold, cooling to gold.
///  2.1  A glint of light sweeps across the lettering.
///  2.2  A diamond pops on each side, tapered gold rules draw outward and "Ang Pagbabalik ni Simoun" settles in
///       under a low glow (chime). Embers drift upward.
///  3.1  "Based on the novel El Filibusterismo by José Rizal" appears under the tagline.
///  3.4  The glow breathes like a real flame; the lockup drifts very slowly closer until the exit.
///  5.3  Everything fades to black and the pre-loaded Auth Page appears (the Main Menu scene was removed in Fix_BX).
///
/// Every visual is a pure function of the timeline clock, so skipping is just moving the clock.
/// First launch plays in full; later launches can be skipped with a tap.
/// Runs in place of SplashLogoFade + Transition (disable those on the scene when using this).
/// </summary>
public class SplashIntroController : MonoBehaviour
{
    [Header("Scene References")]
    [Tooltip("The splash canvas ('Loading Screen').")]
    public Canvas canvas;
    [Tooltip("The dark board the logos live on ('Background').")]
    public RectTransform stage;
    [Tooltip("Gold logo ('Logo Colored').")]
    public Image goldLogo;
    [Tooltip("White logo ('Logo') — used as the white-hot stage of the forging.")]
    public Image whiteLogo;
    [Tooltip("Soft glow behind the gold logo (optional).")]
    public Image logoGlow;
    [Tooltip("Gold-cornered frame ('UniversalBG') — revealed with the logo.")]
    public Image frame;
    public TMP_FontAsset font;
    [Tooltip("Pomegranate Lampara silhouette. Defaults to Resources/UI/Silhouettes/Silhouette_Narrator.")]
    public Sprite lampSilhouette;

    [Header("Flow")]
    public string nextSceneName = "Auth Page";
    public string tagline = "Ang Pagbabalik ni Simoun";
    [Tooltip("Optional card before the lamp, e.g. 'TEAM NAME  presents'. Leave empty to skip it. Not used while the credit cards are on.")]
    public string presentsText = "";

    [Header("Credits (names come from Resources/Settings/credits.txt, the same file as Options > Credits)")]
    [Tooltip("Two cards before the lamp: the school, then the developers and the adviser.")]
    public bool showCredits = true;
    [Tooltip("Small line under the tagline once the logo is forged. Leave empty to hide it.")]
    public string basedOnText = "Based on the novel <i>El Filibusterismo</i> by José Rizal";
    public Color creditKickerColor = new Color(0.86f, 0.76f, 0.58f);
    [Tooltip("Returning players can tap to skip. The very first launch always plays in full.")]
    public bool allowSkipAfterFirstLaunch = true;
    [Tooltip("Off: in the Editor the intro always plays in full, so clicking the Game view doesn't skip it.")]
    public bool allowSkipInEditor = false;

    [Header("Audio — leave a slot empty to use the built-in placeholder sound")]
    public AudioClip emberCrackle;
    public AudioClip ignite;
    public AudioClip impact;
    public AudioClip revealChime;
    public AudioClip fireAmbience;
    [Range(0f, 1f)] public float volume = 0.9f;
    public bool usePlaceholderAudio = true;

    [Header("Look")]
    public Color emberColor = new Color(1f, 0.62f, 0.22f);
    public Color bloomColor = new Color(1f, 0.66f, 0.28f);
    public Color goldText = new Color(0.97f, 0.84f, 0.52f);

    [Tooltip("Visible size of the LAMPARA lettering inside the logo image (the image has empty padding around it).")]
    public Vector2 logoVisualSize = new Vector2(740f, 215f);

    [Tooltip("Tagline position relative to the logo centre.")]
    public float taglineOffsetY = -124f;
    [Tooltip("Tagline size. Its dark edge, bevel and shadow come from the TMP material Resources/UI/Splash/SplashTagline.")]
    public float taglineSize = 48f;   // 56 until "ni Simoun" was added (Fix_AV); 48 keeps the line about as wide as the logo
    [Tooltip("Gold of the tagline, top to bottom of the letters (like the logo's lit gold).")]
    public Color taglineTop = new Color(1f, 0.9f, 0.6f);
    public Color taglineBottom = new Color(0.8f, 0.56f, 0.22f);
    [Tooltip("Moves the logo (and the lamp before it) up, so the logo, tagline and 'Based on' line sit centred together.")]
    public float lockupLift = 52f;

    [Tooltip("Size of the lamp silhouette (and its ember) at the start. 1 = about three-quarters of the screen height.")]
    [Range(0.3f, 1.2f)] public float lampScale = 0.65f;

    [Tooltip("The rendered Lampara (LAMPARA > Splash > Render Lamp Sprites): drawn black as the silhouette, then its ruby " +
             "glass glows. Empty = Resources/UI/Splash/Splash_Lamp_Glow; without that the flat silhouette above is used.")]
    public Sprite lampGlowSprite;
    [Tooltip("Thin light on the lamp's upper edges. Empty = Resources/UI/Splash/Splash_Lamp_Rim.")]
    public Sprite lampRimSprite;
    [Tooltip("Where the heart of the glass is in the rendered lamp image (0-1 from the bottom-left); the ember sits " +
             "there. The render tool logs it.")]
    public Vector2 lampHeart01 = new Vector2(0.518f, 0.551f);

    // ── timeline (seconds; all shifted by the optional presents card) ──
    private const float LAMP_IN = 0.15f, EMBER = 0.35f, IGNITE = 0.95f, REVEAL = 1.35f;
    private const float SWEEP = 2.15f, RULES = 2.5f, TAGLINE = 2.55f, EXIT = 5.3f, EXIT_LEN = 0.7f;
    private const float PRESENTS_LEN = 2.3f;
    // credit cards (absolute clock, before the lamp): school card, then team + adviser card
    // card 2 = the developers only (the adviser's instruction, 2026-09-29: adviser and special mention are acknowledged
    // in Options > Acknowledgements and the end roll, not on the splash); the ADVISER / SPECIAL MENTION code below
    // only draws if those sections come back into credits.txt
    private const float C1_IN = 0.3f, C1_OUT = 1.95f, C2_IN = 2.5f, C2_OUT = 4.85f, CREDITS_LEN = 5.45f;
    private const float BASED_ON = TAGLINE + 0.55f;
    private const float TAGLINE_SPACING = 3f;
    private const string SEEN_KEY = "Lampara_SplashSeen";
    private const float MAX_STEP = 1f / 15f;   // longest time one frame may advance the intro
    private const int HOLD_FRAMES = 2;

    private float clock;
    private int framesSeen;
    private float offset;
    private bool skippable;
    private bool loading;
    private AsyncOperation load;
    private readonly HashSet<string> fired = new HashSet<string>();

    // built at runtime
    private Image bloom, lamp, ember, emberHalo, ring, flash, vignette, fade, sweepBand, ruleL, ruleR, diamondL, diamondR;
    private Image lampLit, lampRim;          // the rendered lamp's glowing glass and edge light (null = flat silhouette)
    private Vector3 stageScale = Vector3.one, frameScale = Vector3.one;
    private CanvasGroup whiteGroup, goldGroup, glowGroup, taglineGroup;
    private Image taglineGlow;
    private float taglineY;
    private TextMeshProUGUI taglineText, presents, skipHint, basedOn;
    private bool creditsOn;
    private CanvasGroup card1, card2;
    private Image creditGlow, card1Rule, card2Rule, adviserRule, specialRule;
    private TextMeshProUGUI card1Kicker, card2Kicker, adviserKicker, specialKicker;
    private CanvasGroup specialGroup;
    private readonly List<CanvasGroup> nameGroups = new List<CanvasGroup>();
    private RectTransform sweepMask;
    private Rect letterLocal;   // the lettering inside the sweep mask, in the mask's local units (relative to its centre)
    private Vector2 stageHome, logoPos;
    private Vector3 goldScale, whiteScale;
    private Color frameColor = Color.white;
    private AudioSource loopSource, sfxSource;
    private readonly List<Ember> embers = new List<Ember>();
    private Sprite dot;

    private class Ember { public RectTransform rt; public Image img; public float born, life, speed, sway, phase, size; public Vector2 origin; public bool alive; }

    // ─────────────────────────────────────────────────────────────── setup

    private void Awake()
    {
        if (lampSilhouette == null) lampSilhouette = Resources.Load<Sprite>("UI/Silhouettes/Silhouette_Narrator");
        if (lampGlowSprite == null) lampGlowSprite = Resources.Load<Sprite>("UI/Splash/Splash_Lamp_Glow");
        if (lampRimSprite == null) lampRimSprite = Resources.Load<Sprite>("UI/Splash/Splash_Lamp_Rim");
        offset = string.IsNullOrEmpty(presentsText) ? 0f : PRESENTS_LEN;   // BuildCredits() replaces this when the cards are on
        skippable = allowSkipAfterFirstLaunch && PlayerPrefs.GetInt(SEEN_KEY, 0) == 1;
#if UNITY_EDITOR
        if (!allowSkipInEditor) skippable = false;
#endif
        Build();
        BuildAudio();
        Apply(0f);
    }

    private void Build()
    {
        var root = (RectTransform)canvas.transform;
        stageHome = stage.anchoredPosition;
        stageScale = stage.localScale;
        foreach (var img in new[] { goldLogo, whiteLogo, logoGlow })
            if (img != null) img.rectTransform.anchoredPosition += new Vector2(0f, lockupLift);
        logoPos = goldLogo.rectTransform.anchoredPosition;
        goldScale = goldLogo.rectTransform.localScale;
        whiteScale = whiteLogo != null ? whiteLogo.rectTransform.localScale : Vector3.one;
        if (frame != null) { frameColor = frame.color; frameScale = frame.rectTransform.localScale; }

        goldGroup = GroupOf(goldLogo.gameObject);
        whiteGroup = whiteLogo != null ? GroupOf(whiteLogo.gameObject) : null;
        glowGroup = logoGlow != null ? GroupOf(logoGlow.gameObject) : null;

        var glowSoft = SplashFX.Glow(256, 2.2f);
        var glowTight = SplashFX.Glow(128, 5f);
        dot = SplashFX.Glow(32, 1.6f);
        var white = SplashFX.White();

        int logoIndex = Mathf.Min(goldLogo.transform.GetSiblingIndex(), whiteLogo != null ? whiteLogo.transform.GetSiblingIndex() : int.MaxValue);
        Vector2 logoSize = LogoSize();

        // behind the logos
        // back to front: bloom and halo BEHIND the lamp (so it reads as a black, backlit silhouette),
        // then only the tight ember core in front, as the flame seen through the glass
        bloom = MakeImage("FX_Bloom", stage, glowSoft, bloomColor, logoPos, new Vector2(1400, 1400), logoIndex++);
        emberHalo = MakeImage("FX_EmberHalo", stage, glowSoft, emberColor, logoPos + LampHeartOffset(), new Vector2(260, 260) * lampScale, logoIndex++);
        lamp = MakeImage("FX_LampSilhouette", stage, lampGlowSprite != null ? lampGlowSprite : lampSilhouette, Color.black, logoPos, LampSize(), logoIndex++);
        if (lampGlowSprite != null)
        {
            lampLit = MakeImage("FX_LampGlass", stage, lampGlowSprite, new Color(1f, 1f, 1f, 0f), logoPos, LampSize(), logoIndex++);
            if (lampRimSprite != null) lampRim = MakeImage("FX_LampRim", stage, lampRimSprite, new Color(1f, 1f, 1f, 0f), logoPos, LampSize(), logoIndex++);
        }
        ember = MakeImage("FX_Ember", stage, glowTight, new Color(1f, 0.93f, 0.75f), logoPos + LampHeartOffset(), new Vector2(46, 46) * lampScale, logoIndex++);
        // with the rendered lamp the flame's halo is light seen through the glass: in front of the lamp, under the ember
        if (lampLit != null) emberHalo.rectTransform.SetSiblingIndex(ember.transform.GetSiblingIndex() - 1);

        // in front of the logos
        sweepMask = MakeMask("FX_SweepMask", stage, goldLogo);
        sweepBand = MakeImage("FX_SweepBand", sweepMask, SplashFX.SweepBand(64, 8), new Color(1f, 0.97f, 0.88f, 0.85f), Vector2.zero, new Vector2(letterLocal.height * 0.6f, letterLocal.height * 2.6f), -1);
        sweepBand.rectTransform.localRotation = Quaternion.Euler(0, 0, -18f);

        float ruleY = logoPos.y + taglineOffsetY;
        taglineY = ruleY;
        // a low warm light behind the words, as if the lamp lit them
        taglineGlow = MakeImage("FX_TaglineGlow", stage, glowSoft, bloomColor, new Vector2(logoPos.x, ruleY), new Vector2(820f, 170f), -1);
        taglineGlow.color = WithAlpha(bloomColor, 0f);
        taglineText = MakeText("FX_Tagline", stage, tagline, taglineSize, Color.white, new Vector2(logoPos.x, ruleY), new Vector2(1200, 100));
        taglineText.alpha = 1f;   // faded by its CanvasGroup
        taglineGroup = GroupOf(taglineText.gameObject);
        taglineGroup.alpha = 0f;
        StyleTagline(taglineText);

        // Ornaments start just clear of the words at their final letter spacing: a diamond, then a rule that
        // tapers away outward and fades out a little past the ends of the lettering.
        taglineText.characterSpacing = TAGLINE_SPACING;
        float halfText = taglineText.GetPreferredValues(tagline).x * 0.5f;
        // the glow follows the words' length ("Ang Pagbabalik ni Simoun" is longer than the first tagline)
        taglineGlow.rectTransform.sizeDelta = new Vector2(Mathf.Max(820f, halfText * 2f + 260f), 170f);
        float letterHalf = letterLocal.width > 1f ? letterLocal.width * 0.5f * goldScale.x : logoSize.x * 0.5f;
        float diamondX = halfText + 30f;
        float ruleStart = diamondX + 15f;
        float ruleLen = Mathf.Clamp(letterHalf + 70f - ruleStart, 90f, 240f);
        float ruleCenter = ruleStart + ruleLen * 0.5f;
        var taper = SplashFX.TaperedRule(512, 16);
        ruleL = MakeImage("FX_RuleLeft", stage, taper, goldText, new Vector2(logoPos.x - ruleCenter, ruleY), new Vector2(ruleLen, 7f), -1);
        ruleR = MakeImage("FX_RuleRight", stage, taper, goldText, new Vector2(logoPos.x + ruleCenter, ruleY), new Vector2(ruleLen, 7f), -1);
        ruleL.rectTransform.localScale = new Vector3(-1f, 1f, 1f);   // mirrored, so its thick end is beside the words
        ruleL.type = ruleR.type = Image.Type.Filled;
        ruleL.fillMethod = ruleR.fillMethod = Image.FillMethod.Horizontal;
        ruleL.fillOrigin = ruleR.fillOrigin = (int)Image.OriginHorizontal.Left;   // both grow outward from the words
        var diamond = SplashFX.Diamond(64);
        diamondL = MakeImage("FX_DiamondLeft", stage, diamond, goldText, new Vector2(logoPos.x - diamondX, ruleY), new Vector2(16, 16), -1);
        diamondR = MakeImage("FX_DiamondRight", stage, diamond, goldText, new Vector2(logoPos.x + diamondX, ruleY), new Vector2(16, 16), -1);

        ring = MakeImage("FX_Shockwave", stage, SplashFX.Ring(512, 0.9f, 0.075f), new Color(1f, 0.8f, 0.5f), logoPos, new Vector2(400, 400), -1);
        vignette = MakeImage("FX_Vignette", stage, SplashFX.Vignette(192, 108), Color.white, Vector2.zero, Vector2.zero, -1);
        Stretch(vignette.rectTransform);

        // overlays on the canvas, above the frame; the flash is a burst of light centred on the logo (see Apply)
        flash = MakeImage("FX_Flash", root, SplashFX.Glow(256, 2.4f), new Color(1f, 0.93f, 0.8f), Vector2.zero, new Vector2(2600, 2600), -1);
        presents = MakeText("FX_Presents", root, presentsText, 40f, goldText, Vector2.zero, new Vector2(1400, 120));
        BuildCredits(root, glowSoft, white);
        if (!string.IsNullOrEmpty(basedOnText))
        {
            basedOn = MakeText("FX_BasedOn", stage, basedOnText, 30f, creditKickerColor, new Vector2(logoPos.x, ruleY - 86f), new Vector2(1400, 60));
            basedOn.characterSpacing = 3f;
        }
        skipHint = MakeText("FX_SkipHint", root, "Tap to skip", 26f, new Color(0.85f, 0.78f, 0.62f), new Vector2(0, -470), new Vector2(600, 60));
        fade = MakeImage("FX_FadeOut", root, white, Color.black, Vector2.zero, Vector2.zero, -1);
        Stretch(fade.rectTransform);

        // rising embers (pooled)
        for (int i = 0; i < 40; i++)
        {
            var e = new Ember { img = MakeImage("FX_Ember" + i, stage, dot, emberColor, logoPos, new Vector2(8, 8), -1) };
            e.rt = e.img.rectTransform;
            e.img.enabled = false;
            embers.Add(e);
        }
    }

    /// <summary>
    /// The two credit cards before the lamp, from credits.txt: (1) "A Capstone Project" + the school lines,
    /// (2) "Developed by" + the team's names, then "Capstone Adviser" + the adviser, then "Special Mention" + the
    /// names under SPECIAL MENTION (if any). Without names in the file
    /// the cards are skipped and the intro starts with the lamp as before.
    /// </summary>
    private void BuildCredits(RectTransform root, Sprite glowSoft, Sprite white)
    {
        if (!showCredits) return;
        var data = Lampara.Settings.CreditsData.Load();
        var team = Lampara.Settings.CreditsData.Names(data, "DEVELOPMENT TEAM");
        var adviser = Lampara.Settings.CreditsData.Names(data, "ADVISER");
        var school = Lampara.Settings.CreditsData.Lines(data, "SCHOOL");
        var special = Lampara.Settings.CreditsData.Names(data, "SPECIAL MENTION");
        if (team.Count == 0) return;
        creditsOn = true;
        offset = CREDITS_LEN;

        // a low lamp glow behind the cards, so they sit in the same warm dark as the lamp that follows
        creditGlow = MakeImage("FX_CreditGlow", root, glowSoft, bloomColor, Vector2.zero, new Vector2(1600, 1100), -1);
        creditGlow.color = WithAlpha(bloomColor, 0f);

        // card 1: the school
        card1 = NewCard("FX_CreditCard_School", root);
        card1Kicker = CardText(card1, "A Capstone Project", 30f, creditKickerColor, 118f, 50f, 12f);
        card1Rule = CardRule(card1, white, 80f, 360f);
        if (school.Count > 0) CardText(card1, school[0], 60f, goldText, 6f, 90f, 2f);
        if (school.Count > 1) CardText(card1, school[1], 34f, creditKickerColor, -68f, 56f, 1f);

        // card 2: the team, then the adviser (spaced for up to four names)
        card2 = NewCard("FX_CreditCard_Team", root);
        float step = 76f;
        // developers only: "Developed by" (top + 108) to the last name centred on the screen; with the adviser (and a
        // special mention) under them, the block starts higher
        float top = adviser.Count == 0 && special.Count == 0
            ? ((team.Count - 1) * step - 108f) * 0.5f
            : 118f + (team.Count - 1) * step * 0.5f + (special.Count > 0 ? 70f : 0f);
        card2Kicker = CardText(card2, "Developed by", 30f, creditKickerColor, top + 108f, 50f, 12f);
        card2Rule = CardRule(card2, white, top + 70f, 300f);
        for (int i = 0; i < team.Count; i++)
        {
            var nameText = CardText(card2, team[i], 54f, goldText, top - i * step, 80f, 2f);
            nameGroups.Add(GroupOf(nameText.gameObject));
        }
        if (adviser.Count > 0)
        {
            float y = top - (team.Count - 1) * step - 118f;
            adviserKicker = CardText(card2, "Capstone Adviser", 26f, creditKickerColor, y, 46f, 10f);
            adviserRule = CardRule(card2, white, y - 34f, 220f);
            var adv = CardText(card2, adviser[0], 42f, goldText, y - 84f, 70f, 1f);
            nameGroups.Add(GroupOf(adv.gameObject));
            if (special.Count > 0)
            {
                float sy = y - 176f;
                specialKicker = CardText(card2, "Special Mention", 26f, creditKickerColor, sy, 46f, 10f);
                specialRule = CardRule(card2, white, sy - 34f, 220f);
                var sp = CardText(card2, string.Join("  ·  ", special), 38f, goldText, sy - 82f, 64f, 1f);
                specialGroup = GroupOf(sp.gameObject);
            }
        }
    }

    private CanvasGroup NewCard(string name, RectTransform root)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(root, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(1800f, 1000f);
        var g = go.AddComponent<CanvasGroup>();
        g.alpha = 0f;
        g.blocksRaycasts = false;
        return g;
    }

    private TextMeshProUGUI CardText(CanvasGroup card, string text, float size, Color color, float y, float height, float spacing)
    {
        var t = MakeText("Text", card.transform, text, size, color, new Vector2(0f, y), new Vector2(1700f, height));
        t.alpha = 1f;   // the card's CanvasGroup fades it
        t.characterSpacing = spacing;
        t.enableAutoSizing = true;
        t.fontSizeMin = size * 0.6f;
        t.fontSizeMax = size;
        return t;
    }

    private Image CardRule(CanvasGroup card, Sprite white, float y, float width)
    {
        var r = MakeImage("Rule", card.transform, white, WithAlpha(goldText, 0.85f), new Vector2(0f, y), new Vector2(width, 2.5f), -1);
        r.rectTransform.localScale = new Vector3(0f, 1f, 1f);   // drawn outward from the centre (ApplyCredits)
        return r;
    }

    /// <summary>Gold lettering like the logo's: a light-to-deep gold gradient, with the dark edge, bevel and drop
    /// shadow of the TMP material Resources/UI/Splash/SplashTagline (same font; kept in Resources so its shader
    /// keywords are built into the app). Without it the words keep the gradient on the plain font.</summary>
    private void StyleTagline(TextMeshProUGUI t)
    {
        var mat = Resources.Load<Material>("UI/Splash/SplashTagline");
        if (mat != null && t.font != null && mat.GetTexture(ShaderUtilities.ID_MainTex) == t.font.atlasTexture) t.fontSharedMaterial = mat;
        t.enableVertexGradient = true;
        t.colorGradient = new VertexGradient(taglineTop, taglineTop, taglineBottom, taglineBottom);
    }

    /// <summary>The credit cards as a function of the clock: each fades in while drifting up a little, its gold
    /// rule draws outward, the names follow one by one, then the card fades before the next.</summary>
    private void ApplyCredits(float time)
    {
        float in1 = EaseOut(Remap(time, C1_IN, C1_IN + 0.55f));
        float out1 = EaseInOut(Remap(time, C1_OUT, C1_OUT + 0.4f));
        float in2 = EaseOut(Remap(time, C2_IN, C2_IN + 0.55f));
        float out2 = EaseInOut(Remap(time, C2_OUT, C2_OUT + 0.45f));

        card1.alpha = in1 * (1f - out1);
        ((RectTransform)card1.transform).anchoredPosition = new Vector2(0f, -14f * (1f - in1) + 10f * out1);
        card2.alpha = in2 * (1f - out2);
        ((RectTransform)card2.transform).anchoredPosition = new Vector2(0f, -14f * (1f - in2) + 10f * out2);

        card1Kicker.characterSpacing = Mathf.Lerp(24f, 12f, EaseOut(Remap(time, C1_IN, C1_IN + 1.2f)));
        card2Kicker.characterSpacing = Mathf.Lerp(24f, 12f, EaseOut(Remap(time, C2_IN, C2_IN + 1.2f)));
        SetRule(card1Rule, EaseOut(Remap(time, C1_IN + 0.15f, C1_IN + 0.8f)));
        SetRule(card2Rule, EaseOut(Remap(time, C2_IN + 0.15f, C2_IN + 0.8f)));
        SetRule(adviserRule, EaseOut(Remap(time, C2_IN + 0.9f, C2_IN + 1.5f)));
        if (adviserKicker != null) adviserKicker.alpha = Remap(time, C2_IN + 0.8f, C2_IN + 1.2f);
        SetRule(specialRule, EaseOut(Remap(time, C2_IN + 1.4f, C2_IN + 2.0f)));
        if (specialKicker != null) specialKicker.alpha = Remap(time, C2_IN + 1.3f, C2_IN + 1.7f);
        if (specialGroup != null) specialGroup.alpha = EaseOut(Remap(time, C2_IN + 1.5f, C2_IN + 2.0f));
        for (int i = 0; i < nameGroups.Count; i++)
        {
            float start = C2_IN + 0.25f + i * 0.18f + (adviserKicker != null && i == nameGroups.Count - 1 ? 0.5f : 0f);
            nameGroups[i].alpha = EaseOut(Remap(time, start, start + 0.5f));
        }

        // the glow never drops to black between the cards; it fades while the lamp rises into it
        float breath = 0.85f + 0.15f * Mathf.Sin(time * 2.1f);
        float held = EaseOut(Remap(time, C1_IN, C1_IN + 0.55f)) * (1f - EaseInOut(Remap(time, CREDITS_LEN + 0.2f, CREDITS_LEN + 1.1f)));
        creditGlow.color = WithAlpha(bloomColor, 0.13f * breath * Mathf.Max(Mathf.Max(card1.alpha, card2.alpha), 0.6f * held));
    }

    private static void SetRule(Image rule, float p)
    {
        if (rule != null) rule.rectTransform.localScale = new Vector3(p, 1f, 1f);
    }

    private void BuildAudio()
    {
        loopSource = gameObject.AddComponent<AudioSource>();
        loopSource.loop = true; loopSource.playOnAwake = false;
        sfxSource = gameObject.AddComponent<AudioSource>();
        sfxSource.playOnAwake = false;

        if (!usePlaceholderAudio) return;
        if (emberCrackle == null) emberCrackle = SplashFX.Crackle(2f, 20f);
        if (ignite == null) ignite = SplashFX.Whoosh();
        if (impact == null) impact = SplashFX.Impact();
        if (revealChime == null) revealChime = SplashFX.Chime();
        if (fireAmbience == null) fireAmbience = SplashFX.Crackle(3f, 9f, "Placeholder_Ambience");
    }

    // ─────────────────────────────────────────────────────────────── loop

    private void Start()
    {
        // Start loading the menu now, while the screen is still black, so the load never stutters the animation.
        Preload();
    }

    private void Update()
    {
        // The first frames after a scene loads (or after entering Play mode) can report seconds of elapsed time.
        // Hold for a couple of frames, and cap each step, so a hitch only slows the intro and never skips it.
        if (framesSeen++ < HOLD_FRAMES) { Apply(clock); return; }
        clock += Mathf.Min(Time.unscaledDeltaTime, MAX_STEP);

        if (skippable && !loading && clock > 0.25f && TapPressed())
        {
            float t = clock - offset;
            if (t < REVEAL) clock = offset + REVEAL - 0.02f;           // jump straight to the reveal
            else if (t < EXIT) clock = offset + EXIT;                   // or straight to the exit
            skippable = false;                                          // one skip only
        }

        Apply(clock);
        UpdateEmbers(clock - offset);
    }

    /// <summary>Sets every element from the timeline clock and fires one-shot events.</summary>
    private void Apply(float time)
    {
        float t = time - offset;

        // optional "presents" card
        if (presents != null)
        {
            float p = time;
            presents.alpha = offset > 0f && !creditsOn ? Remap(p, 0.3f, 0.8f) * (1f - Remap(p, 1.6f, 2.1f)) : 0f;
            presents.characterSpacing = Mathf.Lerp(14f, 6f, Remap(p, 0.3f, 2.1f));
        }
        if (creditsOn) ApplyCredits(time);

        float reveal = Remap(t, REVEAL, REVEAL + 0.001f);               // 0 before the hit, 1 after
        float ignition = EaseInQuad(Remap(t, IGNITE, REVEAL));
        float exitFade = EaseInOut(Remap(t, EXIT, EXIT + EXIT_LEN));
        float breath = 0.9f + 0.1f * Mathf.Sin(t * 2.2f) + 0.08f * (Mathf.PerlinNoise(t * 5f, 0.3f) - 0.5f);

        // lamp silhouette: surfaces from darkness, then stands BACKLIT against the growing flame
        // (it stays dark — the light is behind it), and dissolves into the reveal
        if (lampLit != null)
        {
            // the rendered Lampara: black against the light behind it, the ruby glass waking with the ember and
            // blazing as the flame catches; at the hit the dark body goes first, so what dissolves is light
            float appear = EaseOut(Remap(t, LAMP_IN, LAMP_IN + 0.7f));
            float body = 1f - EaseOut(Remap(t, REVEAL, REVEAL + 0.1f));
            float light = 1f - EaseOut(Remap(t, REVEAL + 0.04f, REVEAL + 0.3f));
            float flicker = 0.75f + 0.25f * Mathf.PerlinNoise(t * 9f, 4.2f);
            float wake = 0.22f * EaseOut(Remap(t, EMBER, EMBER + 0.45f)) * flicker;
            float blaze = EaseInQuad(Remap(t, IGNITE, REVEAL));
            lamp.color = new Color(0.03f, 0.022f, 0.016f, appear * body);
            lampLit.color = new Color(1f, 1f, 1f, Mathf.Clamp01(wake + (1f - wake) * blaze) * appear * light);
            if (lampRim != null)
                lampRim.color = new Color(1f, 1f, 1f, appear * body * Mathf.Lerp(0.25f, 0.7f, EaseOut(Remap(t, EMBER, REVEAL))));
            float s = (1f + 0.03f * blaze) * (1f + 0.25f * EaseOut(Remap(t, REVEAL, REVEAL + 0.5f)));
            lamp.rectTransform.localScale = lampLit.rectTransform.localScale = new Vector3(s, s, 1f);
            if (lampRim != null) lampRim.rectTransform.localScale = new Vector3(s, s, 1f);
        }
        else
        {
            // the flat silhouette (used only when the rendered lamp is missing)
            float appear = EaseOut(Remap(t, LAMP_IN, LAMP_IN + 0.7f));
            float dissolve = 1f - EaseOut(Remap(t, REVEAL, REVEAL + 0.2f));   // swallowed by the flash, so the swap to the logo is hidden
            float backlit = EaseOut(Remap(t, IGNITE, IGNITE + 0.3f));   // snaps to black as the flame catches
            Color tint = Color.Lerp(new Color(0.30f, 0.22f, 0.14f), new Color(0.045f, 0.032f, 0.022f), backlit);
            float a = Mathf.Lerp(0.5f, 1f, backlit) * appear * dissolve;
            lamp.color = new Color(tint.r, tint.g, tint.b, a);
            float s = 1f + 0.4f * EaseOut(Remap(t, REVEAL, REVEAL + 0.6f));
            lamp.rectTransform.localScale = new Vector3(s, s, 1f);
        }

        // ember + its halo
        {
            float flicker = 0.72f + 0.28f * Mathf.PerlinNoise(t * 11f, 1.7f);
            float appear = EaseOut(Remap(t, EMBER, EMBER + 0.25f));
            float die = 1f - Remap(t, REVEAL, REVEAL + 0.25f);
            float grow = Mathf.Lerp(0.55f, 3.4f, ignition);
            ember.color = WithAlpha(ember.color, appear * die * flicker);
            ember.rectTransform.localScale = Vector3.one * grow * (0.9f + 0.1f * flicker);
            emberHalo.color = WithAlpha(emberColor, appear * die * (0.35f + 0.45f * ignition) * flicker);
            emberHalo.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.6f, 2.4f, ignition);
        }

        // bloom: the flame's light grows behind the lamp, then settles into a low breathing glow
        {
            float pre = Mathf.Max(0.14f * EaseOut(Remap(t, LAMP_IN, LAMP_IN + 0.8f)), 0.6f * EaseOut(Remap(t, IGNITE, REVEAL)));
            float post = 0.16f * breath;
            float a = Mathf.Lerp(pre, post, EaseOut(Remap(t, REVEAL, REVEAL + 0.3f)));
            bloom.color = WithAlpha(bloomColor, a * (1f - exitFade));
            float grow = Mathf.Lerp(0.6f, 1.05f, EaseOut(Remap(t, IGNITE, REVEAL)));
            float s = Mathf.Lerp(grow, 0.8f, EaseInOut(Remap(t, REVEAL, REVEAL + 1.2f)));
            bloom.rectTransform.localScale = Vector3.one * s;
        }

        // flash + shockwave: light bursts out of the logo and falls away fast, never a flat full-screen wash
        {
            float fp = Remap(t, REVEAL, REVEAL + 0.42f);
            flash.color = WithAlpha(flash.color, reveal * 0.85f * (1f - EaseOut(fp)));
            flash.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.35f, 0.9f, EaseOut(fp));
            flash.rectTransform.position = goldLogo.rectTransform.position;
            float p = Remap(t, REVEAL, REVEAL + 0.6f);
            ring.color = WithAlpha(ring.color, reveal * 0.2f * (1f - p) * (1f - p));
            ring.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.35f, 2.6f, EaseOut(p));
        }

        // the logo is forged: white-hot, then cools to gold; slams in slightly large and settles
        {
            float settle = EaseOutBack(Remap(t, REVEAL, REVEAL + 0.6f));
            float exitGrow = 1f + 0.035f * EaseInOut(Remap(t, EXIT - 0.4f, EXIT + EXIT_LEN));
            float s = Mathf.Lerp(1.18f, 1f, settle) * exitGrow;
            float cool = EaseInOut(Remap(t, REVEAL + 0.05f, REVEAL + 0.75f));
            if (whiteGroup != null)
            {
                whiteGroup.alpha = reveal * 0.85f * (1f - cool);
                whiteLogo.rectTransform.localScale = whiteScale * s;
            }
            goldGroup.alpha = reveal;
            goldLogo.rectTransform.localScale = goldScale * s;
            if (glowGroup != null) glowGroup.alpha = reveal * cool * breath;
        }

        // screen shake on the hit
        {
            float p = Remap(t, REVEAL, REVEAL + 0.32f);
            float amp = reveal * 14f * (1f - p) * (1f - p);
            var shake = new Vector2(Mathf.PerlinNoise(t * 60f, 0f) - 0.5f, Mathf.PerlinNoise(0f, t * 60f) - 0.5f) * 2f * amp;
            stage.anchoredPosition = stageHome + shake;
            float push = 1f + 0.022f * EaseInOut(Remap(t, REVEAL + 0.6f, EXIT + EXIT_LEN));
            stage.localScale = stageScale * push;
        }

        // frame reveals with the logo
        if (frame != null)
        {
            float fr = EaseOut(Remap(t, REVEAL + 0.15f, REVEAL + 1.1f));
            frame.color = WithAlpha(frameColor, fr);
            frame.rectTransform.localScale = frameScale * Mathf.Lerp(1.03f, 1f, fr);
        }

        // a glint sweeps across the letters (masked to the lettering only), entering and leaving just past its ends
        {
            float bandHalf = sweepBand.rectTransform.sizeDelta.x * 0.5f;
            float p = EaseInOut(Remap(t, SWEEP, SWEEP + 0.85f));
            float x = Mathf.Lerp(letterLocal.xMin - bandHalf, letterLocal.xMax + bandHalf, p);
            sweepBand.rectTransform.anchoredPosition = new Vector2(x, letterLocal.center.y);
            float visible = Remap(t, SWEEP, SWEEP + 0.1f) * (1f - Remap(t, SWEEP + 0.75f, SWEEP + 0.85f));
            sweepBand.color = WithAlpha(sweepBand.color, 0.85f * visible);
            sweepMask.localScale = goldLogo.rectTransform.localScale;
        }

        // the tagline: diamonds pop beside the words, tapered rules draw outward, the words settle in under a low glow
        {
            float dA = Remap(t, RULES, RULES + 0.22f);
            float dS = EaseOutBack(dA);
            diamondL.color = diamondR.color = WithAlpha(goldText, dA);
            diamondL.rectTransform.localScale = diamondR.rectTransform.localScale = Vector3.one * dS;
            diamondL.rectTransform.localRotation = diamondR.rectTransform.localRotation = Quaternion.Euler(0, 0, 45f * (1f - dS));
            ruleL.fillAmount = ruleR.fillAmount = EaseOut(Remap(t, RULES + 0.12f, RULES + 0.9f));
            ruleL.color = ruleR.color = WithAlpha(goldText, 0.9f);

            float tagA = EaseOut(Remap(t, TAGLINE, TAGLINE + 0.7f));
            taglineGroup.alpha = tagA;
            taglineText.characterSpacing = Mathf.Lerp(7f, TAGLINE_SPACING, EaseOut(Remap(t, TAGLINE, TAGLINE + 1.0f)));
            taglineText.rectTransform.anchoredPosition = new Vector2(logoPos.x, taglineY - 10f * (1f - tagA));
            taglineGlow.color = WithAlpha(bloomColor, 0.16f * tagA * breath * (1f - exitFade));
            if (basedOn != null) basedOn.alpha = 0.9f * EaseOut(Remap(t, BASED_ON, BASED_ON + 0.8f));
        }

        vignette.color = WithAlpha(Color.white, 0.9f);

        // skip hint (only when skipping is allowed)
        if (skipHint != null)
            skipHint.alpha = skippable ? 0.5f * Remap(time, 0.6f, 1.2f) * (0.75f + 0.25f * Mathf.Sin(time * 3f)) * (1f - exitFade) : 0f;

        // fade to black and hand over to the menu
        fade.color = WithAlpha(Color.black, exitFade);

        Events(t, exitFade);
    }

    private void Events(float t, float exitFade)
    {
        // a quiet fire under the credit cards; the lamp's crackle takes over when its ember appears
        if (creditsOn && Once("creditFire", t >= C1_IN - offset)) PlayLoop(fireAmbience, 0.12f);
        if (Once("crackle", t >= EMBER)) PlayLoop(emberCrackle, 0.45f);
        if (Once("ignite", t >= IGNITE)) PlayOneShot(ignite, 0.8f);
        if (Once("reveal", t >= REVEAL))
        {
            PlayOneShot(impact, 1f);
            Haptics.Pulse(Haptics.Pattern.Heavy);
            BurstEmbers(18);
            PlayerPrefs.SetInt(SEEN_KEY, 1);
            PlayerPrefs.Save();
        }
        if (Once("ambience", t >= REVEAL + 0.5f)) PlayLoop(fireAmbience, 0.28f);
        if (Once("chime", t >= TAGLINE)) PlayOneShot(revealChime, 0.7f);

        // crackle dies down into the ambience; everything fades with the picture
        float loopLevel = t < EMBER ? 0.12f
                        : t < REVEAL + 0.5f ? Mathf.Lerp(0.45f, 0.2f, Remap(t, REVEAL, REVEAL + 0.5f)) : 0.28f;
        loopSource.volume = volume * loopLevel * (1f - exitFade);
        sfxSource.volume = volume * (1f - exitFade);

        if (t >= EXIT + EXIT_LEN && !loading) Finish();
    }

    // ─────────────────────────────────────────────────────────────── embers

    private float nextTrickle;

    private void BurstEmbers(int count)
    {
        for (int i = 0; i < count; i++) Spawn(Random.Range(0f, 360f), Random.Range(160f, 380f));
    }

    private void Spawn(float angle, float speed)
    {
        foreach (var e in embers)
        {
            if (e.alive) continue;
            Vector2 size = LogoSize();
            e.alive = true;
            e.born = clock - offset;
            e.life = Random.Range(1.6f, 3.4f);
            e.speed = speed;
            e.sway = Random.Range(10f, 34f);
            e.phase = Random.Range(0f, 6.28f);
            e.size = Random.Range(4f, 13f);
            e.origin = logoPos + new Vector2(Random.Range(-size.x * 0.45f, size.x * 0.45f), Random.Range(-size.y * 0.5f, size.y * 0.2f));
            e.rt.sizeDelta = Vector2.one * e.size;
            e.img.color = Color.Lerp(emberColor, new Color(1f, 0.88f, 0.55f), Random.value);
            e.img.enabled = true;
            e.rt.localRotation = Quaternion.Euler(0, 0, angle);
            return;
        }
    }

    private void UpdateEmbers(float t)
    {
        if (t >= REVEAL && t < EXIT && t >= nextTrickle)
        {
            Spawn(0f, Random.Range(50f, 120f));
            nextTrickle = t + Random.Range(0.12f, 0.3f);
        }
        foreach (var e in embers)
        {
            if (!e.alive) continue;
            float age = t - e.born;
            if (age > e.life || age < 0f) { e.alive = false; e.img.enabled = false; continue; }
            float p = age / e.life;
            float rise = e.speed * age * (1f - 0.35f * p);
            float x = Mathf.Sin(e.phase + age * 2.2f) * e.sway;
            e.rt.anchoredPosition = e.origin + new Vector2(x, rise);
            float flick = 0.7f + 0.3f * Mathf.PerlinNoise(e.phase * 10f, age * 8f);
            float a = Mathf.Min(1f, age * 6f) * (1f - p) * flick * (1f - EaseInOut(Remap(t, EXIT, EXIT + EXIT_LEN)));
            e.img.color = WithAlpha(e.img.color, a);
        }
    }

    // ─────────────────────────────────────────────────────────────── scene hand-off

    private void Preload()
    {
        if (string.IsNullOrEmpty(nextSceneName) || load != null) return;
        load = SceneManager.LoadSceneAsync(nextSceneName);
        if (load != null) load.allowSceneActivation = false;
    }

    private void Finish()
    {
        loading = true;
        loopSource.Stop();
        if (load == null) Preload();
        if (load != null) load.allowSceneActivation = true;
        else SceneManager.LoadScene(nextSceneName);
    }

    // ─────────────────────────────────────────────────────────────── audio helpers

    private void PlayLoop(AudioClip clip, float level)
    {
        if (clip == null) return;
        loopSource.clip = clip;
        loopSource.volume = volume * level;
        loopSource.Play();
    }

    private void PlayOneShot(AudioClip clip, float level)
    {
        if (clip != null) sfxSource.PlayOneShot(clip, level);
    }

    // ─────────────────────────────────────────────────────────────── builders

    private Image MakeImage(string name, Transform parent, Sprite sprite, Color color, Vector2 pos, Vector2 size, int siblingIndex)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        if (siblingIndex >= 0) rt.SetSiblingIndex(siblingIndex);
        var img = go.GetComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        img.raycastTarget = false;
        img.preserveAspect = sprite != null && sprite.name != null && name.Contains("Lamp");
        return img;
    }

    private TextMeshProUGUI MakeText(string name, Transform parent, string text, float size, Color color, Vector2 pos, Vector2 box)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = box;
        var t = go.GetComponent<TextMeshProUGUI>();
        if (font != null) t.font = font;
        t.text = text;
        t.fontSize = size;
        t.color = color;
        t.alignment = TextAlignmentOptions.Center;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.raycastTarget = false;
        t.alpha = 0f;
        return t;
    }

    private RectTransform MakeMask(string name, Transform parent, Image source)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Mask));
        var rt = (RectTransform)go.transform;
        var src = source.rectTransform;
        rt.SetParent(parent, false);
        rt.anchorMin = src.anchorMin; rt.anchorMax = src.anchorMax; rt.pivot = src.pivot;
        rt.anchoredPosition = src.anchoredPosition;
        rt.sizeDelta = src.sizeDelta;
        rt.SetSiblingIndex(Mathf.Max(source.transform.GetSiblingIndex(), whiteLogo != null ? whiteLogo.transform.GetSiblingIndex() : 0) + 1);
        var img = go.GetComponent<Image>();
        var letters = SplashFX.LetteringMask(source.sprite, out Rect letterBounds01);
        img.sprite = letters != null ? letters : source.sprite;   // fall back to the whole logo shape
        img.preserveAspect = source.preserveAspect;
        img.type = source.type;
        img.raycastTarget = false;
        go.GetComponent<Mask>().showMaskGraphic = false;
        letterLocal = DrawnRect(source, letterBounds01);
        return rt;
    }

    /// <summary>
    /// Where a fraction (0–1) of an image's sprite lands in the image's local space, relative to its centre,
    /// following uGUI's preserve-aspect fitting.
    /// </summary>
    private static Rect DrawnRect(Image img, Rect fraction)
    {
        var rt = img.rectTransform;
        Rect r = rt.rect;
        var sp = img.sprite;
        if (sp != null && img.preserveAspect && sp.rect.height > 0f)
        {
            float aspect = sp.rect.width / sp.rect.height;
            if (r.width / r.height > aspect) { float w = r.height * aspect; r.x += (r.width - w) * rt.pivot.x; r.width = w; }
            else { float h = r.width / aspect; r.y += (r.height - h) * rt.pivot.y; r.height = h; }
        }
        Vector2 centre = rt.rect.center;
        return new Rect(r.x + fraction.x * r.width - centre.x, r.y + fraction.y * r.height - centre.y,
                        fraction.width * r.width, fraction.height * r.height);
    }

    private static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }

    private static CanvasGroup GroupOf(GameObject go)
    {
        var g = go.GetComponent<CanvasGroup>();
        return g != null ? g : go.AddComponent<CanvasGroup>();
    }

    /// <summary>On-screen size of the logo artwork (the sprite is drawn with preserved aspect inside its rect).</summary>
    private Vector2 LogoSize()
    {
        if (logoVisualSize.x > 1f && logoVisualSize.y > 1f) return logoVisualSize;
        var rect = goldLogo.rectTransform.rect;
        var sp = goldLogo.sprite;
        Vector2 size = new Vector2(rect.width, rect.height);
        if (sp != null && goldLogo.preserveAspect)
        {
            float aspect = sp.rect.width / sp.rect.height;
            size = rect.width / rect.height > aspect ? new Vector2(rect.height * aspect, rect.height) : new Vector2(rect.width, rect.width / aspect);
        }
        Vector3 s = goldScale;
        return new Vector2(size.x * s.x, size.y * s.y);
    }

    private Vector2 LampSize()
    {
        float h = Mathf.Max(600f, LogoSize().y * 3.8f) * lampScale;
        var sp = lampGlowSprite != null ? lampGlowSprite : lampSilhouette;
        float aspect = sp != null ? sp.rect.width / sp.rect.height : 0.75f;
        return new Vector2(h * aspect, h);
    }

    // The heart of the lamp's glass: from the rendered image (lampHeart01), else a little above the silhouette's centre.
    private Vector2 LampHeartOffset()
    {
        Vector2 size = LampSize();
        return lampGlowSprite != null ? new Vector2((lampHeart01.x - 0.5f) * size.x, (lampHeart01.y - 0.5f) * size.y)
                                      : new Vector2(0f, size.y * 0.05f);
    }

    private bool Once(string key, bool condition)
    {
        if (!condition || fired.Contains(key)) return false;
        fired.Add(key);
        return true;
    }

    private static bool TapPressed()
    {
#if ENABLE_INPUT_SYSTEM
        if (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.wasPressedThisFrame) return true;
        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) return true;
        return false;
#else
        return Input.GetMouseButtonDown(0) || (Input.touchCount > 0 && Input.GetTouch(0).phase == TouchPhase.Began);
#endif
    }

    // ─────────────────────────────────────────────────────────────── easing

    private static float Remap(float t, float a, float b) => Mathf.Clamp01((t - a) / Mathf.Max(0.0001f, b - a));
    private static float EaseOut(float x) => 1f - (1f - x) * (1f - x) * (1f - x);
    private static float EaseInQuad(float x) => x * x;
    private static float EaseInOut(float x) => x * x * (3f - 2f * x);
    private static float EaseOutBack(float x) { const float c1 = 1.70158f, c3 = c1 + 1f; float y = x - 1f; return 1f + c3 * y * y * y + c1 * y * y; }
    private static Color WithAlpha(Color c, float a) { c.a = a; return c; }
}
