using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Lampara.Glossary;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif
using static Lampara.Achievements.AchievementUI;

namespace Lampara.Achievements
{
    /// <summary>
    /// The "Logros" screen: the Quest Map board with a red title ribbon, a progress summary, category tabs
    /// on the left and a two-column list of achievement cards. Tapping a card opens its detail page.
    ///
    /// Built entirely from code (art in Resources/Achievements/AchievementArt), in design units of a
    /// 1920 x 1080 canvas. The board is scaled down to fit narrow screens, never up.
    /// Text follows the Glossary sizes: labels 40, body 32-36.
    /// </summary>
    public class AchievementsPanel : MonoBehaviour
    {
        private static AchievementsPanel current;
        public static bool IsOpen => current != null && current.phase != Phase.Closed;
        /// <summary>Fix_GD: fully open (not opening or closing): the screen guide waits for this.</summary>
        public static bool IsSettled => current != null && current.phase == Phase.Open;

        /// <summary>Closes the Achievements book if it is open (Android back button). True if it did something.</summary>
        public static bool CloseCurrent()
        {
            if (!IsOpen) return false;
            current.Close();
            return true;
        }

        public static void Show()
        {
            if (current == null) Create();
            current.Open();
        }

        private static void Create()
        {
            EnsureEventSystem();
            var go = new GameObject("AchievementsPanel", typeof(RectTransform));
            go.layer = 5;
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 520;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 1f;
            go.AddComponent<GraphicRaycaster>();
            current = go.AddComponent<AchievementsPanel>();
            current.Build();
            go.SetActive(false);
        }

        // ── layout (design units, board top-left origin) ──
        private const float BOARD_W = 1800f;
        private const float BOARD_ART_W = 1669f, BOARD_ART_H = 877f;
        private static float BoardH => BOARD_W * BOARD_ART_H / BOARD_ART_W;
        private static readonly Vector2 FitSize = new Vector2(1820f, 1100f);
        private const float CARD_H = 232f;
        private const float DimAlpha = 0.95f;
        private const float ScreenMargin = 16f;

        private static readonly (string label, AchievementCategory? category)[] Tabs =
        {
            ("All", null), ("Story", AchievementCategory.Story), ("Mastery", AchievementCategory.Mastery),
            ("Artifacts", AchievementCategory.Artifacts), ("Knowledge", AchievementCategory.Knowledge), ("Secrets", AchievementCategory.Secrets)
        };

        private enum Phase { Closed, Opening, Open, Closing }
        private Phase phase = Phase.Closed;
        private float phaseTime;

        private AchievementArt art;
        private CanvasGroup rootGroup, boardGroup, detailGroup;
        private Image dim, detailDim;
        private RectTransform fit, board, content, parking, detailWindow;
        private ScrollRect scroll;
        private TextMeshProUGUI countText, percentText;
        private AchievementBarFill summaryFill;
        private readonly List<TabView> tabs = new List<TabView>();
        private readonly List<CardView> cards = new List<CardView>();
        private readonly List<RowView> rows = new List<RowView>();
        private int tabIndex;
        private int shownVersion = -1;
        private int scrollTopFrames;
        private AudioSource audioSource;
        private AudioClip openSound, pageSound;

        // detail page
        private CardView detailCard;
        private float detailTime = -1f;
        private bool detailClosing;
        private MedalView detailMedal;
        private Image detailGlow;
        private TextMeshProUGUI detailTitle, detailTier, detailDesc, detailStatus, detailBarText;
        private Image detailPill;
        private RectTransform detailBar;
        private AchievementBarFill detailBarFill;

        private class TabView { public RectTransform root; public Image frame, glow, dot; public TextMeshProUGUI label, dotCount; }
        private class RowView { public RectTransform root; public RectTransform spacer; }

        private class CardView
        {
            public AchievementDefinition def;
            public RectTransform root, body;
            public Image bg, frame, glow, check, lockImg, nuevo;
            public MedalView medal;
            public TextMeshProUGUI title, desc, status, barText;
            public RectTransform bar;
            public AchievementBarFill barFill;
            public bool isNew;
            public float appear;   // stagger timer for the open animation
        }

        // ─────────────────────────────────────────────────────────── open / close

        public void Open()
        {
            Build();
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            HideDetailImmediate();
            Refresh();
            // the "Nuevo" ribbons show during this visit; the Lobby badge clears now
            AchievementService.MarkAllSeen();
            shownVersion = AchievementService.Version;
            SelectTab(tabIndex, instant: true);
            phase = Phase.Opening;
            phaseTime = 0f;
            rootGroup.interactable = false;
            // Fix_EM: with the cabinet doors, the niches wait until the doors have started to swing open
            doorTime = 0f;
            for (int i = 0; i < cards.Count; i++) cards[i].appear = doors != null ? -0.32f : 0f;
            if (doors != null) doors.Apply(0f);
            ApplyOpenClose(0f, opening: true);
            Play(art.openClip != null ? art.openClip : (openSound != null ? openSound : openSound = Lampara.FX.SfxFiles.Get("Sfx_CabinetOpen") ?? GlossarySfx.Rustle(0.34f)));   // Fix_EK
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

            if (phase == Phase.Opening)
            {
                phaseTime += dt;
                float p = Mathf.Clamp01(phaseTime / 0.3f);
                ApplyOpenClose(p, opening: true);
                if (p >= 1f) { phase = Phase.Open; rootGroup.interactable = true; }
            }
            else if (phase == Phase.Closing)
            {
                phaseTime += dt;
                float p = Mathf.Clamp01(phaseTime / 0.18f);
                ApplyOpenClose(1f - p, opening: false);
                if (p >= 1f)
                {
                    phase = Phase.Closed;
                    gameObject.SetActive(false);
                    return;
                }
            }

            // cards fade and rise in one after another
            int visibleIndex = 0;
            foreach (var row in rows)
            {
                if (!row.root.gameObject.activeSelf) continue;
                for (int c = 0; c < row.root.childCount; c++)
                {
                    var card = cards.Find(x => x.root == row.root.GetChild(c));
                    if (card == null) continue;
                    float delay = Mathf.Min(visibleIndex, 8) * 0.035f;
                    card.appear += dt;
                    float t = Mathf.Clamp01((card.appear - 0.08f - delay) / 0.22f);
                    card.body.anchoredPosition = new Vector2(0f, -18f * (1f - EaseOut(t)));
                    var g = card.body.GetComponent<CanvasGroup>();
                    g.alpha = t;
                    visibleIndex++;
                }
            }

            // "Nuevo" cards breathe
            float pulse = 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 3.2f);
            foreach (var card in cards)
                if (card.isNew) card.glow.color = new Color(1f, 0.82f, 0.35f, 0.55f + 0.45f * pulse);

