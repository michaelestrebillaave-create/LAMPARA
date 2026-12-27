using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Lampara.Glossary;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Opening and closing animation for the Lobby's Quest Map panel.
///
/// Opening ("soft unfold", Fix_DH): the backdrop dims, the board fades in while growing gently from 94% and rising a
/// little (no squash, no bounce, so the art and the texts never stretch), the title settles and its gold rules draw
/// outward, then the seven cards fade in with a small lift in a ripple that starts at the player's current quest, and
/// the Close button comes last. One easing for everything (ease-out quint); fades follow the movement. A tap during
/// the opening finishes it at once. Closing: a quick fade with a slight shrink.
///
/// Runs whenever the panel is switched on (LobbyManager.OnClickArtifactBag). LobbyManager.CloseQuestMap
/// calls Close() instead of switching it off directly. Uses unscaled time with a capped step, so a slow
/// first frame never skips the animation.
/// </summary>
[DefaultExecutionOrder(100)]   // after QuestMapManager.LateUpdate, which sets the board's fit-to-screen scale
public class QuestMapPanelAnimator : MonoBehaviour
{
    [Tooltip("The board inside the panel (holds the header, the chapter grid and the Close button).")]
    public RectTransform board;
    [Tooltip("Supplies the board's fit-to-screen scale.")]
    public QuestMapManager manager;

    [Header("Timing (seconds)")]
    [Range(0.2f, 1.2f)] public float boardFadeDuration = 0.42f;
    [Range(0.15f, 0.8f)] public float cardFadeDuration = 0.36f;
    [Tooltip("Delay between one ring of the ripple and the next")]
    [Range(0f, 0.2f)] public float rippleStagger = 0.05f;
    [Range(0.1f, 0.6f)] public float closeFadeDuration = 0.2f;

    private const float CardsStart = 0.24f;   // the first card starts while the board is still settling

    [Header("Sound")]
    public AudioClip openClip;
    public AudioClip closeClip;
    public bool usePlaceholderSounds = true;
    [Range(0f, 1f)] public float volume = 0.7f;

    private const int MainQuests = 7;

    private enum Phase { Idle, Opening, Closing }
    private Phase phase = Phase.Idle;
    private float time;
    private int heldFrames;

    private bool cached;
    private Image dim;
    private float dimAlpha;
    private CanvasGroup panelGroup, boardGroup, headerGroup, closeGroup;
    private RectTransform header, closeButton;
    private Vector2 headerPos, boardPos;
    private CanvasGroup subGroup;
    private readonly List<float> cardDelays = new List<float>();
    private int rippleFor = -1;
    private readonly List<RectTransform> rules = new List<RectTransform>();
    private readonly List<RectTransform> diamonds = new List<RectTransform>();
    private readonly List<CardParts> cards = new List<CardParts>();
    private AudioSource audioSource;
    private AudioClip placeholderOpen, placeholderClose;

    private class CardParts
    {
        public readonly List<RectTransform> parts = new List<RectTransform>();
        public readonly List<Vector2> basePositions = new List<Vector2>();
        public readonly List<Vector3> baseScales = new List<Vector3>();   // Fix_DM: QuestMapManager enlarges the nodes (nodeScale); keep it
        public readonly List<CanvasGroup> groups = new List<CanvasGroup>();
    }

    private float LastCardDelay
    {
        get { float m = 0f; foreach (var d in cardDelays) m = Mathf.Max(m, d); return m; }
    }

    private float CloseButtonStart => CardsStart + LastCardDelay + cardFadeDuration * 0.5f;
    private float OpenLength => CloseButtonStart + 0.3f;   // the map can be used from here on

    // Fix_EM: the road draws itself, a glint runs to the current quest, and its pin pulses once; this goes on after the map is usable
    private const float RouteStart = 0.34f;
    private float GlintStart => RouteStart + QuestMapRoute.RevealLength + 0.05f;
    private float PulseAt => GlintStart + QuestMapRoute.GlintLength * 0.85f;
    private float FullLength => Mathf.Max(OpenLength, PulseAt + 0.7f);
    private bool usable, pulsed;

    private void OnEnable()
    {
        Cache();
        if (board == null) return;
        phase = Phase.Opening;
        time = 0f;
        heldFrames = 0;
        usable = pulsed = false;
        panelGroup.interactable = false;
        ApplyOpening(0f);
        Play(openClip != null ? openClip : Lampara.FX.SfxFiles.Get("Sfx_QuestMapOpen"), ref placeholderOpen, 0.5f);   // Fix_EK
    }

    private void OnDisable()
    {
        // leave everything at rest, so a panel switched off mid-animation reopens cleanly
        if (cached && board != null) ApplyOpening(999f);
        phase = Phase.Idle;
    }

