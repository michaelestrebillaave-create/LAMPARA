using System;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Lampara.Achievements;
using Lampara.Glossary;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif
using static Lampara.Achievements.AchievementUI;

namespace Lampara.Settings
{
    /// <summary>
    /// The Options ("Opciones") screen, in the same family as Logros: the parchment board with the red title
    /// ribbon and the gold corner X, Quest Map plaques as tabs on the left, and each option on a framed
    /// parchment row.
    ///
    /// Tabs: Audio (Music, Voice and Cutscenes, Sound Effects), Gameplay (Text Speed, Vibration, Screen Shake,
    /// Achievement Pop-ups, Artifact View, Artifact Spin), Graphics (Quality, Resolution, Shadows, Frame Rate),
    /// Profile, Archives (Replay Tutorial and Watch the Prologue in the Lobby, Privacy Policy)
    /// Credits and Acknowledgements (review panel, coordinators, program head, special mention). Opened from the Lobby's Options
    /// button and from the quest Pause menu (OpenSettingsButton). Built from code with the shared art in
    /// Resources/Achievements/AchievementArt.
    /// </summary>
    public class SettingsPanel : MonoBehaviour
    {
        private static SettingsPanel current;
        public static bool IsOpen => current != null && current.phase != Phase.Closed;
        /// <summary>Fix_GD: fully open (not opening or closing): the screen guide waits for this.</summary>
        public static bool IsSettled => current != null && current.phase == Phase.Open;

        /// <summary>Closes Options if it is open (Android back button). True if it did something.</summary>
        public static bool CloseCurrent()
        {
            if (!IsOpen) return false;
            current.Close();
            return true;
        }

        /// <param name="inQuest">Hides Lobby-only options (Replay Tutorial).</param>
        public static bool Show(bool inQuest = false)
        {
            if (AchievementArt.Instance == null) return false;
            if (current == null) Create();
            current.Open(inQuest);
            return true;
        }

        private static void Create()
        {
            EnsureEventSystem();
            var go = new GameObject("SettingsPanel", typeof(RectTransform));
            go.layer = 5;
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 860;   // above quest HUD and pause menus, below achievement notifications
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 1f;
            go.AddComponent<GraphicRaycaster>();
            current = go.AddComponent<SettingsPanel>();
            current.Build();
            go.SetActive(false);
        }

        // ── layout (design units, board top-left origin; same board as Logros) ──
        private const float BOARD_W = 1800f;
        private static float BoardH => BOARD_W * 877f / 1669f;
        private static readonly Vector2 FitSize = new Vector2(1820f, 1100f);
        private const float ROW_H = 132f;
        private const float DimAlpha = 0.95f;
        private const float ScreenMargin = 16f;
        // Fix_DP: with the brass board the pages sit in its right-hand panel (x 500..1755, y 178..900)
        private float CONTENT_X => brass ? 500f : 420f;
        private float CONTENT_Y => brass ? 178f : 196f;
        private float ContentW => BOARD_W - CONTENT_X - (brass ? 45f : 70f);
        private float ContentH => BoardH - CONTENT_Y - (brass ? 46f : 56f);
        private bool brass;   // Fix_DP: the Brass Control Panel (AchievementArt.OptionsBrass)
        private Color Ink => brass ? art.achTitle : art.ink;          // light text on the dark rows
        private Color SoftInk => brass ? art.achSoft : art.inkSoft;
        private static readonly Color BrassInkOnGold = new Color(0.227f, 0.157f, 0.102f);   // 3A281A on the gold tab

        private static readonly string[] TabNames = { "Audio", "Gameplay", "Graphics", "Profile", "Archives", "Credits", "Acknowledgements" };

        private enum Phase { Closed, Opening, Open, Closing }
        private Phase phase = Phase.Closed;
        private float phaseTime, pageTime;

        private AchievementArt art;
        private CanvasGroup rootGroup, boardGroup, confirmGroup;
        private Image dim;
        private RectTransform fit, board, confirm, confirmWindow;
        private readonly List<RectTransform> pages = new List<RectTransform>();
        private readonly List<List<RectTransform>> pageRows = new List<List<RectTransform>>();
        private readonly List<TabView> tabs = new List<TabView>();
        private readonly List<Action> refreshers = new List<Action>();
        private RectTransform replayRow, prologueRow, logOutRow, guideRow, screenGuidesRow;
        private TextMeshProUGUI profileName, profileHandle, profileInitials;
        private readonly List<TextMeshProUGUI> profileStats = new List<TextMeshProUGUI>();

        // The confirm window is shared, so its wording and its action are set when it is shown.
        private TextMeshProUGUI confirmTitle, confirmBody, confirmActionLabel;
        private Action confirmAction;
        private int tabIndex;
        private bool inQuest;
        private float confirmTime = -1f;
        private bool confirmClosing;
        private AudioSource audioSource;
        private AudioClip openSound, tickSound;
        private float lastTick;

        private class TabView { public RectTransform root; public Image plaque, glow; public TextMeshProUGUI label; public Vector2 basePos; }

        // Fix_EM: a slider's fill sweeps up to its value when its page opens
        private class SliderSweep { public Slider slider; public TextMeshProUGUI percent; public Func<float> get; public int page, order; public bool settled; }
        private readonly List<SliderSweep> sweeps = new List<SliderSweep>();
        private float tabIntro = 99f;

        // ─────────────────────────────────────────────────────────── open / close

        public void Open(bool quest)
        {
            Build();
            inQuest = quest;
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            if (replayRow != null) replayRow.gameObject.SetActive(!inQuest);
            if (prologueRow != null) prologueRow.gameObject.SetActive(!inQuest);
            if (guideRow != null) guideRow.gameObject.SetActive(!inQuest && SceneManager.GetActiveScene().name == "LobbyScene");   // Fix_EN
            if (screenGuidesRow != null) screenGuidesRow.gameObject.SetActive(!inQuest && SceneManager.GetActiveScene().name == "LobbyScene");   // Fix_GD
            if (logOutRow != null) logOutRow.gameObject.SetActive(!inQuest);
            foreach (var refresh in refreshers) refresh();
            HideConfirm();
            SelectTab(tabIndex, instant: true);
            phase = Phase.Opening;
            phaseTime = 0f;
            tabIntro = 0f;
            rootGroup.interactable = false;
            Apply(0f, opening: true);
            Play(openSound != null ? openSound : openSound = GlossarySfx.Rustle(0.34f));
        }

        public void Close()
        {
            if (phase == Phase.Closed || phase == Phase.Closing) return;
            phase = Phase.Closing;
            phaseTime = 0f;
            rootGroup.interactable = false;
        }

        private void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 1f / 15f);
            FitToScreen();
            pageTime += dt;

            if (phase == Phase.Opening)
            {
                phaseTime += dt;
                float p = Mathf.Clamp01(phaseTime / 0.3f);
                Apply(p, opening: true);
                if (p >= 1f) { phase = Phase.Open; rootGroup.interactable = true; }
            }
            else if (phase == Phase.Closing)
            {
                phaseTime += dt;
                float p = Mathf.Clamp01(phaseTime / 0.18f);
                Apply(1f - p, opening: false);
                if (p >= 1f) { phase = Phase.Closed; gameObject.SetActive(false); return; }
            }