            if (doors != null && doorTime >= 0f)
            {
                doorTime += dt;
                doors.Apply(doorTime);
                if (doorTime >= CabinetDoors.Total) doorTime = -1f;
            }

            UpdateDetail(dt);

            if (phase == Phase.Open && shownVersion != AchievementService.Version)
            {
                shownVersion = AchievementService.Version;
                Refresh();
            }
        }

        private CabinetDoors doors;
        private float doorTime = -1f;

        private void LateUpdate()
        {
            if (scrollTopFrames > 0)
            {
                scrollTopFrames--;
                if (scroll != null && scroll.content != null)
                {
                    scroll.StopMovement();
                    scroll.content.anchoredPosition = new Vector2(scroll.content.anchoredPosition.x, 0f);
                }
            }
        }

        private void ApplyOpenClose(float p, bool opening)
        {
            float e = opening ? EaseOutBack(p) : EaseOut(p);
            dim.color = new Color(0f, 0f, 0f, DimAlpha * Mathf.Clamp01(p * 1.6f));
            boardGroup.alpha = Mathf.Clamp01(p * 1.8f);
            float s = Mathf.LerpUnclamped(opening ? 0.9f : 0.96f, 1f, e);
            board.localScale = new Vector3(s, s, 1f);
        }

        private void FitToScreen()
        {
            var area = ((RectTransform)transform).rect.size;
            if (area.x <= 1f || area.y <= 1f) return;
            float scale = Mathf.Min(1f, (area.x - ScreenMargin * 2f) / FitSize.x, (area.y - ScreenMargin * 2f) / FitSize.y);
            fit.localScale = new Vector3(scale, scale, 1f);
        }

        // ─────────────────────────────────────────────────────────── state

        private void Refresh()
        {
            int unlocked = 0, total = 0;
            foreach (var card in cards)
            {
                ApplyCard(card);
                total++;
                if (AchievementService.IsUnlocked(card.def.id)) unlocked++;
            }
            countText.text = $"{unlocked} / {total} Unlocked";
            RefreshTabBadges();
            float frac = total > 0 ? (float)unlocked / total : 0f;
            percentText.text = Mathf.RoundToInt(frac * 100f) + "%";
            SetBar(summaryFill, frac);
            if (detailCard != null) ShowDetailContent(detailCard);
        }

        private void ApplyCard(CardView card)
        {
            var def = card.def;
            bool unlocked = AchievementService.IsUnlocked(def.id);
            bool secret = def.hidden && !unlocked;
            card.isNew = AchievementService.IsNew(def.id);
            card.medal.Set(def, unlocked);

            card.title.text = secret ? "???" : def.title;
            card.desc.text = secret ? "Hidden achievement." : def.description;
            if (dark)
            {
                // Fix_DJ: the locked picture carries the state; secrets a little darker still
                card.bg.sprite = unlocked || art.achCardLocked == null ? art.achCard : art.achCardLocked;
                if (cabinet) card.bg.sprite = unlocked || art.achNicheLocked == null ? art.achNiche : art.achNicheLocked;   // Fix_DO
                card.bg.color = secret ? new Color(0.86f, 0.86f, 0.86f) : Color.white;
                card.title.color = unlocked ? art.achTitle : new Color(art.achTitle.r, art.achTitle.g, art.achTitle.b, 0.8f);
                card.desc.color = unlocked ? art.achText : new Color(art.achText.r, art.achText.g, art.achText.b, 0.72f);
            }
            else
            {
                card.title.color = unlocked ? art.ink : new Color(art.ink.r, art.ink.g, art.ink.b, 0.85f);
                card.desc.color = unlocked ? art.ink : new Color(art.inkSoft.r, art.inkSoft.g, art.inkSoft.b, 0.95f);
                // locked cards read as older, darker parchment; secrets darker still (as in the reference)
                card.bg.color = unlocked ? Color.white : secret ? new Color(0.78f, 0.72f, 0.63f) : new Color(0.91f, 0.87f, 0.80f);
                card.frame.color = unlocked ? Color.white : new Color(0.86f, 0.82f, 0.76f);
            }

            bool hasBar = AchievementService.TryGetProgress(def, out int cur, out int target);
            bool hasProgress = !unlocked && hasBar;
            card.check.gameObject.SetActive(unlocked);
            card.lockImg.gameObject.SetActive(!unlocked && !hasProgress);
            card.bar.gameObject.SetActive(hasProgress);
            card.barText.gameObject.SetActive(hasProgress);
            if (hasProgress)
            {
                card.barText.text = $"{cur} / {target}";
                SetBar(card.barFill, target > 0 ? (float)cur / target : 0f);
            }
            card.status.text = unlocked ? AchievementService.UnlockDate(def.id) : hasProgress ? "" : "Locked";

            card.nuevo.gameObject.SetActive(card.isNew);
            card.glow.enabled = card.isNew;
        }

        /// <summary>
        /// Shows on each tab how many earned medals in that group have not been looked at yet, so the "Nuevo"
        /// card is easy to find. The "All" tab carries the total.
        /// </summary>
        private void RefreshTabBadges()
        {
            for (int i = 0; i < tabs.Count; i++)
            {
                var filter = Tabs[i].category;
                int unseen = 0;
                foreach (var card in cards)
                    if ((filter == null || card.def.Category == filter.Value) && AchievementService.IsNew(card.def.id)) unseen++;

                var tab = tabs[i];
                if (tab.dot == null) continue;
                tab.dot.gameObject.SetActive(unseen > 0);
                tab.dotCount.text = unseen > 9 ? "9+" : unseen.ToString();
            }
        }

        private static void SetBar(AchievementBarFill fill, float fraction)
        {
            fill.fraction = Mathf.Clamp01(fraction);
            fill.gameObject.SetActive(fill.fraction > 0.001f);
            fill.Apply();
        }