    /// <summary>Folds the map away, then switches the panel off.</summary>
    public void Close()
    {
        if (!isActiveAndEnabled) { gameObject.SetActive(false); return; }
        if (phase == Phase.Closing) return;
        phase = Phase.Closing;
        time = 0f;
        panelGroup.interactable = false;
        if (manager != null && manager.route != null) manager.route.SetOpening(999f, -1f);   // Fix_EM: a map closed mid-glint leaves the road at rest
        Play(closeClip != null ? closeClip : Lampara.FX.SfxFiles.Get("Sfx_QuestMapClose"), ref placeholderClose, 0.28f);   // Fix_EK
    }

    public bool IsAnimating => phase != Phase.Idle;

    private void LateUpdate()
    {
        if (board == null || phase == Phase.Idle) return;
        // hold the first frames: the frame after a panel switches on can report a long delta
        if (heldFrames++ < 1) { if (phase == Phase.Opening) ApplyOpening(0f); return; }
        time += Mathf.Min(Time.unscaledDeltaTime, 1f / 15f);

        if (phase == Phase.Opening)
        {
            if (TappedThisFrame()) time = FullLength;   // a tap finishes the opening at once
            ApplyOpening(time);
            if (!usable && time >= OpenLength) { usable = true; panelGroup.interactable = true; }
            if (!pulsed && time >= PulseAt) { pulsed = true; PulseCurrentPin(); }
            if (time >= FullLength)
            {
                ApplyOpening(999f);
                phase = Phase.Idle;
                panelGroup.interactable = true;
            }
        }
        else
        {
            float p = Mathf.Clamp01(time / closeFadeDuration);
            ApplyClosing(p);
            if (p >= 1f)
            {
                phase = Phase.Idle;
                gameObject.SetActive(false);   // OnDisable restores the resting pose
                panelGroup.interactable = true;
            }
        }
    }

    // ───────────────────────────────────────────────────────── poses

    private float FitScale => manager != null && manager.BoardFitScale > 0f ? manager.BoardFitScale : board.localScale.y;

    private void ApplyOpening(float t)
    {
        float fit = FitScale;
        UpdateRipple();

        // backdrop
        if (dim != null)
        {
            var c = dim.color;
            c.a = dimAlpha * EaseOutCubic(Mathf.Clamp01(t / 0.3f));
            dim.color = c;
        }

        // board: fades in while growing from 94% and rising 20 units
        float u = EaseOutQuint(Mathf.Clamp01((t - 0.02f) / boardFadeDuration));
        float s = Mathf.Lerp(0.94f, 1f, u);
        board.localScale = new Vector3(fit * s, fit * s, 1f);
        board.anchoredPosition = boardPos + new Vector2(0f, -20f * (1f - u));
        boardGroup.alpha = EaseOutCubic(Mathf.Clamp01((t - 0.02f) / (boardFadeDuration * 0.75f)));

        // title settles from above, the rules draw outward, the diamonds fade in
        float h = EaseOutQuint(Mathf.Clamp01((t - 0.12f) / 0.4f));
        if (headerGroup != null)
        {
            headerGroup.alpha = h;
            header.anchoredPosition = headerPos + new Vector2(0f, 14f * (1f - h));
        }
        if (subGroup != null) subGroup.alpha = EaseOutQuint(Mathf.Clamp01((t - 0.18f) / 0.4f));
        float r = EaseOutQuint(Mathf.Clamp01((t - 0.2f) / 0.45f));
        foreach (var rule in rules) rule.localScale = new Vector3(r, 1f, 1f);
        float d = EaseOutQuint(Mathf.Clamp01((t - 0.3f) / 0.35f));
        foreach (var dia in diamonds) dia.localScale = Vector3.one * Mathf.Lerp(0.6f, 1f, d);
        foreach (var dia in diamonds) { var g = dia.GetComponent<CanvasGroup>(); if (g != null) g.alpha = d; }

        // cards: fade in with a small lift, in a ripple from the current quest
        for (int i = 0; i < cards.Count; i++)
        {
            float delay = i < cardDelays.Count ? cardDelays[i] : i * rippleStagger;
            float n = Mathf.Clamp01((t - CardsStart - delay) / cardFadeDuration);
            float e = EaseOutQuint(n);
            float scale = Mathf.Lerp(0.9f, 1f, e);
            float rise = 46f * (1f - EaseOutBack(n));   // Fix_EM: each pin drops onto the map and settles (a small bounce)
            float alpha = EaseOutCubic(Mathf.Clamp01(n * 1.4f));
            var card = cards[i];
            for (int k = 0; k < card.parts.Count; k++)
            {
                card.parts[k].localScale = Vector3.Scale(card.baseScales[k], new Vector3(scale, scale, 1f));
                card.parts[k].anchoredPosition = card.basePositions[k] + new Vector2(0f, rise);
                card.groups[k].alpha = alpha;
            }
        }

        // the road draws itself from quest I, then a glint runs along it to the current quest
        var route = manager != null ? manager.route : null;
        if (route != null)
        {
            if (t >= 999f) route.SetOpening(999f, -1f);
            else route.SetOpening(t - RouteStart, t >= GlintStart ? t - GlintStart : -1f);
        }

        // Close button last
        float b = EaseOutQuint(Mathf.Clamp01((t - CloseButtonStart) / 0.3f));
        if (closeGroup != null)
        {
            closeGroup.alpha = b;
            closeButton.localScale = Vector3.one * Mathf.Lerp(0.9f, 1f, b);
        }
    }

