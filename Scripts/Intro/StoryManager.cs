using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.Video;
using Lampara.Achievements;
using Lampara.Glossary;
using Lampara.Settings;
using static Lampara.Achievements.AchievementUI;

/// <summary>
/// The Story Introduction scene, played once after a new player's first login (the welcome door already
/// greeted them by name):
///   language card (English / Español) → prologue video with that language's narration, the background
///   music and English subtitles (timed to the chosen narration) → Tutorial (or the Lobby if the Tutorial is somehow done already).
///
/// The video file carries no sound; the narration and music are separate clips kept in time with it
/// (the narration is the clock, the video is nudged back if it drifts). Subtitles come from the .srt text
/// files in Game Assets/Prologue. The Skip button appears <see cref="skipAfter"/> seconds into the prologue.
/// Narration follows the Voice slider in Options, music the Music slider.
/// </summary>
public class StoryManager : MonoBehaviour
{
    [Header("Prologue")]
    [Tooltip("The prologue video (no sound needed: narration and music are the clips below).")]
    public VideoClip prologueVideoClip;
    public AudioClip englishNarration;
    public AudioClip spanishNarration;
    public AudioClip backgroundMusic;
    [Tooltip("SRT subtitles saved as .txt.")]
    public TextAsset englishSubtitles;
    public TextAsset spanishSubtitles;
    [Tooltip("English subtitles timed to the Spanish narration. The prologue always shows English subtitles; the Spanish file is only used if this is empty.")]
    public TextAsset englishSubtitlesSpanishVoice;

    [Header("Display")]
    [Tooltip("Full-screen RawImage the video is drawn on (kept at the video's shape, black bars around).")]
    public RawImage videoRawImage;
    [Tooltip("Parent of the RawImage: shown when the video starts. Its Image should be black.")]
    public GameObject videoPanel;

    [Header("Mix")]
    [Range(0f, 1f)] public float narrationVolume = 1f;
    [Tooltip("Music level under the narration.")]
    [Range(0f, 1f)] public float musicVolume = 0.45f;
    public float musicFadeIn = 2f;
    [Tooltip("The music fades out over this many seconds before the prologue ends.")]
    public float musicFadeOut = 3f;

    [Header("Timing")]
    [Tooltip("Seconds into the prologue before the Skip button appears.")]
    public float skipAfter = 30f;
    [Tooltip("Fade to and from black around the prologue (seconds).")]
    public float fadeDuration = 1f;

    [Header("Navigation")]
    [Tooltip("Scene after the prologue. Becomes LobbyScene if the Tutorial is already done.")]
    public string nextSceneName = "Tutorial";
    public LevelLoader levelLoader;

    // runtime
    private AchievementArt art;
    private RectTransform safeArea;
    private CanvasGroup blackout;
    private RectTransform subtitleRoot;
    private TextMeshProUGUI subtitleText;
    private Image subtitleBack;
    private CanvasGroup subtitleGroup;
    private GameObject skipRoot;
    private CanvasGroup skipGroup;

    private VideoPlayer videoPlayer;
    private RenderTexture videoTexture;
    private AudioSource narration, music;
    private List<PrologueSubtitles.Cue> cues = new List<PrologueSubtitles.Cue>();
    private int shownCue = -2;

    /// <summary>Set by <see cref="Replay"/>: the scene to return to after a replay (null on a first login).</summary>
    private static string replayReturnScene;

    /// <summary>
    /// Options > Archives > Watch the Prologue: plays the prologue again (language card included) and comes back
    /// to <paramref name="returnScene"/>. Skip shows straight away on a replay.
    /// </summary>
    public static void Replay(string returnScene)
    {
        replayReturnScene = string.IsNullOrEmpty(returnScene) ? "LobbyScene" : returnScene;
        var loader = FindAnyObjectByType<LevelLoader>();
        if (loader != null) loader.LoadLevel("Story Introduction");
        else SceneManager.LoadScene("Story Introduction");
    }

    private float clock;           // seconds into the prologue
    private float length;          // the longer of the video and the narration
    private bool playing, skipShown, skipRequested, isTransitioning;
    private float nextVideoFix;