        private void SelectTab(int index, bool instant)
        {
            tabIndex = Mathf.Clamp(index, 0, Tabs.Length - 1);
            for (int i = 0; i < tabs.Count; i++)
            {
                bool on = i == tabIndex;
                if (cabinet)
                {
                    // Fix_DO: the open tab is the gold plaque with dark ink, the others dark wood with light text
                    tabs[i].frame.sprite = on ? art.achTabSelected : art.achTab;
                    tabs[i].label.color = on ? CabinetInkOnGold : art.achTitle;
                    if (art.inkMaterial != null && art.lightMaterial != null)
                        tabs[i].label.fontSharedMaterial = on ? art.inkMaterial : art.lightMaterial;
                    tabs[i].root.localScale = Vector3.one * (on ? 1.03f : 1f);
                    continue;
                }
                tabs[i].glow.enabled = on;
                Lampara.UI.ButtonPlate.SetVariant(tabs[i].frame, tabs[i].label, primary: on);   // Fix_DD: the open tab gets the warm plate
                tabs[i].root.localScale = Vector3.one * (on ? 1.03f : 1f);
            }

            var filter = Tabs[tabIndex].category;
            var list = cards.FindAll(c => filter == null || c.def.Category == filter.Value);
            foreach (var card in cards) card.root.SetParent(parking, false);
            for (int r = 0; r < rows.Count; r++)
            {
                int first = r * 2;
                bool used = first < list.Count;
                rows[r].root.gameObject.SetActive(used);
                if (!used) continue;
                list[first].root.SetParent(rows[r].root, false);
                bool pair = first + 1 < list.Count;
                if (pair) list[first + 1].root.SetParent(rows[r].root, false);
                rows[r].spacer.gameObject.SetActive(!pair);
                rows[r].spacer.SetAsLastSibling();
            }
            foreach (var card in list) card.appear = instant ? card.appear : 0f;
            scrollTopFrames = 3;
            if (!instant) Play(PageSound, 0.5f);
        }

        // ─────────────────────────────────────────────────────────── detail page

        private void OnCardClicked(CardView card)
        {
            if (phase != Phase.Open || card == null) return;
            detailCard = card;
            detailClosing = false;
            detailTime = 0f;
            detailGroup.gameObject.SetActive(true);
            ShowDetailContent(card);
            Play(PageSound, 0.6f);
        }

        private void CloseDetail()
        {
            if (detailCard == null || detailClosing) return;
            detailClosing = true;
            detailTime = 0f;
        }

        private void HideDetailImmediate()
        {
            detailCard = null;
            detailClosing = false;
            detailTime = -1f;
            if (detailGroup != null) detailGroup.gameObject.SetActive(false);
        }

        private void UpdateDetail(float dt)
        {
            if (detailCard == null || detailTime < 0f) return;
            detailTime += dt;
            if (!detailClosing)
            {
                float p = Mathf.Clamp01(detailTime / 0.24f);
                detailGroup.alpha = Mathf.Clamp01(p * 2f);
                float s = Mathf.LerpUnclamped(0.88f, 1f, EaseOutBack(p));
                detailWindow.localScale = new Vector3(s, s, 1f);
            }
            else
            {
                float p = Mathf.Clamp01(detailTime / 0.14f);
                detailGroup.alpha = 1f - p;
                float s = Mathf.Lerp(1f, 0.95f, p);
                detailWindow.localScale = new Vector3(s, s, 1f);
                if (p >= 1f) HideDetailImmediate();
            }
            if (detailGlow.enabled)
                detailGlow.color = new Color(1f, 0.8f, 0.35f, 0.55f + 0.2f * Mathf.Sin(Time.unscaledTime * 2.4f));
        }

        private void ShowDetailContent(CardView card)
        {
            var def = card.def;
            bool unlocked = AchievementService.IsUnlocked(def.id);
            bool secret = def.hidden && !unlocked;
            detailMedal.Set(def, unlocked);
            detailGlow.enabled = unlocked;
            detailTitle.text = secret ? "???" : def.title;
            detailTier.text = $"{def.Tier} Medal  ·  {def.Category}";
            detailDesc.text = secret ? "A secret. Keep playing to discover it." : def.description;

            bool hasBar = AchievementService.TryGetProgress(def, out int cur, out int target);
            bool hasProgress = !unlocked && hasBar;
            detailBar.gameObject.SetActive(hasProgress);
            detailPill.gameObject.SetActive(!hasProgress);
            if (hasProgress)
            {
                detailBarText.text = $"{cur} / {target}";
                SetBar(detailBarFill, target > 0 ? (float)cur / target : 0f);
            }
            else
            {
                string when = AchievementService.UnlockDate(def.id);
                detailStatus.text = !unlocked ? "Not yet unlocked" : when == "Earned earlier" ? "Unlocked  ·  earned earlier" : "Unlocked  ·  " + when;
            }
        }

        // ─────────────────────────────────────────────────────────── building

        private bool built;
        private bool dark;          // Fix_DJ: the dark board, cards and medals (AchievementArt.DarkScreen)
        private float headerDrop;   // Fix_DJ: the summary, tabs and list sit lower, under the new title
        private bool cabinet;       // Fix_DO: the Trophy Cabinet (AchievementArt.CabinetScreen)
        private static readonly Color CabinetInkOnGold = new Color(0.227f, 0.157f, 0.102f);   // 3A281A on the gold tab

        private Color TitleInk => dark ? art.achTitle : art.ink;
        private Color BodyInk => dark ? art.achText : art.ink;
        private Color SoftInk => dark ? art.achSoft : art.inkSoft;

        private void Build()
        {
            if (built) return;
            built = true;
            art = AchievementArt.Instance;
            if (art == null)
            {
                Debug.LogError("[Achievements] Missing Resources/Achievements/AchievementArt asset.");
                return;
            }

            var root = (RectTransform)transform;
            rootGroup = gameObject.AddComponent<CanvasGroup>();

            dim = NewImage("Dim", root, null, new Color(0f, 0f, 0f, DimAlpha));
            Stretch(dim.rectTransform);
            dim.raycastTarget = true;

            fit = NewRect("Fit", root);
            fit.sizeDelta = FitSize;

            dark = art.DarkScreen;   // Fix_DJ
            cabinet = art.CabinetScreen;   // Fix_DO
            headerDrop = dark ? 32f : 0f;
            var boardImg = NewImage("Board", fit, cabinet ? art.achCabinet : dark ? art.achBoard : art.board, Color.white);
            board = boardImg.rectTransform;
            board.sizeDelta = new Vector2(BOARD_W, BoardH);
            board.anchoredPosition = new Vector2(0f, -2f);
            boardImg.raycastTarget = true;
            boardGroup = board.gameObject.AddComponent<CanvasGroup>();

            // the reference board reads as lighter, cream parchment: a soft wash over the painted board
            if (!dark)
            {
                var wash = NewSliced("ParchmentWash", board, art.wash, new Color(1f, 1f, 1f, 0.34f), 0.5f);
                TopLeft(wash.rectTransform, 110f, 60f, BOARD_W - 220f, BoardH - 120f);
            }

            BuildHeader();
            BuildTabs();
            BuildList();
            BuildCards();
            BuildDetail();
            if (cabinet) doors = CabinetDoors.Build(board, 350f, 298f, 1404f, 592f);   // Fix_EM: the shelf panel's two doors
        }

