using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;
using Lampara.Achievements;
using Lampara.Glossary;
using Lampara.Settings;
using static Lampara.Achievements.AchievementUI;

namespace Lampara.Quests
{
    /// <summary>
    /// Plays a main-quest Opening or Ending full screen, like the prologue:
    ///  - out of black, the video letterboxed under the gold border, drifting slowly closer (which also tucks the
    ///    AI marks in the corners under the frame);
    ///  - its levelled sound, the voice-over in the Options language with English subtitles, and a music bed that
    ///    fades in and out and dips under the voices; the scene's own sounds are paused meanwhile;
    ///  - a light vibration on key moments, and a gold chapter card over the first seconds of an Opening;
    ///  - the last frame held while a line is still being said; after the game's last Ending, "Wakas" and the
    ///    credits roll over the sky;
    ///  - a Skip plaque top right, then back to black.
    /// Everything comes from Resources/Cutscenes/CutsceneLibrary; missing pieces are left out. Built at runtime.
    ///
    ///   yield return StartCoroutine(MainQuestCutscene.PlayOpening(3, "III: The Fuse is Lit", "Chapters 17–24"));
    ///
    /// Play returns once the screen is black again, so the caller can switch on what comes next (title card,
    /// completion panel) while the black fades away over it. Skip shows after a few seconds the first time an
    /// account sees a cutscene, and almost at once after that.
    /// </summary>
    public class MainQuestCutscene : MonoBehaviour
    {
        private const int SortingOrder = 800;   // over the quest UI, under the doors (849+) and the loading screen (999)
        private const float FirstSkipAfter = 8f, SeenSkipAfter = 3f;   // Fix_GH: was 3 / 0.5 s, so a cutscene is seen before it can be skipped
        private const float FadeIn = 0.6f, FadeOut = 0.6f, SkipFadeOut = 0.35f, Reveal = 0.5f;
        private const float MaxHold = 2.5f;                 // longest the last frame waits for a line to finish
        private const float AfterLastLine = 0.9f;           // pause after the last line (voice / subtitle) before the fade
        private const float PushFrom = 1.08f, PushTo = 1.13f;   // starts close enough that the AI marks sit under the frame
        private const float MusicLevel = 0.5f, SoundLevel = 0.9f, Duck = 0.55f, MusicFadeIn = 1.2f, MusicFadeOut = 1.5f;
        private const float CardIn = 0.9f, CardOut = 4.6f;  // chapter card, seconds into an Opening
        private const float EndCardHold = 3.6f, CreditsRoll = 17f;

        public static bool IsPlaying { get; private set; }

        private class Request
        {
            public string key;
            public VideoClip video;
            public CutsceneLibrary.Slot slot;
            public string kicker, title, chapters;   // chapter card (Openings)
            public bool credits;                     // "Wakas" and the credits after it (the game's last Ending)
        }

        private Request req;
        private CanvasGroup root, curtain, skipGroup, cardGroup, subtitleGroup, endCardGroup, creditsGroup;
        private GameObject skipRoot;
        private RawImage screen;
        private AspectRatioFitter fitter;
        private RectTransform cardRect, subtitleRoot, creditsColumn, safe;
        private TextMeshProUGUI subtitleText;
        private Image subtitleBack;
        private VideoPlayer player;
        private AudioSource videoAudio, sound, voice, music;
        private RenderTexture texture;
        private List<PrologueSubtitles.Cue> cues = new List<PrologueSubtitles.Cue>();
        private readonly List<AudioSource> pausedSources = new List<AudioSource>();
        private bool skipRequested, skipShown, black, appPaused;
        private Coroutine curtainFade;
        private float clock, videoLength, total, creditsStart = -1f, duck = 1f, nextVideoFix, creditsHeight;
        private int shownCue = -2, nextBeat;

        // ── entry points ──

        /// <summary>A bare video (a scene's own override), with nothing but its own sound.</summary>
        public static IEnumerator Play(VideoClip clip, string key) =>
            Run(new Request { key = key, video = clip });

        /// <summary>The Opening of a main quest, with its chapter card ("III: The Fuse is Lit" → "Main Quest III" / "The Fuse is Lit").</summary>
        public static IEnumerator PlayOpening(int mainQuest, string questTitle, string chapters)
        {
            var slot = CutsceneLibrary.Instance != null ? CutsceneLibrary.Instance.Opening(mainQuest) : null;
            string kicker = "Main Quest " + mainQuest, title = questTitle;
            if (!string.IsNullOrEmpty(questTitle))
            {
                int colon = questTitle.IndexOf(':');
                if (colon > 0) { kicker = "Main Quest " + questTitle.Substring(0, colon).Trim(); title = questTitle.Substring(colon + 1).Trim(); }
            }
            return Run(new Request { key = $"MQ{mainQuest}_Opening", video = slot?.video, slot = slot, kicker = kicker, title = title, chapters = chapters });
        }

