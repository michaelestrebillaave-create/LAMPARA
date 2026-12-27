using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.Video;
using Lampara.Glossary;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif
using static Lampara.Achievements.AchievementUI;

namespace Lampara.Achievements
{
    /// <summary>
    /// Shows earned achievements, one at a time, in any scene (it survives scene loads):
    /// - Bronze and Silver: a small wooden banner slides down under the top buttons and leaves after ~3 s.
    ///   It never blocks play.
    /// - Gold: a short celebration with light rays and a "Continue" button.
    ///
    /// Nothing starts while the game is paused, the book or a loading screen is open, a cutscene video is
    /// playing, or a scene has just loaded; queued unlocks wait and appear right after.
    /// </summary>
    public class AchievementNotifier : MonoBehaviour
    {
        private static AchievementNotifier instance;

        public static void Ensure()
        {
            if (instance != null) return;
            if (AchievementArt.Instance == null) return;
            var go = new GameObject("AchievementNotifier", typeof(RectTransform));
            go.layer = 5;
            DontDestroyOnLoad(go);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 900;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 1f;
            go.AddComponent<GraphicRaycaster>();
            instance = go.AddComponent<AchievementNotifier>();
            instance.Build();
            SceneManager.sceneLoaded += instance.OnSceneLoaded;
        }

        // toast timing
        private const float TOAST_Y_QUEST = -300f;   // top edge of the banner, below the Pause / book buttons
        private const float TOAST_Y_MENU = -34f;     // scenes without a Pause button (Lobby): keep clear of the menu buttons
        private float toastY = TOAST_Y_QUEST;
        private const float TOAST_IN = 0.42f, TOAST_HOLD = 3.0f, TOAST_OUT = 0.3f;

        private enum State { Idle, Toast, Celebration }
        private State state = State.Idle;
        private AchievementDefinition current;   // the unlock on screen now, to show again if a scene change cuts it short
        private float time;
        private float blockedCheck;
        private bool blocked = true;
        private bool continuePressed;

        private AchievementArt art;
        private AudioSource audioSource;
        private AudioClip chime, fanfare;

        // toast
        private RectTransform toast;
        private CanvasGroup toastGroup;
        private MedalView toastMedal;
        private Image toastRays, toastShine;
        private TextMeshProUGUI toastTitle;

        // celebration
        private RectTransform celebration, celebrationCenter;
        private CanvasGroup celebrationGroup, continueGroup;
        private Image celebrationDim, celebrationRays, celebrationGlow;
        private MedalView celebrationMedal;
        private RectTransform celebrationRibbon;
        private TextMeshProUGUI celebrationTitle, celebrationDesc;
        private readonly RectTransform[] embers = new RectTransform[14];
        private readonly Vector3[] emberSeeds = new Vector3[14];

        private void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 1f / 15f);

            blockedCheck -= Time.unscaledDeltaTime;
            if (blockedCheck <= 0f)
            {
                blockedCheck = 0.25f;
                blocked = IsBlocked();
            }

