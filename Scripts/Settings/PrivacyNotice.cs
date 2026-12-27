using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Lampara.Achievements;
using Lampara.Glossary;
using static Lampara.Achievements.AchievementUI;

namespace Lampara.Settings
{
    /// <summary>
    /// The privacy notice on the game's parchment window. The first time the game runs on a phone it shows a short
    /// summary on the Auth Page (or the Main Menu, when Remember Me skipped the Auth Page) with "Read the Full
    /// Policy" and "I Understand"; Options > Archives > Privacy Policy opens the full text any time. The text is
    /// Resources/Settings/privacy.txt. Raise <see cref="Version"/> when the policy changes and everyone sees it again.
    /// Purely a notice: it never touches logging in or registering.
    /// </summary>
    public class PrivacyNotice : MonoBehaviour
    {
        public const int Version = 1;
        private static string AcceptedKey => "Lampara_PrivacyAccepted_v" + Version;

        public static bool Accepted => PlayerPrefs.GetInt(AcceptedKey, 0) == 1;
        public static bool IsOpen => current != null && current.gameObject.activeSelf;

        private static PrivacyNotice current;

        private AchievementArt art;
        private CanvasGroup group;
        private RectTransform window, summaryView, fullView;
        private TextMeshProUGUI title, kicker;
        private ScrollRect scroll;
        private GameObject readButton, closeButton, acceptButton;
        private bool firstRun, closing;
        private float time = -1f;
        private AudioSource audioSource;

        /// <summary>The whole policy, from Options.</summary>
        public static void OpenFull()
        {
            if (AchievementArt.Instance == null) return;
            if (current == null) Create();
            current.Open(firstRunMode: false);
        }

        // first launch: shown once per phone (per policy version), not over a door transition
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Hook()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (OfflineMode.NoServer || Accepted || AchievementArt.Instance == null) return;
            if (scene.name != "Auth Page") return;
            if (current == null) Create();
            current.QueueFirstRun();
        }

        private static void Create()
        {
            var go = new GameObject("PrivacyNotice", typeof(RectTransform));
            go.layer = 5;
            DontDestroyOnLoad(go);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 880;   // over the Options panel (860), under the connection card (9999)
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 1f;
            go.AddComponent<GraphicRaycaster>();
            current = go.AddComponent<PrivacyNotice>();
            current.Build();
        }

        // ── building ──

        private const float W = 1340f, H = 900f;

        private void Build()
        {
            art = AchievementArt.Instance;
            group = gameObject.AddComponent<CanvasGroup>();
            audioSource = NewAudio(gameObject);

            var dim = NewImage("Dim", transform, null, new Color(0.05f, 0.03f, 0.02f, 0.82f));
            Stretch(dim.rectTransform);
            dim.raycastTarget = true;

            var windowImage = NewImage("Window", transform, null, new Color(0f, 0f, 0f, 0f));
            window = windowImage.rectTransform;
            window.sizeDelta = new Vector2(W, H);
            windowImage.raycastTarget = true;
            Lampara.UI.UiCard.Back(window);   // Fix_DQ: the universal card

            kicker = NewText("Kicker", window, "", 28f, Lampara.UI.UiCard.SoftInk, light: Lampara.UI.UiCard.LightText);
            TopLeft(kicker.rectTransform, 80f, 54f, W - 160f, 40f);
            kicker.characterSpacing = 4f;
            Fit(kicker, 22f, 28f, wrap: false);

            title = NewText("Title", window, "", 60f, Lampara.UI.UiCard.TitleInk, light: Lampara.UI.UiCard.LightText);
            TopLeft(title.rectTransform, 80f, 92f, W - 160f, 82f);
            Fit(title, 40f, 60f, wrap: false);

            var rule = NewImage("Rule", window, null, art.goldRule);
            TopLeft(rule.rectTransform, W / 2f - 300f, 182f, 600f, 3f);

            // summary (first launch)
            summaryView = NewRect("Summary", window);
            TopLeft(summaryView, 110f, 206f, W - 220f, 520f);
            var summary = NewText("Text", summaryView, SummaryText(), 36f, Lampara.UI.UiCard.Ink, light: Lampara.UI.UiCard.LightText);
            Stretch(summary.rectTransform);
            summary.alignment = TextAlignmentOptions.TopLeft;
            summary.textWrappingMode = TextWrappingModes.Normal;
            summary.lineSpacing = 10f;
            summary.paragraphSpacing = 14f;
            Fit(summary, 26f, 36f, wrap: true);

            // the full policy, scrolling
            fullView = NewRect("Full", window);
            TopLeft(fullView, 90f, 200f, W - 180f, 540f);
            scroll = fullView.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Elastic;
            scroll.scrollSensitivity = 40f;
            var viewport = NewRect("Viewport", fullView);
            Stretch(viewport);
            viewport.gameObject.AddComponent<RectMask2D>().softness = new Vector2Int(0, 24);
            var hit = viewport.gameObject.AddComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0f);
            scroll.viewport = viewport;
            var content = NewRect("Content", viewport);
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.sizeDelta = Vector2.zero;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var vlg = content.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.childControlWidth = vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            vlg.padding = new RectOffset(20, 20, 6, 24);
            scroll.content = content;
            var body = NewText("Text", content, PolicyText(), 32f, Lampara.UI.UiCard.Ink, light: Lampara.UI.UiCard.LightText);
            body.alignment = TextAlignmentOptions.TopLeft;
            body.textWrappingMode = TextWrappingModes.Normal;
            body.lineSpacing = 6f;

