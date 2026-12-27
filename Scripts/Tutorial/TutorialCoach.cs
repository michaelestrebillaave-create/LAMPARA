using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Coach-mark overlay for tutorial tips.
///
/// Dims the whole screen except a rounded, gold-rimmed hole around one UI element,
/// points a bobbing arrow at it and shows a parchment card with a title, a short
/// explanation, an "Understood" button and a "Skip tips" link.
///
///  * Blocks every tap underneath while open, so the player cannot answer a dialogue
///    choice or trigger an AR gesture through the tip.
///  * Understood / Skip only become pressable after a short delay, so a fast double-tap
///    carried over from the previous screen cannot dismiss a tip unread.
///  * Seen / skipped state is stored per player by <see cref="TutorialTips"/>.
///  * Built entirely at runtime. Art (board, button, font, spotlight material) comes
///    from the Resources prefab "Tutorial/TutorialCoach", so any scene can call
///    <see cref="Instance"/> without wiring.
///  * Runs on unscaled time, so it keeps animating while the game is paused.
///
/// Used in: Tutorial, SampleScene_TRIAL (tutorial AR).
/// </summary>
public class TutorialCoach : MonoBehaviour
{
    private const string RESOURCE_PATH = "Tutorial/TutorialCoach";

    [Header("Art (assigned on the Resources prefab)")]
    public Sprite boardSprite;
    public Sprite buttonSprite;
    public TMP_FontAsset font;
    public Material spotlightMaterial;

    [Header("Layout (1920x1080 reference pixels)")]
    public Vector2 cardSize = new Vector2(1200f, 640f);
    public float holePadding = 16f;
    public float arrowGap = 10f;
    public Vector2 arrowSize = new Vector2(64f, 84f);
    public int sortingOrder = 900;   // above gameplay UI, below the scene fader (999)

    [Header("Behaviour")]
    [Tooltip("Seconds before Understood / Skip tips can be pressed.")]
    public float understoodDelay = 0.4f;
    [Tooltip("URP blends overlay UI in linear light, so alpha reads much weaker than it looks in the picker. ~0.9 gives a clear translucent dim.")]
    public Color dimColor = new Color(0f, 0f, 0f, 0.92f);
    [Tooltip("Card text. Kept very dark so it stays legible on the light parchment on small phone screens.")]
    public Color textColor = Color.black;

    // Transparent bands of the board sprite, measured from its alpha (opaque art spans v 0.185..0.852).
    private const float ART_TOP = 0.148f;
    private const float BOARD_ART_BOTTOM = 0.185f;

    // Button row hangs BELOW the board with a small gap (card-rect units, 1200x640 reference).
    // The button sprite's visible bar is the middle 56% of its image, so a 147-tall rect shows ~82.
    // BTN_ROW_GAP is wider than the arrow (64) so a downward arrow passes cleanly between the two buttons.
    private const float BTN_W = 440f, BTN_H = 147f, BTN_ROW_GAP = 120f, BTN_BAR_H = 82f, BOARD_TO_BUTTONS = 18f;
    private static readonly float BTN_CENTER_Y = BOARD_ART_BOTTOM * 640f - BOARD_TO_BUTTONS - BTN_BAR_H * 0.5f;

    // Lowest visible pixel of the whole card group (bottom of the button bar), as a fraction of card height.
    private static readonly float ART_BOTTOM = (BTN_CENTER_Y - BTN_BAR_H * 0.5f) / 640f;

    private static TutorialCoach _instance;

    /// <summary>The coach for the current scene, created on first use.</summary>
    public static TutorialCoach Instance
    {
        get
        {
            if (_instance == null)
            {
                var prefab = Resources.Load<TutorialCoach>(RESOURCE_PATH);
                if (prefab != null) Instantiate(prefab);
                else
                {
                    Debug.LogWarning("[TutorialCoach] Resources prefab '" + RESOURCE_PATH + "' missing; using unstyled coach.");
                    new GameObject("TutorialCoach").AddComponent<TutorialCoach>();
                }
            }
            return _instance;
        }
    }

    /// <summary>True while a tip is on screen. Gameplay code checks this to hold still.</summary>
    public static bool IsShowing => _instance != null && _instance._current != null;