        /// <summary>The Ending of a main quest; with credits, "Wakas" and the credits roll after it (the end of the game).</summary>
        public static IEnumerator PlayEnding(int mainQuest, bool credits)
        {
            var slot = CutsceneLibrary.Instance != null ? CutsceneLibrary.Instance.Ending(mainQuest) : null;
            return Run(new Request { key = $"MQ{mainQuest}_Ending", video = slot?.video, slot = slot, credits = credits });
        }

        private static IEnumerator Run(Request request)
        {
            if (request.video == null) yield break;
            var cutscene = new GameObject("MainQuestCutscene").AddComponent<MainQuestCutscene>();
            cutscene.req = request;
            IsPlaying = true;
            cutscene.StartCoroutine(cutscene.Body());
            while (cutscene != null && !cutscene.black) yield return null;
        }

        private string SeenKey => "Lampara_CutsceneSeen_" + req.key + (AuthManager.playerId > 0 ? "_" + AuthManager.playerId : "");

        // ── the cutscene ──

        private IEnumerator Body()
        {
            var clip = req.video;
            var slot = req.slot;
            videoLength = (float)clip.length;
            Build();
            PauseSceneAudio();
            PauseSceneCameras();

            texture = new RenderTexture((int)clip.width, (int)clip.height, 0) { name = "MainQuestCutscene" };
            texture.Create();
            player = gameObject.AddComponent<VideoPlayer>();
            player.playOnAwake = false;
            player.isLooping = false;
            player.clip = clip;
            player.renderMode = VideoRenderMode.RenderTexture;
            player.targetTexture = texture;
            player.skipOnDrop = true;
            player.waitForFirstFrame = true;

            // sound: the levelled track if there is one, else the sound inside the video
            if (slot != null && slot.sound != null)
            {
                player.audioOutputMode = VideoAudioOutputMode.None;
                sound = NewSource("CutsceneSound", AudioCategory.Voice, slot.sound, SoundLevel);
            }
            else
            {
                GameAudio.RouteVideo(player, gameObject);   // through the "Voice and Cutscenes" slider
                var holder = transform.Find("CutsceneAudio");
                videoAudio = holder != null ? holder.GetComponent<AudioSource>() : null;
            }
            int language = GameSettings.VoiceLanguage;
            // Fix_HB: Filipino plays its own voice (English subtitles on its timing); without a Filipino recording, the English one
            bool filipino = language == GameSettings.VoiceFilipino && slot != null && slot.voiceFilipino != null;
            bool english = !filipino && language != GameSettings.VoiceSpanish;
            var voiceClip = slot == null ? null : filipino ? slot.voiceFilipino : english ? slot.voiceEnglish : slot.voiceSpanish;
            if (voiceClip != null)
            {
                voice = NewSource("CutsceneVoice", AudioCategory.Voice, voiceClip, 1f);
                // English subtitles, timed to the voice that plays
                var subs = filipino && slot.subtitlesFilipinoVoice != null ? slot.subtitlesFilipinoVoice
                         : !english && !filipino && slot.subtitlesSpanishVoice != null ? slot.subtitlesSpanishVoice : slot.subtitles;
                if (subs != null) cues = PrologueSubtitles.Parse(subs.text);
            }
            if (slot != null && slot.music != null)
            {
                music = NewSource("CutsceneMusic", AudioCategory.Music, slot.music, 0f);
                music.loop = req.credits;   // the credits outlast the track
            }

            // how long: the video, held for a line still being said (and a breath after it, so the last line is
            // heard and read before the fade), and the credits after the game's end
            float spoken = voice != null ? voice.clip.length + AfterLastLine : 0f;
            if (cues.Count > 0) spoken = Mathf.Max(spoken, cues[cues.Count - 1].end + AfterLastLine);
            total = Mathf.Max(videoLength, Mathf.Min(spoken, videoLength + MaxHold));
            if (req.credits)
            {
                creditsStart = cues.Count > 0 ? Mathf.Max(videoLength - 3.5f, cues[cues.Count - 1].end + 0.6f) : videoLength - 3.5f;
                total = Mathf.Max(total, creditsStart + 1f + EndCardHold + CreditsRoll);
            }

            bool failed = false;
            player.errorReceived += (vp, msg) => { failed = true; Debug.LogWarning("[MainQuestCutscene] " + clip.name + ": " + msg); };
            player.Prepare();
            foreach (var s in new[] { sound, voice, music }) if (s != null) s.clip.LoadAudioData();

            float wait = 0f;
            while ((!player.isPrepared || Loading(sound) || Loading(voice) || Loading(music)) && !failed && wait < 10f)
            { wait += Time.unscaledDeltaTime; yield return null; }

            if (player.isPrepared && !failed)
            {
                screen.texture = texture;
                fitter.aspectRatio = (float)clip.width / clip.height;
                screen.enabled = true;
                player.Play();
                wait = 0f;
                while (!player.isPlaying && !failed && wait < 2f) { wait += Time.unscaledDeltaTime; yield return null; }
                if (music != null && req.slot != null && req.slot.musicStart > 0f && req.slot.musicStart < music.clip.length - 1f)
                    music.time = req.slot.musicStart;   // the shared theme starts at the part that fits this cutscene
                foreach (var s in new[] { sound, voice, music }) if (s != null) s.Play();
                curtainFade = StartCoroutine(Fade(curtain, 1f, 0f, FadeIn));

                float skipAfter = PlayerPrefs.GetInt(SeenKey, 0) == 1 ? SeenSkipAfter : FirstSkipAfter;
                clock = 0f;
                // never fade over a line still being said (a phone that stalled the voice), up to the longest hold
                while (!skipRequested && !failed
                       && (clock < total || (voice != null && voice.isPlaying && clock < videoLength + MaxHold + 2f)))
                {
                    Tick();
                    if (!skipShown && clock >= skipAfter) ShowSkip();
                    yield return null;
                }

                if (skipRequested) AchievementService.ReportCutsceneSkipped();
                else if (!failed) AchievementService.ReportCutsceneWatched();
                PlayerPrefs.SetInt(SeenKey, 1);
                PlayerPrefs.Save();
            }
            else Debug.LogWarning("[MainQuestCutscene] " + clip.name + " did not load; skipped.");

            // to black, every sound going with it
            if (curtainFade != null) StopCoroutine(curtainFade);
            if (skipRoot != null) skipRoot.SetActive(false);
            float from = curtain.alpha, d = skipRequested ? SkipFadeOut : FadeOut, t = 0f;
            var sources = new[] { videoAudio, sound, voice, music };
            var start = new float[sources.Length];
            for (int i = 0; i < sources.Length; i++) start[i] = sources[i] != null ? sources[i].volume : 0f;
            while (t < d && from < 1f)
            {
                t += Mathf.Min(Time.unscaledDeltaTime, 0.1f);
                float p = Mathf.Clamp01(t / d);
                curtain.alpha = Mathf.Lerp(from, 1f, p);
                for (int i = 0; i < sources.Length; i++) if (sources[i] != null) sources[i].volume = start[i] * (1f - p);
                yield return null;
            }
            curtain.alpha = 1f;
            player.Stop();
            foreach (var s in sources) if (s != null) s.Stop();
            ResumeSceneAudio();
            ResumeSceneCameras();   // the scene draws again under the black, so the fade-out reveals it

            // the caller carries on under the black; then it fades away
            black = true;
            IsPlaying = false;
            root.blocksRaycasts = false;
            yield return Fade(root, 1f, 0f, Reveal);
            Destroy(gameObject);
        }

