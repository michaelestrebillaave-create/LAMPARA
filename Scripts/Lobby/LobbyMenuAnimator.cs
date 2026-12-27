using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Lampara.Achievements;
using Lampara.Glossary;
using Lampara.Settings;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Lampara.Lobby
{
    /// <summary>
    /// Brings the Lobby menu to life.
    ///
    /// 1. Entrance (about 1.2 s, once per visit): the LAMPARA logo drops in and a gold shine crosses the
    ///    letters, the buttons rise into place one after another, the book icon pops in. A tap skips it.
    /// 2. Idle: the logo floats gently, a thin gold glint crosses a random button every few seconds, and the
    ///    main button (Start / Resume) glows softly.
    /// 3. Panels: while the Quest Map, Logros, Options or the book is open, the logo and buttons slide out of
    ///    the way, and slide back when it closes.
    ///
    /// Buttons stay usable throughout. Unscaled time with a capped step.
    /// </summary>
    public class LobbyMenuAnimator : MonoBehaviour
    {
        [Header("Parts (found by name when empty)")]
        public RectTransform logo;
        public RectTransform[] buttons = new RectTransform[0];   // top to bottom; the first is the main button
        public RectTransform bookButton;
        public GameObject[] panels = new GameObject[0];          // scene panels that cover the menu

        [Header("Art")]
        public Sprite glowSprite;      // 9-sliced soft glow (Quest Map kit)
        public Sprite buttonSprite;    // the button plaque, used as the glint mask
        public bool showMainButtonGlow = true; // keep the halo optional for object-shaped Lobby buttons (Fix_DR)

        [Header("Feel")]
        public float logoFloatPixels = 7f;
        public float logoFloatSeconds = 4.2f;
        public Vector2 glintEverySeconds = new Vector2(3.2f, 5.5f);

        private const float ENTRANCE_END = 1.35f;

        private float time, idleTime, glintTimer, glintTime = -1f, hide;
        private int glintIndex = -1, heldFrames;
        private bool entranceDone, bookRestored;

        private CanvasGroup logoGroup;
        private Vector2 logoPos;
        private Vector3 logoScale;
        private RectTransform logoShine;
        private readonly List<Part> parts = new List<Part>();
        private Image mainGlow;
        private Vector2 bookPos;

        private class Part
        {
            public RectTransform rt;
            public CanvasGroup group;
            public Vector2 basePos;
            public RectTransform glint;
        }

        private void Awake()
        {
            EntranceClock = 0f; EntranceFinished = false; Covered = false;   // a fresh visit
            FindParts();
            if (logo != null)
            {
                logoGroup = GetOrAdd<CanvasGroup>(logo.gameObject);
                logoPos = logo.anchoredPosition;
                logoScale = logo.localScale;
                logoShine = BuildShine(logo, logo.GetComponent<Image>(), 0.26f, 1.6f);
            }
            for (int i = 0; i < buttons.Length; i++)
            {
                var b = buttons[i];
                if (b == null) continue;
                var part = new Part { rt = b, group = GetOrAdd<CanvasGroup>(b.gameObject), basePos = b.anchoredPosition };
                part.glint = BuildShine(b, b.GetComponent<Image>(), 0.18f, 1.25f);   // the glint follows each button's own plate (Fix_DD)
                parts.Add(part);
            }
            if (showMainButtonGlow && parts.Count > 0 && glowSprite != null)
            {
                var main = parts[0].rt;
                mainGlow = new GameObject("MainButtonGlow", typeof(RectTransform)).AddComponent<Image>();
                var g = mainGlow.rectTransform;
                g.SetParent(main.parent, false);
                g.SetSiblingIndex(main.GetSiblingIndex());
                g.anchorMin = main.anchorMin;
                g.anchorMax = main.anchorMax;
                g.pivot = main.pivot;
                g.sizeDelta = main.sizeDelta + new Vector2(70f, 64f);
                g.anchoredPosition = main.anchoredPosition;
                mainGlow.sprite = glowSprite;
                mainGlow.type = Image.Type.Sliced;
                mainGlow.pixelsPerUnitMultiplier = 2.4f;
                mainGlow.raycastTarget = false;
                mainGlow.color = new Color(1f, 0.8f, 0.35f, 0f);
            }
            if (bookButton != null)
            {
                bookPos = bookButton.anchoredPosition;
                // the book's own entrance (GlossaryHudHalo): turns from its spine and lands after the buttons
                Lampara.Glossary.GlossaryHudHalo.PlayEntrance(bookButton, 0.85f);
            }
            glintTimer = Random.Range(glintEverySeconds.x, glintEverySeconds.y);
            Apply();
        }

        private void FindParts()
        {
            var root = transform;
            if (logo == null)
            {
                // the LAMPARA logo image sits under LobbyPanel/Image
                foreach (var img in root.GetComponentsInChildren<Image>(true))
                    if (img.sprite != null && img.sprite.name.StartsWith("ChatGPT Image May 23, 2026, 04_29_35 PM")) { logo = img.rectTransform; break; }
            }
            if (buttons == null || buttons.Length == 0)
            {
                var list = new List<RectTransform>();
                // The last one was renamed when Log Out became Exit; both names are looked for so the
                // button keeps rising with the others whichever name a scene still uses.
                foreach (var n in new[] { "Button_PlayGame", "Button_Artifacts", "Button_Acheivements",
                                          "Button_Options", "Button_Exit", "Button_Logout" })
                {
                    var t = root.Find(n);
                    if (t != null) list.Add((RectTransform)t);
                }
                buttons = list.ToArray();
            }
            if (bookButton == null) bookButton = root.Find("GlossaryButton") as RectTransform;
            if (panels == null || panels.Length == 0)
            {
                var list = new List<GameObject>();
                foreach (var n in new[] { "QuestMapPanel", "BagPanel", "CurrentQuestPanel", "Settings Panel", "Leaderboard", "LoadingScreen" })
                {
                    var t = root.Find(n);
                    if (t != null) list.Add(t.gameObject);
                }
                panels = list.ToArray();
            }
            if (buttonSprite == null && buttons.Length > 0)
            {
                var img = buttons[0] != null ? buttons[0].GetComponent<Image>() : null;
                if (img != null) buttonSprite = img.sprite;
            }
        }

        /// <summary>A soft slanted light bar clipped to the target's own shape, moved by SetShine.</summary>
        private RectTransform BuildShine(RectTransform target, Image shapeSource, float widthFraction, float alpha)
        {
            var sprite = shapeSource != null ? shapeSource.sprite : buttonSprite;
            if (sprite == null || glowSprite == null) return null;
            var mask = new GameObject("ShineMask", typeof(RectTransform)).AddComponent<Image>();
            var m = mask.rectTransform;
            m.SetParent(target, false);
            m.anchorMin = Vector2.zero;
            m.anchorMax = Vector2.one;
            m.offsetMin = m.offsetMax = Vector2.zero;
            mask.sprite = sprite;
            mask.raycastTarget = false;
            if (shapeSource != null)
            {
                mask.preserveAspect = shapeSource.preserveAspect;
                mask.type = shapeSource.type;   // sliced button plates (Fix_DD)
                mask.pixelsPerUnitMultiplier = shapeSource.pixelsPerUnitMultiplier;
            }
            mask.gameObject.AddComponent<Mask>().showMaskGraphic = false;

            var bar = new GameObject("Shine", typeof(RectTransform)).AddComponent<Image>();
            var r = bar.rectTransform;
            r.SetParent(m, false);
            r.anchorMin = new Vector2(0f, 0f);
            r.anchorMax = new Vector2(0f, 1f);
            r.pivot = new Vector2(0.5f, 0.5f);
            r.sizeDelta = new Vector2(0f, 0f);
            r.localRotation = Quaternion.Euler(0f, 0f, -18f);
            bar.sprite = glowSprite;
            bar.type = Image.Type.Sliced;
            bar.pixelsPerUnitMultiplier = 3f;
            bar.raycastTarget = false;
            bar.color = new Color(1f, 0.93f, 0.72f, 0f);
            r.gameObject.SetActive(false);
            r.SetAsLastSibling();
            r.name = "Shine";
            // remember how wide and bright this shine should be
            r.sizeDelta = new Vector2(m.rect.width * widthFraction, m.rect.height * 0.6f);
            bar.color = new Color(1f, 0.93f, 0.72f, Mathf.Clamp01(alpha * 0.5f));
            return r;
        }

        /// <summary>Places a shine at progress p (0 = before the left edge, 1 = past the right edge).</summary>
        private static void SetShine(RectTransform shine, float p)
        {
            if (shine == null) return;
            var area = (RectTransform)shine.parent;
            float w = area.rect.width;
            bool on = p > 0f && p < 1f;
            if (shine.gameObject.activeSelf != on) shine.gameObject.SetActive(on);
            if (!on) return;
            shine.sizeDelta = new Vector2(Mathf.Max(shine.sizeDelta.x, 10f), area.rect.height * 0.6f);
            shine.anchoredPosition = new Vector2(Mathf.Lerp(-w * 0.2f, w * 1.2f, p), 0f);
            var img = shine.GetComponent<Image>();
            var c = img.color;
            c.a = 0.75f * Mathf.Sin(p * Mathf.PI);
            img.color = c;
        }

        private void Update()
        {
            // hold the first frames: a scene load reports a long first delta
            if (heldFrames++ < 2) { Apply(); return; }
            float dt = Mathf.Min(Time.unscaledDeltaTime, 1f / 15f);
            time += dt;
            EntranceClock = time;
            EntranceFinished = entranceDone;

            if (!entranceDone)
            {
                if (time >= ENTRANCE_END || TapPressed()) { entranceDone = true; time = ENTRANCE_END; }
            }
            else
            {
                idleTime += dt;
                glintTimer -= dt;
                if (glintTimer <= 0f && glintTime < 0f && hide < 0.01f && parts.Count > 0)
                {
                    glintIndex = Random.Range(0, parts.Count);
                    glintTime = 0f;
                    glintTimer = Random.Range(glintEverySeconds.x, glintEverySeconds.y);
                }
                if (glintTime >= 0f)
                {
                    glintTime += dt;
                    if (glintTime > 0.9f) { glintTime = -1f; }
                }
            }

            Covered = MenuCovered();
            float target = Covered ? 1f : 0f;
            hide = Mathf.MoveTowards(hide, target, dt / 0.22f);
            Apply();
        }

        /// <summary>True while a panel (Quest Map, Logros, Options, the book...) covers the Lobby menu; other Lobby
        /// pieces such as the leaderboard scroll step aside with the menu.</summary>
        public static bool Covered { get; private set; }

        /// <summary>The menu entrance clock (seconds, same capped step as the menu uses) and whether it has ended,
        /// so pieces added from code can come in after the buttons and skip with them.</summary>
        public static float EntranceClock { get; private set; }
        public static bool EntranceFinished { get; private set; }

        private bool MenuCovered()
        {
            if (AchievementsPanel.IsOpen || SettingsPanel.IsOpen || GlossaryService.IsOpen) return true;
            foreach (var p in panels) if (p != null && p.activeInHierarchy) return true;
            return false;
        }

        private static bool TapPressed()
        {
#if ENABLE_INPUT_SYSTEM
            return Pointer.current != null && Pointer.current.press.wasPressedThisFrame;
#else
            return Input.GetMouseButtonDown(0);
#endif
        }

        private void Apply()
        {
            float t = time;
            float hideEase = hide * hide * (3f - 2f * hide);

            // logo: drops in, then floats; slides up while a panel is open
            if (logo != null)
            {
                float p = Mathf.Clamp01(t / 0.6f);
                float drop = Mathf.LerpUnclamped(90f, 0f, EaseOutBack(p, 1.3f));
                float bob = entranceDone ? Mathf.Sin(idleTime * Mathf.PI * 2f / logoFloatSeconds) * logoFloatPixels : 0f;
                logo.anchoredPosition = logoPos + new Vector2(0f, drop + bob + 60f * hideEase);
                float s = Mathf.Lerp(0.92f, 1f, EaseOut(p));
                logo.localScale = new Vector3(logoScale.x * s, logoScale.y * s, logoScale.z);
                logoGroup.alpha = Mathf.Clamp01(p * 1.8f) * (1f - hideEase);
                SetShine(logoShine, entranceDone ? 0f : Mathf.Clamp01((t - 0.55f) / 0.75f));
            }

            // buttons rise one after another; hide downward while a panel is open
            for (int i = 0; i < parts.Count; i++)
            {
                var part = parts[i];
                float p = Mathf.Clamp01((t - 0.3f - i * 0.08f) / 0.45f);
                float rise = Mathf.LerpUnclamped(-70f, 0f, EaseOutBack(p, 1.5f));
                part.rt.anchoredPosition = part.basePos + new Vector2(0f, rise - 40f * hideEase);
                part.group.alpha = Mathf.Clamp01(p * 2f) * (1f - hideEase);
                part.group.interactable = part.group.blocksRaycasts = hide < 0.5f;
                SetShine(part.glint, i == glintIndex && glintTime >= 0f ? glintTime / 0.9f : 0f);
            }
            if (mainGlow != null && parts.Count > 0)
            {
                float appear = Mathf.Clamp01((t - 0.9f) / 0.4f);
                float pulse = 0.5f + 0.5f * Mathf.Sin(idleTime * 2.2f);
                mainGlow.color = new Color(1f, 0.8f, 0.35f, appear * (0.28f + 0.3f * pulse) * (1f - hideEase));
                mainGlow.rectTransform.anchoredPosition = parts[0].rt.anchoredPosition;
            }

            // The book icon plays its own entrance (GlossaryHudHalo.PlayEntrance, started above): it stays in its
            // place, hidden edge-on until its turn, so it never waits in view. A tap that skips the menu entrance
            // skips the book's too.
            if (bookButton != null && !bookRestored && entranceDone)
            {
                bookButton.anchoredPosition = bookPos;
                Lampara.Glossary.GlossaryHudHalo.FinishEntrance(bookButton);
                bookRestored = true;
            }
        }

        private static T GetOrAdd<T>(GameObject go) where T : Component
        {
            var c = go.GetComponent<T>();
            return c != null ? c : go.AddComponent<T>();
        }

        private static float EaseOut(float x) => 1f - (1f - x) * (1f - x) * (1f - x);
        private static float EaseOutBack(float x, float c1)
        {
            float c3 = c1 + 1f, y = x - 1f;
            return 1f + c3 * y * y * y + c1 * y * y;
        }
    }
}