    private void ApplyClosing(float p)
    {
        float fit = FitScale;
        float e = EaseInCubic(p);
        if (dim != null)
        {
            var c = dim.color;
            c.a = dimAlpha * (1f - EaseInCubic(Mathf.Clamp01((p - 0.1f) / 0.9f)));
            dim.color = c;
        }
        float s = Mathf.Lerp(1f, 0.97f, e);
        board.localScale = new Vector3(fit * s, fit * s, 1f);
        board.anchoredPosition = boardPos;
        boardGroup.alpha = 1f - e;
    }

    /// <summary>
    /// Card delays for the ripple: the current quest's card first, then the others by their distance from it
    /// (cards at about the same distance appear together). Story finished or unknown: reading order.
    /// </summary>
    private void UpdateRipple()
    {
        int current = manager != null ? manager.CurrentMainQuest : 0;
        if (current == rippleFor && cardDelays.Count == cards.Count) return;
        rippleFor = current;
        cardDelays.Clear();
        if (current < 1 || current > cards.Count)
        {
            for (int i = 0; i < cards.Count; i++) cardDelays.Add(i * rippleStagger);
            return;
        }
        Vector2 origin = CardCentre(current - 1);
        float step = 0f;   // distance between neighbouring cards, the ripple's "ring" width
        for (int i = 0; i < cards.Count; i++)
        {
            float dist = Vector2.Distance(CardCentre(i), origin);
            if (dist > 1f && (step <= 0f || dist < step)) step = dist;
        }
        if (step <= 0f) step = 1f;
        for (int i = 0; i < cards.Count; i++)
            cardDelays.Add(Vector2.Distance(CardCentre(i), origin) / step * rippleStagger * 1.6f);
    }

    private Vector2 CardCentre(int i)
    {
        var c = cards[i];
        return c.basePositions.Count > 0 ? c.basePositions[c.basePositions.Count - 1] : Vector2.zero;   // the _Node part
    }

