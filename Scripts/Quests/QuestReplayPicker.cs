using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Lampara.Achievements;
using Lampara.Glossary;
using Lampara.Settings;
using static Lampara.Achievements.AchievementUI;

namespace Lampara.Quests
{
    /// <summary>
    /// "Replay I: The Mask of Simoun": opened from a completed card on the Quest Map. Lists the main quest's
    /// sub-quests as framed parchment rows (the Options row style) with a Play plaque each, and starts a
    /// QuestReplay from the one the player picks. Built from code with the shared art in
    /// Resources/Achievements/AchievementArt.
    /// </summary>
    public class QuestReplayPicker : MonoBehaviour
    {
        private static QuestReplayPicker current;
        public static bool IsOpen => current != null && current.gameObject.activeSelf;

        /// <summary>Closes the replay picker if it is open (Android back button). True if it did something.</summary>
        public static bool CloseCurrent()
        {
            if (!IsOpen) return false;
            current.Close();
            return true;
        }

        /// <param name="questTitle">Display title, e.g. "I: The Mask of Simoun".</param>
        public static bool Show(int mainQuest, string questTitle, string sceneName)
        {
            if (AchievementArt.Instance == null || QuestCatalog.SubQuestNames(mainQuest).Count == 0) return false;
            if (current == null) Create();
            current.Open(mainQuest, questTitle, sceneName);
            return true;
        }

        private static void Create()
        {
            var go = new GameObject("QuestReplayPicker", typeof(RectTransform));
            go.layer = 5;
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 870;   // above the Quest Map and Options, below achievement notifications
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 1f;
            go.AddComponent<GraphicRaycaster>();
            current = go.AddComponent<QuestReplayPicker>();
            go.SetActive(false);
        }

        // ── layout (design units, window top-left origin) ──
        private const float WIN_W = 1120f;
        private const float ROW_W = 1000f, ROW_H = 118f, ROW_STEP = 132f;
        private const float ROWS_Y = 282f;
        private const float BUTTON_W = 230f, BUTTON_H = 84f;   // Fix_ED: was 74
        private const float ScreenMargin = 16f;

        private AchievementArt art;
        private CanvasGroup rootGroup;
        private Image dim;
        private RectTransform fit, window;
        private readonly List<RectTransform> rows = new List<RectTransform>();
        private float time = -1f;
        private bool closing, starting;
        private int mainQuest;
        private string sceneName;
        private AudioSource audioSource;
        private AudioClip tick;

        // ─────────────────────────────────────────────────────────── open / close

        private void Open(int quest, string questTitle, string scene)
        {
            mainQuest = quest;
            sceneName = scene;
            starting = false;
            Build(questTitle);
            gameObject.SetActive(true);
            closing = false;
            time = 0f;
            rootGroup.interactable = true;
            Apply(0f);
            Play(0.6f);
        }

        public void Close()
        {
            if (time < 0f || closing || starting) return;
            closing = true;
            time = 0f;
            rootGroup.interactable = false;
        }

        private void Update()
        {
            if (time < 0f) return;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 1f / 15f);
            time += dt;
            FitToScreen();
            if (closing)
            {
                float p = Mathf.Clamp01(time / 0.14f);
                rootGroup.alpha = 1f - p;
                window.localScale = Vector3.one * Mathf.Lerp(1f, 0.95f, p);
                if (p >= 1f) { time = -1f; gameObject.SetActive(false); }
                return;
            }
            Apply(time);
        }

        private void Apply(float t)
        {
            float p = Mathf.Clamp01(t / 0.22f);
            rootGroup.alpha = 1f;
            dim.color = new Color(0f, 0f, 0f, 0.8f * Mathf.Clamp01(p * 2f));
            window.GetComponent<CanvasGroup>().alpha = Mathf.Clamp01(p * 2f);
            window.localScale = Vector3.one * Mathf.LerpUnclamped(0.88f, 1f, EaseOutBack(p));
            for (int i = 0; i < rows.Count; i++)
            {
                float q = Mathf.Clamp01((t - 0.12f - i * 0.06f) / 0.22f);
                rows[i].GetComponent<CanvasGroup>().alpha = q;
                rows[i].GetChild(0).localPosition = new Vector3(0f, -16f * (1f - EaseOut(q)), 0f);
            }
        }

