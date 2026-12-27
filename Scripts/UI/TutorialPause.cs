using UnityEngine;
using UnityEngine.UI;

namespace Lampara.UI
{
    /// <summary>
    /// The Tutorial's Pause (Fix_AT): the same gold pause plaque as the main quests, top centre, opening a parchment
    /// card with Resume and Options. Lives on an object in the Tutorial scene, which gives it the plaque sprite.
    /// The Android back button opens and closes it too (BackButton).
    /// </summary>
    public class TutorialPause : MonoBehaviour
    {
        public static TutorialPause Current { get; private set; }

        [Tooltip("The main quests' pause plaque.")]
        public Sprite pauseSprite;
        public Vector2 buttonSize = new Vector2(240f, 234f);
        public float topOffset = 8f;

        private const string Reason = "TutorialPauseMenu";
        private GameObject buttonObject;
        private ARNoticeCard card;
        private GameObject menu;   // Fix_EC: the round-button pause menu
        private bool paused, inOptions;

        public bool IsPaused => paused;
        /// <summary>Fix_GU: the round pause button (a coach tip points at it).</summary>
        public RectTransform ButtonRect => buttonObject != null ? (RectTransform)buttonObject.transform : null;

        private void Awake()
        {
            Current = this;
            BuildButton();
        }

        private void OnDestroy()
        {
            if (Current == this) Current = null;
            if (paused) PauseService.ReleasePause(Reason);
        }

        private void BuildButton()
        {
            var canvasGo = new GameObject("TutorialPause_Canvas", typeof(RectTransform));
            canvasGo.layer = 5;
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 40;   // over the HUD, under the dialogue cards, the coach (900) and the notice cards (880)
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 1f;
            canvasGo.AddComponent<GraphicRaycaster>();

            buttonObject = new GameObject("PauseButton", typeof(RectTransform), typeof(Image), typeof(Button));
            buttonObject.layer = 5;
            var rt = (RectTransform)buttonObject.transform;
            rt.SetParent(canvasGo.transform, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -topOffset);
            rt.sizeDelta = buttonSize;
            var img = buttonObject.GetComponent<Image>();
            img.sprite = pauseSprite;
            img.preserveAspect = true;
            if (pauseSprite == null) img.color = new Color(0.83f, 0.66f, 0.3f);
            var btn = buttonObject.GetComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(Pause);
            buttonObject.AddComponent<Lampara.Glossary.GlossaryPressScale>().target = rt;
            Lampara.UI.QuestHudSkin.SkinPauseButton(buttonObject.transform);   // Fix_DW: the round brass button of the quests (when its art is set)
        }

        /// <summary>The back button: pause, or resume when paused.</summary>
        public void Toggle()
        {
            if (paused) Resume(); else Pause();
        }

        public void Pause()
        {
            if (paused) return;
            paused = true;
            PauseService.RequestPause(Reason, pauseAudio: true);
            buttonObject.SetActive(false);
            ShowCard();
        }

        public void Resume()
        {
            if (!paused) return;
            paused = false;
            inOptions = false;
            if (card != null) Destroy(card.gameObject);
            card = null;
            if (menu != null) Destroy(menu);
            menu = null;
            PauseService.ReleasePause(Reason);
            buttonObject.SetActive(true);
        }

        /// <summary>
        /// Fix_EC: the same round gold buttons as the main quests' pause menu (Resume, Options) over the dimmed Tutorial; the notice card below is the fallback
        /// when that art is not set.
        /// </summary>
        private void ShowRoundMenu()
        {
            if (menu != null) Destroy(menu);
            menu = new GameObject("TutorialPauseMenu", typeof(RectTransform));
            menu.layer = 5;
            menu.transform.SetParent(transform, false);
            var canvas = menu.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 880;   // as the notice cards: over the HUD, the dialogue and the coach tips
            var scaler = menu.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 1f;
            menu.AddComponent<GraphicRaycaster>();
            var dim = Lampara.Achievements.AchievementUI.NewImage("Dim", menu.transform, null, new Color(0.05f, 0.03f, 0.02f, 0.86f));
            Lampara.Achievements.AchievementUI.Stretch(dim.rectTransform);
            dim.raycastTarget = true;
            var row = Lampara.Achievements.AchievementUI.NewRect("Row", menu.transform);
            Lampara.Achievements.AchievementUI.Stretch(row);
            if (Lampara.Auth.GuestMode.Active)
            {
                // Fix_GH: a guest also gets a way out of guest mode (the Tutorial is all a guest can play)
                QuestHudSkin.BuildRoundButton(row, "Resume", "Resume", "resume", ResumeAnimated, -350f);
                QuestHudSkin.BuildRoundButton(row, "Options", "Options", "options", OpenOptions, 0f);
                QuestHudSkin.BuildRoundButton(row, "ExitGuest", "Exit Guest", "quit", AskExitGuest, 350f);
            }
            else
            {
                // Fix_GI: Save like the main quests' pause menu (the Tutorial then reopens on this line)
                QuestHudSkin.BuildRoundButton(row, "Resume", "Resume", "resume", ResumeAnimated, -350f);
                QuestHudSkin.BuildRoundButton(row, "Save", "Save", "save", DialogueManager.SaveFromPause, 0f);
                QuestHudSkin.BuildRoundButton(row, "Options", "Options", "options", OpenOptions, 350f);
            }
            menu.AddComponent<QuestHudPauseVeil>();          // Fix_GI: the answer cards step aside under the menu, like the quests' (Fix_EL)
            menuFx = menu.AddComponent<QuestHudResumeFx>();   // Fix_EM: the same Resume effect as the quests
            menuFx.buttonsRoot = row;
        }

        private QuestHudResumeFx menuFx;

        private void ResumeAnimated()
        {
            if (menuFx != null && menuFx.Begin(Resume)) return;
            Resume();
        }

        /// <summary>Fix_GH: "Exit Guest" asks first; Leave goes back to the sign-in page (the guest session ends there).</summary>
        private void AskExitGuest()
        {
            if (menu != null) Destroy(menu);
            menu = null;
            card = ARNoticeCard.Show("Guest Mode", "Leave Guest Mode?",
                "Nothing from this session is saved. On the sign-in page you can create an account, sign in, or play as a guest again.",
                "Leave", () => { card = null; PauseService.ForceReset(); Lampara.Auth.GuestMode.LeaveToAuthPage(openRegistration: false); },
                "Stay", () => { card = null; if (paused) ShowCard(); });
            if (card == null) { PauseService.ForceReset(); Lampara.Auth.GuestMode.LeaveToAuthPage(openRegistration: false); }
        }

        private void OpenOptions()
        {
            if (menu != null) Destroy(menu);
            menu = null;
            inOptions = true;
            Lampara.Settings.SettingsPanel.Show(inQuest: true);
        }

        private void ShowCard()
        {
            if (QuestHudSkin.RoundPauseReady) { ShowRoundMenu(); return; }
            card = ARNoticeCard.Show("Tutorial", "Paused",
                "Take your time. The tutorial waits where you left it.",
                "Resume", () => { card = null; Resume(); },
                "Options", () =>
                {
                    card = null;
                    inOptions = true;
                    Lampara.Settings.SettingsPanel.Show(inQuest: true);
                });
        }

        private void Update()
        {
            // back from Options: the pause card again
            if (inOptions && !Lampara.Settings.SettingsPanel.IsOpen)
            {
                inOptions = false;
                if (paused) ShowCard();
            }
        }
    }
}
