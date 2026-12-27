using System.Collections.Generic;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lampara.Glossary
{
    public enum GlossaryTab
    {
        Characters,
        Artifacts
    }

    /// <summary>
    /// "El Libro del Saber": the open-book glossary of characters and artifacts.
    ///
    /// The whole book is built at runtime from the art references below (see Build), laid out in the
    /// book art's own pixel space so every element sits on the painted pages at any screen size.
    /// Left page: tabs, progress and the entry list. Right page: the selected entry.
    ///
    /// Readability: body text 36, labels 40, entry titles 56 (Mico's phone test). The book is scaled
    /// down to fit narrow screens, never up.
    ///
    /// Animations use unscaled time with a capped step, because the game is paused while the book is
    /// open and the first frame after a load can report seconds of delta time.
    /// </summary>
    public class GlossaryBook : MonoBehaviour
    {
        [Header("Art")]
        public Sprite bookSprite;          // Mico's open book (1800 x 874)
        public Sprite plaqueSprite;        // Quest Map kit plaque (title and tabs)
        public Sprite cardSprite;          // wide entry card
        public Sprite glowSprite;          // 9-sliced soft glow
        public Sprite pillSprite;          // 9-sliced dark pill with gold rim
        public Sprite lockSprite;
        public Sprite diamondSprite;
        public Sprite closeSprite;
        public Sprite portraitRingSprite;
        public Sprite circleMaskSprite;
        public Sprite artifactFrameSprite;

        [Header("Brass nameplates (Fix_DV, Codex T-015; empty = the old look)")]
        public Sprite bkTitle, bkTab, bkTabSelected, bkCard, bkCardSelected, bkCardLocked, bkRing, bkFrame, bkFrameSmall, bkPill, bkNew, bkDivider;
        public Color plateText = new Color(0.953f, 0.910f, 0.812f);          // F3E8CF cream on the dark plates
        public Color plateTextSoft = new Color(0.788f, 0.706f, 0.541f);      // C9B48A
        public Color plateTextOnGold = new Color(0.227f, 0.157f, 0.102f);   // 3A281A on the gold tab
        private bool Brass => bkCard != null && bkTab != null;

        [Header("Text")]
        public TMP_FontAsset font;
        public Material inkMaterial;       // dark ink on parchment
        public Material lightMaterial;     // light text on dark pills
        public string bookTitle = "El Libro del Saber";
        [Tooltip("The English under the Spanish title, like the other panels' ribbons (Fix_AT).")]
        public string bookSubtitle = "The Book of Knowledge";
        public string charactersTabLabel = "Personajes";
        public string artifactsTabLabel = "Artefactos";
        [Range(30, 44)] public float bodySize = 36f;
        [Range(34, 48)] public float labelSize = 40f;
        [Range(44, 72)] public float entryTitleSize = 56f;
        public Color ink = new Color(0.17f, 0.09f, 0.03f);
        public Color inkSoft = new Color(0.30f, 0.19f, 0.09f);
        public Color headingInk = new Color(0.36f, 0.12f, 0.06f);
        public Color gold = new Color(0.98f, 0.85f, 0.55f);
        public Color goldRule = new Color(0.72f, 0.52f, 0.18f);

        [Header("Sound (optional)")]
        public AudioClip openClip;
        public AudioClip closeClip;
        public AudioClip pageClip;

        [Header("Open / Close Animation")]
        [Tooltip("Book frames from closed to nearly open (e.g. closed, 20%, 50%, 80%). The fully open book is Book Sprite. Leave empty for a simple fade.")]
        public Sprite[] openingFrames = new Sprite[0];
        [Tooltip("Where the book sits inside each frame image, as a fraction of that image (x, y from bottom-left, width, height). Measured by the editor setup; used to line the frames up.")]
        public Rect[] openingFrameContent = new Rect[0];
        [Tooltip("Where the book sits inside Book Sprite, same units as above.")]
        public Rect bookSpriteContent = new Rect(0f, 0f, 1f, 1f);
        [Tooltip("Seconds the cover takes to swing open (closing uses 80% of this).")]
        [Range(0.2f, 1.5f)] public float flipDuration = 0.46f;

        [Header("Cover Flip (preferred over frames when all three are set)")]
        [Tooltip("6A: the right page block, drawn on the same canvas as the open book.")]
        public Sprite pageBlockSprite;
        [Tooltip("6B: the front cover lying on the right half, hinge on the centre line.")]
        public Sprite frontCoverSprite;
        [Tooltip("6C: the inside of the cover (left half of the open book).")]
        public Sprite insideCoverSprite;
        [Tooltip("Seconds the cover takes to swing open (closing uses 80% of this).")]
        [Range(0.3f, 1.5f)] public float coverFlipDuration = 0.62f;

        [Header("Page turn (Fix_DU)")]
        [Tooltip("On: choosing an entry or a tab turns the right page like paper (the old page is photographed from the screen and folds into the spine). Off: the old squeeze.")]
        public bool pageFlip = true;
        [Range(0.2f, 1.2f)] public float entryFlipSeconds = 0.46f;
        [Range(0.2f, 1.2f)] public float tabFlipSeconds = 0.58f;

        [Header("Book Sounds (empty slots use generated placeholders)")]
        public AudioClip claspClip;
        public AudioClip creakClip;
        public AudioClip rustleClip;
        public bool usePlaceholderSounds = true;
        [Range(0f, 1f)] public float soundVolume = 0.8f;

        [Header("Fit")]
        [Tooltip("Space kept between the book and the screen edges.")]
        public float screenMargin = 16f;

        // ── book art pixel space ──
        private const float ART_W = 1800f, ART_H = 874f;
        private const float BOOK_W = 1880f;                        // design units the art is drawn at
        private static readonly Vector2 FitSize = new Vector2(1900f, 1030f);
        private const float BOOK_Y = -40f;                          // leaves room for the title plaque above
        private const string SEEN_KEY = "Glossary_KnownUnlocked";
        // One list per account, so several players sharing a phone each get their own "Nuevo" badges.
        // Offline / not logged in (playerId 0) falls back to the plain key.
        private static string SeenKey => AuthManager.playerId > 0 ? SEEN_KEY + "_" + AuthManager.playerId : SEEN_KEY;
        private const float DimAlpha = 0.92f;   // URP linear colour space: lower values leave the scene behind too visible

        private static readonly string[] MainQuestNames =
        {
            "The Mask of Simoun", "Power and Education", "The Fuse is Lit", "Collapse and Consequences",
            "The Lamp Conspiracy", "The Fall of Simoun", "The Final Reckoning"
        };

        // built UI
        private bool built;
        private CanvasGroup rootGroup, fitGroup, detailGroup, listGroup;
        private Image dim, pageShade;
        private RectTransform fit, book, detailRoot;
        private ScrollRect listScroll, bodyScroll;
        private RectTransform charactersContent, artifactsContent, bodyContent;
        private Image tabCharGlow, tabArtGlow;
        private TextMeshProUGUI tabCharText, tabArtText, progressText;
        private RectTransform portraitHolder, artifactHolder;
        private RawImage portraitImage, artifactImage;
        private AspectRatioFitter portraitAspect, artifactAspect;
        private TextMeshProUGUI lockedMark, nameText, subText, pillText;
        private Image pillImage;
        private readonly List<GlossaryEntryButton> characterCards = new List<GlossaryEntryButton>();
        private readonly List<GlossaryEntryButton> artifactCards = new List<GlossaryEntryButton>();
        private readonly List<RectTransform> revealSections = new List<RectTransform>();
        private AudioSource audioSource;

        // state
        private enum Phase { Closed, Opening, Open, Closing }
        private Phase phase = Phase.Closed;
        private float phaseTime;
        private GlossaryTab tab = GlossaryTab.Characters;
        private GlossaryEntryButton selected;
        private readonly HashSet<string> knownUnlocked = new HashSet<string>();
        private bool hadSeenData;

        // page turn
        private enum Turn { None, Out, In, Capture, Flip }
        private Turn turn = Turn.None;
        private Coroutine flipRoutine;
        private RectTransform leafRoot;          // the turning leaf: hinged on the spine, drawn over the right page
        private RawImage leafFront;              // a photograph of the page that is turning away
        private GlossaryCoverPerspective leafPerspective;
        private Texture2D leafTex;
        private float flipLen;
        private float turnTime;
        private System.Action pendingSwap;
        private bool swapList;
        private float revealTime = -1f;
        private int listTopFrames, bodyTopFrames;   // re-apply "scroll to top" after the layout has settled

        // open/close flipbook
        private const float RISE = 0.16f, REVEAL = 0.22f, HIDE = 0.12f, DROP = 0.18f;
        private RectTransform frameLayer;
        private Image frameA, frameB;
        private CanvasGroup frameGroup, bookGroup;
        private Sprite[] frames;
        private Rect[] frameContent;
        private float frameContentHeight;
        private Vector2 frameContentCenter;
        private bool UseFrames => frames != null && frames.Length >= 2;

        // cover flip
        private RectTransform coverLayer, frontCover, insideCover;
        private Image frontCoverImg, insideCoverImg, pageBlockImg, pageShadow;
        private GlossaryCoverPerspective frontPerspective, insidePerspective;
        private CanvasGroup coverGroup;
        private readonly HashSet<string> soundsFired = new HashSet<string>();
        private bool UseCover => coverLayer != null;
        private const float C_RISE = 0.18f, C_DIP = 0.1f, C_LAND = 0.2f, C_REVEAL = 0.24f;
        private const float C_HIDE = 0.12f, C_DROP = 0.2f;

        public bool IsOpen => phase == Phase.Opening || phase == Phase.Open;

        /// <summary>
        /// The book currently on screen, so the inspect window can quiet the book's own close button
        /// while it covers it. Null once the book is destroyed.
        /// </summary>
        public static GlossaryBook Active { get; private set; }

        private Image closeButtonImage;

        /// <summary>
        /// Puts the book away while the inspect window covers it, and brings it back afterwards.
        /// The book is wider than that window, so its two pages used to stick out on either side with
        /// their lines cut in half, and its close button sat right beside the window's own.
        /// </summary>
        public void SetCoveredByWindow(bool covered)
        {
            if (rootGroup != null) rootGroup.alpha = covered ? 0f : 1f;
            if (closeButtonImage != null) closeButtonImage.gameObject.SetActive(!covered);
        }

        // ─────────────────────────────────────────────────────────── lifecycle

        private void Awake()
        {
            Active = this;
            Build();
        }

        private void OnDestroy()
        {
            if (Active == this) Active = null;
            if (leafTex != null) Destroy(leafTex);
            // A scene change can destroy the book while it's open: never leave the game paused.
            if (phase != Phase.Closed) GlossaryService.OnBookClosed();
            // ...nor the 3D stage (it lives across scenes) filming the last model into its 1024² picture every frame (Fix_EH)
            if (phase != Phase.Closed) GlossaryModelStage.ClearIfExists();
        }

        public void Open(GlossaryTab openTab)
        {
            Build();
            gameObject.SetActive(true);
            if (turn != Turn.None) FinishTurnNow();
            LoadKnownUnlocked();
            RefreshCards();
            SaveKnownUnlocked();
            ShowTab(openTab, animate: false);
            phase = Phase.Opening;
            phaseTime = 0f;
            rootGroup.interactable = false;
            soundsFired.Clear();
            SetCoveredByWindow(false);
            ApplyOpening(0f);
            Play(openClip);
        }

        public void Close()
        {
            if (phase == Phase.Closed || phase == Phase.Closing) return;
            phase = Phase.Closing;
            phaseTime = 0f;
            rootGroup.interactable = false;
            soundsFired.Clear();
            Play(closeClip);
        }

        private void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 1f / 15f);
            FitToScreen();

            if (phase == Phase.Opening)
            {
                phaseTime += dt;
                if (ApplyOpening(phaseTime)) { phase = Phase.Open; rootGroup.interactable = true; }
            }
            else if (phase == Phase.Closing)
            {
                phaseTime += dt;
                if (ApplyClosing(phaseTime))
                {
                    phase = Phase.Closed;
                    GlossaryModelStage.Instance.Clear();   // nothing to film while the book is shut
                    gameObject.SetActive(false);
                    GlossaryService.OnBookClosed();
                    return;
                }
            }

            UpdatePageTurn(dt);
            UpdateReveal(dt);
        }

        private void LateUpdate()
        {
            // On the first open the lists get their real height only after this frame's layout pass,
            // which can leave them part-way down. Snap back to the top for a couple of frames.
            if (listTopFrames > 0) { listTopFrames--; ScrollToTop(listScroll, rebuild: false); }
            if (bodyTopFrames > 0) { bodyTopFrames--; ScrollToTop(bodyScroll); }
        }

        /// <summary>Instant open (1) or closed (0) state, for previews and the first frame.</summary>
        private void ApplyOpenCloseVisuals(float p) => ApplyOpening(p >= 1f ? 999f : 0f);

        /// <summary>
        /// Opening: the closed book rises in, the cover swings open through the frames, then the page
        /// content fades in over the matching fully-open frame. Returns true when finished.
        /// </summary>
        private bool ApplyOpening(float t)
        {
            if (UseCover) return ApplyCoverOpening(t);
            dim.color = new Color(0f, 0f, 0f, DimAlpha * EaseOut(Mathf.Clamp01(t / 0.3f)));
            rootGroup.alpha = 1f;
            fitGroup.alpha = 1f;
            book.localScale = Vector3.one;
            book.anchoredPosition = new Vector2(0f, BOOK_Y);

            if (!UseFrames)
            {
                float p = Mathf.Clamp01(t / 0.45f);
                bookGroup.alpha = EaseOut(p);
                float sc = Mathf.LerpUnclamped(0.9f, 1f, EaseOutBack(p));
                book.localScale = new Vector3(sc, sc, 1f);
                book.anchoredPosition = new Vector2(0f, BOOK_Y - 40f * (1f - EaseOut(p)));
                return t >= 0.45f;
            }

            float rise = Mathf.Clamp01(t / RISE);
            float flip = Mathf.Clamp01((t - RISE) / flipDuration);
            float reveal = Mathf.Clamp01((t - RISE - flipDuration) / REVEAL);
            bool done = t >= RISE + flipDuration + REVEAL;

            frameLayer.gameObject.SetActive(!done);
            if (!done)
                ShowFrames((frames.Length - 1) * FlipCurve(flip), EaseOut(Mathf.Clamp01(t / 0.12f)),
                           -50f * (1f - EaseOut(rise)), Mathf.LerpUnclamped(0.9f, 1f, EaseOutBack(rise)));
            bookGroup.alpha = EaseOut(reveal);
            return done;
        }

        /// <summary>Closing: the page content fades, the cover swings shut through the frames, the book drops away.</summary>
        private bool ApplyClosing(float t)
        {
            if (UseCover) return ApplyCoverClosing(t);
            if (!UseFrames)
            {
                float p = 1f - Mathf.Clamp01(t / 0.28f);
                dim.color = new Color(0f, 0f, 0f, DimAlpha * EaseOut(p));
                bookGroup.alpha = EaseOut(p);
                float sc = Mathf.Lerp(0.94f, 1f, EaseOut(p));
                book.localScale = new Vector3(sc, sc, 1f);
                return t >= 0.28f;
            }

            float flipLen = flipDuration * 0.8f;
            float hide = Mathf.Clamp01(t / HIDE);
            float flip = Mathf.Clamp01((t - HIDE) / flipLen);
            float drop = Mathf.Clamp01((t - HIDE - flipLen) / DROP);

            frameLayer.gameObject.SetActive(true);
            bookGroup.alpha = 1f - EaseOut(hide);
            ShowFrames((frames.Length - 1) * (1f - FlipCurve(flip)), 1f - EaseIn(drop), -40f * EaseIn(drop), Mathf.Lerp(1f, 0.94f, EaseIn(drop)));
            float dimOut = Mathf.Clamp01((t - HIDE - flipLen * 0.4f) / (flipLen * 0.6f + DROP));
            dim.color = new Color(0f, 0f, 0f, DimAlpha * (1f - EaseIn(dimOut)));
            return t >= HIDE + flipLen + DROP;
        }

        /// <summary>Near-linear with soft ends, so the cover starts moving right away.</summary>
        private static float FlipCurve(float x) => Mathf.Lerp(x, EaseInOut(x), 0.35f);

        /// <summary>
        /// Shows frame position p (0 = closed .. last = fully open). While one frame crossfades into the next,
        /// the book outline morphs from the first frame's book to the second's, and both images are fitted to
        /// that shared outline, so the edges never show twice and the book reads as one object widening.
        /// </summary>
        private void ShowFrames(float p, float alpha, float yOffset, float scale)
        {
            int last = frames.Length - 1;
            p = Mathf.Clamp(p, 0f, last);
            int i = Mathf.Min(Mathf.FloorToInt(p), last);
            float f = p - i;

            if (i < last)
            {
                float blend = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((f - 0.2f) / 0.8f));
                Vector2 outline = Vector2.Lerp(BookOutline(i), BookOutline(i + 1), blend);
                ImageRectFor(i, outline, out Vector2 sizeA, out Vector2 posA);
                ImageRectFor(i + 1, outline, out Vector2 sizeB, out Vector2 posB);
                SetFrame(frameA, i, sizeA, posA, 1f);
                SetFrame(frameB, i + 1, sizeB, posB, blend);
            }
            else
            {
                ImageRectFor(i, BookOutline(i), out Vector2 size, out Vector2 pos);
                SetFrame(frameA, i, size, pos, 1f);
                frameB.enabled = false;
            }
            frameGroup.alpha = alpha;
            frameLayer.anchoredPosition = new Vector2(0f, BOOK_Y + yOffset);
            frameLayer.localScale = new Vector3(scale, scale, 1f);
        }

        /// <summary>The size of the book drawn in a frame, at the open book's height, keeping that frame's proportions.</summary>
        private Vector2 BookOutline(int index)
        {
            Sprite sp = frames[index];
            Rect c = frameContent[index];
            float aspect = (c.width * sp.rect.width) / Mathf.Max(1f, c.height * sp.rect.height);
            return new Vector2(frameContentHeight * aspect, frameContentHeight);
        }

        /// <summary>Where a frame image must be drawn so the book inside it fills the given outline, centred on the open book.</summary>
        private void ImageRectFor(int index, Vector2 outline, out Vector2 size, out Vector2 position)
        {
            Rect c = frameContent[index];
            size = new Vector2(outline.x / Mathf.Max(0.001f, c.width), outline.y / Mathf.Max(0.001f, c.height));
            var contentOffset = new Vector2((c.center.x - 0.5f) * size.x, (c.center.y - 0.5f) * size.y);
            position = frameContentCenter - contentOffset;
        }

        private void SetFrame(Image img, int index, Vector2 size, Vector2 position, float alpha)
        {
            img.enabled = alpha > 0.001f;
            if (!img.enabled) return;
            img.sprite = frames[index];
            img.rectTransform.sizeDelta = size;
            img.rectTransform.anchoredPosition = position;
            img.color = new Color(1f, 1f, 1f, alpha);
        }

        // ─────────────────────────────────────────────────────────── cover flip

        /// <summary>
        /// Opening with the layered book: the closed book rises in and dips slightly (anticipation), the
        /// cover swings open around the spine while the book slides to the centre and zooms in a touch,
        /// lands with a small overshoot, then the page content fades in. Returns true when finished.
        /// </summary>
        private bool ApplyCoverOpening(float t)
        {
            float flipLen = coverFlipDuration;
            float rise = Mathf.Clamp01(t / C_RISE);
            float dip = Mathf.Clamp01((t - C_RISE) / C_DIP);
            float flip = Mathf.Clamp01((t - C_RISE - C_DIP) / flipLen);
            float landStart = C_RISE + C_DIP + flipLen;
            float land = Mathf.Clamp01((t - landStart) / C_LAND);
            float reveal = Mathf.Clamp01((t - landStart + 0.06f) / C_REVEAL);
            bool done = t >= landStart + Mathf.Max(C_LAND, C_REVEAL - 0.06f);

            dim.color = new Color(0f, 0f, 0f, DimAlpha * EaseOut(Mathf.Clamp01(t / 0.3f)));
            rootGroup.alpha = 1f;
            fitGroup.alpha = 1f;
            book.localScale = Vector3.one;
            book.anchoredPosition = new Vector2(0f, BOOK_Y);

            // weight: rise in, dip before the cover lifts, zoom in while it swings, overshoot on landing
            float scale = Mathf.LerpUnclamped(0.9f, 1f, EaseOut(rise)) * (1f - 0.025f * Mathf.Sin(Mathf.PI * dip))
                          * Mathf.Lerp(0.96f, 1f, EaseOut(flip)) * (1f + 0.02f * Mathf.Sin(Mathf.PI * land));
            float y = -50f * (1f - EaseOut(rise));
            coverGroup.alpha = EaseOut(Mathf.Clamp01(t / 0.12f));
            SetCover(CoverAngle(flip), y, scale);
            bookGroup.alpha = EaseOut(reveal);

            if (dip > 0f) PlayOnce("clasp", claspClip, 0.9f);
            if (flip > 0f) PlayOnce("creak", creakClip, 0.8f);
            if (land > 0f) PlayOnce("rustle", rustleClip, 0.7f);

            coverLayer.gameObject.SetActive(!done);
            return done;
        }

        /// <summary>Closing: page content fades, the cover swings shut, the clasp clicks, the book drops away.</summary>
        private bool ApplyCoverClosing(float t)
        {
            float flipLen = coverFlipDuration * 0.8f;
            float hide = Mathf.Clamp01(t / C_HIDE);
            float flip = Mathf.Clamp01((t - C_HIDE) / flipLen);
            float drop = Mathf.Clamp01((t - C_HIDE - flipLen) / C_DROP);

            coverLayer.gameObject.SetActive(true);
            bookGroup.alpha = 1f - EaseOut(hide);
            float scale = Mathf.Lerp(1f, 0.96f, EaseInOut(flip)) * Mathf.Lerp(1f, 0.94f, EaseIn(drop));
            SetCover(CoverAngle(1f - flip), -40f * EaseIn(drop), scale);
            coverGroup.alpha = 1f - EaseIn(drop);
            float dimOut = Mathf.Clamp01((t - C_HIDE - flipLen * 0.4f) / (flipLen * 0.6f + C_DROP));
            dim.color = new Color(0f, 0f, 0f, DimAlpha * (1f - EaseIn(dimOut)));

            PlayOnce("rustle", rustleClip, 0.6f);
            if (flip > 0f) PlayOnce("creak", creakClip, 0.7f);
            if (flip >= 1f) PlayOnce("clasp", claspClip, 0.9f);
            return t >= C_HIDE + flipLen + C_DROP;
        }

        /// <summary>0..180 degrees; starts moving right away and settles softly (no dead time at either end).</summary>
        private static float CoverAngle(float x) => 180f * Mathf.Lerp(x, EaseInOut(x), 0.6f);

        /// <summary>
        /// Poses the layered book for a cover angle (0 = closed over the right half, 180 = open flat on the left).
        /// Front of the cover for the first half of the swing, its inside for the second. The book slides from
        /// the right half to the centre as it opens, so it always sits in the middle of the screen.
        /// </summary>
        private void SetCover(float angle, float yOffset, float scale)
        {
            float rad = angle * Mathf.Deg2Rad;
            float cos = Mathf.Cos(rad), sin = Mathf.Sin(rad);
            float open01 = (1f - cos) * 0.5f;
            float halfWidth = book.sizeDelta.x * 0.5f;

            coverLayer.anchoredPosition = new Vector2(-halfWidth * 0.5f * (1f - open01), BOOK_Y + yOffset);
            coverLayer.localScale = new Vector3(scale, scale, 1f);

            bool front = angle < 90f;
            frontCover.gameObject.SetActive(front);
            insideCover.gameObject.SetActive(!front);
            // edge-on the cover faces away from the light: darker in the middle of the swing
            float shade = Mathf.Lerp(1f, 0.55f, sin);
            if (front)
            {
                frontCover.localScale = new Vector3(Mathf.Max(0.001f, cos), 1f, 1f);
                frontCoverImg.color = new Color(shade, shade, shade, 1f);
                frontPerspective.SetLift(sin);
            }
            else
            {
                insideCover.localScale = new Vector3(Mathf.Max(0.001f, -cos), 1f, 1f);
                insideCoverImg.color = new Color(shade, shade, shade, 1f);
                insidePerspective.SetLift(sin);
            }
            // shadow the lifting cover throws across the right page, strongest while it is still over it
            float shadow = angle < 120f ? Mathf.Sin(Mathf.Clamp01(angle / 120f) * Mathf.PI) : 0f;
            pageShadow.color = new Color(0f, 0f, 0f, 0.45f * shadow);
        }

        private void PlayOnce(string key, AudioClip clip, float volume)
        {
            if (clip == null || !soundsFired.Add(key)) return;
            if (audioSource == null)
            {
                audioSource = gameObject.AddComponent<AudioSource>();
                audioSource.playOnAwake = false;
                audioSource.ignoreListenerPause = true;
            }
            audioSource.PlayOneShot(clip, volume * soundVolume);
        }

        private void BuildCoverFlip()
        {
            if (pageBlockSprite == null || frontCoverSprite == null || insideCoverSprite == null) return;

            coverLayer = NewRect("CoverFlip", fit);
            coverLayer.sizeDelta = book.sizeDelta;
            coverLayer.anchoredPosition = new Vector2(0f, BOOK_Y);
            coverLayer.SetSiblingIndex(book.GetSiblingIndex());   // under the book, so the page content fades in over it
            coverGroup = GetOrAdd<CanvasGroup>(coverLayer.gameObject);
            coverGroup.blocksRaycasts = false;
            float halfW = book.sizeDelta.x * 0.5f, h = book.sizeDelta.y;

            // right half (page block) and the cover halves, all hinged on the spine at the centre
            pageBlockImg = NewImage("PageBlock", coverLayer, HalfSprite(pageBlockSprite, right: true), Color.white);
            PlaceHalf(pageBlockImg.rectTransform, right: true, halfW, h);

            var shadowTex = new Texture2D(64, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int x = 0; x < 64; x++) shadowTex.SetPixel(x, 0, new Color(1f, 1f, 1f, Mathf.Pow(1f - x / 63f, 1.6f)));
            shadowTex.Apply(false, true);
            pageShadow = NewImage("PageShadow", coverLayer, Sprite.Create(shadowTex, new Rect(0, 0, 64, 1), new Vector2(0f, 0.5f), 100f), new Color(0f, 0f, 0f, 0f));
            pageShadow.rectTransform.pivot = new Vector2(0f, 0.5f);
            pageShadow.rectTransform.sizeDelta = new Vector2(halfW * 0.8f, h * 0.9f);
            pageShadow.rectTransform.anchoredPosition = Vector2.zero;

            insideCoverImg = NewImage("InsideCover", coverLayer, HalfSprite(insideCoverSprite, right: false), Color.white);
            insideCover = insideCoverImg.rectTransform;
            PlaceHalf(insideCover, right: false, halfW, h);
            insidePerspective = insideCover.gameObject.AddComponent<GlossaryCoverPerspective>();
            insidePerspective.hingeOnLeft = false;

            frontCoverImg = NewImage("FrontCover", coverLayer, HalfSprite(frontCoverSprite, right: true), Color.white);
            frontCover = frontCoverImg.rectTransform;
            PlaceHalf(frontCover, right: true, halfW, h);
            frontPerspective = frontCover.gameObject.AddComponent<GlossaryCoverPerspective>();
            frontPerspective.hingeOnLeft = true;

            if (usePlaceholderSounds)
            {
                if (claspClip == null) claspClip = GlossarySfx.Clasp();
                if (creakClip == null) creakClip = GlossarySfx.Creak();
                if (rustleClip == null) rustleClip = GlossarySfx.Rustle();
                // Fix_EK: the cover opening / closing (the real files; empty = silent as before)
                if (openClip == null) openClip = Lampara.FX.SfxFiles.Get("Sfx_BookOpen");
                if (closeClip == null) closeClip = Lampara.FX.SfxFiles.Get("Sfx_BookClose");
            }
            coverLayer.gameObject.SetActive(false);
        }

        /// <summary>The left or right half of a full-book image, cut at the spine (the image's centre line).</summary>
        private static Sprite HalfSprite(Sprite full, bool right)
        {
            Rect r = full.rect;
            float half = r.width * 0.5f;
            var rect = right ? new Rect(r.x + half, r.y, r.width - half, r.height) : new Rect(r.x, r.y, half, r.height);
            return Sprite.Create(full.texture, rect, new Vector2(right ? 0f : 1f, 0.5f), full.pixelsPerUnit, 0, SpriteMeshType.FullRect);
        }

        private static void PlaceHalf(RectTransform rt, bool right, float halfWidth, float height)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(right ? 0f : 1f, 0.5f);
            rt.sizeDelta = new Vector2(halfWidth, height);
            rt.anchoredPosition = Vector2.zero;
        }

        private void FitToScreen()
        {
            var area = ((RectTransform)transform).rect.size;
            if (area.x <= 1f || area.y <= 1f) return;
            float scale = Mathf.Min(1f, (area.x - screenMargin * 2f) / FitSize.x, (area.y - screenMargin * 2f) / FitSize.y);
            fit.localScale = new Vector3(scale, scale, 1f);
        }

        // ─────────────────────────────────────────────────────────── tabs, lists, selection

        private void ShowTab(GlossaryTab newTab, bool animate)
        {
            void Apply()
            {
                tab = newTab;
                bool chars = tab == GlossaryTab.Characters;
                charactersContent.gameObject.SetActive(chars);
                artifactsContent.gameObject.SetActive(!chars);
                listScroll.content = chars ? charactersContent : artifactsContent;
                ScrollToTop(listScroll, rebuild: false);   // the ~70-card list: skip the costly forced layout
                listTopFrames = 2;
                tabCharGlow.enabled = chars;
                tabArtGlow.enabled = !chars;
                if (Brass) { BrassTab(tabCharText, chars); BrassTab(tabArtText, !chars); }
                else if (Lampara.UI.ButtonPlate.Ready)   // Fix_DD: the open tab gets the warm plate
                {
                    Lampara.UI.ButtonPlate.SetVariant(tabCharText.transform.parent.GetComponent<Image>(), tabCharText, primary: chars);
                    Lampara.UI.ButtonPlate.SetVariant(tabArtText.transform.parent.GetComponent<Image>(), tabArtText, primary: !chars);
                }
                else
                {
                    tabCharText.color = chars ? ink : inkSoft;
                    tabArtText.color = chars ? inkSoft : ink;
                }
                tabCharText.transform.parent.localScale = Vector3.one * (chars ? 1.04f : 0.96f);
                tabArtText.transform.parent.localScale = Vector3.one * (chars ? 0.96f : 1.04f);
                var cards = chars ? characterCards : artifactCards;
                int unlocked = 0;
                foreach (var c in cards) if (c.Unlocked) unlocked++;
                progressText.text = $"{unlocked} / {cards.Count} discovered";
                var first = cards.Find(c => c.Unlocked) ?? (cards.Count > 0 ? cards[0] : null);
                ShowEntry(first);
            }

            if (!animate) { Apply(); return; }
            if (newTab == tab) return;
            Play(PageTurnClip());
            StartPageTurn(Apply, listToo: true);
        }

        // Fix_DV: the open tab is the gold plaque with dark lettering, the other the dark wood one with cream lettering
        private void BrassTab(TextMeshProUGUI text, bool open)
        {
            var img = text.transform.parent.GetComponent<Image>();
            img.sprite = open && bkTabSelected != null ? bkTabSelected : bkTab;
            text.color = open ? plateTextOnGold : plateText;
            text.fontSharedMaterial = open ? inkMaterial : lightMaterial;
        }

        public void OnCardClicked(GlossaryEntryButton card)
        {
            if (phase != Phase.Open || card == null) return;
            // With everything unlocked in the editor, reading a card would earn knowledge achievements for the
            // account that is logged in, so it isn't counted.
            if (card.Unlocked && !GlossaryUnlocks.UnlockAllInEditor) Lampara.Achievements.AchievementService.ReportGlossaryEntryRead(card.Key);
            if (!card.Unlocked) card.Shake();
            if (card == selected) return;
            Play(PageTurnClip());
            StartPageTurn(() => ShowEntry(card), listToo: false);
        }

        private void ShowEntry(GlossaryEntryButton card)
        {
            if (selected != null) selected.SetSelected(false);
            selected = card;
            if (card == null) return;
            card.SetSelected(true);
            if (card.Unlocked && card.IsNew) { card.IsNew = false; }

            foreach (var s in revealSections)
            {
                if (s == null) continue;
                if (Application.isPlaying) Destroy(s.gameObject); else DestroyImmediate(s.gameObject);   // editor previews
            }
            revealSections.Clear();

            if (card.IsCharacter) ShowCharacter(card);
            else ShowArtifact(card);

            ScrollToTop(bodyScroll);
            bodyTopFrames = 2;
            revealTime = 0f;
            UpdateReveal(0f);
        }

        private void ShowCharacter(GlossaryEntryButton card)
        {
            var c = card.CharacterData;
            portraitHolder.gameObject.SetActive(true);
            artifactHolder.gameObject.SetActive(false);
            SetPicture(portraitImage, portraitAspect, GlossaryData.LoadCharacterPortrait(c), crop: false);

            if (!card.Unlocked)
            {
                ShowLockedPage(portraitImage, c.firstAppearance, c.unlockAt);
                return;
            }
            portraitImage.color = Color.white;
            lockedMark.gameObject.SetActive(false);
            if (GlossaryModelLibrary.ModelReady(c))
            {
                ShowModel(portraitImage, portraitAspect, GlossaryModelLibrary.ModelFor(c), () => GlossaryModelViewer.ShowCharacter(c), headShot: true,
                          materialOverride: GlossaryModelLibrary.MaterialFor(c));
            }
            else
            {
                // not loaded yet (Fix_AY): the portrait stays while this one model loads in the background, then the
                // model takes its place if the reader is still on this page
                ShowModel(portraitImage, portraitAspect, null, null);
                GlossaryModelLibrary.RequestModel(c, model =>
                {
                    if (this == null || !isActiveAndEnabled || selected != card || model == null) return;
                    ShowModel(portraitImage, portraitAspect, model, () => GlossaryModelViewer.ShowCharacter(c), headShot: true,
                              materialOverride: GlossaryModelLibrary.MaterialFor(c));
                });
            }
            nameText.text = c.displayName;
            subText.text = c.role;
            SetPill(QuestLabel(c.firstAppearance, c.unlockAt));

            AddSection("Introduction", c.shortIntro);
            AddSection("Backstory", GlossaryUnlocks.GetSafeBackstory(c));
            if (!string.IsNullOrEmpty(c.gameNote)) AddSection("Notes", c.gameNote.Replace("→", "›"));
        }

        private void ShowArtifact(GlossaryEntryButton card)
        {
            var a = card.ArtifactData;
            portraitHolder.gameObject.SetActive(false);
            artifactHolder.gameObject.SetActive(true);
            SetPicture(artifactImage, artifactAspect, GlossaryData.LoadArtifactIcon(a), crop: true);

            if (!card.Unlocked)
            {
                ShowLockedPage(artifactImage, a.firstAppearance, "", artifact: true);
                return;
            }
            artifactImage.color = Color.white;
            lockedMark.gameObject.SetActive(false);
            ShowModel(artifactImage, artifactAspect, GlossaryModelLibrary.ModelFor(a), () => GlossaryModelViewer.ShowArtifact(a));
            nameText.text = a.displayName;
            subText.text = a.number > 0 ? $"Artifact No. {a.number}" : "Tutorial Artifact";
            SetPill(QuestLabel(a.firstAppearance, ""));

            AddSection("Description", a.description);
            AddSection("Mastery", a.mastery);
            if (a.clues != null && a.clues.Count > 0)
            {
                var lines = new System.Text.StringBuilder();
                foreach (var clue in a.clues) lines.Append("•  ").Append(clue).Append('\n');
                AddSection("Clues", lines.ToString().TrimEnd('\n'));
            }
        }

        private void ShowLockedPage(RawImage picture, string firstAppearance, string unlockAt, bool artifact = false)
        {
            picture.color = new Color(0.08f, 0.05f, 0.03f, 1f);
            lockedMark.gameObject.SetActive(true);
            lockedMark.transform.SetParent(picture.transform.parent.parent, false);
            nameText.text = "???";
            subText.text = "Not yet discovered";
            string where = QuestTag(string.IsNullOrEmpty(firstAppearance) ? unlockAt : firstAppearance);
            SetPill(string.IsNullOrEmpty(where) ? "Locked" : (artifact ? $"Found in {where}" : $"Unlocks in {where}"));
            // an artifact opens when it is recorded in the Codex (Fix_BS)
            AddSection("", artifact ? "Find it in the AR hunt, examine every clue and record it in the Codex."
                                    : "Continue your journey to learn more.");
        }

        private void RefreshCards()
        {
            foreach (var card in characterCards)
            {
                bool unlocked = GlossaryUnlocks.IsCharacterUnlocked(card.CharacterData);
                card.SetState(unlocked, unlocked && hadSeenData && !knownUnlocked.Contains(card.Key));
                if (unlocked) knownUnlocked.Add(card.Key);
            }
            foreach (var card in artifactCards)
            {
                bool unlocked = GlossaryUnlocks.IsArtifactUnlocked(card.ArtifactData);
                card.SetState(unlocked, unlocked && hadSeenData && !knownUnlocked.Contains(card.Key));
                if (unlocked) knownUnlocked.Add(card.Key);
            }
        }

        private void LoadKnownUnlocked()
        {
            knownUnlocked.Clear();
            hadSeenData = PlayerPrefs.HasKey(SeenKey);
            foreach (var id in PlayerPrefs.GetString(SeenKey, "").Split('|'))
                if (!string.IsNullOrEmpty(id)) knownUnlocked.Add(id);
        }

        private void SaveKnownUnlocked()
        {
            if (GlossaryUnlocks.UnlockAllInEditor) return;   // don't mark real progress as "seen" while testing
            PlayerPrefs.SetString(SeenKey, string.Join("|", knownUnlocked));
            PlayerPrefs.Save();
        }

        // ─────────────────────────────────────────────────────────── animations

        private void StartPageTurn(System.Action swap, bool listToo)
        {
            if (turn != Turn.None) FinishTurnNow();   // finish an interrupted turn at once
            pendingSwap = swap;
            swapList = listToo;
            turnTime = 0f;
            if (pageFlip && Application.isPlaying && isActiveAndEnabled && phase == Phase.Open)
            {
                turn = Turn.Capture;
                flipRoutine = StartCoroutine(CaptureAndFlip());
                return;
            }
            turn = Turn.Out;
        }

        /// <summary>Ends a turn that is still going: the new page is shown, the leaf is put away.</summary>
        private void FinishTurnNow()
        {
            if (flipRoutine != null) { StopCoroutine(flipRoutine); flipRoutine = null; }
            if (pendingSwap != null) { var s = pendingSwap; pendingSwap = null; s(); }
            HideLeaf();
            turn = Turn.None;
            SetTurnVisual(1f);
            if (listGroup != null) listGroup.alpha = 1f;
        }

        // Fix_DU: a real page turn. The right page is photographed from the screen at the end of the frame, the new
        // entry is built underneath, and the photograph (the "leaf") turns on the spine and folds away: it narrows
        // towards the spine, its free edge lifts towards the reader (a little perspective), it darkens as it goes
        // and throws a soft shade on the new page. If the photograph cannot be taken, the old squeeze is used.
        private System.Collections.IEnumerator CaptureAndFlip()
        {
            yield return new WaitForEndOfFrame();
            bool ok = CaptureLeaf();
            var s = pendingSwap;
            pendingSwap = null;
            if (s != null) s();
            flipRoutine = null;
            if (!ok)
            {
                turn = Turn.In;
                turnTime = 0f;
                SetTurnVisual(0.05f);
                yield break;
            }
            flipLen = swapList ? tabFlipSeconds : entryFlipSeconds;
            if (swapList && listGroup != null) listGroup.alpha = 0.25f;
            turn = Turn.Flip;
            turnTime = 0f;
            UpdateFlip(0f);
        }

        private bool CaptureLeaf()
        {
            if (pageShade == null || pageShade.canvas == null) return false;
            var canvas = pageShade.canvas;
            Camera cam = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            var c = new Vector3[4];
            pageShade.rectTransform.GetWorldCorners(c);
            Vector2 a = RectTransformUtility.WorldToScreenPoint(cam, c[0]);
            Vector2 d = RectTransformUtility.WorldToScreenPoint(cam, c[2]);
            int x = Mathf.Clamp(Mathf.RoundToInt(Mathf.Min(a.x, d.x)), 0, Mathf.Max(0, Screen.width - 2));
            int y = Mathf.Clamp(Mathf.RoundToInt(Mathf.Min(a.y, d.y)), 0, Mathf.Max(0, Screen.height - 2));
            int w = Mathf.Clamp(Mathf.RoundToInt(Mathf.Abs(d.x - a.x)), 2, Screen.width - x);
            int h = Mathf.Clamp(Mathf.RoundToInt(Mathf.Abs(d.y - a.y)), 2, Screen.height - y);
            if (w < 32 || h < 32) return false;
            if (leafTex == null || leafTex.width != w || leafTex.height != h)
            {
                if (leafTex != null) Destroy(leafTex);
                leafTex = new Texture2D(w, h, TextureFormat.RGB24, false);
                leafTex.wrapMode = TextureWrapMode.Clamp;
            }
            leafTex.ReadPixels(new Rect(x, y, w, h), 0, 0, false);
            leafTex.Apply(false);
            EnsureLeaf();
            leafFront.texture = leafTex;
            leafFront.color = Color.white;
            leafRoot.localScale = Vector3.one;
            leafPerspective.SetLift(0f);
            leafRoot.gameObject.SetActive(true);
            return true;
        }

        private void EnsureLeaf()
        {
            if (leafRoot != null) return;
            var src = pageShade.rectTransform;
            leafRoot = NewRect("PageLeaf", book);
            leafRoot.anchorMin = src.anchorMin;
            leafRoot.anchorMax = src.anchorMax;
            leafRoot.sizeDelta = src.sizeDelta;
            leafRoot.pivot = src.pivot;
            leafRoot.anchoredPosition = src.anchoredPosition;
            // hinge on the left edge (the spine) without moving the leaf
            var hinge = new Vector2(0f, src.pivot.y);
            leafRoot.anchoredPosition += new Vector2((hinge.x - src.pivot.x) * src.rect.width, 0f);
            leafRoot.pivot = hinge;
            leafRoot.SetSiblingIndex(src.GetSiblingIndex() + 1);
            var front = NewRect("Front", leafRoot);
            Stretch(front);
            leafFront = front.gameObject.AddComponent<RawImage>();
            leafFront.raycastTarget = false;
            leafPerspective = front.gameObject.AddComponent<GlossaryCoverPerspective>();
            leafPerspective.hingeOnLeft = true;
            leafPerspective.maxStretch = 0.07f;
            leafPerspective.columns = 16;
        }

        private void HideLeaf()
        {
            if (leafRoot != null) leafRoot.gameObject.SetActive(false);
        }

        private void UpdateFlip(float dt)
        {
            turnTime += dt;
            float p = Mathf.Clamp01(turnTime / Mathf.Max(0.05f, flipLen));
            float a = Mathf.Clamp01(Mathf.Lerp(p, EaseInOut(p), 0.3f));       // lifts at once, sweeps through the middle
            float angle = a * Mathf.PI * 0.5f;
            if (leafRoot != null)
            {
                leafRoot.localScale = new Vector3(Mathf.Max(0.001f, Mathf.Cos(angle)), 1f, 1f);
                leafPerspective.SetLift(Mathf.Sin(angle));
                float g = Mathf.Lerp(1f, 0.5f, Mathf.Pow(a, 1.2f));              // darker as it turns away
                leafFront.color = new Color(g, g * 0.97f, g * 0.93f, 1f);
            }
            pageShade.color = new Color(0.10f, 0.05f, 0.02f, 0.30f * Mathf.Sin(a * Mathf.PI));
            if (swapList && listGroup != null) listGroup.alpha = Mathf.Lerp(0.25f, 1f, EaseOut(p));
            if (p >= 1f)
            {
                HideLeaf();
                turn = Turn.None;
                SetTurnVisual(1f);
                if (listGroup != null) listGroup.alpha = 1f;
            }
        }

        private void UpdatePageTurn(float dt)
        {
            if (turn == Turn.None || turn == Turn.Capture) return;
            if (turn == Turn.Flip) { UpdateFlip(dt); return; }
            turnTime += dt;
            const float outLen = 0.14f, inLen = 0.22f;
            if (turn == Turn.Out)
            {
                float p = Mathf.Clamp01(turnTime / outLen);
                SetTurnVisual(1f - EaseIn(p));
                if (p >= 1f)
                {
                    pendingSwap?.Invoke();
                    pendingSwap = null;
                    turn = Turn.In;
                    turnTime = 0f;
                }
            }
            else
            {
                float p = Mathf.Clamp01(turnTime / inLen);
                SetTurnVisual(EaseOut(p));
                if (p >= 1f) { turn = Turn.None; SetTurnVisual(1f); }
            }
        }

        private void SetTurnVisual(float open)
        {
            detailRoot.localScale = new Vector3(Mathf.Max(0.001f, open), 1f, 1f);
            detailGroup.alpha = Mathf.Clamp01(open * 1.4f);
            pageShade.color = new Color(0.12f, 0.06f, 0.02f, 0.35f * (1f - open));
            if (swapList) listGroup.alpha = Mathf.Clamp01(0.25f + 0.75f * open);
        }

        private void UpdateReveal(float dt)
        {
            if (revealTime < 0f) return;
            revealTime += dt;
            bool done = true;
            for (int i = 0; i < revealSections.Count; i++)
            {
                var s = revealSections[i];
                if (s == null) continue;
                float p = Mathf.Clamp01((revealTime - 0.06f * i) / 0.3f);
                if (p < 1f) done = false;
                s.GetComponent<CanvasGroup>().alpha = EaseOut(p);   // fade only: the layout group owns positions
            }
            if (done) revealTime = -1f;
        }

        /// <summary>Fix_EK: the page that turns: the Inspector clip, else one of three real variations (none = silent as before).</summary>
        private AudioClip PageTurnClip() => pageClip != null ? pageClip : Lampara.FX.SfxFiles.Pick("Sfx_PageTurn_1", "Sfx_PageTurn_2", "Sfx_PageTurn_3");

        private void Play(AudioClip clip)
        {
            if (clip == null) return;
            if (audioSource == null)
            {
                audioSource = gameObject.AddComponent<AudioSource>();
                audioSource.playOnAwake = false;
                audioSource.ignoreListenerPause = true;
            }
            audioSource.PlayOneShot(clip);
        }

        // ─────────────────────────────────────────────────────────── building

        /// <summary>Builds the book once. Public so the editor can build it for previews.</summary>
        public void Build()
        {
            if (built) return;
            built = true;

            var root = (RectTransform)transform;
            rootGroup = GetOrAdd<CanvasGroup>(gameObject);

            dim = NewImage("Dim", root, null, new Color(0f, 0f, 0f, DimAlpha));
            Stretch(dim.rectTransform);
            dim.raycastTarget = true;

            fit = NewRect("Fit", root);
            fit.sizeDelta = FitSize;
            fitGroup = GetOrAdd<CanvasGroup>(fit.gameObject);

            // flipbook frames sit under the book: the open book content fades in over the last frame
            frameLayer = NewRect("OpeningFrames", fit);
            frameLayer.sizeDelta = Vector2.zero;
            frameLayer.anchoredPosition = new Vector2(0f, BOOK_Y);
            frameGroup = GetOrAdd<CanvasGroup>(frameLayer.gameObject);
            frameGroup.blocksRaycasts = false;
            frameA = NewImage("FrameA", frameLayer, null, Color.white);
            frameB = NewImage("FrameB", frameLayer, null, Color.white);

            float k = BOOK_W / ART_W;
            var bookImg = NewImage("Book", fit, bookSprite, Color.white);
            book = bookImg.rectTransform;
            book.sizeDelta = new Vector2(BOOK_W, ART_H * k);
            book.anchoredPosition = new Vector2(0f, BOOK_Y);
            bookImg.raycastTarget = true;   // taps on the book never fall through to the dim
            bookGroup = GetOrAdd<CanvasGroup>(book.gameObject);

            var frameList = new List<Sprite>();
            var contentList = new List<Rect>();
            for (int i = 0; openingFrames != null && i < openingFrames.Length; i++)
            {
                if (openingFrames[i] == null) continue;
                frameList.Add(openingFrames[i]);
                contentList.Add(openingFrameContent != null && i < openingFrameContent.Length ? openingFrameContent[i] : new Rect(0f, 0f, 1f, 1f));
            }
            if (frameList.Count > 0)
            {
                frameList.Add(bookSprite);
                contentList.Add(bookSpriteContent);
            }
            frames = frameList.ToArray();
            frameContent = contentList.ToArray();
            frameContentHeight = bookSpriteContent.height * book.sizeDelta.y;
            frameContentCenter = new Vector2((bookSpriteContent.center.x - 0.5f) * book.sizeDelta.x, (bookSpriteContent.center.y - 0.5f) * book.sizeDelta.y);
            frameLayer.gameObject.SetActive(false);
            BuildCoverFlip();

            BuildLeftPage();
            BuildRightPage();

            // title plaque over the top of the spine
            var plaque = NewImage("TitlePlaque", book, bkTitle != null ? bkTitle : plaqueSprite, Color.white);
            if (bkTitle != null) Place(plaque.rectTransform, 900f, -4f, 520f, 156f);   // Fix_DV: the new plaque has no clear margins, so it is drawn a little smaller
            else Place(plaque.rectTransform, 900f, 6f, 600f, 180f);
            // Fix_FM: one title in the text language ("The Book of Knowledge"; LocRunner translates it), no second line
            var title = NewText("Title", plaque.rectTransform, "The Book of Knowledge", 48f, bkTitle != null ? gold : ink, bkTitle != null ? lightMaterial : inkMaterial);
            bool subtitled = false;
            if (bkTitle != null) Stretch(title.rectTransform, new Vector4(84f, 16f, 84f, subtitled ? 66f : 22f));   // the new plaque is 156 high, not 180
            else Stretch(title.rectTransform, new Vector4(70f, subtitled ? 12f : 18f, 70f, subtitled ? 74f : 22f));
            Fit(title, 34f, subtitled ? 44f : 52f, wrap: false);
            if (subtitled)
            {
                var sub = NewText("Subtitle", plaque.rectTransform, bookSubtitle, 26f, bkTitle != null ? plateText : ink, bkTitle != null ? lightMaterial : inkMaterial);
                if (bkTitle != null) Stretch(sub.rectTransform, new Vector4(110f, 88f, 110f, 22f));   // Fix_ED: a little taller
                else Stretch(sub.rectTransform, new Vector4(100f, 98f, 100f, 42f));
                Fit(sub, 28f, 29f, wrap: false);   // Fix_ED: was 20-26 (9.6 sp on a phone)
            }

            // close button at the top-right corner
            var close = NewImage("CloseButton", book, closeSprite, Color.white);
            closeButtonImage = close;
            Place(close.rectTransform, 1735f, 58f, 116f, 116f);
            close.raycastTarget = true;
            var closeBtn = close.gameObject.AddComponent<Button>();
            closeBtn.transition = Selectable.Transition.None;
            closeBtn.onClick.AddListener(Close);
            close.gameObject.AddComponent<GlossaryPressScale>();

            BuildCards();
            SetTurnVisual(1f);
        }

        private void BuildLeftPage()
        {
            // tabs
            tabCharGlow = BuildTab("Tab_Personajes", "Characters", 175f, 500f, out tabCharText, GlossaryTab.Characters);   // Fix_FM: English source, translated on screen
            tabArtGlow = BuildTab("Tab_Artefactos", "Artifacts", 520f, 845f, out tabArtText, GlossaryTab.Artifacts);

            progressText = NewText("Progress", book, "", bodySize, inkSoft, inkMaterial);
            PlacePx(progressText.rectTransform, 170f, 170f, 850f, 218f);
            progressText.fontStyle = FontStyles.Italic;

            // Fix_GX: the Fun Facts plate beside the progress line opens every fun fact found so far
            if (Lampara.Quests.FunFacts.All.Count > 0)
            {
                PlacePx(progressText.rectTransform, 170f, 170f, 630f, 218f);
                var plate = NewImage("FunFactsPlate", book, bkPill != null ? bkPill : pillSprite, Color.white);
                plate.type = Image.Type.Sliced;
                plate.pixelsPerUnitMultiplier = bkPill != null ? 2f : 1.4f;
                PlacePx(plate.rectTransform, 640f, 164f, 862f, 222f);
                plate.raycastTarget = true;
                var plateBtn = plate.gameObject.AddComponent<Button>();
                plateBtn.transition = Selectable.Transition.None;
                plateBtn.onClick.AddListener(() => { if (phase == Phase.Open) Lampara.Quests.FunFacts.ShowBookPage(); });
                plate.gameObject.AddComponent<GlossaryPressScale>();
                var funFactsLabel = NewText("Label", plate.rectTransform, "Fun Facts", 30f, gold, lightMaterial);   // English source, translated on screen
                Stretch(funFactsLabel.rectTransform, new Vector4(22f, 4f, 22f, 8f));
                Fit(funFactsLabel, 24f, 30f, wrap: false);
            }

            var rule = NewImage("ProgressRule", book, null, new Color(goldRule.r, goldRule.g, goldRule.b, 0.8f));
            PlacePx(rule.rectTransform, 200f, 224f, 820f, 227f);

            listScroll = NewScroll("EntryList", book, 150f, 234f, 872f, 742f, out RectTransform viewport);
            listGroup = GetOrAdd<CanvasGroup>(viewport.gameObject);
            charactersContent = NewListContent("Characters", viewport);
            artifactsContent = NewListContent("Artifacts", viewport);
        }

        private Image BuildTab(string name, string label, float x0, float x1, out TextMeshProUGUI text, GlossaryTab target)
        {
            var glow = NewImage(name + "_Glow", book, glowSprite, new Color(1f, 0.8f, 0.3f, 1f));
            glow.type = Image.Type.Sliced;
            glow.pixelsPerUnitMultiplier = 2.2f;   // the glow's 96 px border would otherwise swallow the whole tab
            PlacePx(glow.rectTransform, x0 - 34f, 42f, x1 + 34f, 190f);
            var tabImg = NewImage(name, book, Brass ? bkTab : plaqueSprite, Color.white);
            // Fix_DD: the button plate fills its rect, so the tab is drawn at 86.8 x 92.4 % of the old plaque's box (the
            // proportion Mico approved on the login buttons); the old plaque art had clear margins around its shape
            float insetX = (x1 - x0) * 0.066f;
            PlacePx(tabImg.rectTransform, x0 + insetX, 66f + 3.8f, x1 - insetX, 166f - 3.8f);
            tabImg.raycastTarget = true;
            var btn = tabImg.gameObject.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() => { if (phase == Phase.Open) ShowTab(target, animate: true); });
            tabImg.gameObject.AddComponent<GlossaryPressScale>();
            text = NewText("Label", tabImg.rectTransform, label, labelSize, ink, inkMaterial);
            Stretch(text.rectTransform, new Vector4(40f, 10f, 40f, 14f));
            Fit(text, 34f, labelSize, wrap: false);
            if (!Brass) Lampara.UI.ButtonPlate.Style(tabImg, text, primary: false);   // ShowTab makes the open tab primary
            return glow;
        }

        private void BuildRightPage()
        {
            detailRoot = NewRect("Detail", book);
            PlacePx(detailRoot, 915f, 60f, 1680f, 752f);
            // pivot at the spine so the page folds from the middle of the book
            Vector2 size = detailRoot.sizeDelta, pos = detailRoot.anchoredPosition;
            detailRoot.pivot = new Vector2(0f, 0.5f);
            detailRoot.anchoredPosition = pos - new Vector2(size.x * 0.5f, 0f);
            detailGroup = GetOrAdd<CanvasGroup>(detailRoot.gameObject);

            pageShade = NewImage("PageShade", book, null, new Color(0f, 0f, 0f, 0f));
            PlacePx(pageShade.rectTransform, 905f, 50f, 1690f, 760f);

            // detail-local pixel helper: art px relative to the detail rect's top-left (915, 60)
            float k = BOOK_W / ART_W;
            RectTransform D(string n, float x0, float y0, float x1, float y1)
            {
                var r = NewRect(n, detailRoot);
                r.anchorMin = r.anchorMax = new Vector2(0f, 1f);
                r.pivot = new Vector2(0.5f, 0.5f);
                r.sizeDelta = new Vector2((x1 - x0) * k, (y1 - y0) * k);
                r.anchoredPosition = new Vector2((x0 + x1) * 0.5f * k, -(y0 + y1) * 0.5f * k);
                return r;
            }

            // portrait (characters)
            portraitHolder = D("Portrait", 40f, 18f, 270f, 248f);
            var mask = NewImage("Mask", portraitHolder, circleMaskSprite, Color.white);
            float maskInset = bkRing != null ? 13f : 16f;
            Stretch(mask.rectTransform, new Vector4(maskInset, maskInset, maskInset, maskInset));
            mask.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            portraitImage = NewRaw("Picture", mask.rectTransform, out portraitAspect);
            var bg = NewImage("Backdrop", mask.rectTransform, null, new Color(0.84f, 0.74f, 0.55f));
            bg.transform.SetAsFirstSibling();
            Stretch(bg.rectTransform);
            var ring = NewImage("Ring", portraitHolder, bkRing != null ? bkRing : portraitRingSprite, Color.white);
            Stretch(ring.rectTransform);

            // picture (artifacts)
            artifactHolder = D("ArtifactPicture", 32f, 14f, 282f, 252f);
            var frame = NewImage("Frame", artifactHolder, bkFrame != null ? bkFrame : artifactFrameSprite, Color.white);
            Stretch(frame.rectTransform);
            var inner = NewImage("Window", artifactHolder, null, new Color(0.07f, 0.07f, 0.08f));
            float winInset = bkFrame != null ? 26f : 30f;
            Stretch(inner.rectTransform, new Vector4(winInset, winInset, winInset, winInset));
            inner.gameObject.AddComponent<RectMask2D>();
            artifactImage = NewRaw("Picture", inner.rectTransform, out artifactAspect);

            lockedMark = NewText("LockedMark", portraitHolder, "?", 110f, gold, lightMaterial);
            Stretch(lockedMark.rectTransform);
            lockedMark.gameObject.SetActive(false);

            nameText = NewText("Name", D("NameBox", 300f, 20f, 722f, 150f), "", entryTitleSize, ink, inkMaterial);
            Stretch(nameText.rectTransform);
            nameText.alignment = TextAlignmentOptions.Left;
            Fit(nameText, 40f, entryTitleSize, wrap: true);
            nameText.lineSpacing = -18f;

            subText = NewText("Role", D("RoleBox", 300f, 150f, 722f, 205f), "", bodySize, inkSoft, inkMaterial);
            Stretch(subText.rectTransform);
            subText.alignment = TextAlignmentOptions.Left;
            subText.fontStyle = FontStyles.Italic;
            Fit(subText, 30f, bodySize, wrap: false);

            pillImage = NewImage("FirstAppearance", D("PillBox", 296f, 208f, 722f, 262f), bkPill != null ? bkPill : pillSprite, Color.white);
            pillImage.type = Image.Type.Sliced;
            pillImage.pixelsPerUnitMultiplier = bkPill != null ? 2f : 1.4f;
            Stretch(pillImage.rectTransform);
            pillText = NewText("Label", pillImage.rectTransform, "", 32f, gold, lightMaterial);
            Stretch(pillText.rectTransform, new Vector4(26f, 4f, 26f, 8f));
            Fit(pillText, 26f, 32f, wrap: false);

            var divider = NewImage("Divider", D("DividerBox", 40f, 276f, 725f, 279f), null, goldRule);
            Stretch(divider.rectTransform);
            var dia = NewImage("DividerDiamond", D("DividerDiamondBox", 364f, 262f, 400f, 293f), diamondSprite, Color.white);
            Stretch(dia.rectTransform);
            if (bkDivider != null)
            {
                divider.gameObject.SetActive(false);
                dia.gameObject.SetActive(false);
                var brassRule = NewImage("DividerBrass", D("DividerBrassBox", 40f, 262f, 725f, 293f), bkDivider, Color.white);
                Stretch(brassRule.rectTransform);
            }

            var bodyHolder = D("BodyHolder", 20f, 292f, 752f, 684f);
            bodyScroll = NewScrollIn("Body", bodyHolder, out RectTransform bodyViewport);
            bodyContent = NewListContent("Content", bodyViewport);
            var vlg = bodyContent.GetComponent<VerticalLayoutGroup>();
            vlg.spacing = 18f;
            vlg.padding = new RectOffset(18, 34, 8, 30);
            bodyContent.gameObject.SetActive(true);
            bodyScroll.content = bodyContent;
        }

        private void BuildCards()
        {
            var db = GlossaryData.Database;
            if (db == null) return;

            string group = null;
            foreach (var c in db.characters)
            {
                if (c.group != group) { group = c.group; AddGroupHeader(charactersContent, group); }
                characterCards.Add(NewCard(charactersContent, c, null));
            }

            string lastHeader = null;
            foreach (var a in db.artifacts)
            {
                string header = ArtifactGroup(a);
                if (header != lastHeader) { lastHeader = header; AddGroupHeader(artifactsContent, header); }
                artifactCards.Add(NewCard(artifactsContent, null, a));
            }
        }

        private string ArtifactGroup(ArtifactEntry a)
        {
            if (TryParseQuest(a.firstAppearance, out int mq, out _) && mq >= 1 && mq <= MainQuestNames.Length)
                return QuestLabels.MainQuest(mq, MainQuestNames[mq - 1]);
            return "Tutorial";
        }

        private void AddGroupHeader(RectTransform content, string label)
        {
            var row = NewRect("Header_" + label, content);
            var le = row.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = le.minHeight = 76f;
            var text = NewText("Label", row, label, labelSize, headingInk, inkMaterial);
            Stretch(text.rectTransform, new Vector4(10f, 6f, 10f, 14f));
            Fit(text, 30f, labelSize, wrap: false);
            var rule = NewImage("Rule", row, null, new Color(goldRule.r, goldRule.g, goldRule.b, 0.85f));
            rule.rectTransform.anchorMin = new Vector2(0.06f, 0f);
            rule.rectTransform.anchorMax = new Vector2(0.94f, 0f);
            rule.rectTransform.pivot = new Vector2(0.5f, 0f);
            rule.rectTransform.sizeDelta = new Vector2(0f, 3f);
            rule.rectTransform.anchoredPosition = new Vector2(0f, 8f);
        }

        private GlossaryEntryButton NewCard(RectTransform content, CharacterEntry c, ArtifactEntry a)
        {
            const float H = 132f;
            var root = NewRect(c != null ? "Card_" + c.id : "Card_" + a.id, content);
            var le = root.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = le.minHeight = H;

            var glow = NewImage("Glow", root, glowSprite, new Color(1f, 0.8f, 0.3f, 1f));
            glow.type = Image.Type.Sliced;
            glow.pixelsPerUnitMultiplier = 2.6f;
            Stretch(glow.rectTransform, new Vector4(-40f, -34f, -40f, -34f));

            var body = NewRect("Body", root);
            Stretch(body);
            var bg = NewImage("Card", body, Brass ? bkCard : cardSprite, Color.white);
            Stretch(bg.rectTransform);
            if (Brass) { bg.type = Image.Type.Sliced; bg.pixelsPerUnitMultiplier = 2f; }
            bg.raycastTarget = true;

            // picture: round portrait for characters, framed square for artifacts
            var picHolder = NewRect("Picture", body);
            picHolder.anchorMin = picHolder.anchorMax = new Vector2(0f, 0.5f);
            picHolder.sizeDelta = new Vector2(104f, 104f);
            float picShift = Brass ? 18f : 0f;   // the brass card has a diamond at each end: keep the picture clear of it
            picHolder.anchoredPosition = new Vector2(34f + 52f + picShift, 0f);
            RawImage picture;
            if (c != null)
            {
                var m = NewImage("Mask", picHolder, circleMaskSprite, Color.white);
                float cardMask = bkRing != null ? 7f : 8f;
                Stretch(m.rectTransform, new Vector4(cardMask, cardMask, cardMask, cardMask));
                m.gameObject.AddComponent<Mask>().showMaskGraphic = false;
                var back = NewImage("Backdrop", m.rectTransform, null, new Color(0.84f, 0.74f, 0.55f));
                Stretch(back.rectTransform);
                picture = NewRaw("Image", m.rectTransform, out var asp);
                SetPicture(picture, asp, GlossaryData.LoadCardPortrait(c), crop: false);   // the model's picture (Fix_BU)
                var r = NewImage("Ring", picHolder, bkRing != null ? bkRing : portraitRingSprite, Color.white);
                Stretch(r.rectTransform);
            }
            else
            {
                var win = NewImage("Window", picHolder, null, new Color(0.07f, 0.07f, 0.08f));
                Stretch(win.rectTransform, new Vector4(6f, 6f, 6f, 6f));
                win.gameObject.AddComponent<RectMask2D>();
                picture = NewRaw("Image", win.rectTransform, out var asp);
                SetPicture(picture, asp, GlossaryData.LoadArtifactIcon(a), crop: true);
                var border = NewImage("Border", picHolder, bkFrameSmall, bkFrameSmall != null ? Color.white : goldRule);
                Stretch(border.rectTransform);
                if (bkFrameSmall == null) border.transform.SetAsFirstSibling();
            }
            var question = NewText("Question", picHolder, "?", 64f, gold, lightMaterial);
            Stretch(question.rectTransform);

            var nameT = NewText("Name", body, "", labelSize, Brass ? plateText : ink, Brass ? lightMaterial : inkMaterial);
            nameT.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            nameT.rectTransform.anchorMax = new Vector2(1f, 1f);
            nameT.rectTransform.offsetMin = new Vector2(158f + picShift, -4f);
            nameT.rectTransform.offsetMax = new Vector2(-84f, -12f);
            nameT.alignment = TextAlignmentOptions.BottomLeft;
            Fit(nameT, 24f, labelSize, wrap: false);   // Fix_CC: min was 32 (long names were cut off)

            var subT = NewText("Sub", body, "", bodySize, Brass ? plateTextSoft : inkSoft, Brass ? lightMaterial : inkMaterial);
            subT.rectTransform.anchorMin = new Vector2(0f, 0f);
            subT.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            subT.rectTransform.offsetMin = new Vector2(158f + picShift, 12f);
            subT.rectTransform.offsetMax = new Vector2(-84f, 2f);
            subT.alignment = TextAlignmentOptions.TopLeft;
            subT.fontStyle = FontStyles.Italic;
            Fit(subT, 20f, 32f, wrap: false);   // Fix_CC: min was 28

            var lockImg = NewImage("Lock", body, lockSprite, Color.white);
            lockImg.rectTransform.anchorMin = lockImg.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            lockImg.rectTransform.sizeDelta = new Vector2(58f, 58f);
            lockImg.rectTransform.anchoredPosition = new Vector2(-54f, 0f);
            lockImg.preserveAspect = true;

            var newPill = NewImage("New", body, bkNew != null ? bkNew : pillSprite, Color.white);
            newPill.type = bkNew != null ? Image.Type.Simple : Image.Type.Sliced;
            newPill.pixelsPerUnitMultiplier = 1.8f;
            newPill.rectTransform.anchorMin = newPill.rectTransform.anchorMax = new Vector2(1f, 1f);
            newPill.rectTransform.sizeDelta = new Vector2(132f, 46f);
            newPill.rectTransform.anchoredPosition = new Vector2(-80f, -4f);
            var newText = NewText("Label", newPill.rectTransform, "Nuevo", 28f, gold, lightMaterial);
            Stretch(newText.rectTransform, new Vector4(8f, 2f, 8f, 5f));

            var entry = root.gameObject.AddComponent<GlossaryEntryButton>();
            string label = c != null ? c.displayName : a.displayName;
            string sub = c != null ? c.role : (a.number > 0 ? $"No. {a.number} · {QuestTag(a.firstAppearance)}" : "Tutorial");
            entry.Init(this, c, a, label, sub, body, bg, glow, picture, question, nameT, subT, lockImg, newPill);
            if (Brass) entry.UsePlates(bkCard, bkCardSelected != null ? bkCardSelected : bkCard, bkCardLocked != null ? bkCardLocked : bkCard, plateText, plateTextSoft);
            var btn = bg.gameObject.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() => OnCardClicked(entry));
            bg.gameObject.AddComponent<GlossaryPressScale>().target = body;
            return entry;
        }

        // ─────────────────────────────────────────────────────────── detail helpers

        private void AddSection(string heading, string body)
        {
            if (string.IsNullOrEmpty(body)) return;
            var section = NewRect("Section_" + heading, bodyContent);
            GetOrAdd<CanvasGroup>(section.gameObject);
            var block = section;
            var blockLayout = section.gameObject.AddComponent<VerticalLayoutGroup>();
            blockLayout.childControlWidth = blockLayout.childControlHeight = true;
            blockLayout.childForceExpandWidth = true;
            blockLayout.childForceExpandHeight = false;
            blockLayout.spacing = 6f;

            if (!string.IsNullOrEmpty(heading))
            {
                var h = NewText("Heading", block, "• " + heading, labelSize * Lampara.Settings.GameSettings.TextScale, headingInk, inkMaterial);
                h.alignment = TextAlignmentOptions.Left;
                h.textWrappingMode = TextWrappingModes.Normal;
            }
            var t = NewText("Text", block, body, bodySize * Lampara.Settings.GameSettings.TextScale, ink, inkMaterial);
            t.alignment = TextAlignmentOptions.TopLeft;
            t.textWrappingMode = TextWrappingModes.Normal;
            t.lineSpacing = 4f;
            revealSections.Add(section);
        }

        /// <summary>
        /// Jumps a list to its top. The layout is rebuilt first: on the first open the content has no height
        /// yet, so a normalized position alone would land somewhere in the middle once the layout settles.
        /// </summary>
        private static void ScrollToTop(ScrollRect scroll, bool rebuild = true)
        {
            if (scroll == null || scroll.content == null) return;
            if (rebuild) LayoutRebuilder.ForceRebuildLayoutImmediate(scroll.content);
            scroll.StopMovement();
            scroll.content.anchoredPosition = new Vector2(scroll.content.anchoredPosition.x, 0f);
        }

        private void SetPill(string label)
        {
            pillText.text = label;
            pillImage.gameObject.SetActive(!string.IsNullOrEmpty(label));
        }

        /// <summary>
        /// Puts the entry's 3D model on the page: the little studio films it live into this picture and a tap
        /// opens the inspect window. Entries with no model keep the picture that was just set.
        /// </summary>
        private void ShowModel(RawImage picture, AspectRatioFitter aspect, GameObject prefab, System.Func<bool> inspect, bool headShot = false,
                               Material materialOverride = null)
        {
            var tapper = picture.GetComponent<ModelTap>();
            if (prefab == null)
            {
                if (tapper != null) tapper.inspect = null;
                picture.raycastTarget = false;
                return;
            }

            var stage = GlossaryModelStage.Instance;
            stage.SetModel(prefab, headShot, materialOverride);
            picture.texture = stage.Texture;
            picture.enabled = true;
            picture.uvRect = new Rect(0f, 0f, 1f, 1f);
            aspect.aspectRatio = 1f;

            picture.raycastTarget = true;
            if (tapper == null) tapper = picture.gameObject.AddComponent<ModelTap>();
            tapper.inspect = inspect;
        }

        /// <summary>A tap on the page's model opens the inspect window.</summary>
        private class ModelTap : MonoBehaviour, UnityEngine.EventSystems.IPointerClickHandler
        {
            public System.Func<bool> inspect;
            public void OnPointerClick(UnityEngine.EventSystems.PointerEventData eventData) => inspect?.Invoke();
        }

        private static void SetPicture(RawImage raw, AspectRatioFitter aspect, Sprite sprite, bool crop)
        {
            raw.texture = sprite != null ? sprite.texture : null;
            raw.enabled = sprite != null;
            if (sprite == null) return;
            if (crop)
            {
                // Showcase renders carry a "3/4 VIEW" caption along the top: crop it away (texture v runs bottom-up).
                raw.uvRect = new Rect(0.05f, 0.03f, 0.90f, 0.87f);
            }
            else
            {
                // Portraits: tall silhouettes (e.g. Simoun's full figure) show their top square, i.e. the head.
                float w = sprite.texture.width, h = sprite.texture.height;
                raw.uvRect = h > w ? new Rect(0f, 1f - w / h, 1f, w / h) : new Rect(0f, 0f, 1f, 1f);
            }
            aspect.aspectRatio = (sprite.texture.width * raw.uvRect.width) / Mathf.Max(1f, sprite.texture.height * raw.uvRect.height);
        }

        private static string QuestLabel(string firstAppearance, string unlockAt)
        {
            if (!string.IsNullOrEmpty(firstAppearance)) return "First Appearance: " + QuestTag(firstAppearance);
            if (!string.IsNullOrEmpty(unlockAt)) return "First Mentioned: " + QuestTag(unlockAt);
            return "";
        }

        private static string QuestTag(string tag)
        {
            if (string.IsNullOrEmpty(tag)) return "";
            if (tag.Equals("Tutorial", System.StringComparison.OrdinalIgnoreCase)) return "Tutorial";
            return TryParseQuest(tag, out int mq, out int sq) ? QuestLabels.SubQuestIndicator(mq, sq) : tag;
        }

        private static bool TryParseQuest(string tag, out int mq, out int sq)
        {
            mq = sq = 0;
            if (string.IsNullOrEmpty(tag)) return false;
            var m = Regex.Match(tag, @"MQ(\d+)_SQ(\d+)", RegexOptions.IgnoreCase);
            if (!m.Success) return false;
            mq = int.Parse(m.Groups[1].Value);
            sq = int.Parse(m.Groups[2].Value);
            return true;
        }

        // ─────────────────────────────────────────────────────────── UI factory

        private RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = gameObject.layer;
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            return rt;
        }

        private Image NewImage(string name, Transform parent, Sprite sprite, Color color)
        {
            var rt = NewRect(name, parent);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        private RawImage NewRaw(string name, RectTransform parent, out AspectRatioFitter aspect)
        {
            var rt = NewRect(name, parent);
            var raw = rt.gameObject.AddComponent<RawImage>();
            raw.raycastTarget = false;
            aspect = rt.gameObject.AddComponent<AspectRatioFitter>();
            aspect.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            return raw;
        }

        private TextMeshProUGUI NewText(string name, Transform parent, string text, float size, Color color, Material material)
        {
            var rt = NewRect(name, parent);
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            t.font = font;
            if (material != null) t.fontSharedMaterial = material;
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = TextAlignmentOptions.Center;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Overflow;
            t.raycastTarget = false;
            return t;
        }

        private static void Fit(TMP_Text t, float min, float max, bool wrap)
        {
            t.enableAutoSizing = true;
            t.fontSizeMin = min;
            t.fontSizeMax = max;
            t.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Ellipsis;
        }

        private ScrollRect NewScroll(string name, RectTransform parent, float x0, float y0, float x1, float y1, out RectTransform viewport)
        {
            var holder = NewRect(name, parent);
            PlacePx(holder, x0, y0, x1, y1);
            return NewScrollIn(name, holder, out viewport);
        }

        private ScrollRect NewScrollIn(string name, RectTransform holder, out RectTransform viewport)
        {
            var scroll = holder.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Elastic;
            scroll.elasticity = 0.08f;
            scroll.scrollSensitivity = 40f;
            scroll.inertia = true;
            scroll.decelerationRate = 0.12f;

            viewport = NewRect("Viewport", holder);
            Stretch(viewport, new Vector4(0f, 0f, 22f, 0f));
            viewport.gameObject.AddComponent<RectMask2D>().softness = new Vector2Int(0, 26);   // soft fade at the scroll edges
            var hit = viewport.gameObject.AddComponent<Image>();   // lets drags anywhere in the list scroll it
            hit.color = new Color(0f, 0f, 0f, 0f);
            scroll.viewport = viewport;

            // slim gold scrollbar along the right edge
            var bar = NewImage("Scrollbar", holder, null, new Color(inkSoft.r, inkSoft.g, inkSoft.b, 0.08f));
            bar.rectTransform.anchorMin = new Vector2(1f, 0f);
            bar.rectTransform.anchorMax = new Vector2(1f, 1f);
            bar.rectTransform.pivot = new Vector2(1f, 0.5f);
            bar.rectTransform.sizeDelta = new Vector2(8f, -12f);
            bar.rectTransform.anchoredPosition = Vector2.zero;
            var area = NewRect("Area", bar.rectTransform);
            Stretch(area);
            var handle = NewImage("Handle", area, pillSprite, new Color(0.80f, 0.60f, 0.24f, 0.9f));
            handle.type = Image.Type.Sliced;
            handle.pixelsPerUnitMultiplier = 6f;
            Stretch(handle.rectTransform);
            var sb = bar.gameObject.AddComponent<Scrollbar>();
            sb.direction = Scrollbar.Direction.BottomToTop;
            sb.handleRect = handle.rectTransform;
            sb.targetGraphic = handle;
            bar.raycastTarget = true;
            scroll.verticalScrollbar = sb;
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            return scroll;
        }

        private RectTransform NewListContent(string name, RectTransform viewport)
        {
            var content = NewRect(name, viewport);
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.sizeDelta = Vector2.zero;
            content.anchoredPosition = Vector2.zero;
            var vlg = content.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.childControlWidth = vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            vlg.spacing = 14f;
            vlg.padding = new RectOffset(30, 30, 18, 30);
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            content.gameObject.SetActive(false);
            return content;
        }

        /// <summary>Places a rect using the book art's pixel coordinates (origin top-left of the art).</summary>
        private void PlacePx(RectTransform rt, float x0, float y0, float x1, float y1)
        {
            float k = BOOK_W / ART_W;
            rt.SetParent(book, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2((x1 - x0) * k, (y1 - y0) * k);
            rt.anchoredPosition = new Vector2(((x0 + x1) * 0.5f - ART_W * 0.5f) * k, (ART_H * 0.5f - (y0 + y1) * 0.5f) * k);
        }

        private void Place(RectTransform rt, float centerX, float centerY, float width, float height)
        {
            float k = BOOK_W / ART_W;
            PlacePx(rt, centerX - width * 0.5f / k, centerY - height * 0.5f / k, centerX + width * 0.5f / k, centerY + height * 0.5f / k);
        }

        private static void Stretch(RectTransform rt, Vector4 inset = default)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(inset.x, inset.w);
            rt.offsetMax = new Vector2(-inset.z, -inset.y);
        }

        private static T GetOrAdd<T>(GameObject go) where T : Component
        {
            var c = go.GetComponent<T>();
            return c != null ? c : go.AddComponent<T>();
        }

        private static float EaseOut(float x) => 1f - (1f - x) * (1f - x) * (1f - x);
        private static float EaseIn(float x) => x * x;
        private static float EaseInOut(float x) => x * x * (3f - 2f * x);
        private static float EaseOutBack(float x) { const float c1 = 1.4f, c3 = c1 + 1f; float y = x - 1f; return 1f + c3 * y * y * y + c1 * y * y; }
    }
}