        private void FitToScreen()
        {
            var area = ((RectTransform)transform).rect.size;
            if (area.x <= 1f || area.y <= 1f) return;
            var size = window.sizeDelta + new Vector2(40f, 40f);
            float scale = Mathf.Min(1f, (area.x - ScreenMargin * 2f) / size.x, (area.y - ScreenMargin * 2f) / size.y);
            fit.localScale = new Vector3(scale, scale, 1f);
        }

        // ─────────────────────────────────────────────────────────── building

        private void Build(string questTitle)
        {
            art = AchievementArt.Instance;
            var root = (RectTransform)transform;
            if (rootGroup == null)
            {
                rootGroup = gameObject.AddComponent<CanvasGroup>();
                dim = NewImage("Dim", root, null, new Color(0f, 0f, 0f, 0.8f));
                Stretch(dim.rectTransform);
                dim.raycastTarget = true;
                var dimButton = dim.gameObject.AddComponent<Button>();
                dimButton.transition = Selectable.Transition.None;
                dimButton.onClick.AddListener(Close);
                fit = NewRect("Fit", root);
            }

            // the window is rebuilt for each main quest (the number of sub-quests differs)
            if (window != null) Destroy(window.gameObject);
            rows.Clear();

            var names = QuestCatalog.SubQuestNames(mainQuest);
            float height = ROWS_Y + names.Count * ROW_STEP + 50f;

            var windowImg = NewImage("Window", fit, null, new Color(0f, 0f, 0f, 0f));
            windowImg.raycastTarget = true;   // taps on the window must not reach the dim behind it
            window = windowImg.rectTransform;
            window.sizeDelta = new Vector2(WIN_W, height);
            window.gameObject.AddComponent<CanvasGroup>();
            Lampara.UI.UiCard.Back(window);   // Fix_DQ: the universal card

            var title = NewText("Title", window, "Replay " + questTitle, 56f, Lampara.UI.UiCard.TitleInk, light: Lampara.UI.UiCard.LightText);
            TopLeft(title.rectTransform, 140f, 58f, WIN_W - 280f, 80f);   // clear of the X in the corner
            Fit(title, 40f, 56f, wrap: false);
            var rule = NewImage("Rule", window, null, art.goldRule);
            TopLeft(rule.rectTransform, WIN_W * 0.5f - 300f, 146f, 600f, 3f);
            var body = NewText("Body", window, "Choose where to start. Your progress, choices and achievements stay as they are.", 36f, Lampara.UI.UiCard.Ink, light: Lampara.UI.UiCard.LightText);
            TopLeft(body.rectTransform, 110f, 164f, WIN_W - 220f, 96f);
            Fit(body, 30f, 36f, wrap: true);

            for (int i = 0; i < names.Count; i++)
            {
                int subQuest = i + 1;
                rows.Add(NewSubQuestRow(QuestLabels.SubQuest(mainQuest, subQuest, names[i]), ROWS_Y + i * ROW_STEP, () => StartReplay(subQuest)));
            }

            // closes with the round gold X, like every other panel (Fix_AT)
            Lampara.UI.LamparaUI.CloseX(window, Close, 100f, -30f);

            FitToScreen();
        }

        private RectTransform NewSubQuestRow(string label, float y, System.Action onPlay)
        {
            var row = NewRect("Row_" + label, window);
            TopLeft(row, (WIN_W - ROW_W) * 0.5f, y, ROW_W, ROW_H);
            row.gameObject.AddComponent<CanvasGroup>();
            var body = NewRect("Body", row);
            Stretch(body);

            var fill = Lampara.UI.UiCard.Dark ? NewSliced("Panel", body, art.uiCard, Color.white, 5f)   // Fix_DQ: a dark row inside the dark card
                                 : NewSliced("Parchment", body, art.cardFill, Color.white, 1.2f);
            Stretch(fill.rectTransform, Lampara.UI.UiCard.Dark ? Vector4.zero : new Vector4(8f, 8f, 8f, 8f));
            fill.raycastTarget = true;
            var rowButton = fill.gameObject.AddComponent<Button>();   // the whole row plays too
            rowButton.transition = Selectable.Transition.None;
            rowButton.onClick.AddListener(() => onPlay());
            fill.gameObject.AddComponent<GlossaryPressScale>().target = body;
            var frame = NewSliced("Frame", body, art.cardFrame, Color.white, 4.4f);
            Stretch(frame.rectTransform);
            frame.enabled = !Lampara.UI.UiCard.Dark;

            var text = NewText("Label", body, label, 40f, Lampara.UI.UiCard.Ink, light: Lampara.UI.UiCard.LightText);
            text.rectTransform.anchorMin = new Vector2(0f, 0f);
            text.rectTransform.anchorMax = new Vector2(1f, 1f);
            text.rectTransform.offsetMin = new Vector2(64f, 8f);
            text.rectTransform.offsetMax = new Vector2(-(BUTTON_W + 70f), -8f);
            text.alignment = TextAlignmentOptions.MidlineLeft;
            Fit(text, 30f, 40f, wrap: false);

            var play = NewPlaqueButton(body, "Play", BUTTON_W, BUTTON_H, onPlay);
            play.anchorMin = play.anchorMax = new Vector2(1f, 0.5f);
            play.anchoredPosition = new Vector2(-(BUTTON_W * 0.5f + 42f), 0f);
            return row;
        }