    private static bool TappedThisFrame()
    {
#if ENABLE_INPUT_SYSTEM
        if (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.wasPressedThisFrame) return true;
        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) return true;
        return false;
#else
        return Input.GetMouseButtonDown(0);
#endif
    }

    // ───────────────────────────────────────────────────────── setup

    private void Cache()
    {
        if (cached) return;
        cached = true;

        if (board == null)
        {
            var found = transform.Find("Board");
            if (found != null) board = (RectTransform)found;
        }
        if (manager == null) manager = FindAnyObjectByType<QuestMapManager>(FindObjectsInactive.Include);
        if (board == null)
        {
            Debug.LogWarning("[QuestMapPanelAnimator] No board assigned; the Quest Map opens without animation.");
            return;
        }

        panelGroup = GetOrAdd<CanvasGroup>(gameObject);
        boardGroup = GetOrAdd<CanvasGroup>(board.gameObject);
        boardPos = board.anchoredPosition;
        dim = GetComponent<Image>();
        if (dim != null) dimAlpha = dim.color.a;

        foreach (Transform child in board)
        {
            string n = child.name;
            if (n == "Header")
            {
                header = (RectTransform)child;
                headerPos = header.anchoredPosition;
                headerGroup = GetOrAdd<CanvasGroup>(child.gameObject);
            }
            else if (n == "HeaderSub") subGroup = GetOrAdd<CanvasGroup>(child.gameObject);
            else if (n.StartsWith("HeaderRule")) rules.Add((RectTransform)child);
            else if (n.StartsWith("HeaderDiamond")) { diamonds.Add((RectTransform)child); GetOrAdd<CanvasGroup>(child.gameObject); }
            else if (n == "CloseButton")
            {
                closeButton = (RectTransform)child;
                closeGroup = GetOrAdd<CanvasGroup>(child.gameObject);
            }
        }
        // the rules draw outward from the title: pivot on their inner end
        foreach (var r in rules)
        {
            bool left = r.name.EndsWith("Left");
            SetPivotKeepingPlace(r, new Vector2(left ? 1f : 0f, 0.5f));
        }

        var grid = board.Find("Grid");
        for (int i = 1; grid != null && i <= MainQuests; i++)
        {
            var parts = new CardParts();
            foreach (string suffix in new[] { "_Shadow", "_Glow", "_Node" })
            {
                var part = grid.Find("MQ" + i + suffix) as RectTransform;
                if (part == null) continue;
                parts.parts.Add(part);
                parts.basePositions.Add(part.anchoredPosition);
                parts.baseScales.Add(part.localScale);
                parts.groups.Add(GetOrAdd<CanvasGroup>(part.gameObject));
            }
            if (parts.parts.Count > 0) cards.Add(parts);
        }
    }

    private static void SetPivotKeepingPlace(RectTransform rt, Vector2 pivot)
    {
        Vector2 delta = pivot - rt.pivot;
        Vector2 size = rt.rect.size;
        rt.pivot = pivot;
        rt.anchoredPosition += new Vector2(delta.x * size.x, delta.y * size.y);
    }

    private void Play(AudioClip clip, ref AudioClip placeholder, float seconds)
    {
        if (clip == null && usePlaceholderSounds)
        {
            if (placeholder == null) placeholder = GlossarySfx.Rustle(seconds);
            clip = placeholder;
        }
        if (clip == null) return;
        if (audioSource == null)
        {
            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            audioSource.ignoreListenerPause = true;
        }
        audioSource.PlayOneShot(clip, volume);
    }

    private static T GetOrAdd<T>(GameObject go) where T : Component
    {
        var c = go.GetComponent<T>();
        return c != null ? c : go.AddComponent<T>();
    }

    /// <summary>Fix_EM: when the glint reaches the player's current quest, its pin gives a ring of light and a few sparks.</summary>
    private void PulseCurrentPin()
    {
        // Fix_EO: when the map is celebrating new progress (QuestMapJuice: seals, gold dust, chime) this pulse stays quiet,
        // so a player who comes back with more progress, e.g. on a second account on the same phone, sees one set of effects
        if (Lampara.FX.QuestMapJuice.CelebratingNow) return;
        int current = manager != null ? manager.CurrentMainQuest : 0;
        if (current < 1 || current > cards.Count) return;
        var card = cards[current - 1];
        var node = card.parts[card.parts.Count - 1];
        var grid = node.parent as RectTransform;
        if (grid == null) return;
        var go = new GameObject("PinPulse", typeof(RectTransform), typeof(Image));
        go.layer = gameObject.layer;
        var rt = (RectTransform)go.transform;
        rt.SetParent(grid, false);
        rt.SetSiblingIndex(node.GetSiblingIndex());   // behind the pin
        rt.anchorMin = node.anchorMin; rt.anchorMax = node.anchorMax; rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = node.anchoredPosition;
        rt.sizeDelta = new Vector2(300f, 300f);
        var img = go.GetComponent<Image>();
        img.sprite = Lampara.FX.FXSprites.SoftDot; img.raycastTarget = false;
        img.color = new Color(1f, 0.82f, 0.4f, 0f);
        Lampara.FX.FXRunner.Run(PulseRoutine(rt, img));
        Lampara.FX.UIBurst.Burst(node, Lampara.FX.UIBurst.Gold, 12, 360f, 0.6f, 16f);
        Lampara.FX.JuiceAudio.Play(Lampara.FX.SfxFiles.Get("Sfx_StreakChime") ?? Lampara.FX.JuiceSfx.Chime(), 0.4f, 1f);
    }

    private static System.Collections.IEnumerator PulseRoutine(RectTransform rt, Image img)
    {
        float t = 0f;
        while (rt != null && t < 0.8f)
        {
            t += Lampara.FX.FXRunner.Dt;
            float k = Mathf.Clamp01(t / 0.8f);
            rt.localScale = Vector3.one * Mathf.Lerp(0.6f, 2.1f, EaseOutCubic(k));
            img.color = new Color(1f, 0.82f, 0.4f, 0.7f * (1f - k) * (1f - k));
            yield return null;
        }
        if (rt != null) Destroy(rt.gameObject);
    }

    private static float EaseOutBack(float x) { const float c1 = 1.2f, c3 = c1 + 1f; float y = x - 1f; return 1f + c3 * y * y * y + c1 * y * y; }
    private static float EaseOutCubic(float x) { float y = 1f - x; return 1f - y * y * y; }
    private static float EaseOutQuint(float x) { float y = 1f - x; return 1f - y * y * y * y * y; }
    private static float EaseInCubic(float x) => x * x * x;

#if UNITY_EDITOR
    /// <summary>Editor previews: pose the opening at a given time.</summary>
    public void PreviewOpeningAt(float t)
    {
        Cache();
        if (board != null) ApplyOpening(t);
    }

    public void PreviewRestore()
    {
        if (cached && board != null) ApplyOpening(999f);
    }
#endif
}