            AnimateRows();
            AnimateTabs(dt);
            AnimateSweeps();
            UpdateConfirm(dt);
        }

        /// <summary>Fix_EM: the brass tab plaques flip up one after another when Options opens, sliding in from the left.</summary>
        private void AnimateTabs(float dt)
        {
            if (!brass || tabIntro > 1.2f) return;
            tabIntro += dt;
            bool end = tabIntro > 1.2f;
            for (int i = 0; i < tabs.Count; i++)
            {
                var tab = tabs[i];
                float k = end ? 1f : Mathf.Clamp01((tabIntro - 0.05f - i * 0.055f) / 0.3f);
                float b = i == tabIndex ? 1.03f : 1f;
                float flip = k <= 0f ? 0f : EaseOutBack(k);
                tab.root.localScale = new Vector3(b, b * Mathf.Max(0.001f, flip), 1f);
                float slide = 1f - EaseOut(k);
                tab.root.anchoredPosition = tab.basePos + new Vector2(-70f * slide, 0f);
                var g = tab.root.GetComponent<CanvasGroup>();
                if (g == null) g = tab.root.gameObject.AddComponent<CanvasGroup>();
                g.alpha = Mathf.Clamp01(k * 2f);
            }
        }

        /// <summary>Fix_EM: the sliders of the page that just opened fill up to their value, the percent counting with them.</summary>
        private void AnimateSweeps()
        {
            foreach (var s in sweeps)
            {
                if (s.page != tabIndex) continue;
                float local = (pageTime - 0.12f - s.order * 0.08f) / 0.55f;
                if (local < 1f)
                {
                    float v = s.get() * EaseOut(Mathf.Clamp01(local));
                    s.slider.SetValueWithoutNotify(v);
                    s.percent.text = Mathf.RoundToInt(v * 100f) + "%";
                    s.settled = false;
                }
                else if (!s.settled)
                {
                    s.settled = true;
                    s.slider.SetValueWithoutNotify(s.get());
                    s.percent.text = Mathf.RoundToInt(s.slider.value * 100f) + "%";
                }
            }
        }

        private void Apply(float p, bool opening)
        {
            float e = opening ? EaseOutBack(p) : EaseOut(p);
            dim.color = new Color(0f, 0f, 0f, DimAlpha * Mathf.Clamp01(p * 1.6f));
            boardGroup.alpha = Mathf.Clamp01(p * 1.8f);
            float s = Mathf.LerpUnclamped(opening ? 0.9f : 0.96f, 1f, e);
            board.localScale = new Vector3(s, s, 1f);
        }

        /// <summary>Rows of the current page fade and rise in one after another.</summary>
        private void AnimateRows()
        {
            var list = pageRows[tabIndex];
            int visible = 0;
            foreach (var row in list)
            {
                if (!row.gameObject.activeSelf) continue;
                float t = Mathf.Clamp01((pageTime - 0.08f - visible * 0.05f) / 0.22f);
                row.GetComponent<CanvasGroup>().alpha = t;
                row.GetChild(0).localPosition = new Vector3(0f, -16f * (1f - EaseOut(t)), 0f);
                visible++;
            }
        }

        private void FitToScreen()
        {
            var area = ((RectTransform)transform).rect.size;
            if (area.x <= 1f || area.y <= 1f) return;
            float scale = Mathf.Min(1f, (area.x - ScreenMargin * 2f) / FitSize.x, (area.y - ScreenMargin * 2f) / FitSize.y);
            fit.localScale = new Vector3(scale, scale, 1f);
        }

        private void SelectTab(int index, bool instant)
        {
            tabIndex = Mathf.Clamp(index, 0, TabNames.Length - 1);
            for (int i = 0; i < tabs.Count; i++)
            {
                bool on = i == tabIndex;
                if (brass)
                {
                    // Fix_DP: the open tab is the gold plaque with dark ink
                    tabs[i].plaque.sprite = on ? art.optTabSelected : art.optTab;
                    tabs[i].label.color = on ? BrassInkOnGold : art.achTitle;
                    if (art.inkMaterial != null && art.lightMaterial != null)
                        tabs[i].label.fontSharedMaterial = on ? art.inkMaterial : art.lightMaterial;
                }
                else
                {
                    tabs[i].glow.enabled = on;
                    Lampara.UI.ButtonPlate.SetVariant(tabs[i].plaque, tabs[i].label, primary: on);   // Fix_DD: the open tab gets the warm plate
                }
                tabs[i].root.localScale = Vector3.one * (on ? 1.03f : 1f);
                pages[i].gameObject.SetActive(on);
            }
            pageTime = 0f;
            AnimateRows();
            if (!instant) Play(Tick, 0.5f);
        }

        // ─────────────────────────────────────────────────────────── building

        private bool built;

        private void Build()
        {
            if (built) return;
            built = true;
            art = AchievementArt.Instance;
            brass = art.OptionsBrass;   // Fix_DP
            var root = (RectTransform)transform;
            rootGroup = gameObject.AddComponent<CanvasGroup>();

            dim = NewImage("Dim", root, null, new Color(0f, 0f, 0f, DimAlpha));
            Stretch(dim.rectTransform);
            dim.raycastTarget = true;

            fit = NewRect("Fit", root);
            fit.sizeDelta = FitSize;

            var boardImg = NewImage("Board", fit, brass ? art.optBoard : art.board, Color.white);
            board = boardImg.rectTransform;
            board.sizeDelta = new Vector2(BOARD_W, BoardH);
            board.anchoredPosition = new Vector2(0f, -2f);
            boardImg.raycastTarget = true;
            boardGroup = board.gameObject.AddComponent<CanvasGroup>();

            if (brass) BuildBrassTitle(); else BuildParchmentTitle();   // Fix_DP

            var close = NewImage("CloseButton", board, art.closeButton, Color.white);
            if (brass) TopLeft(close.rectTransform, 1636f, 24f, 100f, 100f);   // Fix_DP: in the harbour band, clear of the corner fleur
            else TopLeft(close.rectTransform, BOARD_W - 136f, 20f, 116f, 116f);
            close.raycastTarget = true;
            var closeBtn = close.gameObject.AddComponent<Button>();
            closeBtn.transition = Selectable.Transition.None;
            closeBtn.onClick.AddListener(Close);
            close.gameObject.AddComponent<GlossaryPressScale>();
            Lampara.UI.HitAreaMin.On(close, 105f, 105f, 8f);   // Fix_ED: 40 dp

            BuildTabs();
            BuildAudioPage();
            BuildGameplayPage();
            BuildGraphicsPage();
            BuildProfilePage();
            BuildArchivesPage();
            BuildCreditsPage();
            BuildAcknowledgementsPage();
            BuildConfirm();
        }

        /// <summary>The parchment look's title: wash, bookmark and the red ribbon (used when the brass art is not set).</summary>
        private void BuildParchmentTitle()
        {
            var wash = NewSliced("ParchmentWash", board, art.wash, new Color(1f, 1f, 1f, 0.34f), 0.5f);
            TopLeft(wash.rectTransform, 110f, 60f, BOARD_W - 220f, BoardH - 120f);

            var mark = NewImage("Bookmark", board, art.bookmark, Color.white);
            TopLeft(mark.rectTransform, BOARD_W * 0.5f - 38f, BoardH - 36f, 76f, 124f);
            mark.transform.SetAsFirstSibling();
            var fleur = NewImage("Fleur", mark.rectTransform, AchievementDatabase.Icon("fleur"), art.gold);
            fleur.preserveAspect = true;
            fleur.rectTransform.sizeDelta = new Vector2(40f, 40f);
            fleur.rectTransform.anchoredPosition = new Vector2(0f, -6f);

            var ribbon = NewImage("TitleRibbon", board, art.titleRibbon, Color.white);
            TopLeft(ribbon.rectTransform, BOARD_W * 0.5f - 380f, -80f, 760f, 228f);
            // Fix_FM: one heading in the text language, in the middle of the ribbon
            var title = NewText("Title", ribbon.rectTransform, "Options", 70f, art.gold, light: true);
            Stretch(title.rectTransform, new Vector4(150f, 30f, 150f, 90f));
            Fit(title, 50f, 70f, wrap: false);
        }

        /// <summary>Fix_DP: "Opciones / Options" in light text over the calm water in the middle of the harbour band, gold rules either side.</summary>
        private void BuildBrassTitle()
        {
            float cx = BOARD_W * 0.5f;
            var titleBox = NewRect("TitleBox", board);
            // Fix_FM: one heading in the text language (was "Opciones" over a small "Options"), in the middle of the band
            TopLeft(titleBox, cx - 360f, 30f, 720f, 72f);
            var title = NewText("Title", titleBox, "Options", 58f, art.achTitle, light: true);
            Stretch(title.rectTransform);
            Fit(title, 44f, 58f, wrap: false);
            foreach (float side in new[] { -1f, 1f })
            {
                var rule = NewImage("TitleRule", board, null, new Color(art.goldRule.r, art.goldRule.g, art.goldRule.b, 0.95f));
                TopLeft(rule.rectTransform, cx + side * 240f - 90f, 66f, 180f, 3f);
                var d = NewImage("TitleDiamond", board, art.diamond, Color.white);
                d.preserveAspect = true;
                TopLeft(d.rectTransform, cx + side * 350f - 15f, 54f, 30f, 26f);
            }
        }

        /// <summary>Fix_DP: the 7 tabs as brass plaques in the board's left column (SelectTab makes the open one gold).</summary>
        private void BuildBrassTabs()
        {
            const float X = 61f, W = 360f, H = 92f, TOP = 178f, STEP = 103f;
            for (int i = 0; i < TabNames.Length; i++)
            {
                int index = i;
                var root = NewRect("Tab_" + TabNames[i], board);
                TopLeft(root, X, TOP + i * STEP, W, H);
                var plaque = NewImage("Plaque", root, art.optTab, Color.white);
                Stretch(plaque.rectTransform);
                plaque.raycastTarget = true;
                Lampara.UI.HitAreaMin.On(plaque, 0f, 100f, 6f, left: false, right: false);   // Fix_ED: the whole pitch of the column (about 38 dp)
                var btn = plaque.gameObject.AddComponent<Button>();
                btn.transition = Selectable.Transition.None;
                btn.onClick.AddListener(() => { if (phase == Phase.Open && index != tabIndex) SelectTab(index, instant: false); });
                plaque.gameObject.AddComponent<GlossaryPressScale>().target = root;
                var label = NewText("Label", root, TabNames[i], 38f, art.achTitle, light: true);
                Stretch(label.rectTransform, new Vector4(46f, 4f, 46f, 10f));   // clear of the end diamonds
                Fit(label, 22f, 38f, wrap: false);   // "Acknowledgements" shrinks, the others stay at 38
                tabs.Add(new TabView { root = root, plaque = plaque, glow = null, label = label, basePos = root.anchoredPosition });
            }
        }

        /// <summary>Fix_DP: the slider in the brass style: a slim groove, the gold fill inside it and a brass knob.</summary>
        private void BuildBrassSlider(RectTransform body, out RectTransform root, out Image fill, out Image handle)
        {
            const float TRACK_W = 520f, TRACK_H = 30f, KNOB = 72f;   // a little shorter than the parchment one: long descriptions stay clear
            root = NewRect("Slider", body);
            root.anchorMin = root.anchorMax = new Vector2(1f, 0.5f);
            root.pivot = new Vector2(1f, 0.5f);
            root.sizeDelta = new Vector2(TRACK_W, KNOB);
            root.anchoredPosition = new Vector2(-190f, 0f);
            var hit = NewImage("Hit", root, null, new Color(0f, 0f, 0f, 0f));   // the knob's whole height can be grabbed
            Stretch(hit.rectTransform);
            hit.raycastTarget = true;
            var track = NewSliced("Track", root, art.optSliderTrack, Color.white, 2f);
            track.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            track.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            track.rectTransform.sizeDelta = new Vector2(0f, TRACK_H);
            track.rectTransform.anchoredPosition = Vector2.zero;
            var fillArea = NewRect("FillArea", track.rectTransform);
            Stretch(fillArea, new Vector4(6f, 6f, 6f, 6f));
            fill = NewSliced("Fill", fillArea, art.optSliderFill != null ? art.optSliderFill : art.barFill, Color.white, 2f);
            Stretch(fill.rectTransform);
            var handleArea = NewRect("HandleArea", root);
            Stretch(handleArea, new Vector4(18f, 0f, 18f, 0f));
            handle = NewImage("Knob", handleArea, art.optSliderKnob, Color.white);
            handle.preserveAspect = true;
            handle.raycastTarget = true;
            handle.rectTransform.sizeDelta = new Vector2(KNOB, 0f);
        }

        private void BuildTabs()
        {
            if (brass) { BuildBrassTabs(); return; }   // Fix_DP
            // Quest Map plaques (QuestButton.png: plaque at x 13-1039, y 42-269 of 1052 x 316), as in Logros
            const float TAB_X = 124f, TAB_Y = 214f, TAB_W = 272f, TAB_H = 70f, STEP = 88f;
            var glows = new Image[TabNames.Length];
            for (int i = 0; i < TabNames.Length; i++)
            {
                glows[i] = NewSliced("Tab_" + TabNames[i] + "_Glow", board, art.glow, new Color(1f, 0.82f, 0.32f, 1f), 2.4f);
                TopLeft(glows[i].rectTransform, TAB_X - 14f, TAB_Y + i * STEP - 12f, TAB_W + 28f, TAB_H + 24f);
            }
            for (int i = 0; i < TabNames.Length; i++)
            {
                int index = i;
                var root = NewRect("Tab_" + TabNames[i], board);
                TopLeft(root, TAB_X, TAB_Y + i * STEP, TAB_W, TAB_H);
                var plaque = NewImage("Plaque", root, art.plaque, Color.white);
                Stretch(plaque.rectTransform);   // the button plate fills the button (Fix_DD; the old plaque art had clear margins)
                plaque.raycastTarget = true;
                var btn = plaque.gameObject.AddComponent<Button>();
                btn.transition = Selectable.Transition.None;
                btn.onClick.AddListener(() => { if (phase == Phase.Open && index != tabIndex) SelectTab(index, instant: false); });
                plaque.gameObject.AddComponent<GlossaryPressScale>().target = root;
                var label = NewText("Label", root, TabNames[i], 36f, art.ink, light: false);
                Stretch(label.rectTransform, new Vector4(26f, 2f, 26f, 8f));   // room for "Acknowledgements"
                Fit(label, 20f, 36f, wrap: false);   // the long tab name may shrink; the others stay at 36
                Lampara.UI.ButtonPlate.Style(plaque, label, primary: false);   // SelectTab makes the open tab primary
                tabs.Add(new TabView { root = root, plaque = plaque, glow = glows[i], label = label });
            }
        }

        private RectTransform NewPage(string name)
        {
            var page = NewRect("Page_" + name, board);
            TopLeft(page, CONTENT_X, CONTENT_Y, ContentW, ContentH);
            var vlg = page.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.childControlWidth = vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            vlg.spacing = 18f;
            vlg.padding = new RectOffset(0, 0, 10, 10);
            pages.Add(page);
            pageRows.Add(new List<RectTransform>());
            return page;
        }

        private void BuildAudioPage()
        {
            var page = NewPage("Audio");
            AddSliderRow(page, "Music", "Background music",
                () => GameSettings.MusicVolume, v => GameSettings.MusicVolume = v, false);
            AddSliderRow(page, "Voice and Cutscenes", "Voice lines and cutscene sound",
                () => GameSettings.VoiceVolume, v => GameSettings.VoiceVolume = v, false);
            AddSliderRow(page, "Sound Effects", "Buttons, clues, medals and more",
                () => GameSettings.SfxVolume, v => GameSettings.SfxVolume = v, true);
            AddChoiceRow(page, "Voice Language", "Spoken lines; subtitles stay in English",
                GameSettings.VoiceLanguageNames, () => GameSettings.VoiceLanguage, v => GameSettings.VoiceLanguage = v);
            AddChoiceRow(page, "Text Language", "Menus, cards and story text", GameSettings.TextLanguageNames,   // Fix_FM: beside Voice Language (an 8th Gameplay row hid the labels)
                () => GameSettings.TextLanguage, v => GameSettings.TextLanguage = v);
        }

        private void BuildGameplayPage()
        {
            var page = NewPage("Gameplay");
            AddChoiceRow(page, "Text Speed", "How fast dialogue text appears", GameSettings.TextSpeedNames,
                () => GameSettings.TextSpeed, v => GameSettings.TextSpeed = v);
            AddChoiceRow(page, "Text Size", "Dialogue, answers and the Book", GameSettings.TextSizeNames,
                () => GameSettings.TextSize, v => GameSettings.TextSize = v);
            AddChoiceRow(page, "Vibration", "Short vibrations on taps and discoveries", new[] { "Off", "On" },
                () => GameSettings.Vibration ? 1 : 0, v => GameSettings.Vibration = v == 1);
            AddChoiceRow(page, "Screen Shake", "Shake on wrong answers and suspicion", new[] { "Off", "On" },
                () => GameSettings.ScreenShake ? 1 : 0, v => GameSettings.ScreenShake = v == 1);
            AddChoiceRow(page, "Achievement Pop-ups", "Show a banner when you earn a medal", new[] { "Off", "On" },
                () => GameSettings.AchievementPopups ? 1 : 0, v => GameSettings.AchievementPopups = v == 1);
            AddChoiceRow(page, "Artifact View", "3D View skips the room search", GameSettings.ArtifactViewNames,
                () => GameSettings.ArtifactView, v => GameSettings.ArtifactView = v);
            AddSliderRow(page, "Artifact Spin", "How fast artifacts turn",
                () => GameSettings.SpinSensitivity01, v => GameSettings.SpinSensitivity01 = v, false);
            FitPageRows(page);
        }

        /// <summary>Graphics for weaker phones: a quality level that sets Resolution, Shadows and Frame Rate, each of
        /// which can then be changed on its own (GraphicsQuality and GameSettings apply them).</summary>
        private void BuildGraphicsPage()
        {
            var page = NewPage("Graphics");
            string recommended = GameSettings.GraphicsPresetNames[GraphicsQuality.AutoPreset()];
            AddChoiceRow(page, "Graphics Quality", "Recommended for this phone: " + recommended, GameSettings.GraphicsPresetNames,
                () => GameSettings.GraphicsPreset, v =>
                {
                    GameSettings.GraphicsPreset = v;
                    foreach (var refresh in refreshers) refresh();   // the rows below follow the level
                });
            AddChoiceRow(page, "Resolution", "Sharpness of the 3D scenes", GameSettings.GraphicsResolutionNames,
                () => GameSettings.GraphicsResolution, v => GameSettings.GraphicsResolution = v);
            AddChoiceRow(page, "Shadows", "Off gives the most speed", GameSettings.GraphicsShadowNames,
                () => GameSettings.GraphicsShadows, v => GameSettings.GraphicsShadows = v);
            AddChoiceRow(page, "Frame Rate", "30 fps saves battery and heat", GameSettings.FrameRateNames,
                () => GameSettings.FrameRate, v => GameSettings.FrameRate = v);
        }

        /// <summary>
        /// Shrinks a page's rows so they all fit the board instead of running past its lower frame. Only needed
        /// once a page holds enough rows to overflow at the designed height.
        /// </summary>
        private void FitPageRows(RectTransform page)
        {
            var rows = pageRows[pages.IndexOf(page)];
            if (rows.Count == 0) return;
            var layout = page.GetComponent<VerticalLayoutGroup>();
            float available = ContentH - layout.padding.top - layout.padding.bottom;
            float height = (available - layout.spacing * (rows.Count - 1)) / rows.Count;
            if (height >= ROW_H) return;

            if (height < 104f)
            {
                layout.spacing = 10f;
                height = (available - layout.spacing * (rows.Count - 1)) / rows.Count;
            }
            foreach (var row in rows)
            {
                var element = row.GetComponent<LayoutElement>();
                element.preferredHeight = element.minHeight = height;
            }
        }

        /// <summary>
        /// The player's own tab: who they are signed in as, how far they have come, and the way out of
        /// the account. Kept apart from More, which is for the odds and ends.
        /// </summary>
        private void BuildProfilePage()
        {
            var page = NewPage("Profile");
            AddProfile(page);
            if (!OfflineMode.NoServer) logOutRow = AddButtonRow(page, "Log Out", "Sign out of this account on this device.", "Log Out",
                         () => ShowConfirm("Log out?",
                                           "Your progress is saved to your account. You will need to log in again to play.",
                                           "Log Out", LogOut));
            // Fix_HF: the Offline Edition's one player can begin again (a new name, from the prologue)
            if (OfflineMode.Active) AddButtonRow(page, "Start Over", "Erase this phone's save and begin again from the prologue.", "Start Over",
                () => ShowConfirm("Start Over?", "Your quests, medals, book and Reales on this phone are erased. This cannot be undone.",
                                  "Start Over", () => { Close(); OfflineMode.StartOver(); }));
        }

        /// <summary>The story's records and the game's papers: replays and the privacy policy.</summary>
        private void BuildArchivesPage()
        {
            var page = NewPage("Archives");
            replayRow = AddButtonRow(page, "Replay Tutorial", "Play the tutorial again. Your progress is kept.", "Replay",
                                     () => ShowConfirm("Replay the Tutorial?",
                                                       "Your quest progress, medals and book stay as they are.",
                                                       "Replay", ReplayTutorial));
            prologueRow = AddButtonRow(page, "Watch the Prologue", "See the opening story of Simoun again.", "Watch", WatchPrologue);
            guideRow = AddButtonRow(page, "Lobby Guide", "A short tour of the Lobby's buttons.", "Show", ShowLobbyGuide);   // Fix_EN
            screenGuidesRow = AddButtonRow(page, "Screen Guides", "Show the guide of each screen again.", "Show", ShowScreenGuides);   // Fix_GD
            if (DemoMode.Active) AddButtonRow(page, "Reset Demo", "Start fresh for the next visitor.", "Reset",
                () => ShowConfirm("Reset the Demo?", "Start fresh for the next visitor.", "Reset", () => { Close(); DemoMode.ResetDemo(); }));
            AddButtonRow(page, "Copyright & Use", "Who owns Lampara and how it may be used.", "Read", OpenCopyright);   // Fix_GU
            AddButtonRow(page, "Privacy Policy", "What the game keeps about you, and why.", "Read", PrivacyNotice.OpenFull);
            FitPageRows(page);   // six rows (seven in the demo): they share the page height
        }

        /// <summary>Fix_GU: the copyright notice and how the game may be used (Resources/Settings/copyright[_fil|_es].txt), on the scrolling card.</summary>
        private static void OpenCopyright()
        {
            string file = Loc.Language == Loc.Filipino ? "Settings/copyright_fil" : Loc.Language == Loc.Spanish ? "Settings/copyright_es" : "Settings/copyright";
            var asset = Resources.Load<TextAsset>(file) ?? Resources.Load<TextAsset>("Settings/copyright");
            string body = asset != null ? asset.text.Replace("\r\n", "\n").Trim() : "© 2026 Michael M. Estrebilla, Alexis M. Dela Peña and Charmy King N. Sotaridona. All rights reserved.";
            Lampara.Lobby.PatchNotesCard.Show("Lampara", Loc.T("Copyright & Use"), body, Loc.T("Close"), null);
        }

        /// <summary>The credits on a page of their own, the whole height of the board.</summary>
        private void BuildCreditsPage()
        {
            var page = NewPage("Credits");
            AddCredits(page, "Settings/credits", withVersion: true);
        }

        /// <summary>Thanks to the review panel, the coordinators and everyone else who helped (Resources/Settings/acknowledgements.txt).</summary>
        private void BuildAcknowledgementsPage()
        {
            var page = NewPage("Acknowledgements");
            AddCredits(page, "Settings/acknowledgements", withVersion: false);
        }

        // ── rows ──

        private RectTransform NewRow(RectTransform page, string name, float height, out RectTransform body)
        {
            var row = NewRect("Row_" + name, page);
            var le = row.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = le.minHeight = height;
            row.gameObject.AddComponent<CanvasGroup>();
            body = NewRect("Body", row);
            Stretch(body);
            if (brass)
            {
                var panel = NewSliced("Panel", body, art.optRow, Color.white, 3f);   // Fix_DP: the recessed brass-edged row (thin frame)
                Stretch(panel.rectTransform);
            }
            else
            {
                var fill = NewSliced("Parchment", body, art.cardFill, Color.white, 1.2f);
                Stretch(fill.rectTransform, new Vector4(8f, 8f, 8f, 8f));
                var frame = NewSliced("Frame", body, art.cardFrame, Color.white, 4.4f);
                Stretch(frame.rectTransform);
            }
            pageRows[pages.IndexOf(page)].Add(row);
            return row;
        }

        /// <summary>
        /// The label and the description of a row. Fix_ED: each gets half the row's height (before, the label's box was cut to about 35 units on a page of seven
        /// rows, so its text autosized down to 9 sp on a phone), with a minimum size of 28 / 26 units (about 10 sp). <paramref name="right"/> is how far across the
        /// row the words may run: a slider or a selector sits on the right, so it differs per row type.
        /// </summary>
        private void AddLabels(RectTransform body, string label, string description, float right = 0.41f)
        {
            var text = NewText("Label", body, label, 44f, Ink, light: brass);   // Fix_CC: was 40
            text.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            text.rectTransform.anchorMax = new Vector2(right, 1f);
            text.rectTransform.offsetMin = new Vector2(60f, 0f);
            text.rectTransform.offsetMax = new Vector2(0f, -4f);
            text.alignment = TextAlignmentOptions.BottomLeft;
            Fit(text, 28f, 44f, wrap: false);   // Fix_ED: min 28 (was 14: a seven-row page shrank a title to 9 sp)

            var desc = NewText("Description", body, description, 33f, SoftInk, light: brass);   // Fix_CC: was 28 (about 8-9 sp on a phone)
            desc.rectTransform.anchorMin = new Vector2(0f, 0f);
            desc.rectTransform.anchorMax = new Vector2(right, 0.5f);
            desc.rectTransform.offsetMin = new Vector2(60f, 6f);
            desc.rectTransform.offsetMax = new Vector2(0f, 0f);
            desc.alignment = TextAlignmentOptions.TopLeft;
            desc.fontStyle = FontStyles.Italic;
            Fit(desc, 26f, 33f, wrap: false);   // Fix_ED: min 26 (was 19); the longest descriptions are kept short enough for their box
        }

        /// <summary>A volume slider in the pointed gold frame with a gold medal knob and the percent.</summary>
        private void AddSliderRow(RectTransform page, string label, string description, Func<float> get, Action<float> set, bool tickOnChange)
        {
            NewRow(page, label, ROW_H, out var body);
            AddLabels(body, label, description);

            RectTransform root; Image fill, handle;
            if (brass) BuildBrassSlider(body, out root, out fill, out handle);   // Fix_DP
            else
            {
                const float TRACK_W = 560f, TRACK_H = 58f;
                float ppu = 355f / TRACK_H;
                root = NewRect("Slider", body);
                root.anchorMin = root.anchorMax = new Vector2(1f, 0.5f);
                root.pivot = new Vector2(1f, 0.5f);
                root.sizeDelta = new Vector2(TRACK_W, TRACK_H);
                root.anchoredPosition = new Vector2(-190f, 0f);

                var track = NewSliced("Track", root, art.plaqueInner, new Color(0.17f, 0.09f, 0.04f, 1f), ppu);
                Stretch(track.rectTransform);
                track.raycastTarget = true;
                float side = 290f / ppu + 3f, edge = 47f / ppu + 3f;
                var fillArea = NewRect("FillArea", root);
                Stretch(fillArea, new Vector4(side, edge, side, edge));
                fill = NewSliced("Fill", fillArea, art.barFill, Color.white, 24f / Mathf.Max(1f, (TRACK_H - edge * 2f) * 0.5f));
                Stretch(fill.rectTransform);
                var frame = NewSliced("Frame", root, art.plaqueFrame, Color.white, ppu);
                Stretch(frame.rectTransform);
                var handleArea = NewRect("HandleArea", root);
                Stretch(handleArea, new Vector4(side, 0f, side, 0f));
                handle = NewImage("Knob", handleArea, art.medalGold, Color.white);
                handle.preserveAspect = true;
                handle.raycastTarget = true;
                handle.rectTransform.sizeDelta = new Vector2(72f, 0f);
                var knobPoint = NewImage("KnobDiamond", handle.rectTransform, art.diamond, Color.white);
                knobPoint.preserveAspect = true;
                knobPoint.rectTransform.sizeDelta = new Vector2(30f, 26f);
            }

            var slider = root.gameObject.AddComponent<Slider>();
            slider.transition = Selectable.Transition.None;
            slider.fillRect = fill.rectTransform;
            slider.handleRect = handle.rectTransform;
            slider.targetGraphic = handle;
            slider.direction = Slider.Direction.LeftToRight;
            slider.minValue = 0f;
            slider.maxValue = 1f;

            var percent = NewText("Percent", body, "", 40f, Ink, light: brass);
            percent.rectTransform.anchorMin = percent.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            percent.rectTransform.pivot = new Vector2(1f, 0.5f);
            percent.rectTransform.sizeDelta = new Vector2(130f, 60f);
            percent.rectTransform.anchoredPosition = new Vector2(-48f, 0f);
            percent.alignment = TextAlignmentOptions.Right;

            int sweepPage = pages.IndexOf(page);
            int sweepOrder = 0;
            foreach (var other in sweeps) if (other.page == sweepPage) sweepOrder++;
            sweeps.Add(new SliderSweep { slider = slider, percent = percent, get = get, page = sweepPage, order = sweepOrder });
            float lastKnob = -1f;

            bool refreshing = false;
            void Refresh()
            {
                refreshing = true;
                slider.SetValueWithoutNotify(get());
                percent.text = Mathf.RoundToInt(slider.value * 100f) + "%";
                refreshing = false;
            }
            slider.onValueChanged.AddListener(v =>
            {
                if (refreshing) return;
                set(v);
                percent.text = Mathf.RoundToInt(v * 100f) + "%";
                if (Time.unscaledTime - lastKnob > 0.25f) { lastKnob = Time.unscaledTime; Lampara.FX.UIJuice.Punch(handle.rectTransform, 1.16f, 0.22f); }   // Fix_EM: the knob clicks
                if (tickOnChange && Time.unscaledTime - lastTick > 0.15f) { lastTick = Time.unscaledTime; Play(Tick, 0.8f); }
            });
            refreshers.Add(Refresh);
            Refresh();
        }

        /// <summary>A framed row with a "◀ value ▶" selector in the pointed gold frame.</summary>
        private void AddChoiceRow(RectTransform page, string label, string description, string[] options, Func<int> get, Action<int> set)
        {
            NewRow(page, label, ROW_H, out var body);
            AddLabels(body, label, description, 0.47f);   // the selector starts at about 0.5 of the row

            float PLAQUE_W = 380f, PLAQUE_H = 80f, ARROW_W = brass ? 86f : 140f, ARROW_H = 78f;   // Fix_DP: the brass arrows are square   // Fix_CC: arrows were 62 high (22 dp)
            var selector = NewRect("Selector", body);
            selector.anchorMin = selector.anchorMax = new Vector2(1f, 0.5f);
            selector.pivot = new Vector2(1f, 0.5f);
            selector.sizeDelta = new Vector2(PLAQUE_W + ARROW_W * 2f + 20f, PLAQUE_H);
            selector.anchoredPosition = new Vector2(-48f, 0f);

            RectTransform plaque; Image frame; TextMeshProUGUI value;
            if (brass)
            {
                // Fix_DP: the dark value box between two brass arrows
                plaque = NewRect("Plaque", selector);
                plaque.sizeDelta = new Vector2(PLAQUE_W, PLAQUE_H);
                frame = NewImage("Box", plaque, art.optValueBox, Color.white);
                Stretch(frame.rectTransform);
                frame.raycastTarget = true;
                Lampara.UI.HitAreaMin.On(frame, 0f, 100f, 12f, left: false, right: false);   // Fix_ED
                value = NewText("Value", plaque, "", 36f, art.achText, light: true);
                Stretch(value.rectTransform, new Vector4(26f, 4f, 26f, 10f));
                Fit(value, 26f, 36f, wrap: false);
            }
            else
            {
                float ppu = 355f / PLAQUE_H;
                plaque = NewRect("Plaque", selector);
                plaque.sizeDelta = new Vector2(PLAQUE_W, PLAQUE_H);
                var wood = NewSliced("Wood", plaque, art.plaqueInner, new Color(0.30f, 0.16f, 0.08f), ppu);
                Stretch(wood.rectTransform);
                float side = 290f / ppu + 2f, edge = 47f / ppu + 2f;
                var grain = NewSliced("WoodGrain", plaque, art.woodFill, new Color(1f, 1f, 1f, 0.9f), 1f);
                Stretch(grain.rectTransform, new Vector4(side, edge, side, edge));
                frame = NewSliced("Frame", plaque, art.plaqueFrame, Color.white, ppu);
                Stretch(frame.rectTransform);
                frame.raycastTarget = true;
                value = NewText("Value", plaque, "", 36f, art.parchmentText, light: true);
                Stretch(value.rectTransform, new Vector4(side + 6f, 4f, side + 6f, 10f));
                Fit(value, 26f, 36f, wrap: false);
            }

            int count = options.Length;
            void Refresh() => value.text = options[Mathf.Clamp(get(), 0, count - 1)];
            void Step(int dir)
            {
                if (phase != Phase.Open) return;
                set((Mathf.Clamp(get(), 0, count - 1) + dir + count) % count);
                Refresh();
                Lampara.FX.UIJuice.Punch(plaque, 1.09f, 0.28f);   // Fix_EM: the changed value pulses
                Play(Tick, 0.6f);
                Haptics.Pulse(Haptics.Pattern.Light);
            }

            var hit = frame.gameObject.AddComponent<Button>();
            hit.transition = Selectable.Transition.None;
            hit.onClick.AddListener(() => Step(1));
            frame.gameObject.AddComponent<GlossaryPressScale>().target = plaque;
            NewArrow(selector, "Previous", -(PLAQUE_W * 0.5f + 10f + ARROW_W * 0.5f), ARROW_W, ARROW_H, true, () => Step(-1));
            NewArrow(selector, "Next", PLAQUE_W * 0.5f + 10f + ARROW_W * 0.5f, ARROW_W, ARROW_H, false, () => Step(1));

            refreshers.Add(Refresh);
            Refresh();
        }

        private RectTransform AddButtonRow(RectTransform page, string label, string description, string buttonText, Action onClick)
        {
            var row = NewRow(page, label, ROW_H, out var body);
            AddLabels(body, label, description, 0.62f);   // the button starts at about 0.7 of the row
            var button = NewQuestButton(body, buttonText, 300f, 72f, onClick);
            button.anchorMin = button.anchorMax = new Vector2(1f, 0.5f);
            button.pivot = new Vector2(1f, 0.5f);
            button.anchoredPosition = new Vector2(-70f, 0f);
            return row;
        }

        /// <summary>
        /// The player's own page, at the top of More: who they are signed in as and how far they have
        /// come. It is part of the board rather than a window of its own, so it is drawn on the same
        /// parchment, in the same hand, as every other row.
        /// </summary>
        private void AddProfile(RectTransform page)
        {
            // The row takes the whole tab rather than a fixed band: the Profile page holds only this and
            // Log Out, so a short box left most of the parchment empty and the figures too small to read
            // across the room. It stretches, and everything on it is sized to match.
            var row = NewRow(page, "Personal Homepage", 300f, out var body);
            var layout = row.GetComponent<LayoutElement>();
            layout.minHeight = 300f;
            layout.preferredHeight = -1f;
            layout.flexibleHeight = 1f;

            float inner = ContentW - 172f;

            // the seal with their initials, at the left of the header
            var seal = NewImage("Seal", body, art.badgeSeal != null ? art.badgeSeal : art.plaque, Color.white);
            seal.preserveAspect = true;
            seal.rectTransform.anchorMin = seal.rectTransform.anchorMax = new Vector2(0f, 1f);
            seal.rectTransform.pivot = new Vector2(0f, 1f);
            seal.rectTransform.sizeDelta = new Vector2(148f, 148f);
            seal.rectTransform.anchoredPosition = new Vector2(56f, -30f);
            profileInitials = NewText("Initials", seal.rectTransform, "", 54f, art.ink, light: false);
            Stretch(profileInitials.rectTransform, new Vector4(0f, 10f, 0f, 16f));
            profileInitials.alignment = TextAlignmentOptions.Center;

            profileName = NewText("Name", body, "", 52f, Ink, light: brass);
            TopLeft(profileName.rectTransform, 232f, 38f, ContentW - 300f, 66f);
            profileName.alignment = TextAlignmentOptions.BottomLeft;
            Fit(profileName, 36f, 52f, wrap: false);

            profileHandle = NewText("Handle", body, "", 30f, SoftInk, light: brass);
            TopLeft(profileHandle.rectTransform, 234f, 108f, ContentW - 300f, 40f);
            profileHandle.alignment = TextAlignmentOptions.TopLeft;
            Fit(profileHandle, 21f, 30f, wrap: false);

            var rule = NewImage("Rule", body, null, art.goldRule);
            TopLeft(rule.rectTransform, 56f, 196f, inner, 3f);

            // The figures fill everything under the rule and centre themselves in it, so they stay put
            // wherever the row's height lands.
            var stats = NewRect("Stats", body);
            stats.anchorMin = new Vector2(0f, 0f);
            stats.anchorMax = new Vector2(1f, 1f);
            stats.offsetMin = new Vector2(56f, 34f);
            stats.offsetMax = new Vector2(-116f, -212f);

            profileStats.Clear();
            for (int i = 0; i < ProfileStatNames.Length; i++)
            {
                var column = NewRect("Stat_" + ProfileStatNames[i], stats);
                column.anchorMin = new Vector2((float)i / ProfileStatNames.Length, 0f);
                column.anchorMax = new Vector2((float)(i + 1) / ProfileStatNames.Length, 1f);
                column.offsetMin = Vector2.zero;
                column.offsetMax = Vector2.zero;

                var value = NewText("Value", column, "", 52f, Ink, light: brass);
                value.rectTransform.anchorMin = new Vector2(0f, 0.5f);
                value.rectTransform.anchorMax = new Vector2(1f, 0.5f);
                value.rectTransform.pivot = new Vector2(0.5f, 0f);
                value.rectTransform.sizeDelta = new Vector2(0f, 62f);
                value.rectTransform.anchoredPosition = new Vector2(0f, 2f);
                value.alignment = TextAlignmentOptions.Center;
                Fit(value, 32f, 52f, wrap: false);
                profileStats.Add(value);

                var caption = NewText("Caption", column, ProfileStatNames[i], 30f, SoftInk, light: brass);   // Fix_ED: was 26 (min 18: 9 sp on a phone)
                caption.rectTransform.anchorMin = new Vector2(0f, 0.5f);
                caption.rectTransform.anchorMax = new Vector2(1f, 0.5f);
                caption.rectTransform.pivot = new Vector2(0.5f, 1f);
                caption.rectTransform.sizeDelta = new Vector2(0f, 42f);
                caption.rectTransform.anchoredPosition = new Vector2(0f, -4f);
                caption.alignment = TextAlignmentOptions.Center;
                Fit(caption, 28f, 30f, wrap: false);
            }

            refreshers.Add(RefreshProfile);
        }

        private static readonly string[] ProfileStatNames = { "Chapter", "Progress", "Level", "Artifacts" };

        /// <summary>
        /// Fills the player's page. Everything is read from the device, so it costs nothing to refresh
        /// and it still reads correctly with no connection.
        /// </summary>
        private void RefreshProfile()
        {
            if (profileName == null) return;

            string name = string.IsNullOrEmpty(AuthManager.playerName) ? "Player" : AuthManager.playerName;
            profileName.text = name;
            profileInitials.text = Initials(name);

            string handle = string.IsNullOrEmpty(AuthManager.playerUsername) ? "" : "@" + AuthManager.playerUsername;
            string email = AuthManager.playerEmail ?? "";
            profileHandle.text = string.IsNullOrEmpty(handle) ? email
                               : string.IsNullOrEmpty(email) ? handle
                               : handle + "  ·  " + email;

            var data = GameManager.Instance != null ? GameManager.Instance.currentData : null;
            int mainQuest = data != null ? Mathf.Max(1, data.currentMainQuest) : 1;
            int subQuest = data != null ? Mathf.Max(1, data.currentSubQuest) : 1;

            profileStats[0].text = DemoMode.Active ? "All Quests" : QuestLabels.SubQuestIndicator(mainQuest, subQuest);
            profileStats[1].text = DemoMode.Active ? "Demo" : Mathf.RoundToInt(CompletedFraction(mainQuest, subQuest) * 100f) + "%";
            profileStats[2].text = Mathf.Max(1, AuthManager.playerLevel).ToString();
            profileStats[3].text = ArtifactsFound() + " / " + TotalArtifacts();
        }

        /// <summary>Up to two initials, so a one-word name still fills the seal.</summary>
        private static string Initials(string name)
        {
            var parts = name.Split(new[] { ' ', '.', '-' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0) return "?";
            string first = parts[0].Substring(0, 1);
            string second = parts.Length > 1 ? parts[parts.Length - 1].Substring(0, 1)
                          : parts[0].Length > 1 ? parts[0].Substring(1, 1) : "";
            return (first + second).ToUpperInvariant();
        }

        /// <summary>How much of the story is behind the player, counted in sub-quests across all 7 quests.</summary>
        private static float CompletedFraction(int mainQuest, int subQuest)
        {
            int total = 0, done = 0;
            for (int mq = 1; mq <= 7; mq++)
            {
                int count = Lampara.Quests.QuestCatalog.SubQuestNames(mq).Count;
                total += count;
                if (mq < mainQuest) done += count;
                else if (mq == mainQuest) done += Mathf.Clamp(subQuest - 1, 0, count);
            }
            return total > 0 ? (float)done / total : 0f;
        }

        /// <summary>
        /// Artifacts found for good, counted from the book's unlocks. GameManager has a similarly named
        /// counter but it is per quest and starts again each time, so it is the wrong one to show here.
        /// </summary>
        private static int ArtifactsFound()
        {
            var db = Lampara.Glossary.GlossaryData.Database;
            return db != null ? Lampara.Glossary.GlossaryUnlocks.GetUnlockedArtifactCount(db) : 0;
        }

        private static int TotalArtifacts()
        {
            var db = Lampara.Glossary.GlossaryData.Database;
            return db != null && db.artifacts != null && db.artifacts.Count > 0 ? db.artifacts.Count : 20;
        }

        /// <summary>A text file from Resources (credits, acknowledgements) in a framed scrolling page.</summary>
        private void AddCredits(RectTransform page, string resource, bool withVersion)
        {
            var row = NewRow(page, "Credits", 0f, out var body);
            var le = row.GetComponent<LayoutElement>();
            le.minHeight = 200f;
            le.preferredHeight = -1f;
            le.flexibleHeight = 1f;

            var holder = NewRect("Scroll", body);
            Stretch(holder, new Vector4(40f, 30f, 40f, 30f));
            var scroll = holder.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Elastic;
            scroll.scrollSensitivity = 40f;
            var viewport = NewRect("Viewport", holder);
            Stretch(viewport);
            viewport.gameObject.AddComponent<RectMask2D>().softness = new Vector2Int(0, 20);
            var hitArea = viewport.gameObject.AddComponent<Image>();
            hitArea.color = new Color(0f, 0f, 0f, 0f);
            scroll.viewport = viewport;
            var content = NewRect("Content", viewport);
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.sizeDelta = Vector2.zero;
            var fitter = content.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var vlg = content.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.childControlWidth = vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            vlg.padding = new RectOffset(0, 0, 10, 20);
            scroll.content = content;

            var text = NewText("Text", content, BuildCreditsText(resource, withVersion, brass ? "#E8C766" : "#5C1F10"), 32f, Ink, light: brass);
            text.alignment = TextAlignmentOptions.Top;
            text.textWrappingMode = TextWrappingModes.Normal;
            text.lineSpacing = 6f;
        }

        private static string BuildCreditsText(string resource, bool withVersion, string headingColor)   // Fix_DP: gold headings on the dark rows
        {
            var asset = Resources.Load<TextAsset>(resource);
            var sb = new StringBuilder();
            if (asset != null)
            {
                bool first = true;
                foreach (var raw in asset.text.Replace("\r", "").Split('\n'))
                {
                    string line = raw.Trim();
                    if (line.StartsWith("#")) continue;
                    // one blank line between sections, even where a hidden (#) section sat in between
                    if (line.Length == 0) { if (sb.Length > 0 && !sb.ToString().EndsWith("\n\n")) sb.Append('\n'); continue; }
                    bool heading = line.ToUpperInvariant() == line && line.IndexOfAny("ABCDEFGHIJKLMNOPQRSTUVWXYZ".ToCharArray()) >= 0;
                    if (first) { sb.Append("<size=52><color=" + headingColor + ">").Append(Lampara.UI.LamparaUI.Title(line)).Append("</color></size>\n"); first = false; }
                    else if (heading) sb.Append("<size=38><color=" + headingColor + ">").Append(Lampara.UI.LamparaUI.Title(line)).Append("</color></size>\n");
                    else sb.Append(line).Append('\n');
                }
            }
            if (withVersion) sb.Append("\n<size=28><i>Version ").Append(Application.version).Append("</i></size>");
            return sb.ToString().Trim('\n');
        }

        // ── controls ──

        private RectTransform NewQuestButton(Transform parent, string text, float w, float h, Action onClick, bool primary = false)
        {
            var root = NewRect("Button_" + text, parent);
            root.sizeDelta = new Vector2(w, h);
            var plaque = NewImage("Plaque", root, art.plaque, Color.white);
            Stretch(plaque.rectTransform);   // the button plate fills the button (Fix_DD; the old plaque art had clear margins)
            plaque.raycastTarget = true;
            Lampara.UI.HitAreaMin.On(plaque, 0f, 105f, 16f, left: false, right: false);   // Fix_ED: a 72-unit button gets a 40 dp tap area
            var btn = plaque.gameObject.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() => onClick());
            plaque.gameObject.AddComponent<GlossaryPressScale>().target = root;
            var label = NewText("Label", root, text, 36f, art.ink, light: false);
            Stretch(label.rectTransform, new Vector4(40f, 2f, 40f, 8f));
            Fit(label, 26f, 36f, wrap: false);
            Lampara.UI.ButtonPlate.Style(plaque, label, primary);
            return root;
        }

        private void NewArrow(RectTransform parent, string name, float x, float w, float h, bool flip, Action onClick)
        {
            var img = NewImage(name, parent, brass ? art.optArrow : art.arrowButton, Color.white);
            if (brass) flip = !flip;   // Fix_DP: the brass arrow points left
            img.preserveAspect = true;
            img.raycastTarget = true;
            img.rectTransform.sizeDelta = new Vector2(w, h);
            img.rectTransform.anchoredPosition = new Vector2(x, 0f);
            Lampara.UI.HitAreaMin.On(img, 100f, 100f, 12f);   // Fix_ED: an arrow is 82 x 74 units: 100 x 100 is about 38 dp
            if (flip) img.rectTransform.localScale = new Vector3(-1f, 1f, 1f);
            var btn = img.gameObject.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() => onClick());
            img.gameObject.AddComponent<GlossaryPressScale>();
        }

        // ── Replay Tutorial confirmation ──

        private void BuildConfirm()
        {
            confirm = NewRect("Confirm", fit);
            Stretch(confirm, new Vector4(-2000f, -2000f, -2000f, -2000f));
            confirmGroup = confirm.gameObject.AddComponent<CanvasGroup>();
            var shade = NewImage("Dim", confirm, null, new Color(0f, 0f, 0f, 0.8f));
            Stretch(shade.rectTransform);
            shade.raycastTarget = true;

            var window = NewImage("Window", confirm, null, new Color(0f, 0f, 0f, 0f));
            confirmWindow = window.rectTransform;
            confirmWindow.sizeDelta = new Vector2(940f, 470f);
            window.raycastTarget = true;
            if (brass)
            {
                var panel = NewSliced("Panel", confirmWindow, art.optRow, Color.white, 2f);   // Fix_DP: a big row panel as the card
                Stretch(panel.rectTransform);
            }
            else
            {
                var fill = NewSliced("Parchment", confirmWindow, art.cardFill, Color.white, 0.8f);
                Stretch(fill.rectTransform, new Vector4(16f, 16f, 16f, 16f));
                var frame = NewSliced("Frame", confirmWindow, art.cardFrame, Color.white, 1.9f);
                Stretch(frame.rectTransform, new Vector4(-6f, -6f, -6f, -6f));
            }

            confirmTitle = NewText("Title", confirmWindow, "", 56f, Ink, light: brass);
            TopLeft(confirmTitle.rectTransform, 60f, 60f, 820f, 80f);
            Fit(confirmTitle, 40f, 56f, wrap: false);
            var rule = NewImage("Rule", confirmWindow, null, art.goldRule);
            TopLeft(rule.rectTransform, 200f, 150f, 540f, 3f);
            confirmBody = NewText("Body", confirmWindow, "", 36f, Ink, light: brass);
            TopLeft(confirmBody.rectTransform, 80f, 176f, 780f, 110f);
            Fit(confirmBody, 28f, 36f, wrap: true);

            var act = NewQuestButton(confirmWindow, "Confirm", 300f, 74f, RunConfirmAction, primary: true);
            confirmActionLabel = act.GetComponentInChildren<TextMeshProUGUI>();
            TopLeft(act, 470f - 320f, 330f, 300f, 74f);
            var cancel = NewQuestButton(confirmWindow, "Cancel", 300f, 74f, HideConfirmAnimated);
            TopLeft(cancel, 470f + 20f, 330f, 300f, 74f);

            confirm.gameObject.SetActive(false);
        }

        /// <summary>Asks before something the player cannot casually undo. One window, reworded per use.</summary>
        private void ShowConfirm(string title, string body, string buttonText, Action action)
        {
            if (phase != Phase.Open) return;
            confirmTitle.text = title;
            confirmBody.text = body;
            if (confirmActionLabel != null) confirmActionLabel.text = buttonText;
            confirmAction = action;
            confirm.gameObject.SetActive(true);
            confirmClosing = false;
            confirmTime = 0f;
            Play(Tick, 0.6f);
        }

        private void RunConfirmAction()
        {
            var action = confirmAction;
            confirmAction = null;
            action?.Invoke();
        }

        private void HideConfirmAnimated()
        {
            if (confirmTime < 0f || confirmClosing) return;
            confirmClosing = true;
            confirmTime = 0f;
        }

        private void HideConfirm()
        {
            confirmTime = -1f;
            confirmClosing = false;
            if (confirm != null) confirm.gameObject.SetActive(false);
        }

        private void UpdateConfirm(float dt)
        {
            if (confirmTime < 0f) return;
            confirmTime += dt;
            float p = Mathf.Clamp01(confirmTime / (confirmClosing ? 0.14f : 0.22f));
            confirmGroup.alpha = confirmClosing ? 1f - p : Mathf.Clamp01(p * 2f);
            float s = confirmClosing ? Mathf.Lerp(1f, 0.95f, p) : Mathf.LerpUnclamped(0.88f, 1f, EaseOutBack(p));
            confirmWindow.localScale = new Vector3(s, s, 1f);
            if (confirmClosing && p >= 1f) HideConfirm();
        }

        private void ReplayTutorial()
        {
            // start the tutorial from its first stage; quest progress and achievements are untouched
            PlayerPrefs.DeleteKey(DialogueManager.TutorialStageKey);
            PlayerPrefs.DeleteKey("TUTORIAL_SUSPICION");
            PlayerPrefs.DeleteKey("AR_CODEX_COMPLETED");
            PlayerPrefs.Save();
            HideConfirm();
            phase = Phase.Closed;
            gameObject.SetActive(false);
            var loader = FindAnyObjectByType<LevelLoader>();
            if (loader != null) loader.LoadLevel("Tutorial");
            else SceneManager.LoadScene("Tutorial");
        }

        /// <summary>Fix_EN: closes Options and plays the Lobby tour (the row only shows in the Lobby).</summary>
        private void ShowLobbyGuide()
        {
            HideConfirm();
            Close();
            Lampara.Lobby.LobbyGuide.ReplayAfterPanelCloses();
        }

        /// <summary>Fix_GD: every screen's first-time guide shows again the next time that screen opens.</summary>
        private void ShowScreenGuides()
        {
            Lampara.Lobby.PanelGuides.ResetAll();
            ARNoticeCard.Show("Screen Guides", "Guides Ready",
                              "The guide of each screen will show again the next time you open that screen: the Quest Map, Achievements, Options, Leaderboard and the Book.",
                              "OK", null);
        }

        /// <summary>Plays the prologue again and comes back here (the row is hidden during a quest).</summary>
        private void WatchPrologue()
        {
            HideConfirm();
            phase = Phase.Closed;
            gameObject.SetActive(false);
            StoryManager.Replay(SceneManager.GetActiveScene().name);
        }

        /// <summary>
        /// Signs out and returns to the login screen. Progress is already saved at each checkpoint, so
        /// there is nothing to flush here; AuthManager.ClearLocalSession is the one path that clears the
        /// token, the static player fields and GameManager's in-memory data together.
        ///
        /// The row is hidden during a quest, so this only ever runs from the Lobby or the Main Menu.
        /// </summary>
        private void LogOut()
        {
            HideConfirm();
            phase = Phase.Closed;
            gameObject.SetActive(false);

            // the same sign-out as the Lobby's button (saves the last suspicion change, tells the server)
            var runner = FindAnyObjectByType<LevelLoader>();
            var host = runner != null ? (MonoBehaviour)runner : FindAnyObjectByType<GameManager>();
            if (host != null) host.StartCoroutine(LobbyManager.SignOutRoutine(runner));
            else
            {
                Lampara.Auth.RememberMe.Forget();
                AuthManager.ClearLocalSession();
                SceneManager.LoadScene("Auth Page");
            }
        }

        // ─────────────────────────────────────────────────────────── misc

        private AudioClip Tick => tickSound != null ? tickSound : tickSound = GlossarySfx.Rustle(0.16f);

        private void Play(AudioClip clip, float volumeScale = 1f)
        {
            if (clip == null) return;
            if (audioSource == null)
            {
                audioSource = NewAudio(gameObject);
                GameAudio.Route(audioSource, AudioCategory.Sfx);
            }
            audioSource.PlayOneShot(clip, (art != null ? art.volume : 0.8f) * volumeScale);
        }

        private static void EnsureEventSystem()
        {
            if (EventSystem.current != null || FindAnyObjectByType<EventSystem>() != null) return;
            var es = new GameObject("EventSystem", typeof(EventSystem));
#if ENABLE_INPUT_SYSTEM
            es.AddComponent<InputSystemUIInputModule>();
#else
            es.AddComponent<StandaloneInputModule>();
#endif
        }

        private void OnDestroy()
        {
            if (current == this) current = null;
        }

#if UNITY_EDITOR
        /// <summary>Editor previews: build and show a tab fully open without animation.</summary>
        public void PreviewOpen(int tab, bool quest, bool withConfirm)
        {
            Build();
            inQuest = quest;
            if (replayRow != null) replayRow.gameObject.SetActive(!inQuest);
            if (prologueRow != null) prologueRow.gameObject.SetActive(!inQuest);
            if (logOutRow != null) logOutRow.gameObject.SetActive(!inQuest);
            foreach (var refresh in refreshers) refresh();
            SelectTab(tab, instant: true);
            phase = Phase.Open;
            Apply(1f, opening: true);
            pageTime = 99f;
            AnimateRows();
            if (withConfirm)
            {
                confirm.gameObject.SetActive(true);
                confirmGroup.alpha = 1f;
                confirmWindow.localScale = Vector3.one;
            }
            FitToScreen();
        }
#endif
    }
}
