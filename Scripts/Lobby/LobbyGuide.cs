using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Lampara.Achievements;
using Lampara.FX;
using Lampara.Glossary;
using Lampara.Settings;
using Lampara.UI;
using static Lampara.Achievements.AchievementUI;

namespace Lampara.Lobby
{
    /// <summary>
    /// Fix_EN: the first-time tour of the Lobby. A new account that has just finished the Tutorial and reaches the Lobby (position Main Quest I,
    /// Sub Quest 1, Tutorial done) is walked through the menu: the screen dims, a gold frame glows round one button at a time and a dark-wood
    /// plaque with a pointer says what it is (Start, Quest Map, Achievements, Options, the Leaderboard board, the Book of Knowledge). Next /
    /// Skip; the Android back button skips. It is shown once per account on this phone (<c>Lampara_LobbyGuideSeen_&lt;playerId&gt;</c>) and can be
    /// played again from Options > Archives (<see cref="Replay"/>). Built entirely in code from the game's existing art; nothing in the scene changes.
    /// </summary>
    public class LobbyGuide : MonoBehaviour
    {
        private const string LobbySceneName = "LobbyScene";
        private const string SeenKeyPrefix = "Lampara_LobbyGuideSeen_";
        private const float GiveUpSeconds = 90f, SettleSeconds = 2.2f;

        /// <summary>Tests: allow the automatic tour in the Editor (it never runs there otherwise).</summary>
        public static bool ForceInEditor;

        private static LobbyGuide instance;
        private static LobbyGuide open;
        public static bool IsOpen => open != null;
        /// <summary>Fix_GU: true while the first-time Lobby tour (not a screen guide) is showing; the demo purse stays visible for its Reales step.</summary>
        public static bool IsTour => open != null && !open.IsScreenGuide;

        private static bool Active => !Application.isEditor || ForceInEditor;

        // ── the steps ──
        public class Step
        {
            public string kicker, title, body;
            public Func<RectTransform> target;
            public Vector2 pad = new Vector2(26f, 22f);

            // Fix_GD: the screen guides (Quest Map, Achievements, Options, Leaderboard, Book) reuse this overlay
            public Func<Rect?> screenRect;        // a lit area given in screen pixels (a group of buttons), used when there is no target
            public Action onEnter;                // runs when the step starts (select a tab...)
            public float settle;                  // seconds to wait after onEnter before the lit area is measured (a page sliding in)
            public bool keepIfMissing;            // no lit area found: the step still shows, centred
            public float mockHeight;              // room under the words for a picture of something a new player does not have yet
            public Action<RectTransform> buildMock;   // fills that room
        }

        private static List<Step> BuildSteps()
        {
            string who = !string.IsNullOrWhiteSpace(AuthManager.playerUsername) ? AuthManager.playerUsername
                       : !string.IsNullOrWhiteSpace(AuthManager.playerName) ? AuthManager.playerName : "";
            who = LeaderboardScrollData.PlainName(who ?? "");
            var tour = new List<Step>
            {
                new Step { kicker = "The Lobby", title = who.Length > 0 ? "Welcome, " + who : "Welcome",
                           body = "This is your hub between quests. Let's take a quick look at where everything is." },
                new Step { kicker = "Your Story", title = "Start", target = () => ByName("Button_PlayGame"),
                           body = "Continue the story from here. It takes you to your next Sub Quest, or back to where you stopped." },
                new Step { kicker = "Seven Main Quests", title = "Quest Map", target = () => ByName("Button_Artifacts"),
                           body = "One pin for each Main Quest. See how far you have come and replay the quests you have finished." },
                new Step { kicker = "Trophies", title = "Achievements", target = () => ByName("Button_Acheivements"),
                           body = "Every trophy you earn is kept in the cabinet. Look for the Nuevo tag on new ones." },
                new Step { kicker = "Make It Yours", title = "Options", target = () => ByName("Button_Options"),
                           body = "Sound, graphics, text size, and voice and text language. You can replay the Tutorial or this tour from here too." },
                new Step { kicker = "Honour Board", title = "Leaderboard", target = LeaderboardHandle,
                           body = "Pull the board out from the right edge to see the top players and where you stand." },
                new Step { kicker = "Knowledge", title = "Book of Knowledge", target = () => ByName("GlossaryButton"), pad = new Vector2(20f, 20f),
                           body = "Every character you meet and every artifact you find is written here, with its story." },
                new Step { kicker = "Letters", title = "Mail", target = () => ByName("MailButton"), pad = new Vector2(20f, 20f),
                           body = "What changed in each update arrives here. A red seal means there is something new to read." },
            };
            // Fix_GU: the demo's currency
            if (OfflineMode.Reales && Lampara.Currency.Wallet.Enabled)
                tour.Add(new Step { kicker = "Reales", title = "Your Purse", target = () => ByName("WalletBadge"), pad = new Vector2(20f, 20f),
                           body = "Earn Reales in the quests and spend them in the Jeweler's Case on tools that light your way. A tool you own shows on the left during a quest when it can help." });
            return tour;
        }