    private Canvas _canvas;
    private GameObject _root;
    private RectTransform _dimRt;
    private Image _dimImg;
    private Material _dimMat;
    private Material _textMat;
    private RectTransform _arrowRt;
    private Texture2D _arrowTex;
    private RectTransform _cardRt;
    private CanvasGroup _cardGroup;
    private TextMeshProUGUI _title;
    private TextMeshProUGUI _body;
    private Button _understood;
    private Image _understoodImg;
    private Button _skip;
    private Image _skipImg;

    private CoachStep _current;
    private Action _onClosed;
    private float _shownAt;

    private static readonly int HoleId = Shader.PropertyToID("_Hole");
    private static readonly int SizeId = Shader.PropertyToID("_Size");
    private static readonly int HoleOnId = Shader.PropertyToID("_HoleOn");
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int RimColorId = Shader.PropertyToID("_RimColor");
    private static readonly int RadiusId = Shader.PropertyToID("_Radius");
    private static readonly int FeatherId = Shader.PropertyToID("_Feather");

    void Awake()
    {
        if (_instance != null && _instance != this) { Destroy(gameObject); return; }
        _instance = this;
        Build();
        _root.SetActive(false);
    }

    void OnDestroy()
    {
        if (_instance == this) _instance = null;
        if (_dimMat != null) Destroy(_dimMat);
        if (_textMat != null) Destroy(_textMat);
        if (_arrowTex != null) Destroy(_arrowTex);
    }

    // ───────────────────────────────────────────────────────────── public API

    /// <summary>Shows the step (if not seen / skipped) and waits until it is closed.</summary>
    public IEnumerator Run(CoachStep step)
    {
        if (!TutorialTips.WillShow(step)) yield break;
        bool done = false;
        Show(step, () => done = true);
        while (!done) yield return null;
    }

    /// <summary>Shows the step, calling onClosed when dismissed (immediately if it will not show).</summary>
    public void Show(CoachStep step, Action onClosed)
    {
        if (!TutorialTips.WillShow(step)) { onClosed?.Invoke(); return; }
        if (_current != null) Close(false);   // never stack; release the previous waiter

        _current = step;
        _onClosed = onClosed;
        _shownAt = Time.unscaledTime;
        _title.text = step.title;
        _body.text = step.body;
        _root.SetActive(true);
        LayoutNow();
    }

    // ────────────────────────────────────────────────────────────── internals

    private void Close(bool skipAll)
    {
        CoachStep step = _current;
        Action cb = _onClosed;
        _current = null;
        _onClosed = null;
        if (step != null) TutorialTips.MarkSeen(step.id);
        if (skipAll) TutorialTips.SkipAll = true;
        _root.SetActive(false);
        cb?.Invoke();
    }

    private void OnUnderstood()
    {
        if (_current == null || Time.unscaledTime - _shownAt < understoodDelay) return;
        Close(false);
    }

    private void OnSkip()
    {
        if (_current == null || Time.unscaledTime - _shownAt < understoodDelay) return;
        Close(true);
    }

    void Update()
    {
        if (_current == null) return;
        LayoutNow();

        bool ready = Time.unscaledTime - _shownAt >= understoodDelay;
        _understood.interactable = ready;
        _skip.interactable = ready;
        float a = ready ? 1f : 0.55f;
        _understoodImg.color = new Color(1f, 1f, 1f, a);
        // Skip is the secondary action: same art, slightly muted so Understood reads as primary.
        _skipImg.color = new Color(0.82f, 0.78f, 0.72f, a);
    }