        /// <summary>One frame of the cutscene: the clock, sync, sound levels, push-in, beats, subtitles and cards.</summary>
        private void Tick()
        {
            if (appPaused) return;
            clock += Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            var master = voice != null && voice.isPlaying ? voice : sound != null && sound.isPlaying ? sound : null;
            if (master != null && Mathf.Abs(master.time - clock) > 0.08f) clock = master.time;

            // nudge the video back if the phone let it drift (as the prologue does)
            if (player.isPlaying && clock < videoLength - 1f && Time.unscaledTime > nextVideoFix
                && Mathf.Abs((float)player.time - clock) > 0.3f && player.canSetTime)
            {
                player.time = clock;
                nextVideoFix = Time.unscaledTime + 2f;
            }

            // slow push-in over the whole cutscene
            float s = Mathf.Lerp(PushFrom, PushTo, EaseInOut(Mathf.Clamp01(clock / Mathf.Max(1f, total))));
            screen.rectTransform.localScale = new Vector3(s, s, 1f);

            // subtitles, and the music and sound dipping under a line
            int cue = cues.Count > 0 ? PrologueSubtitles.IndexAt(cues, clock) : -1;
            duck = Mathf.MoveTowards(duck, cue >= 0 ? Duck : 1f, Time.unscaledDeltaTime / 0.35f);
            if (music != null)
            {
                float fadeIn = Mathf.Clamp01(clock / MusicFadeIn), fadeOut = Mathf.Clamp01((total - clock) / MusicFadeOut);
                music.volume = MusicLevel * Mathf.Min(fadeIn, fadeOut) * duck;
            }
            if (sound != null) sound.volume = SoundLevel * Mathf.Lerp(1f, duck, 0.6f);
            UpdateSubtitle(cue);

            // vibrations on key moments
            var beats = req.slot != null ? req.slot.beats : null;
            while (beats != null && nextBeat < beats.Length && clock >= beats[nextBeat].time)
                Haptics.Pulse(beats[nextBeat++].pattern);

            // chapter card (Openings)
            if (cardGroup != null)
            {
                float a = EaseOut(Mathf.Clamp01((clock - CardIn) / 0.8f)) * (1f - EaseInOut(Mathf.Clamp01((clock - CardOut) / 0.8f)));
                cardGroup.alpha = a;
                cardRect.anchoredPosition = new Vector2(0f, (barH > 0f ? 190f : 250f) - 12f * (1f - Mathf.Clamp01((clock - CardIn) / 0.8f)));   // clear of the top letterbox bar
            }

            // the end of the game: "Wakas", then the credits roll over the sky
            if (creditsStart >= 0f)
            {
                float c = clock - creditsStart;
                endCardGroup.alpha = EaseOut(Mathf.Clamp01(c / 1f)) * (1f - EaseInOut(Mathf.Clamp01((c - 1f - EndCardHold) / 0.8f)));
                float r = c - 1f - EndCardHold;
                creditsGroup.alpha = Mathf.Clamp01(r / 0.6f);
                float travel = creditsHeight + 1180f;
                creditsColumn.anchoredPosition = new Vector2(0f, -590f - creditsHeight * 0.5f + travel * Mathf.Clamp01(r / CreditsRoll));
            }
        }