    void Start()
    {
        // Auth guard. Editor only: Direct Scene Play keeps the scene running as an offline test admin.
        if (!AuthManager.IsAuthenticated() && !Lampara.Auth.GuestMode.Active && !EditorTestSession.TryStartDirectPlay("StoryManager"))
        {
            Debug.LogWarning("[StoryManager] No player logged in! Returning to Login.");
            LoadSceneWithLoader("Auth Page");
            return;
        }

        if (GameManager.Instance != null && GameManager.Instance.currentData != null && GameManager.Instance.currentData.hasCompletedTutorial)
            nextSceneName = "LobbyScene";

        if (replayReturnScene != null)
        {
            nextSceneName = replayReturnScene;
            replayReturnScene = null;
            skipAfter = 0f;   // they have seen it before
        }

        // the old Transition component would load the next scene on its own timer
        var transition = FindAnyObjectByType<Transition>();
        if (transition != null)
        {
            transition.StopAllCoroutines();
            transition.enabled = false;
        }

        if (videoPanel != null) videoPanel.SetActive(false);
        art = AchievementArt.Instance;
        BuildOverlay();

        if (art != null)
            PrologueLanguagePicker.Show(safeArea, language => StartCoroutine(PlayPrologue(language)));
        else
            StartCoroutine(PlayPrologue(GameSettings.VoiceLanguage));
    }

    // ── the prologue ──

    /// <summary>Fix_HB: the Filipino prologue narration and its subtitles (English text on the Filipino timing, like the Spanish voice).</summary>
    public const string FilipinoNarrationPath = "Audio/Voice/FIL/Prologue/VO_Prologue_FIL";
    public const string FilipinoSubtitlesPath = "Audio/Voice/FIL/Prologue/Subtitles_EN_FilipinoVO";