            switch (state)
            {
                case State.Idle:
                    if (!blocked && AchievementService.TryDequeueNotification(out var def)) Begin(def);
                    break;
                case State.Toast:
                    time += dt;
                    UpdateToast();
                    break;
                case State.Celebration:
                    time += dt;
                    UpdateCelebration(dt);
                    break;
            }
        }

        private static bool IsBlocked()
        {
            if (PauseService.IsPaused || GlossaryService.IsOpen) return true;
            if (Time.timeSinceLevelLoad < 1.2f) return true;
            if (FullScreenPanelUp()) return true;
            var ar = ARSceneController.Instance;   // the AR codex page fills the screen too
            if (ar != null && ar.codexPanel != null && ar.codexPanel.activeInHierarchy) return true;
            var loader = FindAnyObjectByType<LevelLoader>();
            if (loader != null && loader.loadingScreen != null && loader.loadingScreen.activeInHierarchy) return true;
            foreach (var video in FindObjectsByType<VideoPlayer>(FindObjectsSortMode.None))
                if (video.isPlaying) return true;
            return false;
        }

        /// <summary>
        /// Quest title cards and end screens own the whole screen; a banner across them covers their text.
        /// The queue holds the unlock until they are gone.
        /// </summary>
        private static bool FullScreenPanelUp()
        {
            var quest = FindAnyObjectByType<SubQuestSequenceManager>();
            if (quest != null && (Up(quest.completionPanel) || Up(quest.gameOverPanel)
                || Up(quest.mainQuestIntroPanel) || Up(quest.subQuestPanel))) return true;

            var tutorial = FindAnyObjectByType<DialogueManager>();
            if (tutorial != null && (Up(tutorial.gameOverPanel) || Up(tutorial.tutorialCompletePanel)
                || Up(tutorial.suspicionInfoPanel))) return true;

            return false;
        }

        private static bool Up(GameObject go) => go != null && go.activeInHierarchy;

        private void Begin(AchievementDefinition def)
        {
            time = 0f;
            current = def;
            if (def.Tier == AchievementTier.Gold)
            {
                state = State.Celebration;
                continuePressed = false;
                EnsureEventSystem();
                celebrationMedal.Set(def, true);
                celebrationTitle.text = def.title;
                celebrationDesc.text = def.description;
                celebration.gameObject.SetActive(true);
                for (int i = 0; i < embers.Length; i++)
                    emberSeeds[i] = new Vector3(Random.Range(-520f, 520f), Random.Range(0f, 1f), Random.Range(0.6f, 1.4f));
                UpdateCelebration(0f);
                Play(art.goldUnlockClip != null ? art.goldUnlockClip : (fanfare != null ? fanfare : fanfare = AchievementSfx.Fanfare()));
                Haptics.Pulse(Haptics.Pattern.Heavy);
            }
            else
            {
                state = State.Toast;
                var pause = GameObject.Find("Pausebutton");
                toastY = pause != null && pause.activeInHierarchy ? TOAST_Y_QUEST : TOAST_Y_MENU;
                toastMedal.Set(def, true);
                toastTitle.text = def.title;
                toast.gameObject.SetActive(true);
                UpdateToast();
                Play(art.unlockClip != null ? art.unlockClip : (chime != null ? chime : chime = AchievementSfx.Chime()));
                Haptics.Pulse(Haptics.Pattern.Medium);
            }
        }

        private void UpdateToast()
        {
            float y, alpha;
            if (time < TOAST_IN)
            {
                float p = time / TOAST_IN;
                y = Mathf.LerpUnclamped(180f, toastY, EaseOutBack(p));
                alpha = Mathf.Clamp01(p * 2.5f);
            }
            else if (time < TOAST_IN + TOAST_HOLD)
            {
                y = toastY;
                alpha = 1f;
            }
            else
            {
                float p = Mathf.Clamp01((time - TOAST_IN - TOAST_HOLD) / TOAST_OUT);
                y = Mathf.Lerp(toastY, toastY + 90f, EaseInOut(p));
                alpha = 1f - p;
                if (p >= 1f)
                {
                    toast.gameObject.SetActive(false);
                    state = State.Idle;
                    blockedCheck = 0f;
                    return;
                }
            }
            toast.anchoredPosition = new Vector2(0f, y);
            toastGroup.alpha = alpha;

            // medal pops, rays turn, a shine sweeps across the plaque once
            float pop = Mathf.Clamp01((time - 0.18f) / 0.35f);
            float medalScale = time < 0.18f ? 0.6f : Mathf.LerpUnclamped(0.6f, 1f, EaseOutBack(pop));
            toastMedal.Root.localScale = new Vector3(medalScale, medalScale, 1f);
            toastRays.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -time * 25f);
            toastRays.color = new Color(1f, 0.85f, 0.45f, (art.CabinetPopup ? 0f : 0.75f) * Mathf.Clamp01(pop) * (0.7f + 0.3f * Mathf.Sin(time * 5f)));
            float sweep = Mathf.Clamp01((time - 0.45f) / 0.9f);
            toastShine.rectTransform.anchoredPosition = new Vector2(Mathf.Lerp(-520f, 520f, EaseInOut(sweep)), 0f);
            toastShine.color = new Color(1f, 0.95f, 0.75f, 0.35f * Mathf.Sin(sweep * Mathf.PI));
        }

        private void UpdateCelebration(float dt)
        {
            float inP = Mathf.Clamp01(time / 0.5f);
            float outP = continuePressed ? Mathf.Clamp01(outTime / 0.28f) : 0f;
            if (continuePressed) outTime += dt;

            celebrationGroup.alpha = Mathf.Clamp01(inP * 2.5f) * (1f - outP);
            celebrationDim.color = new Color(0f, 0f, 0f, 0.95f);
            float medalScale = Mathf.LerpUnclamped(0.3f, 1f, EaseOutBack(Mathf.Clamp01((time - 0.05f) / 0.5f))) * Mathf.Lerp(1f, 0.9f, outP);
            celebrationMedal.Root.localScale = new Vector3(medalScale, medalScale, 1f);
            bool cab = art.CabinetPopup;   // Fix_FJ: the medal rests on its cushion (no wobble), no sunburst, a soft lamp glow
            celebrationMedal.Root.localRotation = Quaternion.Euler(0f, 0f, cab ? 0f : Mathf.Sin(time * 1.6f) * 3f);
            celebrationRays.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -time * 12f);
            celebrationRays.color = new Color(1f, 0.8f, 0.4f, (cab ? 0f : 0.8f) * Mathf.Clamp01(inP * 1.5f));
            celebrationGlow.color = new Color(1f, 0.78f, 0.35f, cab ? (0.22f + 0.06f * Mathf.Sin(time * 2.2f)) * Mathf.Clamp01(inP * 1.5f) : 0.55f + 0.15f * Mathf.Sin(time * 2.2f));
            float ribbonP = Mathf.Clamp01((time - 0.2f) / 0.4f);
            celebrationRibbon.localScale = new Vector3(Mathf.LerpUnclamped(0.6f, 1f, EaseOutBack(ribbonP)), 1f, 1f);
            celebrationTitle.alpha = celebrationDesc.alpha = Mathf.Clamp01((time - 0.35f) / 0.35f);
            continueGroup.alpha = Mathf.Clamp01((time - 0.8f) / 0.3f);
            continueGroup.interactable = continueGroup.blocksRaycasts = time > 0.9f && !continuePressed;

            for (int i = 0; i < embers.Length; i++)
            {
                var seed = emberSeeds[i];
                float life = Mathf.Repeat(time * 0.22f * seed.z + seed.y, 1f);
                embers[i].anchoredPosition = new Vector2(seed.x + Mathf.Sin((time + i) * 1.3f) * 20f, Mathf.Lerp(-300f, 420f, life));
                float a = Mathf.Sin(life * Mathf.PI) * Mathf.Clamp01(inP * 2f);
                embers[i].GetComponent<Image>().color = new Color(1f, 0.8f, 0.4f, a * (cab ? 0.45f : 0.9f));
                float s = 18f * seed.z;
                embers[i].sizeDelta = new Vector2(s, s);
            }

            if (continuePressed && outP >= 1f)
            {
                celebration.gameObject.SetActive(false);
                state = State.Idle;
                blockedCheck = 0f;
            }
        }

        private float outTime;

        private void OnContinue()
        {
            if (continuePressed) return;
            continuePressed = true;
            outTime = 0f;
        }

        // ─────────────────────────────────────────────────────────── building

        private void Build()
        {
            art = AchievementArt.Instance;
            var root = (RectTransform)transform;
            BuildToast(root);
            BuildCelebration(root);
        }

        private void BuildToast(RectTransform root)
        {
            toast = NewRect("Toast", root);
            toast.anchorMin = toast.anchorMax = new Vector2(0.5f, 1f);
            toast.pivot = new Vector2(0.5f, 1f);
            toast.sizeDelta = new Vector2(880f, 172f);
            toastGroup = toast.gameObject.AddComponent<CanvasGroup>();
            toastGroup.blocksRaycasts = false;
            toastGroup.interactable = false;

            var shadow = NewSliced("Shadow", toast, art.glow, new Color(0f, 0f, 0f, 0.55f), 1.6f);
            Stretch(shadow.rectTransform, new Vector4(-40f, -30f, -40f, -50f));

            var plaque = art.CabinetPopup
                ? NewSliced("Plaque", toast, art.acToastPlate, Color.white, 224f / 172f)   // Fix_FJ: the cabinet plaque, its medal end kept
                : art.achToast != null
                ? NewImage("Plaque", toast, art.achToast, Color.white)   // Fix_DJ: the dark plaque, drawn at its own shape
                : NewSliced("Plaque", toast, art.toastPlaque, Color.white, 1.4f);
            Stretch(plaque.rectTransform);

            var shineArea = NewRect("ShineArea", plaque.rectTransform);
            Stretch(shineArea, new Vector4(14f, 12f, 14f, 12f));
            shineArea.gameObject.AddComponent<RectMask2D>().softness = new Vector2Int(40, 0);
            toastShine = NewSliced("Shine", shineArea, art.glow, new Color(1f, 1f, 1f, 0f), 3f);
            toastShine.rectTransform.sizeDelta = new Vector2(220f, 260f);
            toastShine.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -18f);

            toastRays = NewImage("Rays", toast, art.rays, new Color(1f, 0.85f, 0.45f, 0f));
            toastRays.rectTransform.anchorMin = toastRays.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            toastRays.rectTransform.sizeDelta = new Vector2(250f, 250f);
            toastRays.rectTransform.anchoredPosition = new Vector2(104f, 0f);

            toastMedal = NewMedal("Medal", toast, 136f);
            toastMedal.Root.anchorMin = toastMedal.Root.anchorMax = new Vector2(0f, 0.5f);
            toastMedal.Root.anchoredPosition = new Vector2(104f, 0f);

            var header = NewText("Header", toast, "Achievement Unlocked!", 30f, art.gold, light: true);   // Fix_FJ: title case (Luminari's capitals)
            header.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            header.rectTransform.anchorMax = new Vector2(1f, 1f);
            header.rectTransform.offsetMin = new Vector2(196f, 2f);
            header.rectTransform.offsetMax = new Vector2(-40f, -22f);
            header.alignment = TextAlignmentOptions.BottomLeft;
            header.characterSpacing = art.CabinetPopup ? 1f : 4f;
            Fit(header, 24f, 30f, wrap: false);

            toastTitle = NewText("Title", toast, "", 46f, art.parchmentText, light: true);
            toastTitle.rectTransform.anchorMin = new Vector2(0f, 0f);
            toastTitle.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            toastTitle.rectTransform.offsetMin = new Vector2(196f, 22f);
            toastTitle.rectTransform.offsetMax = new Vector2(-40f, 6f);
            toastTitle.alignment = TextAlignmentOptions.TopLeft;
            Fit(toastTitle, 34f, 46f, wrap: false);

            toast.gameObject.SetActive(false);
        }

        private void BuildCelebration(RectTransform root)
        {
            celebration = NewRect("Celebration", root);
            Stretch(celebration);
            celebrationGroup = celebration.gameObject.AddComponent<CanvasGroup>();

            celebrationDim = NewImage("Dim", celebration, null, new Color(0f, 0f, 0f, 0.86f));
            Stretch(celebrationDim.rectTransform);
            celebrationDim.raycastTarget = true;

            celebrationCenter = NewRect("Center", celebration);
            celebrationCenter.sizeDelta = new Vector2(1200f, 1000f);

            // Fix_FJ: concept A "Cabinet Plaque": the medal on a velvet cushion on the shelf of a dark-wood niche (laid out like Codex's
            // T-049 preview on 1920 x 1080: niche 1064 x 840, heading plate, title panel, Continue under the niche)
            bool cab = art.CabinetPopup;
            if (cab)
            {
                var niche = NewImage("Niche", celebrationCenter, art.acNiche, Color.white);
                niche.preserveAspect = true;
                niche.rectTransform.sizeDelta = new Vector2(1064f, 840f);
                niche.rectTransform.anchoredPosition = new Vector2(0f, 57f);
            }

            celebrationRays = NewImage("Rays", celebrationCenter, art.rays, new Color(1f, 0.8f, 0.4f, 0f));
            celebrationRays.rectTransform.sizeDelta = new Vector2(1100f, 1100f);
            celebrationRays.rectTransform.anchoredPosition = new Vector2(0f, 120f);

            for (int i = 0; i < embers.Length; i++)
            {
                var e = NewImage("Ember" + i, celebrationCenter, art.glow, new Color(1f, 0.8f, 0.4f, 0f));
                embers[i] = e.rectTransform;
            }

            celebrationGlow = NewSliced("Glow", celebrationCenter, art.glow, new Color(1f, 0.78f, 0.35f, 0.6f), 0.7f);
            celebrationGlow.rectTransform.sizeDelta = new Vector2(520f, 520f);
            celebrationGlow.rectTransform.anchoredPosition = new Vector2(0f, 120f);

            if (cab)
            {
                var cushion = NewImage("Cushion", celebrationCenter, art.acCushion, Color.white);
                cushion.preserveAspect = true;
                cushion.rectTransform.sizeDelta = new Vector2(476f, 98f);
                cushion.rectTransform.anchoredPosition = new Vector2(0f, 2f);
                celebrationGlow.rectTransform.anchoredPosition = new Vector2(0f, 114f);
                celebrationGlow.rectTransform.sizeDelta = new Vector2(560f, 560f);
            }
            celebrationMedal = NewMedal("Medal", celebrationCenter, cab ? 312f : 330f);
            celebrationMedal.Root.anchoredPosition = new Vector2(0f, cab ? 114f : 120f);

            var ribbon = NewImage("Ribbon", celebrationCenter, cab ? art.acHeadingPlate : art.titleRibbon, Color.white);
            celebrationRibbon = ribbon.rectTransform;
            celebrationRibbon.sizeDelta = cab ? new Vector2(770f, 126f) : new Vector2(860f, 258f);
            celebrationRibbon.anchoredPosition = new Vector2(0f, cab ? 333f : 395f);
            var ribbonText = NewText("Label", celebrationRibbon, "Achievement Unlocked!", 52f, cab ? art.ink : art.gold, light: !cab);
            Stretch(ribbonText.rectTransform, cab ? new Vector4(90f, 18f, 90f, 24f) : new Vector4(170f, 40f, 170f, 128f));
            Fit(ribbonText, 38f, 52f, wrap: false);

            if (cab)
            {
                var panel = NewImage("TitlePanel", celebrationCenter, art.acTitlePanel, Color.white);
                panel.preserveAspect = true;
                panel.rectTransform.sizeDelta = new Vector2(952f, 163f);
                panel.rectTransform.anchoredPosition = new Vector2(0f, -225f);
            }

            celebrationTitle = NewText("Title", celebrationCenter, "", 64f, art.parchmentText, light: true);
            celebrationTitle.rectTransform.sizeDelta = cab ? new Vector2(860f, 90f) : new Vector2(1100f, 90f);
            celebrationTitle.rectTransform.anchoredPosition = new Vector2(0f, cab ? -192f : -110f);
            Fit(celebrationTitle, 44f, 64f, wrap: false);

            celebrationDesc = NewText("Description", celebrationCenter, "", 38f, new Color(0.93f, 0.86f, 0.70f), light: true);
            celebrationDesc.rectTransform.sizeDelta = cab ? new Vector2(860f, 60f) : new Vector2(1000f, 100f);
            celebrationDesc.rectTransform.anchoredPosition = new Vector2(0f, cab ? -262f : -190f);
            Fit(celebrationDesc, 30f, 38f, wrap: true);

            var button = NewImage("ContinueButton", celebrationCenter, art.plaque, Color.white);
            button.rectTransform.sizeDelta = new Vector2(365f, 107f);   // Fix_DD: the plate fills its rect (was 420 x 116 with the old art's clear margins)
            button.rectTransform.anchoredPosition = new Vector2(0f, cab ? -443f : -320f);
            button.raycastTarget = true;
            continueGroup = button.gameObject.AddComponent<CanvasGroup>();
            var btn = button.gameObject.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(OnContinue);
            button.gameObject.AddComponent<GlossaryPressScale>();
            var label = NewText("Label", button.rectTransform, "Continue", 44f, art.ink, light: false);
            Stretch(label.rectTransform, new Vector4(40f, 12f, 40f, 18f));
            Fit(label, 34f, 44f, wrap: false);
            Lampara.UI.ButtonPlate.Style(button, label, primary: true);

            celebration.gameObject.SetActive(false);
        }

        private void Play(AudioClip clip)
        {
            if (clip == null) return;
            if (audioSource == null) audioSource = NewAudio(gameObject);
            audioSource.PlayOneShot(clip, art != null ? art.volume : 0.8f);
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
            SceneManager.sceneLoaded -= OnSceneLoaded;
            if (instance == this) instance = null;
        }

        /// <summary>
        /// A banner still on screen when the scene changes (an unlock in the AR scene, then straight back to the
        /// quest) used to carry on over the new scene and its completion panel. Take it down and put the unlock back
        /// at the front of the queue; IsBlocked holds it until the new scene has settled, then it plays in full.
        /// One that was already fading out, or a celebration already dismissed, is simply closed.
        /// </summary>
        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode != LoadSceneMode.Single || state == State.Idle) return;
            bool nearlyDone = state == State.Toast ? time >= TOAST_IN + TOAST_HOLD : continuePressed;
            if (toast != null) toast.gameObject.SetActive(false);
            if (celebration != null) celebration.gameObject.SetActive(false);
            if (!nearlyDone && current != null) AchievementService.RequeueNotificationFirst(current);
            current = null;
            state = State.Idle;
            blocked = true;
            blockedCheck = 0f;
        }

#if UNITY_EDITOR
        /// <summary>Editor previews: pose the toast or the celebration at a moment of its animation.</summary>
        public static AchievementNotifier PreviewBuild(Transform parent)
        {
            var go = new GameObject("AchievementNotifierPreview", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var n = go.AddComponent<AchievementNotifier>();
            n.Build();
            return n;
        }

        public void PreviewPose(string id, float atTime)
        {
            var def = AchievementDatabase.Get(id);
            if (def == null) return;
            Begin(def);
            time = atTime;
            if (state == State.Toast) UpdateToast(); else UpdateCelebration(0f);
            if (audioSource != null) audioSource.Stop();
        }
#endif
    }
}