        private static bool Loading(AudioSource s) => s != null && s.clip.loadState == AudioDataLoadState.Loading;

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

        // ── scene sound: paused while the cutscene plays ──

        private void PauseSceneAudio()
        {
            foreach (var source in FindObjectsByType<AudioSource>(FindObjectsSortMode.None))
                if (source.isPlaying) { source.Pause(); pausedSources.Add(source); }
        }

        private void ResumeSceneAudio()
        {
            foreach (var source in pausedSources) if (source != null) source.UnPause();
            pausedSources.Clear();
        }

        void OnApplicationPause(bool paused)
        {
            appPaused = paused;
            if (player == null || black) return;
            foreach (var s in new[] { sound, voice, music }) if (s != null) { if (paused) s.Pause(); else s.UnPause(); }
            if (paused) player.Pause();
            else if (clock < videoLength) player.Play();
        }

        // ── Fix_CW (phone heat): the overlay is opaque black from its first frame, so the quest scene behind it (rooms,
        // NPCs, lights, shadows) was drawn 30-60 times a second for nothing during the whole cutscene. Its cameras are
        // switched off meanwhile and switched back on before the fade back to the scene. ──
        private readonly List<Camera> pausedCameras = new List<Camera>();

        private void PauseSceneCameras()
        {
            foreach (var cam in Camera.allCameras)
            {
                if (cam == null || !cam.enabled || cam.targetTexture != null) continue;   // only cameras drawing to the screen
                cam.enabled = false;
                pausedCameras.Add(cam);
            }
        }

        private void ResumeSceneCameras()
        {
            foreach (var cam in pausedCameras) if (cam != null) cam.enabled = true;
            pausedCameras.Clear();
        }

        void OnDestroy()
        {
            ResumeSceneCameras();
            ResumeSceneAudio();
            if (texture != null) { texture.Release(); Destroy(texture); }
            if (!black) IsPlaying = false;
        }

        // ── overlay ──