            // buttons along the bottom
            readButton = Plaque("Button_Read", "Read the Full Policy", W / 2f - 390f, 380f, ShowFull);
            acceptButton = Plaque("Button_Accept", "I Understand", W / 2f + 10f, 380f, Accept);
            // the full policy from Options closes with the round gold X, like every other panel (Fix_AT)
            closeButton = Lampara.UI.LamparaUI.CloseX(window, Close, 104f, -34f).gameObject;

            gameObject.SetActive(false);
        }

        private GameObject Plaque(string name, string text, float x, float w, UnityEngine.Events.UnityAction onClick)
        {
            var button = NewRect(name, window);
            TopLeft(button, x, H - 128f, w, 82f);
            var plaque = NewImage("Plaque", button, art.plaque, Color.white);
            Stretch(plaque.rectTransform);   // the button plate fills the button (Fix_DD; the old plaque art had clear margins)
            plaque.raycastTarget = true;
            var btn = plaque.gameObject.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(onClick);
            plaque.gameObject.AddComponent<GlossaryPressScale>().target = button;
            var label = NewText("Label", button, text, 36f, art.ink, light: false);
            Stretch(label.rectTransform, new Vector4(36f, 2f, 36f, 8f));
            Fit(label, 24f, 36f, wrap: false);
            Lampara.UI.ButtonPlate.Style(plaque, label, primary: name == "Button_Accept");
            return button.gameObject;
        }

        private static string SummaryText()
        {
            return "Here is what LAMPARA keeps about you, and why:\n" +
                   "<indent=4%>•</indent><indent=8%>Your name, username, email address and birthdate, so you have an account. Your password is stored only in scrambled form.</indent>\n" +
                   "<indent=4%>•</indent><indent=8%>Your progress, points and achievements, for your saves and the leaderboard, where other players see your name and points.</indent>\n" +
                   "<indent=4%>•</indent><indent=8%>The camera is used only for AR, on your phone. Nothing it sees is recorded or sent.</indent>\n" +
                   "<indent=4%>•</indent><indent=8%>No ads, no tracking, and your information is never sold or shared.</indent>";
        }

        /// <summary>privacy.txt with the same styling as the credits: title large, headings in the red ink.</summary>
        private static string PolicyText()
        {
            var asset = Resources.Load<TextAsset>("Settings/privacy");
            if (asset == null) return "The privacy policy could not be loaded.";
            var sb = new StringBuilder();
            bool first = true;
            foreach (var raw in asset.text.Replace("\r", "").Split('\n'))
            {
                string line = raw.Trim();
                if (line.StartsWith("#")) continue;
                if (line.Length == 0) { sb.Append('\n'); continue; }
                bool heading = line.ToUpperInvariant() == line && line.IndexOfAny("ABCDEFGHIJKLMNOPQRSTUVWXYZ".ToCharArray()) >= 0;
                if (first) { first = false; continue; }   // the window's own title already says it
                if (heading) sb.Append("<size=36><color=#5C1F10>").Append(Lampara.UI.LamparaUI.Title(line)).Append("</color></size>\n");
                else sb.Append(line).Append('\n');
            }
            return sb.ToString().Trim('\n');
        }

        // ── showing ──

        private bool waitingForFirstRun;
        private float firstRunDelay;

        private void QueueFirstRun()
        {
            waitingForFirstRun = true;
            firstRunDelay = 0.9f;   // let the scene settle and a Remember Me door start, if there is one
            gameObject.SetActive(true);
            group.alpha = 0f;
            group.blocksRaycasts = group.interactable = false;
            time = -1f;
        }

        private static bool DoorPlaying => FindFirstObjectByType<Lampara.Quests.BriefingDoorTransition>() != null;

        private void Open(bool firstRunMode)
        {
            waitingForFirstRun = false;
            firstRun = firstRunMode;
            closing = false;
            kicker.text = firstRunMode ? "Before You Begin" : "Lampara";
            title.text = firstRunMode ? "Your Privacy" : "Privacy Policy";
            summaryView.gameObject.SetActive(firstRunMode);
            fullView.gameObject.SetActive(!firstRunMode);
            readButton.SetActive(firstRunMode);
            acceptButton.SetActive(firstRunMode);
            closeButton.SetActive(!firstRunMode);
            // without the bottom buttons the policy runs further down the page
            TopLeft(fullView, 90f, 200f, W - 180f, firstRunMode ? 540f : H - 270f);
            scroll.verticalNormalizedPosition = 1f;
            gameObject.SetActive(true);
            group.blocksRaycasts = group.interactable = true;
            time = 0f;
            Apply(0f);
            var rustle = GlossarySfx.Rustle(0.3f);
            if (rustle != null) audioSource.PlayOneShot(rustle, 0.7f);
        }

        /// <summary>From the first-launch summary: the whole text, then "I Understand" to go on.</summary>
        private void ShowFull()
        {
            if (time < 0.25f) return;
            summaryView.gameObject.SetActive(false);
            fullView.gameObject.SetActive(true);
            readButton.SetActive(false);
            var acceptRect = (RectTransform)acceptButton.transform;
            TopLeft(acceptRect, W / 2f - 190f, H - 128f, 380f, 82f);
            title.text = "Privacy Policy";
            scroll.verticalNormalizedPosition = 1f;
            Lampara.FX.UIJuice.FadeIn(fullView.gameObject, 0.2f);
        }

        private void Accept()
        {
            if (closing || time < 0.25f) return;
            PlayerPrefs.SetInt(AcceptedKey, 1);
            PlayerPrefs.Save();
            Close();
        }

        private void Close()
        {
            if (closing || time < 0.25f) return;
            closing = true;
            time = 0f;
            Haptics.Pulse(Haptics.Pattern.Light);
        }

        private void Update()
        {
            if (waitingForFirstRun)
            {
                if (Accepted) { waitingForFirstRun = false; gameObject.SetActive(false); return; }
                if (DoorPlaying) { firstRunDelay = 0.9f; return; }   // not over a door: wait, or go with it to the next scene
                firstRunDelay -= Time.unscaledDeltaTime;
                if (firstRunDelay <= 0f) Open(firstRunMode: true);
                return;
            }
            if (time < 0f) return;
            // a Remember Me door started under the first-launch notice: step aside, it comes back in the Main Menu
            if (firstRun && !closing && DoorPlaying) { time = -1f; gameObject.SetActive(false); return; }

            time += Mathf.Min(Time.unscaledDeltaTime, 1f / 30f);
            if (!closing) { Apply(Mathf.Clamp01(time / 0.32f)); return; }
            float p = Mathf.Clamp01(time / 0.18f);
            group.alpha = 1f - p;
            float s = Mathf.Lerp(1f, 0.96f, p);
            window.localScale = new Vector3(s, s, 1f);
            if (p >= 1f)
            {
                time = -1f;
                gameObject.SetActive(false);
                // restore the summary layout for next time
                TopLeft((RectTransform)acceptButton.transform, W / 2f + 10f, H - 128f, 380f, 82f);
            }
        }

        private void Apply(float p)
        {
            group.alpha = Mathf.Clamp01(p * 2f);
            float s = Mathf.LerpUnclamped(0.88f, 1f, EaseOutBack(p));
            window.localScale = new Vector3(s, s, 1f);
        }

        private void OnDestroy()
        {
            if (current == this) current = null;
        }
    }
}
