using System;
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
    /// Fix_GD: a first-time guide for each Lobby screen, in the same overlay as the Lobby tour (<see cref="LobbyGuide"/>): the Quest Map (with a
    /// small picture of how a finished quest is replayed, because a new player has none), the Achievements cabinet, Options (every tab, and how to
    /// log out), the Leaderboard and the Book of Knowledge. A screen's guide opens the first time the player opens that screen, once per account on
    /// this phone (<c>Lampara_PanelGuideSeen_&lt;screen&gt;_&lt;playerId&gt;</c>); Skip counts as seen. An account that already has progress when the
    /// feature first meets it (<c>Lampara_PanelGuidesInit_&lt;playerId&gt;</c>) is marked as having seen them all, like the Lobby tour does.
    /// Options > Archives > Screen Guides makes them all show again (<see cref="ResetAll"/>). Never in the Editor unless a test allows it
    /// (<see cref="LobbyGuide.ForceInEditor"/>), never in a quest. Nothing in the scenes or the panels changes: the targets are found by name.
    /// </summary>
    public class PanelGuides : MonoBehaviour
    {
        public enum Panel { QuestMap, Achievements, Options, Leaderboard, Book, ArtifactView }
        private static readonly Panel[] All = { Panel.QuestMap, Panel.Achievements, Panel.Options, Panel.Leaderboard, Panel.Book, Panel.ArtifactView };

        private const string LobbySceneName = "LobbyScene";

        // ── seen flags ──
        private static string Key(Panel p) => "Lampara_PanelGuideSeen_" + p + "_" + AuthManager.playerId;
        private static string InitKey => "Lampara_PanelGuidesInit_" + AuthManager.playerId;
        public static bool Seen(Panel p) => PlayerPrefs.GetInt(Key(p), 0) == 1;
        public static void MarkSeen(Panel p) { PlayerPrefs.SetInt(Key(p), 1); PlayerPrefs.Save(); }

        /// <summary>Makes every screen guide show again the next time its screen opens (Options > Archives).</summary>
        public static void ResetAll()
        {
            foreach (var p in All) PlayerPrefs.DeleteKey(Key(p));
            PlayerPrefs.SetInt(InitKey, 1);
            PlayerPrefs.Save();
        }

        /// <summary>An account that already has progress when it first meets this feature does not need the guides.</summary>
        private static void EnsureInit()
        {
            if (PlayerPrefs.HasKey(InitKey)) return;
            var d = GameManager.Instance != null ? GameManager.Instance.currentData : null;
            if (d == null) return;
            PlayerPrefs.SetInt(InitKey, 1);
            if (d.currentMainQuest > 1 || d.currentSubQuest > 1) foreach (var p in All) PlayerPrefs.SetInt(Key(p), 1);
            PlayerPrefs.Save();
        }

        // ── the driver: watches which screen is open ──

        private static PanelGuides instance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { instance = null; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            if (instance != null) return;
            var go = new GameObject("PanelGuides");
            DontDestroyOnLoad(go);
            go.hideFlags = HideFlags.HideInHierarchy;
            instance = go.AddComponent<PanelGuides>();
        }

        private readonly float[] openFor = new float[6];
        private float nextPoll;
        private const float PollEvery = 0.25f;

        private void Update()
        {
            if (!LobbyGuide.AutoAllowed) return;
            if (SceneManager.GetActiveScene().name != LobbySceneName) { Array.Clear(openFor, 0, openFor.Length); return; }
            if (Time.unscaledTime < nextPoll) return;
            nextPoll = Time.unscaledTime + PollEvery;

            EnsureInit();
            var lobby = FindFirstObjectByType<LobbyManager>();
            for (int i = 0; i < All.Length; i++) openFor[i] = IsOpen(All[i], lobby) ? openFor[i] + PollEvery : 0f;
            if (LobbyGuide.IsOpen || Busy()) return;
            for (int i = 0; i < All.Length; i++)
            {
                if (openFor[i] < Settle(All[i]) || Seen(All[i])) continue;
                if (Start(All[i], lobby)) openFor[i] = 0f;
                break;
            }
        }

        /// <summary>The seconds a screen must have been open (its opening animation done) before its guide starts.</summary>
        private static float Settle(Panel p)
        {
            switch (p)
            {
                case Panel.QuestMap: return 0.6f;
                case Panel.Achievements: return 1.6f;
                case Panel.Options: return 1.6f;
                case Panel.Leaderboard: return 0.8f;
                case Panel.ArtifactView: return 0.6f;
                default: return 2.8f;   // the Book opens slowly
            }
        }

        private static bool IsOpen(Panel p, LobbyManager lobby)
        {
            switch (p)
            {
                case Panel.QuestMap:
                {
                    if (lobby == null || lobby.questMapPanel == null || !lobby.questMapPanel.activeInHierarchy) return false;
                    var animator = lobby.questMapPanel.GetComponent<QuestMapPanelAnimator>();
                    return animator == null || !animator.IsAnimating;
                }
                case Panel.Achievements: return AchievementsPanel.IsSettled;
                case Panel.Options: return SettingsPanel.IsSettled;
                case Panel.Leaderboard:
                {
                    var lb = FindFirstObjectByType<LeaderboardScroll>();
                    return lb != null && lb.IsOpen && lb.OpenAmount > 0.95f;
                }
                case Panel.ArtifactView: return GlossaryModelViewer.ShowsClues;
                default: return GlossaryService.IsOpen && !GlossaryModelViewer.IsOpen;   // not under the 3D window
            }
        }

        private static bool Busy()
        {
            var loader = FindFirstObjectByType<LevelLoader>();
            return FindFirstObjectByType<Lampara.Quests.BriefingDoorTransition>() != null
                   || (loader != null && loader.IsLoading)
                   || PrivacyNotice.IsOpen || FindFirstObjectByType<ARNoticeCard>() != null
                   || FindFirstObjectByType<PatchNotesCard>() != null || AchievementArt.Instance == null;
        }

        private static bool Start(Panel p, LobbyManager lobby)
        {
            List<LobbyGuide.Step> steps; Action after = null;
            switch (p)
            {
                case Panel.QuestMap: steps = QuestMapSteps(lobby); break;
                case Panel.Achievements: steps = AchievementsSteps(); break;
                case Panel.Options: steps = OptionsSteps(out after); break;
                case Panel.Leaderboard: steps = LeaderboardSteps(); break;
                case Panel.ArtifactView: steps = ArtifactViewSteps(); break;
                default: steps = BookSteps(); break;
            }
            if (steps == null || steps.Count == 0) { MarkSeen(p); return false; }
            // Fix_GF: a consistent screen name above the title, with progress kept separate.
            string guideName = p == Panel.QuestMap ? "Quest Map" : p == Panel.Book ? "Book of Knowledge" : p == Panel.ArtifactView ? "3D View" : p.ToString();
            foreach (var step in steps) step.kicker = guideName;
            int order = p == Panel.ArtifactView ? 895 : 870;   // Fix_GH: the 3D window sits above the Book (890)
            return LobbyGuide.ShowSteps(steps, () => { MarkSeen(p); after?.Invoke(); }, order);
        }

        // ── finding things ──

        private static RectTransform Rt(Component root, string path) => root != null ? root.transform.Find(path) as RectTransform : null;

        private static Rect? ScreenOf(RectTransform rt)
        {
            if (rt == null || !rt.gameObject.activeInHierarchy) return null;
            var corners = new Vector3[4];
            rt.GetWorldCorners(corners);
            var canvas = rt.GetComponentInParent<Canvas>();
            Camera cam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            var a = RectTransformUtility.WorldToScreenPoint(cam, corners[0]);
            var b = RectTransformUtility.WorldToScreenPoint(cam, corners[2]);
            return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
        }

        private static Func<Rect?> Union(params RectTransform[] rts)
        {
            return () =>
            {
                Rect? sum = null;
                foreach (var rt in rts)
                {
                    var r = ScreenOf(rt);
                    if (!r.HasValue) continue;
                    sum = sum.HasValue ? Rect.MinMaxRect(Mathf.Min(sum.Value.xMin, r.Value.xMin), Mathf.Min(sum.Value.yMin, r.Value.yMin),
                                                         Mathf.Max(sum.Value.xMax, r.Value.xMax), Mathf.Max(sum.Value.yMax, r.Value.yMax)) : r;
                }
                return sum;
            };
        }

        private static LobbyGuide.Step Step(string kicker, string title, string body) =>
            new LobbyGuide.Step { kicker = kicker, title = title, body = body, keepIfMissing = true };

        // ── Quest Map ──

        private static List<LobbyGuide.Step> QuestMapSteps(LobbyManager lobby)
        {
            if (lobby == null || lobby.questMapPanel == null) return null;
            var panel = lobby.questMapPanel.transform;
            var d = GameManager.Instance != null ? GameManager.Instance.currentData : null;
            int mq = Mathf.Clamp(d != null ? d.currentMainQuest : 1, 1, 7);
            Func<int, RectTransform> node = n => panel.Find("Board/Grid/MQ" + n + "_Node") as RectTransform;

            var list = new List<LobbyGuide.Step>
            {
                Step("Quest Map", "Your Journey",
                     "Seven pins, seven Main Quests. Finish one to unlock the next."),
            };
            var here = Step("Where You Are", "Your Quest", "Tap the glowing pin to continue your current quest.");
            here.target = () => node(mq); here.pad = new Vector2(30f, 24f);
            list.Add(here);
            if (mq < 7)
            {
                var locked = Step("Locked", "Quests Ahead", "Grey pins unlock as you finish the earlier quests.");
                locked.target = () => node(mq + 1); locked.pad = new Vector2(30f, 24f);
                list.Add(locked);
            }
            var replay = Step("Replay", "Play It Again",
                              "Tap a finished quest, choose a Sub Quest, then Play. Replays do not change your saved progress or medals.");
            replay.mockHeight = 156f;
            replay.buildMock = BuildReplayMock;
            list.Add(replay);
            var close = Step("All Done", "Close the Map", "Use the gold X or your phone's Back button to close the map.");
            close.target = () => panel.Find("Board/CloseButton") as RectTransform; close.pad = new Vector2(18f, 18f);
            list.Add(close);
            return list;
        }

        private static readonly Color MockBack = new Color(0.11f, 0.075f, 0.05f, 0.96f);
        private static readonly Color MockGold = new Color(0.91f, 0.78f, 0.40f, 1f);
        private static readonly Color MockGreen = new Color32(0xB9, 0xD9, 0x8C, 0xFF);

        private static Image MockPanel(string name, RectTransform parent, float x, float y, float w, float h)
        {
            var img = NewImage(name, parent, null, MockBack);
            TopLeft(img.rectTransform, x, y, w, h);
            img.raycastTarget = false;
            var outline = img.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(MockGold.r, MockGold.g, MockGold.b, 0.35f);
            outline.effectDistance = new Vector2(1f, -1f);
            return img;
        }

        private static TextMeshProUGUI MockText(RectTransform parent, string text, float size, Color color, float x, float y, float w, float h, TextAlignmentOptions align)
        {
            var t = NewText("Text", parent, text, size, color, light: true);
            TopLeft(t.rectTransform, x, y, w, h);
            t.alignment = align;
            t.raycastTarget = false;
            Fit(t, 22f, size, wrap: true);
            return t;
        }

        /// <summary>Fix_GF: three quiet example tiles; no tiny replica of the full replay picker.</summary>
        private static void BuildReplayMock(RectTransform area)
        {
            var art = AchievementArt.Instance;
            if (art == null) return;
            float width = area.rect.width;
            const float gap = 18f;
            float tileWidth = (width - gap * 2f) / 3f;
            string[] labels = { "Completed · Replay", "Pick a Sub Quest", "Play" };
            for (int i = 0; i < 3; i++)
            {
                var tile = MockPanel("ReplayStep" + (i + 1), area, i * (tileWidth + gap), 4f, tileWidth, 144f);
                MockText(tile.rectTransform, (i + 1).ToString(), 24f, MockGold, 12f, 10f, tileWidth - 24f, 30f, TextAlignmentOptions.Center);
                if (i < 2)
                {
                    MockText(tile.rectTransform, labels[i], 28f, i == 0 ? MockGreen : ArHudSkin.Cream,
                             12f, 46f, tileWidth - 24f, 84f, TextAlignmentOptions.Center);
                }
                else
                {
                    var plate = NewImage("Play", tile.rectTransform, art.buttonPrimary, Color.white);
                    plate.type = Image.Type.Sliced; plate.raycastTarget = false;
                    TopLeft(plate.rectTransform, 20f, 54f, tileWidth - 40f, 64f);
                    var word = NewText("Label", plate.rectTransform, labels[i], 28f, ButtonPlate.PrimaryText, light: false);
                    Stretch(word.rectTransform, new Vector4(10f, 0f, 10f, 6f));
                    word.alignment = TextAlignmentOptions.Center;
                    Fit(word, 22f, 28f, wrap: false);
                }
            }
        }

        // ── Achievements ──

        private static List<LobbyGuide.Step> AchievementsSteps()
        {
            var panel = FindFirstObjectByType<AchievementsPanel>(FindObjectsInactive.Include);
            if (panel == null) return null;
            var list = new List<LobbyGuide.Step>
            {
                Step("Trophies", "The Trophy Cabinet", "Your earned medals are kept here."),
            };
            var count = Step("Progress", "Your Count", "Track your unlocked medals and overall completion here.");
            count.screenRect = Union(Rt(panel, "Fit/Board/SummaryMedal"), Rt(panel, "Fit/Board/PercentBox")); count.pad = new Vector2(24f, 20f);
            list.Add(count);
            var tabs = Step("Categories", "Sort the Medals", "Filter by category. Red dots mark medals you have not viewed.");
            tabs.screenRect = Union(Rt(panel, "Fit/Board/Tab_All"), Rt(panel, "Fit/Board/Tab_Secrets")); tabs.pad = new Vector2(24f, 20f);
            list.Add(tabs);
            var shelves = Step("The Shelves", "Your Medals", "Tap a medal for details. Medals come in bronze, silver and gold. Nuevo means new; secret medals stay hidden until earned.");
            shelves.target = () => Rt(panel, "Fit/Board/List"); shelves.pad = new Vector2(14f, 14f);
            list.Add(shelves);
            return list;
        }

        // ── Options ──

        private static void ClickTab(SettingsPanel panel, string name)
        {
            var tab = Rt(panel, "Fit/Board/Tab_" + name);
            var button = tab != null ? tab.GetComponentInChildren<Button>() : null;
            if (button != null) button.onClick.Invoke();
        }

        private static List<LobbyGuide.Step> OptionsSteps(out Action after)
        {
            after = null;
            var panel = FindFirstObjectByType<SettingsPanel>(FindObjectsInactive.Include);
            if (panel == null) return null;
            after = () => ClickTab(panel, "Audio");   // Options goes back to its first tab

            LobbyGuide.Step TabStep(string tab, string kicker, string title, string body)
            {
                var s = Step(kicker, title, body);
                s.onEnter = () => ClickTab(panel, tab);
                s.settle = 0.5f;
                s.target = () => Rt(panel, "Fit/Board/Tab_" + tab);
                s.pad = new Vector2(20f, 16f);
                return s;
            }

            var list = new List<LobbyGuide.Step>
            {
                Step("Options", "Make It Yours", "A quick tour of all seven tabs."),
                TabStep("Audio", "Audio", "Sound and Language", "Adjust music, voices and sound effects. Choose your voice and text languages."),
                TabStep("Gameplay", "Gameplay", "How It Plays", "Set text speed and size, vibration, screen shake, pop-ups, and whether artifacts are found with the camera or examined in 3D."),
                TabStep("Graphics", "Graphics", "Looks and Speed", "Adjust quality, resolution, shadows and frame rate to suit your phone."),
                TabStep("Profile", "Profile", "Your Profile", "See your name and progress, or sign out."),
            };
            var logOut = Step("Signing Out", "Log Out", "Choose Log Out to return to sign-in. Your account keeps your saved progress.");
            logOut.onEnter = () => ClickTab(panel, "Profile");
            logOut.settle = 0.5f;
            logOut.target = () => Rt(panel, "Fit/Board/Page_Profile/Row_Log Out");
            logOut.pad = new Vector2(14f, 12f);
            list.Add(logOut);
            list.Add(TabStep("Archives", "Archives", "Replays and Papers", "Replay the Tutorial, Prologue or guides. Read the Privacy Policy here too."));
            list.Add(TabStep("Credits", "Credits", "Credits", "Meet the developers behind Lampara."));
            list.Add(TabStep("Acknowledgements", "Acknowledgements", "Acknowledgements", "See the advisers, coordinators and others who helped."));
            return list;
        }

        // ── Leaderboard ──

        private static List<LobbyGuide.Step> LeaderboardSteps()
        {
            var lb = FindFirstObjectByType<LeaderboardScroll>();
            if (lb == null) return null;
            var list = new List<LobbyGuide.Step>();
            var board = Step("Honour Board", "The Leaderboard", "Players are ranked by points. The top three appear first.");
            board.target = () => lb.transform.Find("Anchor/SheetMask/Paper") as RectTransform ?? lb.paper; board.pad = new Vector2(10f, 10f);
            list.Add(board);
            var rows = Step("The Ranks", "The Top Ten", "Ranks 4 to 10 follow below the top three.");
            rows.target = () => lb.list != null ? lb.list.GetComponent<RectTransform>() : null; rows.pad = new Vector2(10f, 10f);
            list.Add(rows);
            var you = Step("You", "Your Row", "Your rank stays at the bottom. Under Review means your account is being checked.");
            you.target = () => lb.youRow; you.pad = new Vector2(12f, 12f);
            list.Add(you);
            var handle = Step("Handle", "Open and Close", "Use the handle to open or close the board. Drag it back, or tap outside, to close.");
            handle.target = () => lb.tab != null ? lb.tab : lb.grip; handle.pad = new Vector2(12f, 12f);
            list.Add(handle);
            return list;
        }

        // ── Book ──

        private static List<LobbyGuide.Step> BookSteps()
        {
            var book = FindFirstObjectByType<GlossaryBook>(FindObjectsInactive.Include);
            if (book == null) return null;
            var list = new List<LobbyGuide.Step>
            {
                Step("Knowledge", "The Book of Knowledge", "The people and artifacts you discover are collected here."),
            };
            var tabs = Step("Two Chapters", "Characters and Artifacts", "Switch between Characters and Artifacts.");
            tabs.screenRect = Union(Rt(book, "Fit/Book/Tab_Personajes"), Rt(book, "Fit/Book/Tab_Artefactos")); tabs.pad = new Vector2(24f, 18f);
            list.Add(tabs);
            var entries = Step("The List", "Pick an Entry", "Tap an entry to read it. Locked pages open as you progress; artifacts unlock when recorded in the Codex.");
            entries.target = () => Rt(book, "Fit/Book/EntryList"); entries.pad = new Vector2(12f, 12f);
            list.Add(entries);
            var page = Step("The Page", "Read the Page", "The right page tells who the character is or what the artifact is, and where it appears in the story.");
            page.target = () => Rt(book, "Fit/Book/Detail"); page.pad = new Vector2(12f, 12f);
            list.Add(page);
            // Fix_GH: the portrait itself, so the 3D view is not missed
            var view = Step("3D View", "See It in 3D", "Tap the portrait on the right page to open the 3D model. Drag to turn it; for an artifact, the clues you examined are listed there too.");
            view.target = () =>
            {
                var portrait = Rt(book, "Fit/Book/Detail/Portrait");
                if (portrait != null && portrait.gameObject.activeInHierarchy) return portrait;
                return Rt(book, "Fit/Book/Detail/ArtifactPicture");
            };
            view.pad = new Vector2(14f, 14f);
            list.Add(view);
            return list;
        }

        // ── the 3D view of an artifact (Fix_GH) ──

        private static List<LobbyGuide.Step> ArtifactViewSteps()
        {
            var viewer = GlossaryModelViewer.Current;
            if (viewer == null) return null;
            var list = new List<LobbyGuide.Step>();
            var model = Step("The Artifact", "Turn It Around", "Drag to turn the artifact and pinch to zoom. The marks on it show where its clues were found.");
            model.target = () => Rt(viewer, "Fit/Window/View"); model.pad = new Vector2(10f, 10f);
            list.Add(model);
            var clues = Step("Your Clues", "Clues You Examined", "Every clue you examined in the artifact hunt is listed here. Tap one to read it again; a locked one has not been examined yet.");
            clues.target = () => Rt(viewer, "Fit/Window/Clues"); clues.pad = new Vector2(12f, 12f);
            list.Add(clues);
            var close = Step("Done", "Back to the Book", "Tap the round button in the corner to close the 3D view.");
            close.target = () => Rt(viewer, "Fit/Window/Close"); close.pad = new Vector2(14f, 14f);
            list.Add(close);
            return list;
        }
    }
}