        /// <summary>A Quest Map plaque button (same as the Options screen's).</summary>
        private RectTransform NewPlaqueButton(Transform parent, string text, float w, float h, System.Action onClick)
        {
            var root = NewRect("Button_" + text, parent);
            root.sizeDelta = new Vector2(w, h);
            var plaque = NewImage("Plaque", root, art.plaque, Color.white);
            Stretch(plaque.rectTransform);   // the button plate fills the button (Fix_DD; the old plaque art had clear margins)
            plaque.raycastTarget = true;
            Lampara.UI.HitAreaMin.On(plaque, 0f, 105f, 12f, left: false, right: false);   // Fix_ED: a 40 dp tap area
            var btn = plaque.gameObject.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() => onClick());
            plaque.gameObject.AddComponent<GlossaryPressScale>().target = root;
            var label = NewText("Label", root, text, 36f, art.ink, light: false);
            Stretch(label.rectTransform, new Vector4(36f, 2f, 36f, 8f));
            Fit(label, 26f, 36f, wrap: false);
            Lampara.UI.ButtonPlate.Style(plaque, label, primary: false);
            return root;
        }

        // ─────────────────────────────────────────────────────────── start

        private void StartReplay(int subQuest)
        {
            if (starting || closing || string.IsNullOrEmpty(sceneName)) return;
            if (!Application.CanStreamedLevelBeLoaded(sceneName))
            {
                Debug.LogError($"[QuestReplayPicker] Scene '{sceneName}' for MQ{mainQuest} is not in the build. Check the Quest Map node's scene name.");
                return;
            }
            starting = true;
            rootGroup.interactable = false;
            Play(0.8f);
            // Fix_HC: hide the picker (and its dim) at once; the loading screen follows on its own
            time = -1f;
            rootGroup.alpha = 0f;
            rootGroup.blocksRaycasts = false;

            QuestReplay.Begin(mainQuest, subQuest, sceneName);
            // start the chosen sub-quest from its beginning; the real resume state is left alone
            PlayerPrefs.SetInt("IS_RESUMING", 0);
            PlayerPrefs.DeleteKey("IS_REPLAYING");
            PlayerPrefs.DeleteKey("AR_CODEX_COMPLETED");
            PlayerPrefs.Save();

            var loader = FindAnyObjectByType<LevelLoader>();
            if (loader != null) loader.LoadLevel(sceneName);
            else SceneManager.LoadScene(sceneName);
        }

        // ─────────────────────────────────────────────────────────── misc

        private void Play(float volumeScale)
        {
            if (tick == null) tick = GlossarySfx.Rustle(0.16f);
            if (audioSource == null)
            {
                audioSource = NewAudio(gameObject);
                GameAudio.Route(audioSource, AudioCategory.Sfx);
            }
            audioSource.PlayOneShot(tick, (art != null ? art.volume : 0.8f) * volumeScale);
        }

        private void OnDestroy()
        {
            if (current == this) current = null;
        }

#if UNITY_EDITOR
        /// <summary>Editor previews: build and show fully open without animation.</summary>
        public static QuestReplayPicker PreviewOpen(int quest, string questTitle)
        {
            if (current == null) Create();
            current.mainQuest = quest;
            current.sceneName = null;
            current.closing = current.starting = false;
            current.Build(questTitle);
            current.gameObject.SetActive(true);
            current.rootGroup.interactable = true;
            current.time = 5f;
            current.Apply(5f);
            return current;
        }
#endif
    }
}
