using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Shows what the player is typing in a bar pinned to the top of the screen while a
/// TMP_InputField has focus.
///
/// On phones the soft keyboard covers the lower half of a landscape screen, so the field
/// being edited is hidden and the player types blind. The bar sits at the top (inside the
/// safe area), mirrors the focused field live, masks password fields unless their eye
/// toggle has switched them to plain text, and blinks a caret.
///
/// Also releases focus that Android leaves stuck on a field after the keyboard is closed
/// with the back button: the field stays "focused" with no keyboard, so tapping it again
/// does nothing until something else is tapped first.
///
/// Builds its own overlay UI at runtime, so it needs no scene wiring. Drop it on any
/// GameObject in the scene.
///
/// Used in: Auth Page.
/// </summary>
public class MobileInputPreview : MonoBehaviour
{
    [Tooltip("Show the bar in the Editor / on desktop too, for testing without a phone.")]
    public bool showOnDesktop = false;

    [Tooltip("Deselect a field whose soft keyboard has been dismissed, so the next tap reopens it.")]
    public bool releaseFocusWhenKeyboardCloses = true;

    [Tooltip("Sorting order of the overlay canvas. Must stay below the scene fader (999).")]
    public int sortingOrder = 500;

    [Tooltip("Longest run of characters shown before the start is elided.")]
    public int maxVisibleChars = 42;

    private const float BAR_HEIGHT_FRACTION = 0.15f;
    private const float KEYBOARD_GONE_GRACE = 0.35f;

    private GameObject _bar;
    private TextMeshProUGUI _label;
    private TextMeshProUGUI _value;
    private TMP_InputField _current;
    private float _keyboardGoneFor;
    private bool _keyboardWasVisible;

    void Awake()
    {
        BuildOverlay();
        _bar.SetActive(false);
    }

    void Update()
    {
        TMP_InputField field = FocusedField();
        bool active = field != null && (Application.isMobilePlatform || showOnDesktop);

        if (active != _bar.activeSelf) _bar.SetActive(active);
        if (field != _current)
        {
            _current = field;
            _keyboardWasVisible = false;
            _keyboardGoneFor = 0f;
            if (field != null) StyleFrom(field);
        }

        if (field == null) return;

        if (active) Refresh(field);

        if (releaseFocusWhenKeyboardCloses && Application.isMobilePlatform)
            ReleaseStuckFocus(field);
    }

    private static TMP_InputField FocusedField()
    {
        if (EventSystem.current == null) return null;
        GameObject sel = EventSystem.current.currentSelectedGameObject;
        if (sel == null) return null;
        var field = sel.GetComponent<TMP_InputField>();
        return field != null && field.isFocused ? field : null;
    }

    private void Refresh(TMP_InputField field)
    {
        string raw = field.text ?? string.Empty;
        string shown = field.contentType == TMP_InputField.ContentType.Password
            ? new string(field.asteriskChar, raw.Length)
            : raw;

        if (shown.Length > maxVisibleChars)
            shown = "…" + shown.Substring(shown.Length - maxVisibleChars);

        // <noparse> so a player typing "<b>" sees exactly that instead of bold text.
        bool caretOn = Mathf.Repeat(Time.unscaledTime, 1f) < 0.55f;
        _value.text = "<noparse>" + shown.Replace("</noparse>", "</no parse>") + "</noparse>"
                      + (caretOn ? "|" : "<alpha=#00>|");
    }

    private void StyleFrom(TMP_InputField field)
    {
        // Name the bar after the field so the player knows which box they are in.
        string label = field.placeholder is TMP_Text ph && !string.IsNullOrWhiteSpace(ph.text)
            ? ph.text.Trim()
            : field.name;
        _label.text = label;

        if (field.textComponent != null && field.textComponent.font != null)
        {
            _value.font = field.textComponent.font;
            _label.font = field.textComponent.font;
        }
    }

    private void ReleaseStuckFocus(TMP_InputField field)
    {
        if (TouchScreenKeyboard.visible)
        {
            _keyboardWasVisible = true;
            _keyboardGoneFor = 0f;
            return;
        }
        if (!_keyboardWasVisible) return;   // keyboard has not opened yet for this focus

        _keyboardGoneFor += Time.unscaledDeltaTime;
        if (_keyboardGoneFor < KEYBOARD_GONE_GRACE) return;

        field.DeactivateInputField();
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        _keyboardWasVisible = false;
        _keyboardGoneFor = 0f;
    }

    private void BuildOverlay()
    {
        var canvasGo = new GameObject("MobileInputPreview_Canvas", typeof(Canvas), typeof(CanvasScaler));
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = sortingOrder;
        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 1f;
        // No GraphicRaycaster: the bar is display-only and must never eat a tap.

        // Safe-area container so notches never clip the bar.
        var safe = new GameObject("SafeArea", typeof(RectTransform));
        safe.transform.SetParent(canvasGo.transform, false);
        var safeRt = (RectTransform)safe.transform;
        Rect sa = Screen.safeArea;
        safeRt.anchorMin = new Vector2(sa.xMin / Screen.width, sa.yMin / Screen.height);
        safeRt.anchorMax = new Vector2(sa.xMax / Screen.width, sa.yMax / Screen.height);
        safeRt.offsetMin = safeRt.offsetMax = Vector2.zero;

        _bar = new GameObject("Bar", typeof(RectTransform), typeof(Image));
        _bar.transform.SetParent(safe.transform, false);
        var barRt = (RectTransform)_bar.transform;
        barRt.anchorMin = new Vector2(0.18f, 1f - BAR_HEIGHT_FRACTION);
        barRt.anchorMax = new Vector2(0.82f, 1f);
        barRt.offsetMin = new Vector2(0f, 10f);
        barRt.offsetMax = new Vector2(0f, -10f);
        var bg = _bar.GetComponent<Image>();
        bg.color = new Color(0.07f, 0.05f, 0.03f, 0.92f);
        bg.raycastTarget = false;

        // Thin gold rule along the bottom edge, matching the game's gold UI trim.
        var rule = new GameObject("GoldRule", typeof(RectTransform), typeof(Image));
        rule.transform.SetParent(_bar.transform, false);
        var ruleRt = (RectTransform)rule.transform;
        ruleRt.anchorMin = new Vector2(0f, 0f);
        ruleRt.anchorMax = new Vector2(1f, 0f);
        ruleRt.pivot = new Vector2(0.5f, 0f);
        ruleRt.sizeDelta = new Vector2(0f, 4f);
        var ruleImg = rule.GetComponent<Image>();
        ruleImg.color = new Color(0.83f, 0.66f, 0.30f, 1f);
        ruleImg.raycastTarget = false;

        _label = MakeText("Label", 0.62f, 1f, 26f, new Color(0.83f, 0.66f, 0.30f, 1f));
        _value = MakeText("Value", 0f, 0.66f, 46f, new Color(0.96f, 0.92f, 0.84f, 1f));
    }

    private TextMeshProUGUI MakeText(string goName, float yMin, float yMax, float size, Color color)
    {
        var go = new GameObject(goName, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(_bar.transform, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = new Vector2(0f, yMin);
        rt.anchorMax = new Vector2(1f, yMax);
        rt.offsetMin = new Vector2(28f, 4f);
        rt.offsetMax = new Vector2(-28f, -4f);
        var t = go.GetComponent<TextMeshProUGUI>();
        t.fontSize = size;
        t.color = color;
        t.alignment = TextAlignmentOptions.MidlineLeft;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.overflowMode = TextOverflowModes.Ellipsis;
        t.raycastTarget = false;
        t.richText = true;
        return t;
    }
}