        private void Build()
        {
            gameObject.layer = 5;
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = SortingOrder;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 1f;
            gameObject.AddComponent<GraphicRaycaster>();
            root = gameObject.AddComponent<CanvasGroup>();

            var backdrop = NewImage("Backdrop", transform, null, Color.black);
            Stretch(backdrop.rectTransform);
            backdrop.raycastTarget = true;   // the game underneath takes no taps meanwhile

            var frame = NewRect("Video", transform);
            Stretch(frame);
            screen = new GameObject("Screen", typeof(RectTransform)).AddComponent<RawImage>();
            screen.gameObject.layer = 5;
            screen.transform.SetParent(frame, false);
            screen.raycastTarget = false;
            screen.enabled = false;
            fitter = screen.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fitter.aspectRatio = 16f / 9f;

            BuildBars();   // Fix_EA: the letterbox
            if (!string.IsNullOrEmpty(req.title)) BuildChapterCard();
            if (req.credits) BuildCredits();
            safe = SafeRect("SafeArea");
            BuildSubtitles();

            var library = CutsceneLibrary.Instance;
            if (library != null && library.border != null && !Lampara.UI.ScreenBorderOverlay.Showing)   // Fix_FD: the overlay draws it on top
            {
                var border = NewImage("Border", transform, library.border, Color.white);
                Stretch(border.rectTransform);
                // the same thin border as the scenes' UniversalBG (Fix_CQ): on the screen, scale 1.02 like the scenes
                border.rectTransform.sizeDelta = Vector2.zero;
                border.rectTransform.localScale = Vector3.one * 1.02f;
            }

            var cover = NewImage("Curtain", transform, null, Color.black);
            Stretch(cover.rectTransform);
            curtain = cover.gameObject.AddComponent<CanvasGroup>();
            curtain.alpha = 1f;
            curtain.blocksRaycasts = false;

            BuildSkip(SafeRect("SkipArea"));   // the only thing over the black
        }

        // ── Fix_EA (Mico's pick: concept B "Cinema", with A's Skip plate): a 2.39:1 letterbox with a fine gold line on each bar's inner edge,
        // the subtitle and the Skip plate in the bars, the chapter card as spaced gold lettering between two fine rules (no plaque), and the
        // credits as clean centred columns. Luminari has no true capitals (its capitals look like small ones), so the lettering stays in title
        // case with wide spacing. ──

        private float barH;   // height of each letterbox bar in canvas units (0 = no bars: a screen as wide as the film already)

        /// <summary>Black bars above and below the picture so it reads as 2.39:1, each with a fine gold line on its inner edge.</summary>
        private void BuildBars()
        {
            float canvasW = 1080f * Screen.width / Mathf.Max(1f, Screen.height);
            float aspect = req.video != null && req.video.height > 0 ? (float)req.video.width / req.video.height : 16f / 9f;
            float videoW = Mathf.Min(canvasW, 1080f * aspect);   // the picture's width on the canvas (it is fitted inside the screen)
            barH = Mathf.Max(0f, (1080f - videoW / 2.39f) * 0.5f);
            if (barH < 24f) { barH = 0f; return; }
            var gold = new Color(0.93f, 0.78f, 0.45f, 0.85f);
            for (int i = 0; i < 2; i++)
            {
                bool top = i == 0;
                var bar = NewImage(top ? "BarTop" : "BarBottom", transform, null, Color.black);
                var rt = bar.rectTransform;
                rt.anchorMin = new Vector2(0f, top ? 1f : 0f);
                rt.anchorMax = new Vector2(1f, top ? 1f : 0f);
                rt.pivot = new Vector2(0.5f, top ? 1f : 0f);
                rt.sizeDelta = new Vector2(0f, barH);
                rt.anchoredPosition = Vector2.zero;
                bar.raycastTarget = false;
                var line = NewImage("Line", rt, null, gold);
                var lrt = line.rectTransform;
                lrt.anchorMin = new Vector2(0f, top ? 0f : 1f);
                lrt.anchorMax = new Vector2(1f, top ? 0f : 1f);
                lrt.pivot = new Vector2(0.5f, top ? 0f : 1f);
                lrt.sizeDelta = new Vector2(0f, 2f);
                lrt.anchoredPosition = Vector2.zero;
                line.raycastTarget = false;
            }
        }

