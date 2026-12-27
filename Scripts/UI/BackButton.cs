using UnityEngine;
using UnityEngine.SceneManagement;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Lampara.UI
{
    /// <summary>
    /// The Android back button (Escape on a keyboard). Closes the topmost thing, in this order:
    /// Options, Achievements, the Glossary, the replay picker, the leaderboard scroll, the Quest Map, the
    /// registration form (back to login); during a quest it opens or closes the Pause menu; on the Lobby,
    /// Main Menu and login screens it asks whether to leave the game; in the AR hunt it asks whether to leave the search
    /// (Fix_GT). It does nothing while a cutscene, the prologue, a door, a loading screen or a notice card is showing.
    /// Created on its own at start-up; nothing to set up in a scene.
    /// </summary>
    public class BackButton : MonoBehaviour
    {
        private static BackButton instance;
        private ARNoticeCard quitCard;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            if (instance != null) return;
            var go = new GameObject("[BackButton]");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<BackButton>();
        }

        private void Update()
        {
            if (!Pressed()) return;
            Handle();
        }

        private static bool Pressed()
        {
#if ENABLE_INPUT_SYSTEM
            return Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.Escape);
#endif
        }

        private void Handle()
        {
            string scene = SceneManager.GetActiveScene().name;

            // moments that must not be interrupted (or have their own Skip)
            if (Lampara.Quests.MainQuestCutscene.IsPlaying) return;
            if (FindAnyObjectByType<Lampara.Quests.BriefingDoorTransition>() != null) return;
            // the Tutorial's pause card: back = Resume (Options first closes itself below)
            var tutorialPause = TutorialPause.Current;
            if (tutorialPause != null && tutorialPause.IsPaused && !Lampara.Settings.SettingsPanel.IsOpen) { tutorialPause.Resume(); return; }
            if (Lampara.Lobby.LobbyGuide.IsOpen) { Lampara.Lobby.LobbyGuide.SkipIfOpen(); return; }   // Fix_EN: back skips the Lobby tour
            if (FindAnyObjectByType<ARNoticeCard>() != null) return;   // cards ask for an explicit choice
            var notes = FindAnyObjectByType<Lampara.Lobby.PatchNotesCard>();
            if (notes != null) { notes.CloseByBack(); return; }   // the letter / What's New card: back = its button (Fix_EY)
            var loader = FindAnyObjectByType<LevelLoader>();
            if (loader != null && loader.IsLoading) return;
            // Fix_GT: the AR hunt asks "Leave the Search?" (not over the safety card, clue mode, the Codex card or a rescan)
            if (scene == "SampleScene_TRIAL") { ARSceneController.Instance?.AskToLeaveSearch(); return; }
            if (scene == "Splash Screen" || scene == "Story Introduction" || scene == "AR_ImageTracking") return;

            if (Lampara.Currency.JewelersCaseShop.CloseCurrent()) return;
            // panels, topmost first
            if (Lampara.Settings.SettingsPanel.CloseCurrent()) return;
            if (Lampara.Achievements.AchievementsPanel.CloseCurrent()) return;
            if (Lampara.Glossary.GlossaryService.IsOpen) { Lampara.Glossary.GlossaryService.Close(); return; }
            if (Lampara.Quests.QuestReplayPicker.CloseCurrent()) return;

            var scroll = FindAnyObjectByType<Lampara.Lobby.LeaderboardScroll>();
            if (scroll != null && scroll.IsOpen) { scroll.Close(); return; }

            var lobby = FindAnyObjectByType<LobbyManager>();
            if (lobby != null && lobby.questMapPanel != null && lobby.questMapPanel.activeInHierarchy) { lobby.CloseQuestMap(); return; }

            var auth = FindAnyObjectByType<AuthManager>();
            if (auth != null && auth.registrationPanel != null && auth.registrationPanel.activeInHierarchy) { auth.backToLogIn(); return; }

            // during a quest: the Pause menu (only when its button is on screen, i.e. normal play)
            var quest = FindAnyObjectByType<SubQuestSequenceManager>();
            if (quest != null)
            {
                if (quest.pauseMenuPanel != null && quest.pauseMenuPanel.activeInHierarchy) quest.ResumeGame();
                else if (quest.pauseButton != null && quest.pauseButton.activeInHierarchy) quest.PauseGame();
                return;
            }
            if (tutorialPause != null && !tutorialPause.IsPaused && !TutorialCoach.IsShowing) { tutorialPause.Pause(); return; }

            // the main screens: ask before leaving
            if (scene == "LobbyScene" || scene == "Auth Page") AskToQuit();
        }

        private void AskToQuit()
        {
            if (quitCard != null) return;
            quitCard = ARNoticeCard.Show("Lampara", "Leave the Game?", "Your progress is saved. You can continue where you left off.",
                "Leave", () => StartCoroutine(LobbyManager.QuitRoutine()),   // Fix_DF: same as the Lobby's Exit button
                "Stay", () => { });
        }
    }
}