        private static RectTransform ByName(string name)
        {
            var go = GameObject.Find(name);
            return go != null && go.activeInHierarchy ? go.transform as RectTransform : null;
        }

        private static RectTransform LeaderboardHandle()
        {
            var lb = FindFirstObjectByType<LeaderboardScroll>();
            if (lb == null) return null;
            var rt = lb.grip != null ? lb.grip : lb.tab != null ? lb.tab : lb.anchor;
            return rt != null && rt.gameObject.activeInHierarchy ? rt : null;
        }

        // ── start-up: the automatic tour ──

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { instance = null; open = null; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            if (instance != null) return;
            var go = new GameObject("LobbyGuide");
            DontDestroyOnLoad(go);
            go.hideFlags = HideFlags.HideInHierarchy;
            instance = go.AddComponent<LobbyGuide>();
            if (SceneManager.GetActiveScene().name == LobbySceneName) instance.StartCoroutine(instance.AutoRun());
        }

        private void OnEnable() => SceneManager.sceneLoaded += OnSceneLoaded;
        private void OnDisable() => SceneManager.sceneLoaded -= OnSceneLoaded;

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name == LobbySceneName) StartCoroutine(AutoRun());
        }

        private static string SeenKey => SeenKeyPrefix + AuthManager.playerId;
        public static bool Seen => PlayerPrefs.GetInt(SeenKey, 0) == 1;
        public static void MarkSeen() { PlayerPrefs.SetInt(SeenKey, 1); PlayerPrefs.Save(); }
        public static void ClearSeen() { PlayerPrefs.DeleteKey(SeenKey); PlayerPrefs.Save(); }

        /// <summary>True for a player who has finished the Tutorial and not yet started the story (Main Quest I, Sub Quest 1).</summary>
        private static bool IsFreshPlayer()
        {
            var gm = GameManager.Instance;
            var d = gm != null ? gm.currentData : null;
            return d != null && d.hasCompletedTutorial && d.currentMainQuest <= 1 && d.currentSubQuest <= 1;
        }

        private IEnumerator AutoRun()
        {
            if (!Active || Seen) yield break;
            float waited = 0f, calm = 0f;
            while (waited < GiveUpSeconds)
            {
                waited += Time.unscaledDeltaTime;
                if (SceneManager.GetActiveScene().name != LobbySceneName) yield break;
                calm = Busy() ? 0f : calm + Time.unscaledDeltaTime;
                if (calm >= SettleSeconds) break;
                yield return null;
            }
            if (waited >= GiveUpSeconds || AchievementArt.Instance == null) yield break;
            if (!IsFreshPlayer())
            {
                // a player with progress never needs the tour; remember that so it is not worked out again
                if (GameManager.Instance != null && GameManager.Instance.currentData != null && GameManager.Instance.currentData.hasCompletedTutorial) MarkSeen();
                yield break;
            }
            Show(markWhenDone: true);
        }

        private static bool Busy()
        {
            var loader = FindFirstObjectByType<LevelLoader>();
            var lobby = FindFirstObjectByType<LobbyManager>();
            return FindFirstObjectByType<Lampara.Quests.BriefingDoorTransition>() != null
                   || (loader != null && loader.IsLoading)
                   || PrivacyNotice.IsOpen || FindFirstObjectByType<ARNoticeCard>() != null
                   || FindFirstObjectByType<PatchNotesCard>() != null || IsOpen
                   || SettingsPanel.IsOpen || AchievementsPanel.IsOpen || GlossaryService.IsOpen
                   || (lobby != null && lobby.questMapPanel != null && lobby.questMapPanel.activeInHierarchy);
        }

        /// <summary>Plays the tour again (Options > Archives). Does nothing outside the Lobby or while another tour is open.</summary>
        public static void Replay()
        {
            if (IsOpen || AchievementArt.Instance == null || SceneManager.GetActiveScene().name != LobbySceneName) return;
            Show(markWhenDone: false);
        }

        /// <summary>Options calls this: the tour starts once the Options panel has finished closing.</summary>
        public static void ReplayAfterPanelCloses()
        {
            if (instance != null) instance.StartCoroutine(instance.ReplayWhenClosed());
        }

        private IEnumerator ReplayWhenClosed()
        {
            float t = 0f;
            while (SettingsPanel.IsOpen && t < 3f) { t += Time.unscaledDeltaTime; yield return null; }
            yield return new WaitForSecondsRealtime(0.15f);
            Replay();
        }

        /// <summary>The Android back button skips the tour.</summary>
        public static void SkipIfOpen() { if (open != null) open.Finish(); }

        /// <summary>Fix_GD: plays a screen guide (a list of steps) over whatever is open. False when a guide is already showing.</summary>
        public static bool ShowSteps(List<Step> list, Action onFinished, int sortingOrder = 870)
        {
            if (IsOpen || AchievementArt.Instance == null || list == null || list.Count == 0) return false;
            Show(false, list, onFinished, sortingOrder);
            return true;
        }

        /// <summary>True where the automatic guides may run (never in the Editor unless a test allows it).</summary>
        public static bool AutoAllowed => Active;

        private static void Show(bool markWhenDone, List<Step> list = null, Action done = null, int sortingOrder = 870)
        {
            var go = new GameObject("LobbyGuideOverlay", typeof(RectTransform));
            go.layer = 5;
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;   // 870: over the Lobby and its panels, under the notice cards (880); Fix_GH: 895 over the Book's 3D view (890)
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 1f;
            go.AddComponent<GraphicRaycaster>();
            var guide = go.AddComponent<LobbyGuide>();
            guide.markWhenDone = markWhenDone;
            guide.customSteps = list;
            guide.onFinished = done;
            open = guide;
            guide.Build();
        }

        // ───────────────────────────────────────────────────────── the overlay

        private bool markWhenDone, finishing;
        private List<Step> customSteps;          // Fix_GD: a screen guide's own steps
        private Action onFinished;
        private RectTransform mockRoot;
        private float settleLeft;
        private AchievementArt art;
        private RectTransform root;
        private CanvasGroup group;
        private readonly Image[] dimPieces = new Image[4];   // left, right, top, bottom
        private RectTransform blocker;
        private RectTransform frame;
        private readonly Image[] frameLines = new Image[4];
        private Image frameGlow;
        private RectTransform plaque;
        private Image plaqueImage;
        private CanvasGroup plaqueGroup;
        private TextMeshProUGUI kickerText, titleText, bodyText, nextLabel, progressText;
        private bool IsScreenGuide => customSteps != null;   // Fix_GF: the original Lobby tour keeps its presentation
        private RectTransform skipRt, nextRt, pointer;
        private CanvasGroup pointerGroup;
        private Image nextPlate;

        private List<Step> steps;
        private int index = -1;
        private float stepTime;
        private Rect holeFrom, holeTo, hole;
        private bool stepHasTarget;   // the step lights a button
        private float openTime;
        private float lastNext = -1f;

        private const float PlaqueW = 1000f, PlaqueMinH = 300f, Margin = 56f;
        private static readonly Color DimColor = new Color(0.05f, 0.03f, 0.02f, 0.86f);
        private static readonly Color Gold = new Color(0.91f, 0.78f, 0.40f, 1f);

        private void Build()
        {
            art = AchievementArt.Instance;
            root = (RectTransform)transform;
            group = gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;

            for (int i = 0; i < 4; i++)
            {
                dimPieces[i] = NewImage("Dim" + i, root, null, IsScreenGuide ? new Color(0.05f, 0.03f, 0.02f, 0.70f) : DimColor);
                dimPieces[i].raycastTarget = true;
                SetCentred(dimPieces[i].rectTransform);
            }
            // an invisible blocker over the lit button: its real button must not be pressed during the tour
            blocker = NewImage("Blocker", root, null, new Color(0f, 0f, 0f, 0f)).rectTransform;
            blocker.GetComponent<Image>().raycastTarget = true;
            SetCentred(blocker);

            frame = NewRect("Frame", root);
            SetCentred(frame);
            frameGlow = NewSliced("Glow", frame, art.glow, new Color(1f, 0.82f, 0.38f, 0.6f), 2.2f);
            Stretch(frameGlow.rectTransform, new Vector4(-34f, -30f, -34f, -30f));
            frameGlow.raycastTarget = false;
            frameGlow.fillCenter = false;   // a halo round the button, not a wash over it
            if (IsScreenGuide) frameGlow.gameObject.SetActive(false);
            for (int i = 0; i < 4; i++)
            {
                frameLines[i] = NewImage("Line" + i, frame, null, Gold);
                frameLines[i].raycastTarget = false;
            }

            plaque = NewRect("Plaque", root);
            plaque.anchorMin = plaque.anchorMax = plaque.pivot = new Vector2(0.5f, 0.5f);
            plaqueGroup = plaque.gameObject.AddComponent<CanvasGroup>();
            plaqueImage = NewImage("Back", plaque, art.arPlaque, Color.white);
            Stretch(plaqueImage.rectTransform);
            plaqueImage.raycastTarget = true;
            if (IsScreenGuide) StyleScreenCard();
            else if (ArHudSkin.Active) ArHudSkin.Plaque(plaqueImage, PlaqueMinH);
            plaqueImage.raycastTarget = true;

            kickerText = NewText("Kicker", plaque, "", 28f, ArHudSkin.SoftCream, light: true);
            kickerText.characterSpacing = 6f;
            kickerText.alignment = TextAlignmentOptions.Center;
            titleText = NewText("Title", plaque, "", 56f, art.achTitle, light: true);
            titleText.alignment = TextAlignmentOptions.Center;
            bodyText = NewText("Body", plaque, "", 36f, ArHudSkin.Cream, light: true);
            bodyText.alignment = TextAlignmentOptions.Top;
            bodyText.textWrappingMode = TextWrappingModes.Normal;
            bodyText.lineSpacing = 4f;
            mockRoot = NewRect("Mock", plaque);

            nextRt = NewButton("Next", true, Next, out nextPlate, out nextLabel);
            skipRt = IsScreenGuide ? NewSkipLink() : NewButton("Skip", false, () => Finish(), out _, out _);
            ((TextMeshProUGUI)skipRt.GetComponentInChildren<TextMeshProUGUI>()).text = "Skip";

            if (IsScreenGuide)
            {
                kickerText.characterSpacing = 0f;
                kickerText.alignment = TextAlignmentOptions.Left;
                titleText.alignment = TextAlignmentOptions.TopLeft;
                bodyText.alignment = TextAlignmentOptions.TopLeft;
                bodyText.lineSpacing = 6f;
                progressText = NewText("Progress", plaque, "", 26f, ArHudSkin.SoftCream, light: true);
                progressText.alignment = TextAlignmentOptions.Right;
            }

            var arrow = NewImage("Pointer", root, FXSprites.Arrow, Gold);
            arrow.raycastTarget = false;
            pointer = arrow.rectTransform;
            pointer.anchorMin = pointer.anchorMax = pointer.pivot = new Vector2(0.5f, 0.5f);
            pointer.sizeDelta = new Vector2(84f, 84f);
            pointerGroup = pointer.gameObject.AddComponent<CanvasGroup>();

            steps = customSteps ?? BuildSteps();
            // steps whose button is not on screen are left out (the board of an older scene, a hidden Book icon...); a screen guide's steps are measured when they start
            if (customSteps == null) steps.RemoveAll(s => s.target != null && s.target() == null);
            holeFrom = holeTo = hole = new Rect(0f, 0f, 0f, 0f);
            GoTo(0);
            JuiceAudio.Play(SfxFiles.Get("Sfx_Whoosh") ?? JuiceSfx.Whoosh(), 0.4f, 0.9f);
        }

        private RectTransform NewButton(string name, bool primary, Action onClick, out Image plate, out TextMeshProUGUI label)
        {
            var rt = NewRect("Button_" + name, plaque);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            plate = NewImage("Plate", rt, primary ? art.buttonPrimary : art.buttonSecondary, Color.white);
            Stretch(plate.rectTransform);
            plate.raycastTarget = true;
            var btn = plate.gameObject.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() => onClick());
            plate.gameObject.AddComponent<GlossaryPressScale>().target = rt;
            label = NewText("Label", rt, name, 38f, primary ? ButtonPlate.PrimaryText : ButtonPlate.SecondaryText, light: !primary);
            Stretch(label.rectTransform, new Vector4(24f, 2f, 24f, 8f));
            label.alignment = TextAlignmentOptions.Center;
            Fit(label, 24f, 38f, wrap: false);
            ButtonPlate.Style(plate, label, primary);
            HitAreaMin.On(plate, 0f, 105f, 16f);
            return rt;
        }

        // Fix_GF: one quiet secondary action; only Next uses a brass button.
        private RectTransform NewSkipLink()
        {
            var rt = NewRect("Button_Skip", plaque);
            SetCentred(rt);
            var hit = NewImage("Plate", rt, null, Color.clear);
            Stretch(hit.rectTransform);
            hit.raycastTarget = true;
            var label = NewText("Label", rt, "Skip", 32f, ArHudSkin.SoftCream, light: true);
            Stretch(label.rectTransform);
            label.alignment = TextAlignmentOptions.Left;
            Fit(label, 24f, 32f, wrap: false);
            var button = hit.gameObject.AddComponent<Button>();
            button.targetGraphic = label;
            button.transition = Selectable.Transition.ColorTint;
            button.onClick.AddListener(Finish);
            HitAreaMin.On(hit, 0f, 105f, 16f);
            return rt;
        }

        private void StyleScreenCard()
        {
            // Reuse the small-corner wood row, without the old plaque's large side diamonds.
            plaqueImage.sprite = art.optRow;
            plaqueImage.type = Image.Type.Sliced;
            plaqueImage.pixelsPerUnitMultiplier = 1.5f;
            plaqueImage.color = art.optRow != null ? Color.white : new Color(0.16f, 0.105f, 0.07f, 1f);
            plaqueImage.raycastTarget = true;
        }

        private static void SetCentred(RectTransform rt)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        }

        // ── steps ──

        private void GoTo(int i)
        {
            index = i;
            stepTime = 0f;
            var s = steps[i];
            kickerText.text = Lampara.UI.LamparaUI.Title(s.kicker) + (!IsScreenGuide && steps.Count > 1 ? "  ·  " + (i + 1) + " / " + steps.Count : "");
            if (progressText != null) progressText.text = (i + 1) + " / " + steps.Count;
            titleText.text = s.title;
            bodyText.text = s.body;
            nextLabel.text = i == steps.Count - 1 ? "Got It" : "Next";
            skipRt.gameObject.SetActive(i < steps.Count - 1);
            holeFrom = hole;
            if (s.onEnter != null)
            {
                try { s.onEnter(); }
                catch (Exception e) { Debug.LogWarning("[LobbyGuide] A step's start action failed: " + e.Message); }
            }
            if (s.settle > 0f)
            {
                // the lit area is measured once the page it belongs to has settled; until then the old one stays and the plaque waits
                settleLeft = s.settle;
                stepTime = -s.settle;
                stepHasTarget = false;
                holeTo = new Rect(0f, 0f, 0f, 0f);
            }
            else ApplyStepTarget(s);
            if (i > 0) JuiceAudio.Play(SfxFiles.Get("Sfx_PageTurn_1") ?? JuiceSfx.Click(), 0.5f, 1.1f);
        }

        /// <summary>Measures the step's lit area, fills its picture and places the plaque.</summary>
        private void ApplyStepTarget(Step s)
        {
            RectTransform target = s.target != null ? s.target() : null;
            bool found = false; Rect r = default;
            if (target != null) found = TryHole(target, s.pad, out r);
            else if (s.screenRect != null)
            {
                var px = s.screenRect();
                if (px.HasValue) found = TryHoleScreen(px.Value, s.pad, out r);
            }
            stepHasTarget = found;
            holeTo = found ? r : new Rect(0f, 0f, 0f, 0f);
            float scale = Mathf.Clamp(GameSettings.TextScale, 1f, 1.3f);
            bodyText.fontSize = 36f * scale;
            for (int c = mockRoot.childCount - 1; c >= 0; c--) Destroy(mockRoot.GetChild(c).gameObject);
            if (IsScreenGuide) mockRoot.sizeDelta = new Vector2(Mathf.Min(840f, Mathf.Max(320f, root.rect.width - Margin * 2f)) - 112f, s.mockHeight);
            if (s.buildMock != null) s.buildMock(mockRoot);
            PlacePlaque();
        }

        private void Next()
        {
            if (finishing || stepTime < 0.35f) return;
            if (index >= steps.Count - 1) { Finish(); return; }
            GoTo(index + 1);
        }

        private void Finish()
        {
            if (finishing) return;
            finishing = true;
            if (markWhenDone) MarkSeen();
            if (onFinished != null)
            {
                try { onFinished(); }
                catch (Exception e) { Debug.LogWarning("[LobbyGuide] The guide's closing action failed: " + e.Message); }
            }
            JuiceAudio.Play(SfxFiles.Get("Sfx_StreakChime") ?? JuiceSfx.Chime(), 0.4f, 1f);
            StartCoroutine(FadeOut());
        }

        private IEnumerator FadeOut()
        {
            group.blocksRaycasts = false;
            float t = 0f;
            while (t < 0.25f) { t += FXRunner.Dt; group.alpha = 1f - Mathf.Clamp01(t / 0.25f); yield return null; }
            if (open == this) open = null;
            Destroy(gameObject);
        }

        private void OnDestroy() { if (open == this) open = null; }

        // ── geometry ──

        /// <summary>The target's rectangle on screen, in this overlay's own units (origin at the screen's centre), grown by <paramref name="pad"/>.</summary>
        private bool TryHole(RectTransform target, Vector2 pad, out Rect result)
        {
            result = default;
            var corners = new Vector3[4];
            target.GetWorldCorners(corners);
            var canvas = target.GetComponentInParent<Canvas>();
            Camera cam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            Vector2 min = new Vector2(float.MaxValue, float.MaxValue), max = new Vector2(float.MinValue, float.MinValue);
            foreach (var c in corners)
            {
                var sp = RectTransformUtility.WorldToScreenPoint(cam, c);
                if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(root, sp, null, out var local)) return false;
                min = Vector2.Min(min, local); max = Vector2.Max(max, local);
            }
            if (max.x - min.x < 4f || max.y - min.y < 4f) return false;
            result = Rect.MinMaxRect(min.x - pad.x, min.y - pad.y, max.x + pad.x, max.y + pad.y);
            return true;
        }

        /// <summary>Same as TryHole for a rectangle given in screen pixels.</summary>
        private bool TryHoleScreen(Rect px, Vector2 pad, out Rect result)
        {
            result = default;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(root, new Vector2(px.xMin, px.yMin), null, out var a)) return false;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(root, new Vector2(px.xMax, px.yMax), null, out var b)) return false;
            Vector2 min = Vector2.Min(a, b), max = Vector2.Max(a, b);
            if (max.x - min.x < 4f || max.y - min.y < 4f) return false;
            result = Rect.MinMaxRect(min.x - pad.x, min.y - pad.y, max.x + pad.x, max.y + pad.y);
            return true;
        }

        private void PlacePlaque()
        {
            // the plaque's height follows its words
            kickerText.ForceMeshUpdate(); titleText.ForceMeshUpdate();
            Vector2 area = root.rect.size;
            bool simple = IsScreenGuide;
            float w = simple ? Mathf.Min(840f, Mathf.Max(320f, area.x - Margin * 2f)) : PlaqueW;
            float bodyW = simple ? w - 112f : PlaqueW - 340f;
            float textScale = Mathf.Clamp(GameSettings.TextScale, 1f, 1.3f);
            if (simple)
            {
                // Translate before measuring. Generous temporary boxes prevent the global
                // localization runner from shrinking a new step into the previous step's box.
                titleText.enableAutoSizing = false;
                titleText.fontSize = 44f * textScale;
                titleText.textWrappingMode = TextWrappingModes.Normal;
                titleText.overflowMode = TextOverflowModes.Overflow;
                titleText.rectTransform.sizeDelta = new Vector2(bodyW, area.y);
                bodyText.enableAutoSizing = false;
                bodyText.fontSize = 34f * textScale;
                bodyText.rectTransform.sizeDelta = new Vector2(bodyW, area.y);
                LocRunner.Refresh();
            }
            else bodyText.rectTransform.sizeDelta = new Vector2(bodyW, 10f);
            bodyText.ForceMeshUpdate();
            float bodyH = bodyText.GetPreferredValues(bodyText.text, bodyW, 0f).y;
            float mock = steps[index].mockHeight;   // Fix_GD: room for a picture under the words
            float h = Mathf.Max(PlaqueMinH, 40f + 44f + 82f + bodyH + 30f + mock + (mock > 0f ? 26f : 0f) + 92f + 44f);
            float titleH = simple ? Mathf.Max(58f, titleText.GetPreferredValues(titleText.text, bodyW, 0f).y + 4f) : 78f;
            if (simple) h = 36f + 38f + 12f + titleH + 14f + bodyH + 28f + mock + (mock > 0f ? 24f : 0f) + 92f + 36f;

            // choose the side of the lit button where the plaque (kept on screen) covers the least of it; the welcome step is centred
            Vector2 centre = Vector2.zero; int side = -1;   // 0 below, 1 above, 2 right, 3 left
            Rect t = holeTo;
            float half = area.x * 0.5f, halfH = area.y * 0.5f;
            float maxScale = simple ? Mathf.Min(1f, Mathf.Max(1f, area.y - Margin * 2f) / h) : 1f;
            float scale = maxScale;
            if (stepHasTarget)
            {
                float Gap = simple ? 36f : 92f;
                var keep = new Rect(t.xMin - 14f, t.yMin - 14f, t.width + 28f, t.height + 28f);
                float bestOverlap = float.MaxValue;
                // a big button in the middle of the screen leaves little room: the plaque shrinks a little until it clears the lit area
                foreach (float fraction in new[] { 1f, 0.92f, 0.84f, 0.76f })
                {
                    float sc = fraction * maxScale;
                    float sw = w * sc, sh = h * sc;
                    for (int sd = 0; sd < 4; sd++)
                    {
                        Vector2 c;
                        switch (sd)
                        {
                            case 0: c = new Vector2(t.center.x, t.yMin - Gap - sh * 0.5f); break;
                            case 1: c = new Vector2(t.center.x, t.yMax + Gap + sh * 0.5f); break;
                            case 2: c = new Vector2(t.xMax + Gap + sw * 0.5f, t.center.y); break;
                            default: c = new Vector2(t.xMin - Gap - sw * 0.5f, t.center.y); break;
                        }
                        c.x = Mathf.Clamp(c.x, -half + Margin + sw * 0.5f, half - Margin - sw * 0.5f);
                        c.y = Mathf.Clamp(c.y, -halfH + Margin + sh * 0.5f, halfH - Margin - sh * 0.5f);
                        var r = new Rect(c - new Vector2(sw, sh) * 0.5f, new Vector2(sw, sh));
                        float ox = Mathf.Max(0f, Mathf.Min(r.xMax, keep.xMax) - Mathf.Max(r.xMin, keep.xMin));
                        float oy = Mathf.Max(0f, Mathf.Min(r.yMax, keep.yMax) - Mathf.Max(r.yMin, keep.yMin));
                        float overlap = ox * oy;
                        if (overlap < bestOverlap - 1f) { bestOverlap = overlap; side = sd; centre = c; scale = sc; }
                    }
                    if (bestOverlap <= 1f) break;
                }
            }
            plaque.sizeDelta = new Vector2(w, h);
            plaque.localScale = new Vector3(scale, scale, 1f);
            plaqueScale = scale;
            plaquePos = centre;
            plaqueSide = side;
            if (simple)
            {
                StyleScreenCard();
                float simpleTop = 36f;
                PlaceInPlaque(kickerText.rectTransform, 56f, simpleTop, bodyW - 120f, 38f, w);
                PlaceInPlaque(progressText.rectTransform, w - 150f, simpleTop, 94f, 38f, w);
                simpleTop += 50f;
                PlaceInPlaque(titleText.rectTransform, 56f, simpleTop, bodyW, titleH, w); simpleTop += titleH + 14f;
                PlaceInPlaque(bodyText.rectTransform, 56f, simpleTop, bodyW, bodyH + 8f, w); simpleTop += bodyH + 28f;
                mockRoot.gameObject.SetActive(mock > 0f);
                if (mock > 0f) PlaceInPlaque(mockRoot, 56f, simpleTop, bodyW, mock, w);
                Fit(kickerText, 22f, 26f, wrap: false);
                float buttonY = -h * 0.5f + 36f + 46f;
                nextRt.sizeDelta = new Vector2(240f, 92f);
                skipRt.sizeDelta = new Vector2(200f, 92f);
                nextRt.anchoredPosition = new Vector2(w * 0.5f - 56f - 120f, buttonY);
                skipRt.anchoredPosition = new Vector2(-w * 0.5f + 56f + 100f, buttonY);
                return;
            }
            if (ArHudSkin.Active) ArHudSkin.Plaque(plaqueImage, h);

            // inside the plaque (top-left origin of its own rect)
            float top = 40f;
            PlaceInPlaque(kickerText.rectTransform, 40f, top, w - 80f, 40f); top += 44f;
            PlaceInPlaque(titleText.rectTransform, 40f, top, w - 80f, 78f); top += 82f;
            PlaceInPlaque(bodyText.rectTransform, 170f, top, bodyW, bodyH + 8f); top += bodyH + 34f;
            mockRoot.gameObject.SetActive(mock > 0f);
            if (mock > 0f) { PlaceInPlaque(mockRoot, 170f, top, bodyW, mock); top += mock; }
            Fit(titleText, 34f, 56f, wrap: false);
            Fit(kickerText, 20f, 28f, wrap: false);
            bool last = index == steps.Count - 1;
            float by = h - 44f - 46f;   // button centre from the plaque's top
            nextRt.sizeDelta = new Vector2(330f, 92f);
            skipRt.sizeDelta = new Vector2(230f, 80f);
            float nextX = last ? 0f : 130f, skipX = -(330f * 0.5f + 40f);
            nextRt.anchoredPosition = new Vector2(nextX, h * 0.5f - by);
            skipRt.anchoredPosition = new Vector2(skipX + 130f - 60f, h * 0.5f - by);
        }

        private Vector2 plaquePos; private int plaqueSide; private float plaqueScale = 1f;

        private static void PlaceInPlaque(RectTransform rt, float x, float yTop, float w, float h, float cardWidth = PlaqueW)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.sizeDelta = new Vector2(w, h);
            rt.anchoredPosition = new Vector2(x + w * 0.5f - cardWidth * 0.5f, -yTop);
        }

        private void Layout(bool has)
        {
            Vector2 area = root.rect.size;
            float l = -area.x * 0.5f, r = area.x * 0.5f, b = -area.y * 0.5f, tp = area.y * 0.5f;
            // pieces around the hole: left and right are full height, top and bottom fit between them
            Rect h = has ? hole : new Rect(0f, 0f, 0f, 0f);
            float xMin = has ? Mathf.Clamp(h.xMin, l, r) : 0f, xMax = has ? Mathf.Clamp(h.xMax, l, r) : 0f;
            float yMin = has ? Mathf.Clamp(h.yMin, b, tp) : 0f, yMax = has ? Mathf.Clamp(h.yMax, b, tp) : 0f;
            if (!has) { Fill(dimPieces[0], l, b, r, tp); Fill(dimPieces[1], 0f, 0f, 0f, 0f); Fill(dimPieces[2], 0f, 0f, 0f, 0f); Fill(dimPieces[3], 0f, 0f, 0f, 0f); }
            else
            {
                Fill(dimPieces[0], l, b, xMin, tp);
                Fill(dimPieces[1], xMax, b, r, tp);
                Fill(dimPieces[2], xMin, yMax, xMax, tp);
                Fill(dimPieces[3], xMin, b, xMax, yMin);
            }
            blocker.gameObject.SetActive(has);
            if (has) { blocker.sizeDelta = new Vector2(xMax - xMin, yMax - yMin); blocker.anchoredPosition = new Vector2((xMin + xMax) * 0.5f, (yMin + yMax) * 0.5f); }

            frame.gameObject.SetActive(has);
            if (!has) return;
            frame.sizeDelta = new Vector2(h.width, h.height);
            frame.anchoredPosition = h.center;
            float T = IsScreenGuide ? 2f : 4f;
            SetLine(frameLines[0], 0f, h.height * 0.5f - T * 0.5f, h.width, T);
            SetLine(frameLines[1], 0f, -h.height * 0.5f + T * 0.5f, h.width, T);
            SetLine(frameLines[2], -h.width * 0.5f + T * 0.5f, 0f, T, h.height);
            SetLine(frameLines[3], h.width * 0.5f - T * 0.5f, 0f, T, h.height);
        }

        private static void Fill(Image img, float xMin, float yMin, float xMax, float yMax)
        {
            var rt = img.rectTransform;
            float w = Mathf.Max(0f, xMax - xMin), h = Mathf.Max(0f, yMax - yMin);
            rt.sizeDelta = new Vector2(w, h);
            rt.anchoredPosition = new Vector2((xMin + xMax) * 0.5f, (yMin + yMax) * 0.5f);
            img.enabled = w > 0.5f && h > 0.5f;
        }

        private static void SetLine(Image img, float x, float y, float w, float h)
        {
            var rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(w, h);
            rt.anchoredPosition = new Vector2(x, y);
        }

        // ── per frame ──

        private void Update()
        {
            if (group == null) return;   // Fix_EP: the hidden start-up driver (Install) has no overlay; only a built guide animates
            float dt = FXRunner.Dt;
            openTime += dt;
            stepTime += dt;
            if (settleLeft > 0f)
            {
                settleLeft -= dt;
                if (settleLeft <= 0f) { stepTime = 0f; ApplyStepTarget(steps[index]); }   // Fix_GD: the page has settled: measure now
            }
            group.alpha = finishing ? group.alpha : Mathf.Clamp01(openTime / 0.3f);

            // the lit area glides from the last button to the next
            float k = EaseInOut(Mathf.Clamp01(stepTime / 0.45f));
            if (stepHasTarget)
            {
                Rect from = holeFrom.width > 1f ? holeFrom : GrowFrom(holeTo);
                hole = Rect.MinMaxRect(Mathf.Lerp(from.xMin, holeTo.xMin, k), Mathf.Lerp(from.yMin, holeTo.yMin, k),
                                       Mathf.Lerp(from.xMax, holeTo.xMax, k), Mathf.Lerp(from.yMax, holeTo.yMax, k));
            }
            else
            {
                // leaving a lit button for the centred welcome: close the hole to its centre
                hole = holeFrom.width > 1f ? Rect.MinMaxRect(Mathf.Lerp(holeFrom.xMin, holeFrom.center.x, k), Mathf.Lerp(holeFrom.yMin, holeFrom.center.y, k),
                                                              Mathf.Lerp(holeFrom.xMax, holeFrom.center.x, k), Mathf.Lerp(holeFrom.yMax, holeFrom.center.y, k)) : new Rect(0, 0, 0, 0);
            }
            Layout(stepHasTarget || hole.width > 6f);

            // the frame breathes
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 3.4f);
            if (!IsScreenGuide && frameGlow != null) frameGlow.color = new Color(1f, 0.82f, 0.38f, 0.35f + 0.35f * pulse);

            // the plaque rises in after the lit area has moved a little
            float p = EaseOut(Mathf.Clamp01((stepTime - 0.12f) / 0.35f));
            plaqueGroup.alpha = p;
            plaque.anchoredPosition = plaquePos + new Vector2(0f, -22f * (1f - p));
            UpdatePointer(p);
        }

        /// <summary>The clear distance between the plaque and the lit button along the side the plaque sits on.</summary>
        private float PointerRoom()
        {
            Rect t = holeTo; Vector2 pc = plaquePos; Vector2 ps = plaque.sizeDelta * plaqueScale;
            switch (plaqueSide)
            {
                case 0: return (pc.y + ps.y * 0.5f) < t.yMin ? t.yMin - (pc.y + ps.y * 0.5f) : 0f;
                case 1: return (pc.y - ps.y * 0.5f) > t.yMax ? (pc.y - ps.y * 0.5f) - t.yMax : 0f;
                case 2: return (pc.x - ps.x * 0.5f) > t.xMax ? (pc.x - ps.x * 0.5f) - t.xMax : 0f;
                default: return (pc.x + ps.x * 0.5f) < t.xMin ? t.xMin - (pc.x + ps.x * 0.5f) : 0f;
            }
        }

        private Rect GrowFrom(Rect to) => Rect.MinMaxRect(to.center.x - 4f, to.center.y - 4f, to.center.x + 4f, to.center.y + 4f);

        /// <summary>A gold chevron between the plaque and the lit button, pointing at the button and nodding towards it.</summary>
        private void UpdatePointer(float p)
        {
            bool show = !IsScreenGuide && stepHasTarget && plaqueSide >= 0 && holeTo.width > 1f && PointerRoom() >= 70f;
            pointerGroup.alpha = show ? p : 0f;
            if (!show) return;
            Vector2 dir; Vector2 at;
            Rect t = holeTo; Vector2 pc = plaquePos; Vector2 ps = plaque.sizeDelta * plaqueScale;
            switch (plaqueSide)
            {
                case 0: dir = Vector2.up; at = new Vector2(Mathf.Clamp(t.center.x, pc.x - ps.x * 0.4f, pc.x + ps.x * 0.4f), (pc.y + ps.y * 0.5f + t.yMin) * 0.5f); break;
                case 1: dir = Vector2.down; at = new Vector2(Mathf.Clamp(t.center.x, pc.x - ps.x * 0.4f, pc.x + ps.x * 0.4f), (pc.y - ps.y * 0.5f + t.yMax) * 0.5f); break;
                case 2: dir = Vector2.left; at = new Vector2((pc.x - ps.x * 0.5f + t.xMax) * 0.5f, Mathf.Clamp(t.center.y, pc.y - ps.y * 0.4f, pc.y + ps.y * 0.4f)); break;
                default: dir = Vector2.right; at = new Vector2((pc.x + ps.x * 0.5f + t.xMin) * 0.5f, Mathf.Clamp(t.center.y, pc.y - ps.y * 0.4f, pc.y + ps.y * 0.4f)); break;
            }
            float nod = Mathf.Sin(Time.unscaledTime * 6f) * 10f;
            pointer.anchoredPosition = at + dir * nod;
            pointer.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
        }

        private static float EaseOut(float x) { float y = 1f - x; return 1f - y * y * y; }
        private static float EaseInOut(float x) => x * x * (3f - 2f * x);

#if UNITY_EDITOR
        // tests read these
        public static LobbyGuide Current => open;
        public int StepIndex => index;
        public int StepCount => steps != null ? steps.Count : 0;
        public Rect HoleNow => hole;
        public Rect HoleTarget => holeTo;
        public RectTransform PlaqueRect => plaque;
        public RectTransform PointerRect => pointer;
        public void TestNext() { stepTime = 1f; Next(); }
#endif
    }
}