        private RectTransform Box(string name, Transform parent, float x, float y, float w, float h)
        {
            var rt = NewRect(name, parent);
            TopLeft(rt, x, y, w, h);
            return rt;
        }

        private void BuildHeader()
        {
            if (dark) BuildDarkTitle();
            else BuildRibbonTitle();
            float dy = headerDrop;

            // close button in the top-right corner
            var close = NewImage("CloseButton", board, art.closeButton, Color.white);
            if (cabinet) TopLeft(close.rectTransform, 1652f, 52f, 96f, 96f);   // Fix_DO: inside the skyline band, clear of the corner fleur
            else TopLeft(close.rectTransform, BOARD_W - 136f, 20f, 116f, 116f);
            close.raycastTarget = true;
            var closeBtn = close.gameObject.AddComponent<Button>();
            closeBtn.transition = Selectable.Transition.None;
            closeBtn.onClick.AddListener(Close);
            close.gameObject.AddComponent<GlossaryPressScale>();

            if (cabinet) { BuildCabinetSummary(); return; }

            // summary: an ornate gold medal, "9 / 25 Unlocked", an ornate progress bar and the percent
            var medalGlow = NewSliced("SummaryGlow", board, art.glow, new Color(1f, 0.8f, 0.35f, 0.45f), 1.4f);
            TopLeft(medalGlow.rectTransform, 64f, 86f + dy, 220f, 220f);
            var summaryMedal = NewMedal("SummaryMedal", board, 156f);
            TopLeft(summaryMedal.Root, 96f, 118f + dy, 156f, 156f);
            summaryMedal.Medal.sprite = art.Medal(AchievementTier.Gold, true);
            summaryMedal.Icon.sprite = summaryMedal.IconHighlight.sprite = AchievementDatabase.Icon("lamp");
            summaryMedal.Icon.color = AchievementArt.ReliefColor(AchievementTier.Gold, true);
            summaryMedal.IconHighlight.color = AchievementArt.ReliefShadow(true);
            foreach (var (px, py) in new[] { (0f, -88f), (0f, 88f), (-88f, 0f), (88f, 0f) })
            {
                var point = NewImage("MedalPoint", board, art.diamond, Color.white);
                point.preserveAspect = true;
                TopLeft(point.rectTransform, 96f + 78f + px - 15f, 118f + dy + 78f + py - 13f, 30f, 26f);
            }

            countText = NewText("Count", Box("CountBox", board, 300f, 164f + dy, 420f, 64f), "", 46f, TitleInk, light: dark);
            Stretch(countText.rectTransform);
            countText.alignment = TextAlignmentOptions.Left;
            Fit(countText, 36f, 46f, wrap: false);

            var bar = NewBar("SummaryBar", board, 58f, out summaryFill);
            TopLeft(bar, 740f, 167f + dy, 700f, 58f);

            percentText = NewText("Percent", Box("PercentBox", board, 1462f, 164f + dy, 170f, 64f), "", 46f, TitleInk, light: dark);
            Stretch(percentText.rectTransform);
            percentText.alignment = TextAlignmentOptions.Left;

            AddRule(board, 84f, 304f + dy, BOARD_W - 168f, true);
        }

        /// <summary>Fix_DO: the summary as one row in the cabinet's skyline band, under the title (medal, count, bar, percent).</summary>
        private void BuildCabinetSummary()
        {
            var medalGlow = NewSliced("SummaryGlow", board, art.glow, new Color(1f, 0.8f, 0.35f, 0.30f), 1.4f);
            TopLeft(medalGlow.rectTransform, 488f, 128f, 156f, 156f);
            var summaryMedal = NewMedal("SummaryMedal", board, 100f);
            TopLeft(summaryMedal.Root, 516f, 156f, 100f, 100f);
            summaryMedal.Medal.sprite = art.Medal(AchievementTier.Gold, true);
            summaryMedal.Icon.sprite = summaryMedal.IconHighlight.sprite = AchievementDatabase.Icon("lamp");
            summaryMedal.Icon.color = AchievementArt.ReliefColor(AchievementTier.Gold, true);
            summaryMedal.IconHighlight.color = AchievementArt.ReliefShadow(true);

            countText = NewText("Count", Box("CountBox", board, 636f, 176f, 360f, 60f), "", 42f, TitleInk, light: true);
            Stretch(countText.rectTransform);
            countText.alignment = TextAlignmentOptions.Left;
            Fit(countText, 32f, 42f, wrap: false);

            var bar = NewBar("SummaryBar", board, 46f, out summaryFill);
            TopLeft(bar, 1000f, 183f, 440f, 46f);

            percentText = NewText("Percent", Box("PercentBox", board, 1456f, 176f, 160f, 60f), "", 42f, TitleInk, light: true);
            Stretch(percentText.rectTransform);
            percentText.alignment = TextAlignmentOptions.Left;
        }

        /// <summary>Fix_DJ: "Logros / Achievements" as light text under the board's top diamond, with gold rules, like the Quest Map.</summary>
        private void BuildDarkTitle()
        {
            float cx = BOARD_W * 0.5f;
            float ty = cabinet ? -18f : 0f;   // Fix_DO: higher, so the summary row fits in the skyline band under it
            // Fix_FM: one heading in the text language (was "Logros" over a small "Achievements")
            var title = NewText("Title", Box("TitleBox", board, cx - 380f, 64f + ty, 760f, 72f), "Achievements", 60f, art.achTitle, light: true);
            Stretch(title.rectTransform);
            Fit(title, 46f, 60f, wrap: false);
            foreach (float side in new[] { -1f, 1f })
            {
                var rule = NewImage("TitleRule", Box("TitleRuleBox", board, cx + side * 250f - 95f, 98.5f + ty, 190f, 3f), null,
                                    new Color(art.goldRule.r, art.goldRule.g, art.goldRule.b, 0.95f));
                Stretch(rule.rectTransform);
                var d = NewImage("TitleDiamond", board, art.diamond, Color.white);
                d.preserveAspect = true;
                TopLeft(d.rectTransform, cx + side * 456f - 17f, 100f - 15f + ty, 34f, 30f);
            }
        }