    private IEnumerator PlayPrologue(int language)
    {
        bool english = language == GameSettings.VoiceEnglish;
        var voiceClip = english ? englishNarration : spanishNarration;
        // subtitles are English; with the Spanish voice they follow its timing
        var srt = english ? englishSubtitles : (englishSubtitlesSpanishVoice != null ? englishSubtitlesSpanishVoice : spanishSubtitles);
        if (language == GameSettings.VoiceFilipino)
        {
            // Fix_HB: the Filipino narration and its English subtitles (on the Filipino timing) live in Resources (no scene change);
            // missing files = the English narration
            var filVoice = Resources.Load<AudioClip>(FilipinoNarrationPath);
            var filSubs = Resources.Load<TextAsset>(FilipinoSubtitlesPath);
            if (filVoice != null) { voiceClip = filVoice; srt = filSubs != null ? filSubs : srt; }
            else { voiceClip = englishNarration; srt = englishSubtitles; }
        }
        cues = PrologueSubtitles.Parse(srt != null ? srt.text : null);

        // to black, then get everything ready behind it
        yield return Fade(blackout, 0f, 1f, fadeDuration * 0.6f);

        narration = NewSource("Narration", AudioCategory.Voice, voiceClip, narrationVolume);
        music = NewSource("Music", AudioCategory.Music, backgroundMusic, 0f);
        if (voiceClip != null) voiceClip.LoadAudioData();
        if (backgroundMusic != null) backgroundMusic.LoadAudioData();

        bool videoReady = false;
        if (prologueVideoClip != null && videoRawImage != null)
        {
            videoTexture = new RenderTexture((int)prologueVideoClip.width, (int)prologueVideoClip.height, 0) { name = "PrologueVideo" };
            videoTexture.Create();
            videoPlayer = gameObject.AddComponent<VideoPlayer>();
            videoPlayer.playOnAwake = false;
            videoPlayer.isLooping = false;
            videoPlayer.clip = prologueVideoClip;
            videoPlayer.renderMode = VideoRenderMode.RenderTexture;
            videoPlayer.targetTexture = videoTexture;
            videoPlayer.audioOutputMode = VideoAudioOutputMode.None;   // the narration and music are separate
            videoPlayer.skipOnDrop = true;
            videoPlayer.waitForFirstFrame = true;
            bool failed = false;
            videoPlayer.errorReceived += (vp, msg) => { failed = true; Debug.LogWarning("[StoryManager] Video error: " + msg); };
            videoPlayer.Prepare();

            float wait = 0f;
            while (!videoPlayer.isPrepared && !failed && wait < 10f) { wait += Time.unscaledDeltaTime; yield return null; }
            videoReady = videoPlayer.isPrepared && !failed;
            if (!videoReady) Debug.LogWarning("[StoryManager] Prologue video did not load; playing the narration over black.");
        }

        float audioWait = 0f;
        while (audioWait < 6f && (Loading(voiceClip) || Loading(backgroundMusic))) { audioWait += Time.unscaledDeltaTime; yield return null; }

        if (skipRequested) { Finish(); yield break; }

        // start together: the video first (its first frame is ready), the sound as soon as it moves
        if (videoReady)
        {
            videoRawImage.texture = videoTexture;
            var fitter = videoRawImage.GetComponent<AspectRatioFitter>();
            if (fitter == null) fitter = videoRawImage.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fitter.aspectRatio = (float)prologueVideoClip.width / prologueVideoClip.height;
            if (videoPanel != null) videoPanel.SetActive(true);
            else videoRawImage.gameObject.SetActive(true);
            videoPlayer.Play();
            float wait = 0f;
            while (!videoPlayer.isPlaying && wait < 2f) { wait += Time.unscaledDeltaTime; yield return null; }
        }

        length = Mathf.Max(videoReady ? (float)prologueVideoClip.length : 0f, voiceClip != null ? voiceClip.length : 0f);
        if (length <= 0f) { Finish(); yield break; }
        if (narration.clip != null) narration.Play();
        if (music.clip != null) music.Play();
        clock = 0f;
        playing = true;

        StartCoroutine(Fade(blackout, 1f, 0f, fadeDuration));
        while (playing && !skipRequested && clock < length) yield return null;

        // the end: music out, to black, next scene
        playing = false;
        float fromVolume = music != null ? music.volume : 0f, fromVoice = narration != null ? narration.volume : 0f;
        float t = 0f, d = skipRequested ? 0.6f : fadeDuration;
        HideSkip();
        while (t < d)
        {
            t += Time.unscaledDeltaTime;
            float p = Mathf.Clamp01(t / d);
            blackout.alpha = Mathf.Max(blackout.alpha, p);
            if (music != null) music.volume = fromVolume * (1f - p);
            if (skipRequested && narration != null) narration.volume = fromVoice * (1f - p);
            if (subtitleGroup != null) subtitleGroup.alpha = Mathf.Min(subtitleGroup.alpha, 1f - p);
            yield return null;
        }
        Finish();
    }

    private static bool Loading(AudioClip clip) => clip != null && clip.loadState == AudioDataLoadState.Loading;

