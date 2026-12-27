#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using Lampara.Achievements;
using Lampara.Glossary;
using Lampara.Lobby;
using Lampara.Settings;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Lampara.EditorTools
{
    /// <summary>Fix_GG: manual screen-guide testing, with guide-history restoration on exit.</summary>
    [InitializeOnLoad]
    public sealed class ScreenGuidesTestWindow : EditorWindow
    {
        private const string MenuPath = "LAMPARA/Testing/Screen Guides";
        private const string StateKey = "LAMPARA_ScreenGuidesTest_Snapshot";
        private const string PendingKey = "LAMPARA_ScreenGuidesTest_Pending";
        private const string OwnKey = "LAMPARA_ScreenGuidesTest_OwnPlayTest";
        private static double readyUntil, openAt;
        private static PanelGuides.Panel? pendingPanel;
        private static string status = "Open LobbyScene, then start a test below.";

        [Serializable]
        private sealed class Snapshot
        {
            public int playerId;
            public bool forceBefore;
            public float timeoutBefore;
            public string[] keys;
            public bool[] existed;
            public int[] values;
        }

        static ScreenGuidesTestWindow()
        {
            EditorApplication.playModeStateChanged += OnPlayMode;
            EditorApplication.update += Tick;
        }

        [MenuItem(MenuPath)]
        public static void ShowWindow()
        {
            var window = GetWindow<ScreenGuidesTestWindow>("Screen Guides");
            window.minSize = new Vector2(360f, 430f);
            window.Show();
        }

        private static bool Active => !string.IsNullOrEmpty(SessionState.GetString(StateKey, ""));
        private static bool InLobby => SceneManager.GetActiveScene().name == "LobbyScene";
        private static bool Ready => EditorApplication.isPlaying && InLobby
            && UnityEngine.Object.FindFirstObjectByType<LobbyManager>() != null
            && GameManager.Instance != null && GameManager.Instance.currentData != null
            && AchievementArt.Instance != null;

        private void OnInspectorUpdate() => Repaint();

        private void OnGUI()
        {
            GUILayout.Label("Screen Guides", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Open LobbyScene, start the test, then choose a screen. Use Next or Skip in the Game view. Guide history is restored when testing ends.", MessageType.Info);
            if (!EditorApplication.isPlaying)
            {
                EditorGUILayout.LabelField("1. Open LobbyScene in the Editor.");
                EditorGUILayout.LabelField("2. Click Start Lobby Test.");
                EditorGUILayout.LabelField("3. Choose a screen below once Play is ready.");
                using (new EditorGUI.DisabledScope(!InLobby || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling))
                    if (GUILayout.Button("Start Lobby Test", GUILayout.Height(34f))) StartLobbyTest();
                if (!InLobby) EditorGUILayout.HelpBox("This tool uses the scene already open. Open LobbyScene yourself; it will not switch or save scenes.", MessageType.None);
                if (!EditorTestSession.Enabled) EditorGUILayout.HelpBox("Enable LAMPARA > Testing > Direct Scene Play before starting the offline test.", MessageType.Warning);
            }
            else
            {
                using (new EditorGUI.DisabledScope(!Ready || Blocked()))
                    if (GUILayout.Button(Active ? "Reset All Guides Again" : "Enable Guides for This Play Session", GUILayout.Height(32f))) Arm();
                GUILayout.Space(8f);
                using (new EditorGUI.DisabledScope(!Ready || Blocked() || pendingPanel.HasValue))
                {
                    GuideButton("Quest Map", PanelGuides.Panel.QuestMap);
                    GuideButton("Achievements", PanelGuides.Panel.Achievements);
                    GuideButton("Options (all seven tabs)", PanelGuides.Panel.Options);
                    GuideButton("Leaderboard", PanelGuides.Panel.Leaderboard);
                    GuideButton("Book of Knowledge", PanelGuides.Panel.Book);
                }
                if (Blocked()) EditorGUILayout.HelpBox("Dismiss the in-game notice or wait for loading to finish first.", MessageType.None);
                GUILayout.Space(8f);
                using (new EditorGUI.DisabledScope(!Active))
                    if (GUILayout.Button(SessionState.GetBool(OwnKey, false) ? "Stop Lobby Test" : "End Guide Preview"))
                    {
                        if (SessionState.GetBool(OwnKey, false)) EditorApplication.ExitPlaymode();
                        else EndPreview(true);
                    }
            }
            GUILayout.Space(8f);
            EditorGUILayout.HelpBox(status, MessageType.None);
            EditorGUILayout.LabelField("To check other languages: Options > Audio.", EditorStyles.wordWrappedLabel);
        }

        private static void GuideButton(string label, PanelGuides.Panel panel)
        {
            if (!GUILayout.Button("Test " + label, GUILayout.Height(28f))) return;
            Arm();
            LobbyGuide.SkipIfOpen();
            SettingsPanel.CloseCurrent();
            AchievementsPanel.CloseCurrent();
            GlossaryService.Close();
            var lobby = UnityEngine.Object.FindFirstObjectByType<LobbyManager>();
            if (lobby != null && lobby.questMapPanel != null && lobby.questMapPanel.activeInHierarchy) lobby.CloseQuestMap();
            var board = UnityEngine.Object.FindFirstObjectByType<LeaderboardScroll>();
            if (board != null && board.IsOpen) board.Close();
            pendingPanel = panel;
            openAt = EditorApplication.timeSinceStartup + 1.8f;
            status = "Opening " + label + ". Its guide appears after the screen settles.";
        }

        private static void StartLobbyTest()
        {
            if (!InLobby || EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!EditorTestSession.Enabled)
            {
                status = "Enable LAMPARA > Testing > Direct Scene Play, then click Start Lobby Test again.";
                return;
            }
            string run = "screen_guides_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff");
            string result = PlayTestMenu.Start(run, 1, false, 0f, "manual");
            bool started = result.StartsWith("started ", StringComparison.Ordinal);
            SessionState.SetBool(PendingKey, started);
            SessionState.SetBool(OwnKey, started);
            status = started ? "Starting the existing offline Lobby test. Wait for Play to settle." : result;
        }

        private static void Arm()
        {
            if (!Ready) return;
            if (!Active)
            {
                var keys = new List<string> { "Lampara_PanelGuidesInit_" + AuthManager.playerId, "Lampara_LobbyGuideSeen_" + AuthManager.playerId };
                foreach (PanelGuides.Panel panel in Enum.GetValues(typeof(PanelGuides.Panel)))
                    keys.Add("Lampara_PanelGuideSeen_" + panel + "_" + AuthManager.playerId);
                var saved = new Snapshot
                {
                    playerId = AuthManager.playerId, forceBefore = LobbyGuide.ForceInEditor,
                    timeoutBefore = PlayTestProbe.ManualTimeout, keys = keys.ToArray(),
                    existed = new bool[keys.Count], values = new int[keys.Count]
                };
                for (int i = 0; i < keys.Count; i++)
                {
                    saved.existed[i] = PlayerPrefs.HasKey(keys[i]);
                    saved.values[i] = PlayerPrefs.GetInt(keys[i], 0);
                }
                SessionState.SetString(StateKey, JsonUtility.ToJson(saved));
            }
            LobbyGuide.SkipIfOpen();
            LobbyGuide.MarkSeen(); // keep the original Lobby tour out of the way, temporarily
            PanelGuides.ResetAll();
            LobbyGuide.ForceInEditor = true;
            if (SessionState.GetBool(OwnKey, false)) PlayTestProbe.ManualTimeout = 1800f;
            status = "Guides enabled. Choose a screen or open one normally. Stop Play when finished.";
        }

        private static bool Blocked()
        {
            if (!EditorApplication.isPlaying) return false;
            var loader = UnityEngine.Object.FindFirstObjectByType<LevelLoader>();
            return PrivacyNotice.IsOpen || UnityEngine.Object.FindFirstObjectByType<ARNoticeCard>() != null
                || UnityEngine.Object.FindFirstObjectByType<PatchNotesCard>() != null
                || UnityEngine.Object.FindFirstObjectByType<Lampara.Quests.BriefingDoorTransition>() != null
                || (loader != null && loader.IsLoading);
        }

        private static void Tick()
        {
            if (!EditorApplication.isPlaying) return;
            if (SessionState.GetBool(PendingKey, false))
            {
                if (readyUntil == 0) readyUntil = EditorApplication.timeSinceStartup + 45f;
                if (Ready)
                {
                    SessionState.SetBool(PendingKey, false);
                    Arm();
                }
                else if (EditorApplication.timeSinceStartup > readyUntil)
                {
                    SessionState.SetBool(PendingKey, false);
                    status = "Lobby did not become ready. Stop Play, check the Console, then try again.";
                }
            }
            if (!Active) return;
            var saved = JsonUtility.FromJson<Snapshot>(SessionState.GetString(StateKey, ""));
            if (!InLobby || saved.playerId != AuthManager.playerId) { EndPreview(false); return; }
            if (!Ready) return;
            LobbyGuide.ForceInEditor = true; // also recover the preview after a Play-mode domain reload
            if (!pendingPanel.HasValue || EditorApplication.timeSinceStartup < openAt || Blocked()) return;
            var panel = pendingPanel.Value;
            pendingPanel = null;
            PanelGuides.ResetAll();
            switch (panel)
            {
                case PanelGuides.Panel.QuestMap: UnityEngine.Object.FindFirstObjectByType<LobbyManager>().OnClickArtifactBag(); break;
                case PanelGuides.Panel.Achievements: AchievementsPanel.Show(); break;
                case PanelGuides.Panel.Options: SettingsPanel.Show(false); break;
                case PanelGuides.Panel.Leaderboard:
                    var board = UnityEngine.Object.FindFirstObjectByType<LeaderboardScroll>();
                    if (board != null) board.Open(); else status = "LeaderboardScroll is missing in this Lobby.";
                    break;
                case PanelGuides.Panel.Book: GlossaryService.Open(); break;
            }
        }

        private static void OnPlayMode(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredPlayMode) readyUntil = 0;
            if (change != PlayModeStateChange.ExitingPlayMode && change != PlayModeStateChange.EnteredEditMode) return;
            EndPreview(false);
            SessionState.SetBool(PendingKey, false);
            SessionState.SetBool(OwnKey, false);
        }

        private static void EndPreview(bool closeGuide)
        {
            pendingPanel = null;
            if (!Active) return;
            var saved = JsonUtility.FromJson<Snapshot>(SessionState.GetString(StateKey, ""));
            if (closeGuide && EditorApplication.isPlaying) LobbyGuide.SkipIfOpen();
            LobbyGuide.ForceInEditor = saved.forceBefore;
            PlayTestProbe.ManualTimeout = saved.timeoutBefore;
            for (int i = 0; i < saved.keys.Length; i++)
            {
                if (saved.existed[i]) PlayerPrefs.SetInt(saved.keys[i], saved.values[i]);
                else PlayerPrefs.DeleteKey(saved.keys[i]);
            }
            PlayerPrefs.Save();
            SessionState.EraseString(StateKey);
            status = "Guide history restored. You can start another preview whenever you like.";
        }
    }
}
#endif