        private void BuildRibbonTitle()
        {
            // bookmark hanging from the bottom edge (drawn first so the board frame overlaps its top)
            var mark = NewImage("Bookmark", board, art.bookmark, Color.white);
            TopLeft(mark.rectTransform, BOARD_W * 0.5f - 38f, BoardH - 36f, 76f, 124f);
            mark.transform.SetAsFirstSibling();
            var fleur = NewImage("Fleur", mark.rectTransform, AchievementDatabase.Icon("fleur"), art.gold);
            fleur.preserveAspect = true;
            fleur.rectTransform.sizeDelta = new Vector2(40f, 40f);
            fleur.rectTransform.anchoredPosition = new Vector2(0f, -6f);

            // title ribbon across the top edge, with a gold flourish under it
            var ribbon = NewImage("TitleRibbon", board, art.titleRibbon, Color.white);
            TopLeft(ribbon.rectTransform, BOARD_W * 0.5f - 380f, -80f, 760f, 228f);
            // Fix_FM: one heading in the text language, in the middle of the ribbon
            var title = NewText("Title", ribbon.rectTransform, "Achievements", 70f, art.gold, light: true);
            Stretch(title.rectTransform, new Vector4(150f, 30f, 150f, 90f));
            Fit(title, 50f, 70f, wrap: false);
        }

        /// <summary>A thin gold rule with diamonds at its ends (and centre).</summary>
        private void AddRule(Transform parent, float x, float y, float width, bool centreDiamond)
        {
            var rule = NewImage("Rule", Box("RuleBox", parent, x + 14f, y - 1.5f, width - 28f, 3f), null, new Color(art.goldRule.r, art.goldRule.g, art.goldRule.b, 0.9f));
            Stretch(rule.rectTransform);
            var shade = NewImage("RuleShade", Box("RuleShadeBox", parent, x + 14f, y + 1.5f, width - 28f, 2f), null, new Color(0.25f, 0.14f, 0.05f, 0.35f));
            Stretch(shade.rectTransform);
            var ends = centreDiamond ? new[] { x, x + width * 0.5f, x + width } : new[] { x, x + width };
            foreach (float cx in ends)
            {
                bool mid = Mathf.Abs(cx - (x + width * 0.5f)) < 1f;
                float w = mid ? 40f : 26f, h = mid ? 35f : 23f;
                var d = NewImage("RuleDiamond", parent, art.diamond, Color.white);
                d.preserveAspect = true;
                TopLeft(d.rectTransform, cx - w * 0.5f, y - h * 0.5f, w, h);
            }
        }

        private RectTransform NewBar(string name, Transform parent, float height, out AchievementBarFill fill)
        {
            // Frame art: 2131 x 355, 9-sliced 380 / 60. Its opening starts 228 px in (290 px at the top and
            // bottom rows) and 47 px down. The track uses a mask of exactly that opening, sliced the same way,
            // so it fills the frame edge to edge with no parchment showing in the corners.
            float ppu = 355f / height;
            var root = NewRect(name, parent);
            var track = NewSliced("Track", root, art.plaqueInner, new Color(0.17f, 0.09f, 0.04f, 1f), ppu);
            Stretch(track.rectTransform);
            var area = NewRect("FillArea", root);
            float side = 290f / ppu + 3f, edge = 47f / ppu + 3f;
            Stretch(area, new Vector4(side, edge, side, edge));
            float inner = height - edge * 2f;
            var img = NewSliced("Fill", area, art.barFill, Color.white, 24f / Mathf.Max(1f, inner * 0.5f));
            img.rectTransform.anchorMin = new Vector2(0f, 0f);
            img.rectTransform.anchorMax = new Vector2(0f, 1f);
            img.rectTransform.pivot = new Vector2(0f, 0.5f);
            img.rectTransform.anchoredPosition = Vector2.zero;
            img.rectTransform.sizeDelta = Vector2.zero;
            fill = img.gameObject.AddComponent<AchievementBarFill>();
            var frame = NewSliced("Frame", root, art.plaqueFrame, Color.white, ppu);
            Stretch(frame.rectTransform);
            return root;
        }

        private void BuildTabs()
        {
            if (cabinet) { BuildCabinetTabs(); return; }   // Fix_DO
            // Same plaque as the Lobby and Quest Map buttons (QuestButton.png). The tab rect is the visible plaque;
            // the image extends past it by the art's transparent margin. The column stays clear of the board's
            // corner curls (x < 120 below y 820) and of the card list (x >= 408).
            const float TAB_X = 124f, TAB_W = 272f, TAB_H = 70f, STEP = 88f;
            float TAB_Y = 334f + headerDrop;
            // glows first, so a selected tab's glow never draws over its neighbours
            var glows = new Image[Tabs.Length];
            for (int i = 0; i < Tabs.Length; i++)
            {
                glows[i] = NewSliced("Tab_" + Tabs[i].label + "_Glow", board, art.glow, new Color(1f, 0.82f, 0.32f, 1f), 2.4f);
                TopLeft(glows[i].rectTransform, TAB_X - 14f, TAB_Y + i * STEP - 12f, TAB_W + 28f, TAB_H + 24f);
            }
            for (int i = 0; i < Tabs.Length; i++)
            {
                int index = i;
                var root = Box("Tab_" + Tabs[i].label, board, TAB_X, TAB_Y + i * STEP, TAB_W, TAB_H);
                var plaque = NewImage("Plaque", root, art.plaque, Color.white);
                Stretch(plaque.rectTransform);   // the button plate fills the button (Fix_DD; the old plaque art had clear margins)
                plaque.raycastTarget = true;
                var btn = plaque.gameObject.AddComponent<Button>();
                btn.transition = Selectable.Transition.None;
                btn.onClick.AddListener(() => { if (phase == Phase.Open && index != tabIndex) SelectTab(index, instant: false); });
                plaque.gameObject.AddComponent<GlossaryPressScale>().target = root;
                var label = NewText("Label", root, Tabs[i].label, 36f, art.ink, light: false);
                Stretch(label.rectTransform, new Vector4(40f, 2f, 40f, 8f));
                Fit(label, 26f, 36f, wrap: false);
                Lampara.UI.ButtonPlate.Style(plaque, label, primary: false);   // SelectTab makes the open tab primary

                // red badge on the tab that holds a medal you have not looked at yet
                var dot = NewSliced("NewDot", root, art.pill, new Color(0.62f, 0.09f, 0.09f, 1f), 3.2f);
                dot.rectTransform.anchorMin = dot.rectTransform.anchorMax = new Vector2(1f, 1f);
                dot.rectTransform.sizeDelta = new Vector2(44f, 44f);
                dot.rectTransform.anchoredPosition = new Vector2(-6f, -2f);
                var dotCount = NewText("Count", dot.rectTransform, "", 26f, new Color(1f, 0.93f, 0.80f), light: true);
                Stretch(dotCount.rectTransform, new Vector4(2f, 2f, 2f, 4f));
                Fit(dotCount, 18f, 26f, wrap: false);
                dot.gameObject.SetActive(false);

                tabs.Add(new TabView { root = root, frame = plaque, glow = glows[i], label = label, dot = dot, dotCount = dotCount });
            }
        }