    private AudioSource NewSource(string name, AudioCategory category, AudioClip clip, float volume)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var source = go.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = false;
        source.spatialBlend = 0f;
        source.clip = clip;
        source.volume = volume;
        GameAudio.Route(source, category);
        return source;
    }

    void Update()
    {
        if (!playing) return;

        // the narration is the clock; without it (or after it ends) real time carries on
        clock += Mathf.Min(Time.unscaledDeltaTime, 0.1f);
        if (narration != null && narration.isPlaying && Mathf.Abs(narration.time - clock) > 0.08f) clock = narration.time;

        // nudge the video back if the phone let it drift
        if (videoPlayer != null && videoPlayer.isPlaying && clock < prologueVideoClip.length - 1f && Time.unscaledTime > nextVideoFix
            && Mathf.Abs((float)videoPlayer.time - clock) > 0.3f && videoPlayer.canSetTime)
        {
            videoPlayer.time = clock;
            nextVideoFix = Time.unscaledTime + 2f;
        }

        // music: in at the start, out before the end
        if (music != null && music.clip != null)
        {
            float fadeIn = musicFadeIn > 0f ? Mathf.Clamp01(clock / musicFadeIn) : 1f;
            float fadeOut = musicFadeOut > 0f ? Mathf.Clamp01((length - clock) / musicFadeOut) : 1f;
            music.volume = musicVolume * Mathf.Min(fadeIn, fadeOut);
        }

        UpdateSubtitle();

        if (!skipShown && clock >= skipAfter) ShowSkip();
    }

    void OnApplicationPause(bool paused)
    {
        if (!playing) return;
        if (paused)
        {
            if (videoPlayer != null) videoPlayer.Pause();
            if (narration != null) narration.Pause();
            if (music != null) music.Pause();
        }
        else
        {
            if (videoPlayer != null && clock < prologueVideoClip.length) videoPlayer.Play();
            if (narration != null) narration.UnPause();
            if (music != null) music.UnPause();
        }
    }

    // ── overlay: subtitles, Skip, the black fade ──

    private void BuildOverlay()
    {
        var go = new GameObject("PrologueOverlay", typeof(RectTransform));
        go.layer = 5;
        go.transform.SetParent(transform, false);
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 20;   // over the scene canvas, under the loading screen (999)
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 1f;
        go.AddComponent<GraphicRaycaster>();

        var black = NewImageSafe("Blackout", go.transform, Color.black);
        Stretch(black.rectTransform);
        blackout = black.gameObject.AddComponent<CanvasGroup>();
        blackout.alpha = 0f;
        blackout.blocksRaycasts = false;

        safeArea = NewRect("SafeArea", go.transform);
        Stretch(safeArea);
        FitSafeArea();

        if (art == null) return;

        // subtitles: cream text on a soft dark band, low on the screen
        subtitleRoot = NewRect("Subtitles", safeArea);
        subtitleRoot.anchorMin = new Vector2(0.5f, 0f);
        subtitleRoot.anchorMax = new Vector2(0.5f, 0f);
        subtitleRoot.pivot = new Vector2(0.5f, 0f);
        subtitleRoot.anchoredPosition = new Vector2(0f, 76f);   // clear of the frame's bottom ornament
        subtitleRoot.sizeDelta = new Vector2(1500f, 120f);
        subtitleGroup = subtitleRoot.gameObject.AddComponent<CanvasGroup>();
        subtitleGroup.alpha = 0f;
        subtitleGroup.blocksRaycasts = false;
        subtitleBack = NewSliced("Band", subtitleRoot, BandSprite(), new Color(0.03f, 0.02f, 0.01f, 0.7f), 1f);
        subtitleBack.rectTransform.anchorMin = subtitleBack.rectTransform.anchorMax = new Vector2(0.5f, 0f);
        subtitleBack.rectTransform.pivot = new Vector2(0.5f, 0f);
        subtitleText = NewText("Text", subtitleRoot, "", 46f, art.parchmentText, light: true);
        Stretch(subtitleText.rectTransform);
        subtitleText.alignment = TextAlignmentOptions.Bottom;
        subtitleText.textWrappingMode = TextWrappingModes.Normal;
        subtitleText.lineSpacing = 4f;
        subtitleText.outlineWidth = 0.18f;   // readable on white frames too
        subtitleText.outlineColor = new Color32(20, 12, 6, 255);

        // Skip, top right, after skipAfter seconds: the shared brass plate (Fix_EB; it was the old button plate)
        var button = Lampara.UI.SkipPlate.Build(safeArea, OnSkipButtonPressed);
        skipRoot = button.gameObject;
        skipGroup = skipRoot.AddComponent<CanvasGroup>();
        skipRoot.SetActive(false);
    }

    private static Image NewImageSafe(string name, Transform parent, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = 5;
        go.transform.SetParent(parent, false);
        var img = go.AddComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    private static Sprite bandSprite;

    /// <summary>A soft-edged rounded box (9-sliced) for the band behind the subtitles.</summary>
    internal static Sprite BandSprite()
    {
        if (bandSprite != null) return bandSprite;
        const int size = 64, edge = 24;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Prologue_SubtitleBand" };
        var px = new Color[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = Mathf.Max(0f, Mathf.Max(edge - (x + 0.5f), (x + 0.5f) - (size - edge)));
                float dy = Mathf.Max(0f, Mathf.Max(edge - (y + 0.5f), (y + 0.5f) - (size - edge)));
                float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy) / edge);
                px[y * size + x] = new Color(1f, 1f, 1f, a * a * (3f - 2f * a));
            }
        tex.SetPixels(px);
        tex.Apply(false, true);
        return bandSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(edge, edge, edge, edge));
    }

    /// <summary>Keeps the subtitles and Skip clear of notches and rounded corners.</summary>
    private void FitSafeArea()
    {
        var area = Screen.safeArea;
        float w = Mathf.Max(1f, Screen.width), h = Mathf.Max(1f, Screen.height);
        safeArea.anchorMin = new Vector2(area.xMin / w, area.yMin / h);
        safeArea.anchorMax = new Vector2(area.xMax / w, area.yMax / h);
        safeArea.offsetMin = safeArea.offsetMax = Vector2.zero;
    }

    private void UpdateSubtitle()
    {
        if (subtitleText == null) return;

        // at most 1500 wide, and always inside the border's corner ornaments (a 4:3 screen is only ~1440 wide)
        float width = Mathf.Min(1500f, safeArea.rect.width - 2f * 170f);
        if (width > 100f && !Mathf.Approximately(width, subtitleRoot.sizeDelta.x))
        {
            subtitleRoot.sizeDelta = new Vector2(width, subtitleRoot.sizeDelta.y);
            shownCue = -2;   // lay the current line out again at the new width
        }

        int index = PrologueSubtitles.IndexAt(cues, clock);
        if (index != shownCue && index >= 0)
        {
            subtitleText.text = cues[index].text;
            subtitleText.ForceMeshUpdate();
            var size = subtitleText.textBounds.size;   // all lines, as laid out in the box
            subtitleBack.rectTransform.sizeDelta = new Vector2(Mathf.Min(size.x, subtitleRoot.sizeDelta.x) + 110f, size.y + 40f);
            subtitleBack.rectTransform.anchoredPosition = new Vector2(0f, -22f);
        }
        if (index >= 0) shownCue = index;
        float target = index >= 0 ? 1f : 0f;
        subtitleGroup.alpha = Mathf.MoveTowards(subtitleGroup.alpha, target, Time.unscaledDeltaTime / 0.15f);
    }

    private void ShowSkip()
    {
        skipShown = true;
        if (skipRoot == null) return;
        skipRoot.SetActive(true);
        StartCoroutine(Fade(skipGroup, 0f, 1f, 1.2f));
    }

    private void HideSkip()
    {
        if (skipRoot != null) skipRoot.SetActive(false);
    }

    /// <summary>Skip button: straight to the Tutorial (the prologue fades out quickly).</summary>
    public void OnSkipButtonPressed()
    {
        if (skipRequested || !skipShown) return;
        skipRequested = true;
        Haptics.Pulse(Haptics.Pattern.Light);
        HideSkip();
    }

    private static IEnumerator Fade(CanvasGroup group, float from, float to, float duration)
    {
        if (group == null) yield break;
        float t = 0f;
        group.alpha = from;
        while (t < duration)
        {
            t += Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            group.alpha = Mathf.Lerp(from, to, Mathf.Clamp01(t / duration));
            yield return null;
        }
        group.alpha = to;
    }

    // ── leaving ──

    private void Finish()
    {
        if (isTransitioning) return;
        isTransitioning = true;
        playing = false;
        if (videoPlayer != null) videoPlayer.Stop();
        if (narration != null) narration.Stop();
        if (music != null) music.Stop();
        LoadSceneWithLoader(nextSceneName);
    }

    private void LoadSceneWithLoader(string sceneName)
    {
        if (levelLoader != null) levelLoader.LoadLevel(sceneName);
        else SceneManager.LoadScene(sceneName);
    }

    void OnDestroy()
    {
        if (videoTexture != null)
        {
            videoTexture.Release();
            Destroy(videoTexture);
        }
    }
}