        /// <summary>"Main Quest III" / "The Fuse is Lit" / "Chapters 17-24": spaced cream, gold title, between two fine gold rules, upper third.</summary>
        private void BuildChapterCard()
        {
            cardRect = NewRect("ChapterCard", transform);
            cardRect.anchorMin = cardRect.anchorMax = new Vector2(0.5f, 0.5f);
            cardRect.sizeDelta = new Vector2(1400f, 320f);
            cardGroup = cardRect.gameObject.AddComponent<CanvasGroup>();
            cardGroup.alpha = 0f;
            cardGroup.blocksRaycasts = false;

            // Fix_HC: a black band behind the card, fading out to the left and right (keeps the words readable on a bright frame)
            var shade = NewImage("Shade", cardRect, SideFadeBand(), new Color(0f, 0f, 0f, 0.85f));   // 0.85: the UI blends in linear colour, so a lower value barely darkens a bright frame
            shade.rectTransform.sizeDelta = new Vector2(1920f, 380f);
            shade.rectTransform.anchoredPosition = new Vector2(0f, 4f);
            shade.raycastTarget = false;

            var cream = new Color(0.93f, 0.86f, 0.68f);
            var kicker = CardText(cardRect, req.kicker, 32f, cream, 84f);
            kicker.characterSpacing = 16f;
            var title = CardText(cardRect, req.title, 74f, Color.white, 6f);
            GoldLettering(title);
            title.characterSpacing = 6f;
            float ruleW = Mathf.Clamp(title.GetPreferredValues(req.title).x + 200f, 560f, 1250f);
            var taper = SplashFX.TaperedRule(512, 16);
            var gold = new Color(0.93f, 0.78f, 0.45f, 0.9f);
            for (int i = 0; i < 2; i++)
            {
                var rule = NewImage("Rule", cardRect, taper, gold);
                rule.rectTransform.sizeDelta = new Vector2(ruleW, 6f);
                rule.rectTransform.anchoredPosition = new Vector2(0f, i == 0 ? 136f : -128f);
                rule.raycastTarget = false;
            }
            if (!string.IsNullOrEmpty(req.chapters))
                CardText(cardRect, req.chapters, 30f, cream, -76f).characterSpacing = 8f;
        }

        private static Sprite sideFadeBand;