        /// <summary>Fix_DO: the category buttons as plaques in the cabinet's side column, above its books and lantern (SelectTab makes the open one gold).</summary>
        private void BuildCabinetTabs()
        {
            const float X = 54f, W = 242f, H = 76f, TOP = 310f, STEP = 88f;   // Fix_ED: H 66 -> 76, STEP 72 -> 88 (a tab was 24 dp tall on a phone; now 28 dp with a 33 dp tap area)
            for (int i = 0; i < Tabs.Length; i++)
            {
                int index = i;
                var root = Box("Tab_" + Tabs[i].label, board, X, TOP + i * STEP, W, H);
                var plaque = NewImage("Plaque", root, art.achTab, Color.white);
                Stretch(plaque.rectTransform);
                plaque.raycastTarget = true;
                Lampara.UI.HitAreaMin.On(plaque, 0f, 92f, 6f, left: false, right: false);   // Fix_ED: the whole pitch of the column
                var btn = plaque.gameObject.AddComponent<Button>();
                btn.transition = Selectable.Transition.None;
                btn.onClick.AddListener(() => { if (phase == Phase.Open && index != tabIndex) SelectTab(index, instant: false); });
                plaque.gameObject.AddComponent<GlossaryPressScale>().target = root;
                var label = NewText("Label", root, Tabs[i].label, 34f, art.achTitle, light: true);
                Stretch(label.rectTransform, new Vector4(22f, 4f, 22f, 10f));   // clear of the bottom diamond
                Fit(label, 24f, 34f, wrap: false);

                // red badge on the top-right corner: the tab holds a medal you have not looked at yet
                var dot = NewSliced("NewDot", root, art.pill, new Color(0.62f, 0.09f, 0.09f, 1f), 3.2f);
                dot.rectTransform.anchorMin = dot.rectTransform.anchorMax = new Vector2(1f, 1f);
                dot.rectTransform.sizeDelta = new Vector2(40f, 40f);
                dot.rectTransform.anchoredPosition = new Vector2(-8f, -4f);
                var dotCount = NewText("Count", dot.rectTransform, "", 24f, new Color(1f, 0.93f, 0.80f), light: true);
                Stretch(dotCount.rectTransform, new Vector4(2f, 2f, 2f, 4f));
                Fit(dotCount, 18f, 24f, wrap: false);
                dot.gameObject.SetActive(false);

                tabs.Add(new TabView { root = root, frame = plaque, glow = null, label = label, dot = dot, dotCount = dotCount });
            }
        }

        private void BuildList()
        {
            float listTop = 318f + headerDrop, listBottom = dark ? 62f : 44f;   // Fix_DJ: clear of the dark board's frame
            float listX = 408f, listRight = 58f;
            if (cabinet) { listTop = 302f; listBottom = 56f; listX = 352f; listRight = BOARD_W - 1756f; }   // Fix_DO: inside the shelf panel
            var holder = Box("List", board, listX, listTop, BOARD_W - listX - listRight, BoardH - listTop - listBottom);
            scroll = holder.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Elastic;
            scroll.elasticity = 0.08f;
            scroll.scrollSensitivity = 40f;
            scroll.inertia = true;
            scroll.decelerationRate = 0.12f;

            var viewport = NewRect("Viewport", holder);
            Stretch(viewport, new Vector4(0f, 0f, 34f, 0f));
            viewport.gameObject.AddComponent<RectMask2D>().softness = new Vector2Int(0, 22);
            var hit = viewport.gameObject.AddComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0f);
            scroll.viewport = viewport;

            content = NewRect("Content", viewport);
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.sizeDelta = Vector2.zero;
            var vlg = content.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.childControlWidth = vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            vlg.spacing = 16f;
            vlg.padding = new RectOffset(16, 16, 34, 28);   // room for a top-row "Nuevo" ribbon under the rule
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.content = content;

            // ornate gold scrollbar: a rail with diamond caps and a gold knob
            var bar = NewImage("Scrollbar", holder, null, new Color(0f, 0f, 0f, 0f));
            bar.rectTransform.anchorMin = new Vector2(1f, 0f);
            bar.rectTransform.anchorMax = new Vector2(1f, 1f);
            bar.rectTransform.pivot = new Vector2(1f, 0.5f);
            bar.rectTransform.offsetMin = new Vector2(-24f, cabinet ? 20f : 118f);   // stop above the board's bottom-right curl (Fix_DJ board)
            bar.rectTransform.offsetMax = new Vector2(0f, -22f);
            bar.raycastTarget = true;
            var rail = NewImage("Rail", bar.rectTransform, null, new Color(0.62f, 0.44f, 0.15f, 1f));
            rail.rectTransform.anchorMin = new Vector2(0.5f, 0f);
            rail.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            rail.rectTransform.sizeDelta = new Vector2(7f, 0f);
            var railCore = NewImage("RailCore", rail.rectTransform, null, new Color(0.22f, 0.12f, 0.05f, 1f));
            Stretch(railCore.rectTransform, new Vector4(2f, 0f, 2f, 0f));
            foreach (float yAnchor in new[] { 0f, 1f })
            {
                var cap = NewImage("Cap", bar.rectTransform, art.diamond, Color.white);
                cap.preserveAspect = true;
                cap.rectTransform.anchorMin = cap.rectTransform.anchorMax = new Vector2(0.5f, yAnchor);
                cap.rectTransform.sizeDelta = new Vector2(30f, 26f);
                cap.rectTransform.anchoredPosition = new Vector2(0f, yAnchor < 0.5f ? -10f : 10f);
            }
            var area = NewRect("Area", bar.rectTransform);
            Stretch(area, new Vector4(0f, 14f, 0f, 14f));
            var handle = NewSliced("Handle", area, art.barFill, Color.white, 4f);
            Stretch(handle.rectTransform, new Vector4(5f, 0f, 5f, 0f));
            var knob = NewImage("Knob", handle.rectTransform, art.diamond, Color.white);
            knob.preserveAspect = true;
            knob.rectTransform.sizeDelta = new Vector2(28f, 24f);
            var sb = bar.gameObject.AddComponent<Scrollbar>();
            sb.direction = Scrollbar.Direction.BottomToTop;
            sb.handleRect = handle.rectTransform;
            sb.targetGraphic = handle;
            scroll.verticalScrollbar = sb;
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;