    private void LayoutNow()
    {
        float sf = Mathf.Max(_canvas.scaleFactor, 0.0001f);
        float sw = Mathf.Max(Screen.width, 1), sh = Mathf.Max(Screen.height, 1);
        Rect safe = Screen.safeArea;
        if (safe.width <= 0f || safe.height <= 0f) safe = new Rect(0, 0, sw, sh);
        float margin = 12f * sf;
        float now = Time.unscaledTime;

        float appear = Mathf.Clamp01((now - _shownAt) / 0.18f);
        float ease = 1f - (1f - appear) * (1f - appear);
        _cardGroup.alpha = ease;

        _dimMat.SetVector(SizeId, new Vector4(sw, sh, 0f, 0f));
        _dimMat.SetColor(ColorId, new Color(dimColor.r, dimColor.g, dimColor.b, dimColor.a * ease));
        _dimMat.SetFloat(RadiusId, 22f * sf);
        _dimMat.SetFloat(FeatherId, 10f * sf);
        var rim = new Color(0.83f, 0.66f, 0.30f, (0.55f + 0.45f * Mathf.Sin(now * 4f)) * ease);
        _dimMat.SetColor(RimColorId, rim);

        Vector2 cardPx = cardSize * sf;
        Rect? maybeTarget = _current.target != null ? _current.target() : null;

        if (maybeTarget.HasValue)
        {
            Rect t = maybeTarget.Value;
            float pad = holePadding * sf;
            Rect hole = Rect.MinMaxRect(t.xMin - pad, t.yMin - pad, t.xMax + pad, t.yMax + pad);
            _dimMat.SetFloat(HoleOnId, 1f);
            _dimMat.SetVector(HoleId, new Vector4(hole.xMin / sw, hole.yMin / sh, hole.xMax / sw, hole.yMax / sh));

            float gap = arrowGap * sf;
            Vector2 arrowPx = arrowSize * sf;
            // The arrow's tail tucks under the card's ornamental edge, so only ~55% of its
            // height costs vertical space. That keeps the card large even in tight spots
            // like the choice buttons on a short landscape phone.
            float reach = gap + arrowPx.y * 0.55f;
            float spaceAbove = safe.yMax - hole.yMax - reach - margin;
            float spaceBelow = hole.yMin - safe.yMin - reach - margin;
            bool cardAbove = spaceAbove >= spaceBelow;
            float space = cardAbove ? spaceAbove : spaceBelow;

            // Spacing is measured against the VISIBLE board art, not the image rect: the board
            // sprite has transparent bands (ART_BOTTOM / ART_TOP) that would otherwise leave the
            // card floating well away from its arrow.
            float artFrac = 1f - ART_TOP - ART_BOTTOM;
            float scale = Mathf.Clamp(space / (cardPx.y * artFrac), 0.5f, 1f);
            Vector2 cs = cardPx * scale;

            // Card always sits on the horizontal centre of the screen, for symmetry.
            float cx = safe.center.x;
            float cy = cardAbove ? hole.yMax + reach - cs.y * ART_BOTTOM + cs.y * 0.5f
                                 : hole.yMin - reach + cs.y * ART_TOP - cs.y * 0.5f;
            cy = Mathf.Clamp(cy, safe.yMin + margin + cs.y * (0.5f - ART_BOTTOM),
                                 safe.yMax - margin - cs.y * (0.5f - ART_TOP));
            _cardRt.anchoredPosition = new Vector2(cx, cy) / sf;
            _cardRt.localScale = Vector3.one * scale * (0.92f + 0.08f * ease);

            // Arrow: over the target, but kept within the card's span when both are possible
            // so it visibly connects the card to what it is explaining.
            float half = arrowPx.x * 0.5f;
            float lo = Mathf.Max(hole.xMin + half, cx - cs.x * 0.40f);
            float hi = Mathf.Min(hole.xMax - half, cx + cs.x * 0.40f);
            float ax = lo <= hi ? Mathf.Clamp(hole.center.x, lo, hi)
                                : Mathf.Clamp(hole.center.x, hole.xMin + half, hole.xMax - half);
            float bob = (Mathf.Sin(now * 5f) * 0.5f + 0.5f) * 8f * sf;
            float ay = cardAbove ? hole.yMax + gap + arrowPx.y * 0.5f + bob
                                 : hole.yMin - gap - arrowPx.y * 0.5f - bob;
            _arrowRt.gameObject.SetActive(true);
            _arrowRt.anchoredPosition = new Vector2(ax, ay) / sf;
            _arrowRt.localEulerAngles = new Vector3(0f, 0f, cardAbove ? 180f : 0f);
            _arrowRt.GetComponent<RawImage>().color = new Color(1f, 1f, 1f, ease);
        }
        else
        {
            _dimMat.SetFloat(HoleOnId, 0f);
            _arrowRt.gameObject.SetActive(false);
            // Nothing to point at, so the whole screen is free: show the card a little larger.
            float artFrac = 1f - ART_TOP - ART_BOTTOM;
            float scale = Mathf.Min(1.1f, (safe.height - margin * 2f) / (cardPx.y * artFrac), (safe.width - margin * 2f) / cardPx.x);
            // Centre the VISIBLE group (board + button row), not the image rect with its empty bands.
            float visibleMid = (ART_BOTTOM + (1f - ART_TOP)) * 0.5f;
            Vector2 centre = safe.center + new Vector2(0f, (0.5f - visibleMid) * cardPx.y * scale);
            _cardRt.anchoredPosition = centre / sf;
            _cardRt.localScale = Vector3.one * scale * (0.92f + 0.08f * ease);
        }

        // uGUI snapshots a material's values when it batches; without this the dim keeps
        // whatever it had on the first frame (fully transparent, mid fade-in).
        _dimImg.SetMaterialDirty();
    }