        /// <summary>Fix_HC: a horizontal band, solid in the middle, fading to nothing at the left and right ends (and softly at
        /// the top and bottom). Made once in code.</summary>
        private static Sprite SideFadeBand()
        {
            if (sideFadeBand != null) return sideFadeBand;
            const int W = 512, H = 64;
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "CutsceneCardBand" };
            var px = new Color32[W * H];
            for (int y = 0; y < H; y++)
            {
                float v = Mathf.Abs(y / (H - 1f) * 2f - 1f);
                float av = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 1f, v));
                for (int x = 0; x < W; x++)
                {
                    float u = Mathf.Abs(x / (W - 1f) * 2f - 1f);
                    float ah = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.25f, 1f, u));
                    px[y * W + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(255f * ah * av));
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            sideFadeBand = Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(0.5f, 0.5f), 100f);
            return sideFadeBand;
        }

        /// <summary>"Wakas · The End", then the credits (from credits.txt) rolling up over the sky.</summary>
        private void BuildCredits()
        {
            var end = NewRect("EndCard", transform);
            end.anchorMin = end.anchorMax = new Vector2(0.5f, 0.5f);
            end.sizeDelta = new Vector2(1400f, 400f);
            endCardGroup = end.gameObject.AddComponent<CanvasGroup>();
            endCardGroup.alpha = 0f;
            endCardGroup.blocksRaycasts = false;
            var shade = NewImage("Shade", end, SideFadeBand(), new Color(0f, 0f, 0f, 0.8f));   // Fix_HC: the same band as the chapter card
            shade.rectTransform.sizeDelta = new Vector2(1920f, 420f);
            shade.rectTransform.anchoredPosition = new Vector2(0f, 10f);
            shade.raycastTarget = false;
            GoldLettering(CardText(end, "Wakas", 120f, Color.white, 30f));
            CardText(end, "The End", 38f, new Color(0.98f, 0.93f, 0.80f), -70f).characterSpacing = 6f;
            var endRule = SplashFX.TaperedRule(512, 16);
            for (int i = 0; i < 2; i++)
            {
                var rule = NewImage("Rule", end, endRule, new Color(0.93f, 0.78f, 0.45f, 0.9f));
                rule.rectTransform.sizeDelta = new Vector2(700f, 6f);
                rule.rectTransform.anchoredPosition = new Vector2(0f, i == 0 ? 150f : -128f);
                rule.raycastTarget = false;
            }

            var layer = NewRect("CreditsLayer", transform);
            Stretch(layer);
            creditsGroup = layer.gameObject.AddComponent<CanvasGroup>();
            creditsGroup.alpha = 0f;
            creditsGroup.blocksRaycasts = false;
            var band = NewImage("Shade", layer, SplashFX.Glow(128, 1.2f), new Color(0f, 0f, 0f, 0.42f));   // the gold reads on a bright sky
            band.rectTransform.sizeDelta = new Vector2(1800f, 1400f);
            var mask = NewRect("CreditsMask", layer);
            float maskInset = Mathf.Max(70f, barH + 10f);
            Stretch(mask, new Vector4(0f, maskInset, 0f, maskInset));   // inside the border's top and bottom (and the letterbox bars)
            mask.gameObject.AddComponent<RectMask2D>();
            creditsColumn = NewRect("Credits", mask);
            creditsColumn.anchorMin = creditsColumn.anchorMax = new Vector2(0.5f, 0.5f);

            var data = CreditsData.Load();
            var lines = new List<(string text, float size, bool gold, float gap)>
            {
                ("Lampara", 96f, true, 0f),
                ("Based on the novel El Filibusterismo by José Rizal", 34f, false, 30f),
            };
            void Section(string heading, List<string> names)
            {
                if (names.Count == 0) return;
                lines.Add((heading, 32f, true, 90f));                       // small gold headings
                foreach (var n in names) lines.Add((n, 52f, false, 16f));   // cream names
            }
            Section("Developed by", CreditsData.Names(data, "DEVELOPMENT TEAM"));
            Section("A capstone project of", CreditsData.Lines(data, "SCHOOL"));
            // the adviser and the special mention are acknowledged, not credited (the adviser's instruction):
            // they come from acknowledgements.txt, under their own heading
            var ack = CreditsData.Load("Settings/acknowledgements");
            var adviser = CreditsData.Names(ack, "CAPSTONE PROJECT ADVISER");
            var special = CreditsData.Names(ack, "SPECIAL MENTION");
            if (adviser.Count + special.Count > 0) lines.Add(("Acknowledgements", 58f, true, 130f));
            Section("Capstone Project Adviser", adviser);
            Section("Special Mention", special);
            lines.Add(("Thank you for playing.", 44f, true, 130f));
            foreach (var c in CreditsData.Lines(data, "COPYRIGHT")) lines.Add((c, 28f, false, 50f));   // Fix_GU: the copyright notice, small print

            float y = 0f;
            var placed = new List<(TextMeshProUGUI t, float y)>();
            foreach (var (text, size, isGold, gap) in lines)
            {
                y -= gap;
                var t = CardText(creditsColumn, text, size, isGold ? Color.white : new Color(0.98f, 0.93f, 0.80f), 0f);
                if (isGold) GoldLettering(t);
                if (!isGold) t.characterSpacing = 3f;
                y -= size * 0.6f;
                placed.Add((t, y));
                y -= size * 0.6f;
            }
            creditsHeight = -y;
            foreach (var (t, py) in placed) t.rectTransform.anchoredPosition = new Vector2(0f, py + creditsHeight * 0.5f);
            creditsColumn.sizeDelta = new Vector2(1600f, creditsHeight);
        }

        private void BuildSubtitles()
        {
            var art = AchievementArt.Instance;
            if (art == null) return;
            subtitleRoot = NewRect("Subtitles", safe);
            subtitleRoot.anchorMin = subtitleRoot.anchorMax = new Vector2(0.5f, 0f);
            subtitleRoot.pivot = new Vector2(0.5f, 0f);
            subtitleRoot.anchoredPosition = new Vector2(0f, 76f);   // clear of the frame's bottom ornament
            subtitleRoot.sizeDelta = new Vector2(1500f, 120f);
            subtitleGroup = subtitleRoot.gameObject.AddComponent<CanvasGroup>();
            subtitleGroup.alpha = 0f;
            subtitleGroup.blocksRaycasts = false;
            subtitleBack = NewSliced("Band", subtitleRoot, StoryManager.BandSprite(), new Color(0.03f, 0.02f, 0.01f, 0.7f), 1f);
            subtitleBack.rectTransform.anchorMin = subtitleBack.rectTransform.anchorMax = new Vector2(0.5f, 0f);
            subtitleBack.rectTransform.pivot = new Vector2(0.5f, 0f);
            subtitleText = NewText("Text", subtitleRoot, "", 46f, art.parchmentText, light: true);
            Stretch(subtitleText.rectTransform);
            subtitleText.alignment = TextAlignmentOptions.Bottom;
            subtitleText.textWrappingMode = TextWrappingModes.Normal;
            subtitleText.lineSpacing = 4f;
            subtitleText.outlineWidth = 0.18f;
            subtitleText.outlineColor = new Color32(20, 12, 6, 255);
            if (barH >= 100f)
            {
                // concept B: plain cream with a soft dark edge, centred in the lower bar, no band behind it
                subtitleRoot.pivot = new Vector2(0.5f, 0.5f);
                subtitleRoot.anchoredPosition = new Vector2(0f, barH * 0.5f + 4f);
                subtitleRoot.sizeDelta = new Vector2(1500f, barH - 30f);
                subtitleBack.enabled = false;
                subtitleText.alignment = TextAlignmentOptions.Midline;
                subtitleText.enableAutoSizing = true;
                subtitleText.fontSizeMin = 28f;
                subtitleText.fontSizeMax = 46f;
                subtitleText.color = new Color32(0xF3, 0xE8, 0xCF, 0xFF);
                subtitleText.outlineWidth = 0.12f;
            }
        }

        private void UpdateSubtitle(int index)
        {
            if (subtitleText == null) return;
            float width = Mathf.Min(1500f, safe.rect.width - 2f * 170f);   // inside the border's corner ornaments
            if (width > 100f && !Mathf.Approximately(width, subtitleRoot.sizeDelta.x))
            {
                subtitleRoot.sizeDelta = new Vector2(width, subtitleRoot.sizeDelta.y);
                shownCue = -2;
            }
            if (index != shownCue && index >= 0)
            {
                subtitleText.text = cues[index].text;
                subtitleText.ForceMeshUpdate();
                var size = subtitleText.textBounds.size;
                subtitleBack.rectTransform.sizeDelta = new Vector2(Mathf.Min(size.x, subtitleRoot.sizeDelta.x) + 110f, size.y + 40f);
                subtitleBack.rectTransform.anchoredPosition = new Vector2(0f, -22f);
            }
            if (index >= 0) shownCue = index;
            subtitleGroup.alpha = Mathf.MoveTowards(subtitleGroup.alpha, index >= 0 ? 1f : 0f, Time.unscaledDeltaTime / 0.15f);
        }

        /// <summary>Skip, top right inside the border's corner: the shared brass plate (<see cref="Lampara.UI.SkipPlate"/>, Fix_EB; Mico's pick of concept A, Fix_EA).</summary>
        private void BuildSkip(RectTransform parent)
        {
            var button = Lampara.UI.SkipPlate.Build(parent, OnSkip);
            skipRoot = button.gameObject;
            skipGroup = skipRoot.AddComponent<CanvasGroup>();
            skipRoot.SetActive(false);
        }

        private void ShowSkip()
        {
            skipShown = true;
            skipRoot.SetActive(true);
            StartCoroutine(Fade(skipGroup, 0f, 1f, 0.8f));
        }

        private void OnSkip()
        {
            if (skipRequested || !skipShown) return;
            skipRequested = true;
            Haptics.Pulse(Haptics.Pattern.Light);
        }

        // ── helpers ──

        /// <summary>A full-screen rect inside the phone's safe area (clear of notches and rounded corners).</summary>
        private RectTransform SafeRect(string name)
        {
            var rt = NewRect(name, transform);
            var area = Screen.safeArea;
            float w = Mathf.Max(1f, Screen.width), h = Mathf.Max(1f, Screen.height);
            rt.anchorMin = new Vector2(area.xMin / w, area.yMin / h);
            rt.anchorMax = new Vector2(area.xMax / w, area.yMax / h);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            return rt;
        }

        private static TextMeshProUGUI CardText(RectTransform parent, string text, float size, Color color, float y)
        {
            var t = NewText("Text", parent, text, size, color, light: true);
            t.rectTransform.sizeDelta = new Vector2(1500f, size * 1.6f);
            t.rectTransform.anchoredPosition = new Vector2(0f, y);
            return t;
        }

        /// <summary>The splash tagline's look: light-to-deep gold with a dark edge, bevel and shadow (same font only).</summary>
        private static void GoldLettering(TextMeshProUGUI t)
        {
            var mat = Resources.Load<Material>("UI/Splash/SplashTagline");
            if (mat != null && t.font != null && mat.GetTexture(ShaderUtilities.ID_MainTex) == t.font.atlasTexture) t.fontSharedMaterial = mat;
            t.color = Color.white;
            t.enableVertexGradient = true;
            var top = new Color(1f, 0.9f, 0.6f);
            var bottom = new Color(0.8f, 0.56f, 0.22f);
            t.colorGradient = new VertexGradient(top, top, bottom, bottom);
        }

        private static Color WithAlpha(Color c, float a) { c.a = a; return c; }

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
    }
}