            parking = NewRect("Parking", holder);
            parking.gameObject.SetActive(false);
        }

        private void BuildCards()
        {
            var defs = AchievementDatabase.All;
            int rowCount = (defs.Count + 1) / 2;
            for (int r = 0; r < rowCount; r++)
            {
                var row = AchievementUI.NewRect("Row" + r, content);
                var le = row.gameObject.AddComponent<LayoutElement>();
                le.preferredHeight = le.minHeight = CARD_H;
                var hlg = row.gameObject.AddComponent<HorizontalLayoutGroup>();
                hlg.childControlWidth = hlg.childControlHeight = true;
                hlg.childForceExpandWidth = true;
                hlg.childForceExpandHeight = true;
                hlg.spacing = 20f;
                var spacer = AchievementUI.NewRect("Spacer", row);
                spacer.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
                rows.Add(new RowView { root = row, spacer = spacer });
            }
            foreach (var def in defs) cards.Add(NewCard(def));
        }

        private CardView NewCard(AchievementDefinition def)
        {
            var card = new CardView { def = def };
            card.root = AchievementUI.NewRect("Card_" + def.id, parking);
            var le = card.root.gameObject.AddComponent<LayoutElement>();
            le.flexibleWidth = 1f;
            le.minHeight = le.preferredHeight = CARD_H;

            card.glow = NewSliced("Glow", card.root, art.glow, new Color(1f, 0.82f, 0.35f, 1f), 2.2f);
            Stretch(card.glow.rectTransform, new Vector4(-38f, -34f, -38f, -34f));

            card.body = AchievementUI.NewRect("Body", card.root);
            Stretch(card.body);
            card.body.gameObject.AddComponent<CanvasGroup>();

            if (dark)
            {
                // Fix_DJ: one picture per state, made at the card's exact shape (624 x 232)
                card.bg = NewImage("Card", card.body, cabinet ? art.achNiche : art.achCard, Color.white);
                Stretch(card.bg.rectTransform);
            }
            else
            {
                card.bg = NewSliced("Parchment", card.body, art.cardFill, Color.white, 1.2f);
                Stretch(card.bg.rectTransform, new Vector4(8f, 8f, 8f, 8f));
            }
            card.bg.raycastTarget = true;
            card.frame = NewSliced("Frame", card.body, art.cardFrame, Color.white, 4.4f);
            Stretch(card.frame.rectTransform);
            card.frame.enabled = !dark;

            card.medal = NewMedal("Medal", card.body, 150f);
            card.medal.Root.anchorMin = card.medal.Root.anchorMax = new Vector2(0f, 0.5f);
            card.medal.Root.anchoredPosition = new Vector2(30f + 75f, cabinet ? 10f : 0f);   // Fix_DO: stands on the shelf ledge

            card.title = NewText("Title", card.body, "", 40f, TitleInk, light: dark);
            Anchor(card.title.rectTransform, 200f, cabinet ? 22f : 26f, 112f, 52f);
            card.title.alignment = TextAlignmentOptions.BottomLeft;
            Fit(card.title, 22f, 40f, wrap: false);   // Fix_CC: min was 30

            card.desc = NewText("Description", card.body, "", 32f, BodyInk, light: dark);
            Anchor(card.desc.rectTransform, 200f, cabinet ? 72f : 78f, 40f, cabinet ? 68f : 74f);
            card.desc.alignment = TextAlignmentOptions.TopLeft;
            card.desc.lineSpacing = -8f;
            Fit(card.desc, 26f, 31f, wrap: true);

            // top-right: the check seal (earned) or a padlock (locked), as in the reference
            card.check = NewImage("Check", card.body, dark && art.achCheck != null ? art.achCheck : art.checkSeal, Color.white);
            card.check.preserveAspect = true;
            AnchorTopRight(card.check.rectTransform, 56f, 30f, 50f, 50f);
            card.lockImg = NewImage("Lock", card.body, dark && art.achLock != null ? art.achLock : art.lockIcon, Color.white);
            card.lockImg.preserveAspect = true;
            AnchorTopRight(card.lockImg.rectTransform, 58f, 28f, 44f, 50f);

            // bottom-right: the date, "Earned earlier" or "Locked"; progress bar + count for counted ones
            card.status = NewText("Status", card.body, "", 30f, SoftInk, light: dark);
            AnchorBottomRight(card.status.rectTransform, 60f, cabinet ? 46f : 16f, 340f, 42f);   // Fix_DO: above the shelf ledge
            card.status.alignment = TextAlignmentOptions.Right;
            card.status.fontStyle = FontStyles.Italic;

            card.bar = NewBar("Progress", card.body, 36f, out card.barFill);
            card.bar.anchorMin = new Vector2(0f, 0f);
            card.bar.anchorMax = new Vector2(1f, 0f);
            card.bar.pivot = new Vector2(0.5f, 0f);
            card.bar.offsetMin = new Vector2(196f, cabinet ? 52f : 30f);
            card.bar.offsetMax = new Vector2(-170f, cabinet ? 86f : 66f);
            card.barText = NewText("ProgressText", card.body, "", 32f, TitleInk, light: dark);
            AnchorBottomRight(card.barText.rectTransform, 60f, cabinet ? 46f : 26f, 104f, 46f);
            card.barText.alignment = TextAlignmentOptions.Right;

            card.nuevo = NewImage("Nuevo", card.root, cabinet && art.achNuevoPill != null ? art.achNuevoPill : art.nuevoRibbon, Color.white);
            card.nuevo.rectTransform.anchorMin = card.nuevo.rectTransform.anchorMax = new Vector2(1f, 1f);
            card.nuevo.rectTransform.sizeDelta = new Vector2(150f, 44f);
            card.nuevo.rectTransform.anchoredPosition = new Vector2(-160f, 4f);
            var nuevoText = NewText("Label", card.nuevo.rectTransform, "Nuevo", 26f, art.parchmentText, light: true);
            Stretch(nuevoText.rectTransform, cabinet ? new Vector4(22f, 2f, 22f, 6f) : new Vector4(24f, 2f, 30f, 6f));

            var btn = card.bg.gameObject.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() => OnCardClicked(card));
            card.bg.gameObject.AddComponent<GlossaryPressScale>().target = card.body;
            return card;
        }

        private static void AnchorTopRight(RectTransform rt, float right, float top, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(1f, 1f);
            rt.sizeDelta = new Vector2(w, h);
            rt.anchoredPosition = new Vector2(-right, -top);
        }

        /// <summary>Stretches horizontally between left and right insets, at a fixed top offset and height.</summary>
        private static void Anchor(RectTransform rt, float left, float top, float right, float height)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.offsetMin = new Vector2(left, -top - height);
            rt.offsetMax = new Vector2(-right, -top);
        }

        private static void AnchorBottomRight(RectTransform rt, float right, float bottom, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(1f, 0f);
            rt.sizeDelta = new Vector2(w, h);
            rt.anchoredPosition = new Vector2(-right, bottom);
        }

        private void BuildDetail()
        {
            var holder = AchievementUI.NewRect("Detail", fit);
            Stretch(holder, new Vector4(-2000f, -2000f, -2000f, -2000f));
            detailGroup = holder.gameObject.AddComponent<CanvasGroup>();

            detailDim = NewImage("Dim", holder, null, new Color(0f, 0f, 0f, 0.8f));
            Stretch(detailDim.rectTransform);
            detailDim.raycastTarget = true;
            var dimBtn = detailDim.gameObject.AddComponent<Button>();
            dimBtn.transition = Selectable.Transition.None;
            dimBtn.onClick.AddListener(CloseDetail);

            var window = NewImage("Window", holder, null, new Color(0f, 0f, 0f, 0f));
            detailWindow = window.rectTransform;
            detailWindow.sizeDelta = new Vector2(1000f, 700f);
            window.raycastTarget = true;   // taps on the page itself don't close it
            if (dark && art.achDetail != null)
            {
                var windowArt = NewImage("Window", detailWindow, art.achDetail, Color.white);   // Fix_DJ: 1000 x 700 dark card
                Stretch(windowArt.rectTransform);
            }
            else
            {
                var windowFill = NewSliced("Parchment", detailWindow, art.cardFill, Color.white, 0.8f);
                Stretch(windowFill.rectTransform, new Vector4(16f, 16f, 16f, 16f));   // tucked inside the frame's curled corners
                var windowFrame = NewSliced("Frame", detailWindow, art.cardFrame, Color.white, 1.9f);
                Stretch(windowFrame.rectTransform, new Vector4(-6f, -6f, -6f, -6f));
            }

            detailGlow = NewSliced("MedalGlow", detailWindow, art.glow, new Color(1f, 0.8f, 0.35f, 0.7f), 0.9f);
            TopLeft(detailGlow.rectTransform, 500f - 190f, -20f, 380f, 380f);

            detailMedal = NewMedal("Medal", detailWindow, 250f);
            TopLeft(detailMedal.Root, 500f - 125f, 42f, 250f, 250f);

            detailTitle = NewText("Title", Box("TitleBox", detailWindow, 60f, 300f, 880f, 76f), "", 56f, TitleInk, light: dark);
            Stretch(detailTitle.rectTransform);
            Fit(detailTitle, 40f, 56f, wrap: false);

            detailTier = NewText("Tier", Box("TierBox", detailWindow, 60f, 376f, 880f, 48f), "", 34f, SoftInk, light: dark);
            Stretch(detailTier.rectTransform);
            detailTier.fontStyle = FontStyles.Italic;

            var rule = NewImage("Rule", Box("RuleBox", detailWindow, 180f, 436f, 640f, 3f), null, art.goldRule);
            Stretch(rule.rectTransform);

            detailDesc = NewText("Description", Box("DescBox", detailWindow, 80f, 452f, 840f, 110f), "", 38f, BodyInk, light: dark);
            Stretch(detailDesc.rectTransform);
            Fit(detailDesc, 30f, 38f, wrap: true);

            detailPill = NewSliced("StatusPill", detailWindow, art.pill, Color.white, 1.2f);
            TopLeft(detailPill.rectTransform, 500f - 290f, 584f, 580f, 70f);
            detailStatus = NewText("Label", detailPill.rectTransform, "", 34f, art.gold, light: true);
            Stretch(detailStatus.rectTransform, new Vector4(30f, 6f, 30f, 10f));
            Fit(detailStatus, 26f, 34f, wrap: false);

            detailBar = AchievementUI.NewRect("ProgressRow", detailWindow);
            TopLeft(detailBar, 500f - 330f, 590f, 660f, 60f);
            var bar = NewBar("Bar", detailBar, 54f, out detailBarFill);
            TopLeft(bar, 0f, 3f, 510f, 54f);
            detailBarText = NewText("Count", Box("CountBox", detailBar, 520f, 0f, 140f, 60f), "", 40f, TitleInk, light: dark);
            Stretch(detailBarText.rectTransform);
            detailBarText.alignment = TextAlignmentOptions.Left;

            var close = NewImage("Close", detailWindow, art.closeButton, Color.white);
            TopLeft(close.rectTransform, 1000f + 6f - 56f - 50f, -6f + 56f - 50f, 100f, 100f);   // centred on the corner curl
            close.raycastTarget = true;
            var closeBtn = close.gameObject.AddComponent<Button>();
            closeBtn.transition = Selectable.Transition.None;
            closeBtn.onClick.AddListener(CloseDetail);
            close.gameObject.AddComponent<GlossaryPressScale>();

            holder.gameObject.SetActive(false);
        }

        // ─────────────────────────────────────────────────────────── misc

        private AudioClip PageSound => pageSound != null ? pageSound : pageSound = GlossarySfx.Rustle(0.2f);

        private void Play(AudioClip clip, float volumeScale = 1f)
        {
            if (clip == null) return;
            if (audioSource == null) audioSource = NewAudio(gameObject);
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
        /// <summary>Editor previews: build and show fully open without animation.</summary>
        public void PreviewOpen(int tab, string detailId)
        {
            Build();
            Refresh();
            SelectTab(tab, instant: true);
            phase = Phase.Open;
            ApplyOpenClose(1f, opening: true);
            foreach (var c in cards) { c.body.anchoredPosition = Vector2.zero; c.body.GetComponent<CanvasGroup>().alpha = 1f; }
            var d = cards.Find(c => c.def.id == detailId);
            if (d != null)
            {
                detailCard = d;
                detailGroup.gameObject.SetActive(true);
                detailGroup.alpha = 1f;
                detailWindow.localScale = Vector3.one;
                ShowDetailContent(d);
            }
            FitToScreen();
        }
#endif
    }
}