    private void Build()
    {
        // Canvas
        var canvasGo = new GameObject("TutorialCoach_Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasGo.transform.SetParent(transform, false);
        _canvas = canvasGo.GetComponent<Canvas>();
        _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        _canvas.sortingOrder = sortingOrder;
        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        _root = new GameObject("Root", typeof(RectTransform));
        _root.transform.SetParent(canvasGo.transform, false);
        Stretch((RectTransform)_root.transform);

        // Dim with spotlight hole. Raycast target = swallows every tap underneath.
        var dimGo = new GameObject("Dim", typeof(RectTransform), typeof(Image));
        dimGo.transform.SetParent(_root.transform, false);
        _dimRt = (RectTransform)dimGo.transform;
        Stretch(_dimRt);
        var dimImg = dimGo.GetComponent<Image>();
        _dimImg = dimImg;
        Material baseMat = spotlightMaterial;
        if (baseMat == null)
        {
            Shader sh = Shader.Find("LAMPARA/UI/TutorialSpotlight");
            baseMat = sh != null ? new Material(sh) : null;
        }
        _dimMat = baseMat != null ? new Material(baseMat) : new Material(Shader.Find("UI/Default"));
        dimImg.material = _dimMat;
        dimImg.color = Color.white;
        dimImg.raycastTarget = true;

        // Card
        var cardGo = new GameObject("Card", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
        cardGo.transform.SetParent(_root.transform, false);
        _cardRt = (RectTransform)cardGo.transform;
        _cardRt.anchorMin = _cardRt.anchorMax = Vector2.zero;
        _cardRt.pivot = new Vector2(0.5f, 0.5f);
        _cardRt.sizeDelta = cardSize;
        _cardGroup = cardGo.GetComponent<CanvasGroup>();
        var cardImg = cardGo.GetComponent<Image>();
        if (boardSprite != null) { cardImg.sprite = boardSprite; cardImg.color = Color.white; }
        else cardImg.color = new Color(0.90f, 0.82f, 0.62f, 1f);
        cardImg.raycastTarget = true;
        var art = Lampara.Achievements.AchievementArt.Instance;
        bool parchment = UseParchmentCard(cardImg, art);

        // Measured from the board art: the parchment runs from 21% to ~90% of the card height
        // (the bottom frame and its centre flourish are thicker). Everything sits inside that.
        // Verified in the Game view: the top border covers the upper ~18%, so the title band
        // stops at 80% or its tall script capitals get cut by the frame.
        _title = MakeText(_cardRt, "Title", new Vector2(0.13f, 0.655f), new Vector2(0.87f, 0.80f), 52f, FontStyles.Normal);
        _title.enableAutoSizing = true;
        _title.fontSizeMin = 34f;
        _title.fontSizeMax = 52f;
        // RectTransform Bottom = -50: extends the title band down so the title sits lower on the board
        _title.rectTransform.offsetMin = new Vector2(_title.rectTransform.offsetMin.x, -50f);

        // Buttons no longer live on the parchment, so the body gets the whole lower area.
        _body = MakeText(_cardRt, "Body", new Vector2(0.13f, 0.25f), new Vector2(0.87f, 0.655f), 40f, FontStyles.Normal);
        _body.enableAutoSizing = true;
        _body.fontSizeMin = 26f;
        _body.fontSizeMax = 42f;
        _body.textWrappingMode = TextWrappingModes.Normal;

        // Button row below the board, mirrored about the card centre: [ Skip Tips ]  [ Understood ]
        float offset = BTN_W * 0.5f + BTN_ROW_GAP * 0.5f;
        float btnY = BTN_CENTER_Y - BTN_H * 0.5f;   // MakeButton pivots at the bottom edge
        _skip = MakeButton("SkipTips", "Skip Tips", -offset, btnY, BTN_W, BTN_H, out _skipImg);
        _skip.onClick.AddListener(OnSkip);
        _understood = MakeButton("Understood", "Understood", offset, btnY, BTN_W, BTN_H, out _understoodImg);
        _understood.onClick.AddListener(OnUnderstood);

        if (parchment)
        {
            // the parchment card is wider inside than the old plate; ink like every other card
            _title.rectTransform.anchorMin = new Vector2(0.08f, _title.rectTransform.anchorMin.y);
            _title.rectTransform.anchorMax = new Vector2(0.92f, _title.rectTransform.anchorMax.y);
            _body.rectTransform.anchorMin = new Vector2(0.08f, _body.rectTransform.anchorMin.y);
            _body.rectTransform.anchorMax = new Vector2(0.92f, _body.rectTransform.anchorMax.y);
            _title.color = Lampara.UI.UiCard.TitleInk;   // Fix_DQ: light on the dark card
            _body.color = Lampara.UI.UiCard.Ink;
        }

        // Arrow, created last so it draws over the card edge it tucks under.
        _arrowTex = BuildArrowTexture(96, 128);
        var arrowGo = new GameObject("Arrow", typeof(RectTransform), typeof(RawImage));
        arrowGo.transform.SetParent(_root.transform, false);
        _arrowRt = (RectTransform)arrowGo.transform;
        _arrowRt.anchorMin = _arrowRt.anchorMax = Vector2.zero;
        _arrowRt.pivot = new Vector2(0.5f, 0.5f);
        _arrowRt.sizeDelta = arrowSize;
        var raw = arrowGo.GetComponent<RawImage>();
        raw.texture = _arrowTex;
        raw.raycastTarget = false;
    }

    /// <summary>
    /// The game's parchment card (the notices, the privacy card and the AR briefing use it) in place of the gold
    /// stone plate (Fix_AT). It fills the band the plate's art covered, so the placement above stays right.
    /// </summary>
    private static bool UseParchmentCard(Image cardImg, Lampara.Achievements.AchievementArt art)
    {
        if (art == null || art.cardFill == null || art.cardFrame == null) return false;
        cardImg.sprite = null;
        cardImg.color = new Color(0f, 0f, 0f, 0f);   // still takes the taps
        var band = new GameObject("Parchment Card", typeof(RectTransform));
        var rt = (RectTransform)band.transform;
        rt.SetParent(cardImg.transform, false);
        rt.SetAsFirstSibling();
        rt.anchorMin = new Vector2(0f, BOARD_ART_BOTTOM);
        rt.anchorMax = new Vector2(1f, 1f - ART_TOP);
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        Lampara.UI.UiCard.Back(rt);   // Fix_DQ: the universal card
        return true;
    }

    private Button MakeButton(string goName, string label, float x, float y, float w, float h, out Image image)
    {
        var go = new GameObject(goName, typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(_cardRt, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
        rt.pivot = new Vector2(0.5f, 0f);
        rt.anchoredPosition = new Vector2(x, y);
        rt.sizeDelta = new Vector2(w, h);
        image = go.GetComponent<Image>();
        if (buttonSprite != null) { image.sprite = buttonSprite; image.preserveAspect = true; }
        else image.color = new Color(0.83f, 0.66f, 0.30f, 1f);
        var btn = go.GetComponent<Button>();
        btn.transition = Selectable.Transition.None;
        var t = MakeText(rt, "Label", Vector2.zero, Vector2.one, 34f, FontStyles.Normal);
        t.text = label;
        t.enableAutoSizing = true;
        t.fontSizeMin = 24f;
        t.fontSizeMax = 34f;
        // keep the label inside the ornate end-caps of the button art
        t.margin = new Vector4(w * 0.16f, 0f, w * 0.16f, 0f);
        if (Lampara.UI.UiCard.Dark)   // Fix_DQ: the game's button plates on the dark card (Understood = the warm one)
        {
            image.sprite = null;
            image.preserveAspect = false;
            image.color = Color.white;
            Lampara.UI.ButtonPlate.Style(image, t, primary: goName == "Understood");
        }
        return btn;
    }

    private TextMeshProUGUI MakeText(RectTransform parent, string goName, Vector2 aMin, Vector2 aMax, float size, FontStyles style)
    {
        var go = new GameObject(goName, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = aMin;
        rt.anchorMax = aMax;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        var t = go.GetComponent<TextMeshProUGUI>();
        if (font != null) t.font = font;
        t.fontSharedMaterial = GetSolidTextMaterial(t.font);
        t.fontSize = size;
        t.fontStyle = style;
        t.color = textColor;
        t.alignment = TextAlignmentOptions.Center;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.raycastTarget = false;
        return t;
    }

    /// <summary>
    /// The shared Luminari material thins the glyphs (negative Face Dilate) and adds a soft
    /// underlay, which washes black text out to grey on the parchment. The coach uses its own
    /// copy with full-weight faces and no underlay so the text reads as solid black.
    /// </summary>
    private Material GetSolidTextMaterial(TMP_FontAsset fontAsset)
    {
        if (_textMat != null) return _textMat;
        if (fontAsset == null || fontAsset.material == null) return null;

        _textMat = new Material(fontAsset.material) { name = "TutorialCoach_SolidText" };
        _textMat.SetFloat(ShaderUtilities.ID_FaceDilate, 0f);
        _textMat.SetColor(ShaderUtilities.ID_FaceColor, Color.white);
        _textMat.DisableKeyword(ShaderUtilities.Keyword_Underlay);
        return _textMat;
    }

    private static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }

    /// <summary>Upward-pointing gold arrow with a dark outline, antialiased by supersampling.</summary>
    private static Texture2D BuildArrowTexture(int w, int h)
    {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        Color outline = new Color(0.16f, 0.09f, 0.04f, 1f);
        Color goldTop = new Color(0.98f, 0.82f, 0.45f, 1f);
        Color goldBottom = new Color(0.80f, 0.58f, 0.24f, 1f);
        const int SS = 3;
        var px = new Color[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int inOuter = 0, inInner = 0;
                for (int sy = 0; sy < SS; sy++)
                    for (int sx = 0; sx < SS; sx++)
                    {
                        float u = (x + (sx + 0.5f) / SS) / w;
                        float v = (y + (sy + 0.5f) / SS) / h;
                        if (InArrow(u, v, 0f)) inOuter++;
                        if (InArrow(u, v, 0.06f)) inInner++;
                    }
                float outerA = inOuter / (float)(SS * SS);
                float innerA = inInner / (float)(SS * SS);
                Color gold = Color.Lerp(goldBottom, goldTop, y / (float)h);
                Color c = Color.Lerp(outline, gold, innerA / Mathf.Max(outerA, 0.0001f));
                c.a = outerA;
                px[y * w + x] = c;
            }
        tex.SetPixels(px);
        tex.Apply(false, true);
        return tex;
    }

    // Arrow shape in 0..1 space, shrunk inward by `inset` for the fill layer.
    private static bool InArrow(float u, float v, float inset)
    {
        // Head: triangle (0.5,1) (0.02,0.46) (0.98,0.46)
        Vector2 a = new Vector2(0.5f, 1f - inset * 1.4f);
        Vector2 b = new Vector2(0.02f + inset * 1.6f, 0.46f + inset * 0.6f);
        Vector2 c = new Vector2(0.98f - inset * 1.6f, 0.46f + inset * 0.6f);
        if (InTri(new Vector2(u, v), a, b, c)) return true;
        // Shaft
        return u >= 0.33f + inset && u <= 0.67f - inset && v >= inset && v <= 0.50f;
    }

    private static bool InTri(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
    {
        float d1 = (p.x - b.x) * (a.y - b.y) - (a.x - b.x) * (p.y - b.y);
        float d2 = (p.x - c.x) * (b.y - c.y) - (b.x - c.x) * (p.y - c.y);
        float d3 = (p.x - a.x) * (c.y - a.y) - (c.x - a.x) * (p.y - a.y);
        bool neg = d1 < 0 || d2 < 0 || d3 < 0;
        bool pos = d1 > 0 || d2 > 0 || d3 > 0;
        return !(neg && pos);
    }
}
