using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.EnhancedTouch;
using ETouch = UnityEngine.InputSystem.EnhancedTouch.Touch;
#endif
using Lampara.Achievements;
using Lampara.Settings;
using static Lampara.Achievements.AchievementUI;

namespace Lampara.Glossary
{
    /// <summary>
    /// The book's inspect window: the artifact (or character) on its turntable, big enough to study. Drag to
    /// turn it, pinch or scroll to zoom. For an artifact, every clue sits on the model where it was found in
    /// the quest: the ones already examined can be read again, the rest show a "?" until they are found in AR.
    /// </summary>
    public class GlossaryModelViewer : MonoBehaviour
    {
        private static GlossaryModelViewer current;
        public static bool IsOpen => current != null && current.gameObject.activeSelf;

        /// <summary>Fix_GH: the open window shows an artifact with its clue list (the screen guide of the 3D view waits for this).</summary>
        public static bool ShowsClues => IsOpen && current.withClues && current.time >= 0.6f && !current.closing;

        /// <summary>Fix_GH: the open window (the screen guide finds its parts by name under it).</summary>
        public static Transform Current => current != null ? current.transform : null;

        /// <summary>Opens an artifact with its clues. Clue state comes from this account's saved AR progress.</summary>
        public static bool ShowArtifact(ArtifactEntry artifact)
        {
            var prefab = GlossaryModelLibrary.ModelFor(artifact);
            if (prefab == null || AchievementArt.Instance == null) return false;
            Ensure();
            return current.Open(prefab, artifact.displayName,
                artifact.number > 0 ? $"Artifact No. {artifact.number}" : "Tutorial Artifact", withClues: true);
        }

        /// <summary>Opens a character's stand-in model. No clues, just the turntable.</summary>
        public static bool ShowCharacter(CharacterEntry character)
        {
            var prefab = GlossaryModelLibrary.ModelFor(character);
            if (prefab == null || AchievementArt.Instance == null) return false;
            Ensure();
            return current.Open(prefab, character.displayName, character.role, withClues: false,
                                GlossaryModelLibrary.MaterialFor(character));
        }

        private static void Ensure()
        {
            if (current != null) return;
            var go = new GameObject("GlossaryModelViewer", typeof(RectTransform));
            go.layer = 5;
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 890;   // above the book
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 1f;
            go.AddComponent<GraphicRaycaster>();
            current = go.AddComponent<GlossaryModelViewer>();
            go.SetActive(false);
        }

        // ── layout (design units, window top-left origin) ──
        private const float WIN_W = 1320f, WIN_H = 940f;
        // Fix_EA: fields, not constants: the display-case look (Mico's pick, concept A) sits inside a thicker frame and has a name plaque above the picture
        private float VIEW_X = 40f, VIEW_Y = 132f, VIEW_W = 860f, VIEW_H = 700f;
        private float LIST_X = 930f, LIST_Y = 132f, LIST_W = 350f;
        private const float ScreenMargin = 16f;

        /// <summary>
        /// A character has no clue list beside the picture, so the window closes in around the picture
        /// and the picture grows to fill it. Laid out wide, the right half of the parchment sat empty
        /// and the portrait looked pushed into the left corner.
        /// </summary>
        /// <summary>How far the picture's frame reaches outside the picture itself.</summary>
        private const float FRAME_INSET = 8f;

        private float PORTRAIT_VIEW = 740f;
        private float PORTRAIT_W => PORTRAIT_VIEW + VIEW_X * 2f;
        private float PORTRAIT_H => VIEW_Y + PORTRAIT_VIEW + portraitFoot;
        private float portraitFoot = 108f;

        /// <summary>
        /// How dark the screen goes behind the window. The book is wider than the window, so at a
        /// lighter value its pages stuck out on both sides with their lines cut in half, which read
        /// as text spilling out of the window. Near-black, the book is only a hint of shape.
        /// </summary>
        private const float DimAlpha = 0.965f;

        private AchievementArt art;
        private bool cabinet;                         // the display-case look (art slots set), else the old parchment window
        private Image titlePlaque, subtitleTag, hintPlate;
        private float lastViewH;
        private CanvasGroup rootGroup;
        private Image dim;
        private RectTransform fit, window, viewArea, pictureBox, clueList, cardRoot, closeRect;

        /// <summary>The window's current size, which depends on whether there is a clue list.</summary>
        private Vector2 windowSize = new Vector2(WIN_W, WIN_H);
        private RawImage picture;
        private TextMeshProUGUI titleText, subtitleText, hintText, cardTitle, cardBody;
        private readonly List<MarkerView> markers = new List<MarkerView>();
        private readonly List<RectTransform> clueRows = new List<RectTransform>();
        private HashSet<string> found = new HashSet<string>();
        private bool withClues;
        private float time = -1f;
        private bool closing;
        private AudioSource audioSource;
        private AudioClip tick;

        private class MarkerView { public RectTransform root; public Image ring; public TextMeshProUGUI label; public ArtifactHotspot hotspot; public bool known; }

        // ─────────────────────────────────────────────────────────── open / close

        private bool Open(GameObject prefab, string title, string subtitle, bool withClues, Material materialOverride = null)
        {
            Build();
            this.withClues = withClues;
            Layout(portrait: !withClues);
            if (!GlossaryModelStage.Instance.SetModel(prefab, headShot: !withClues, materialOverride)) return false;

            picture.texture = GlossaryModelStage.Instance.Texture;
            titleText.text = title;
            subtitleText.text = subtitle;
            hintText.text = withClues
                ? "Drag to turn  ·  Pinch to zoom  ·  Tap a mark to read a clue"
                : "Drag to turn  ·  Pinch to zoom";

            if (cabinet) LayoutCabinet(windowSize.x, lastViewH);   // the plaques follow the words that are in now

            found = LoadFoundClues(prefab.name);
            BuildMarkers();
            BuildClueList();
            HideCard();

            if (GlossaryBook.Active != null) GlossaryBook.Active.SetCoveredByWindow(true);

            gameObject.SetActive(true);
            // Fix_EB: lay the plaques out AGAIN now that the window is alive. On the very first open the window is still an inactive object while
            // the layout above runs, and TMP then reports a text width far too small, so the hint plate (and the name plaque and role tag) shrank to
            // their minimum and the words ran out of them. The second and later opens were right, which is why it only showed the first time.
            if (cabinet) LayoutCabinet(windowSize.x, lastViewH);
            closing = false;
            time = 0f;
            rootGroup.interactable = true;
            Apply(0f);
            Play(0.7f);
            return true;
        }

        public void Close()
        {
            if (time < 0f || closing) return;
            closing = true;
            time = 0f;
            rootGroup.interactable = false;
            if (GlossaryBook.Active != null) GlossaryBook.Active.SetCoveredByWindow(false);
        }

        /// <summary>Clues this account already examined in AR, saved per artifact by the inspection screen.</summary>
        private static HashSet<string> LoadFoundClues(string prefabName)
        {
            string key = prefabName.Replace("(Clone)", "").Trim();
            string saved = PlayerPrefs.GetString(ArtifactInspectionController.ArtifactPrefsKey("Clues", key), "");
            var set = new HashSet<string>();
            foreach (var id in saved.Split(','))
                if (!string.IsNullOrEmpty(id)) set.Add(id);
            return set;
        }

        // ─────────────────────────────────────────────────────────── building

        private bool built;

        private void Build()
        {
            if (built) return;
            built = true;
            art = AchievementArt.Instance;
            cabinet = art.BookCabinet;
            if (cabinet)
            {
                VIEW_X = 110f; VIEW_Y = 166f; VIEW_W = 700f; VIEW_H = 590f;
                LIST_X = 860f; LIST_Y = 166f; LIST_W = 340f;
                PORTRAIT_VIEW = 570f; portraitFoot = 182f;
            }
            var root = (RectTransform)transform;
            rootGroup = gameObject.AddComponent<CanvasGroup>();

            dim = NewImage("Dim", root, null, new Color(0f, 0f, 0f, DimAlpha));
            Stretch(dim.rectTransform);
            dim.raycastTarget = true;
            var dimButton = dim.gameObject.AddComponent<Button>();
            dimButton.transition = Selectable.Transition.None;
            dimButton.onClick.AddListener(Close);

            fit = NewRect("Fit", root);
            var windowImg = NewImage("Window", fit, null, new Color(0f, 0f, 0f, 0f));
            windowImg.raycastTarget = true;
            window = windowImg.rectTransform;
            window.sizeDelta = new Vector2(WIN_W, WIN_H);
            if (cabinet)
            {
                // the display case: a dark wood cabinet with a brass line and corner studs (9-sliced), the name on a dark wood plaque, the role on a brass tag
                var cab = NewSliced("Cabinet", window, art.bvCabinet, Color.white, 1.6f);
                Stretch(cab.rectTransform);
                cab.raycastTarget = false;
                titlePlaque = NewSliced("TitlePlaque", window, art.arPlaque, Color.white, art.arPlaque.rect.height / 88f);
                titlePlaque.raycastTarget = false;
                subtitleTag = NewSliced("SubtitleTag", window, art.laTag, Color.white, art.laTag.rect.height / 52f);
                subtitleTag.raycastTarget = false;
                hintPlate = NewSliced("HintPlate", window, art.laTag, Color.white, art.laTag.rect.height / 52f);
                hintPlate.raycastTarget = false;
            }
            else
            {
                var fill = NewSliced("Parchment", window, art.cardFill, Color.white, 0.8f);
                Stretch(fill.rectTransform, new Vector4(16f, 16f, 16f, 16f));
                var frame = NewSliced("Frame", window, art.cardFrame, Color.white, 1.9f);
                Stretch(frame.rectTransform, new Vector4(-6f, -6f, -6f, -6f));
            }

            var cream = new Color32(0xF3, 0xE8, 0xCF, 0xFF);
            titleText = NewText("Title", window, "", 52f, cabinet ? (Color)cream : art.ink, light: cabinet);
            titleText.alignment = TextAlignmentOptions.Midline;   // centred over the picture
            Fit(titleText, 26f, 52f, wrap: true);   // Fix_EC: a long name ("Sister Penchang (Hermana Penchang)") wraps onto two lines instead of ending in "..."
            subtitleText = NewText("Subtitle", window, "", 30f, cabinet ? art.ink : art.inkSoft, light: false);
            subtitleText.alignment = cabinet ? TextAlignmentOptions.Midline : TextAlignmentOptions.MidlineLeft;
            subtitleText.fontStyle = FontStyles.Italic;

            var close = NewImage("Close", window, art.closeButton, Color.white);
            closeRect = close.rectTransform;
            TopLeft(closeRect, WIN_W - 104f, 18f, 92f, 92f);
            close.raycastTarget = true;
            var closeButton = close.gameObject.AddComponent<Button>();
            closeButton.transition = Selectable.Transition.None;
            closeButton.onClick.AddListener(Close);
            close.gameObject.AddComponent<GlossaryPressScale>();

            // the picture of the stage, with the drag area over it
            viewArea = NewRect("View", window);
            TopLeft(viewArea, VIEW_X, VIEW_Y, VIEW_W, VIEW_H);
            pictureBox = NewRect("PictureBox", viewArea);
            Stretch(pictureBox, new Vector4(10f, 10f, 10f, 10f));
            var fitter = pictureBox.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fitter.aspectRatio = 1f;   // the stage films a square, so show it square instead of stretched
            picture = NewRect("Picture", pictureBox).gameObject.AddComponent<RawImage>();
            Stretch(picture.rectTransform);
            picture.raycastTarget = true;
            picture.rectTransform.localScale = new Vector3(0.98f, 0.97f, 1f);   // tuned in play
            picture.gameObject.AddComponent<DragSurface>().viewer = this;

            // The frame belongs to the picture, not to the box around it: the picture is square while
            // the box need not be, so a frame on the box left its rails out on the parchment and had
            // its corners swallowed by the picture. It never takes a tap, so a clue mark under one of
            // its corners is still reachable.
            Image viewFrame;
            if (cabinet)
            {
                // the Book's brass picture frame is the glass niche of the display case
                viewFrame = NewImage("ViewFrame", pictureBox, art.bvNiche, Color.white);
                viewFrame.preserveAspect = false;
                Stretch(viewFrame.rectTransform, -Vector4.one * (FRAME_INSET + 14f));
            }
            else
            {
                viewFrame = NewSliced("ViewFrame", pictureBox, art.cardFrame, Color.white, 2.6f);
                Stretch(viewFrame.rectTransform, -Vector4.one * FRAME_INSET);
            }
            viewFrame.raycastTarget = false;

            hintText = NewText("Hint", window, "", 26f, cabinet ? art.ink : art.inkSoft, light: false);
            if (cabinet)
            {
                hintText.alignment = TextAlignmentOptions.Midline;
                subtitleText.fontSize = 26f;   // fixed sizes: the brass tag and plate are sized from the words, so nothing shrinks inside them
                hintText.fontSize = 24f;
            }
            TopLeft(hintText.rectTransform, VIEW_X, VIEW_Y + VIEW_H + 12f, VIEW_W, 34f);
            hintText.fontStyle = FontStyles.Italic;

            clueList = NewRect("Clues", window);
            TopLeft(clueList, LIST_X, LIST_Y, LIST_W, VIEW_H + 46f);

            BuildCard();
            if (cabinet)
            {
                // each plaque, then its words, over the picture's frame; the clue card last, on top of everything
                foreach (var t in new Transform[] { titlePlaque.transform, titleText.transform, subtitleTag.transform, subtitleText.transform,
                                                     hintPlate.transform, hintText.transform, closeRect })
                    t.SetAsLastSibling();
                cardRoot.SetAsLastSibling();
            }
            FitToScreen();
        }

        /// <summary>
        /// Sizes the window for what it is about to show. An artifact keeps the wide window with its
        /// clue list on the right; a character gets a window that closes in around the picture, so the
        /// portrait sits in the middle of the parchment instead of off in one corner.
        /// </summary>
        private void Layout(bool portrait)
        {
            float winW = portrait ? PORTRAIT_W : WIN_W;
            float winH = portrait ? PORTRAIT_H : WIN_H;
            float viewW = portrait ? PORTRAIT_VIEW : VIEW_W;
            float viewH = portrait ? PORTRAIT_VIEW : VIEW_H;

            windowSize = new Vector2(winW, winH);
            window.sizeDelta = windowSize;

            // The name belongs to the picture, so it is laid out over the picture's frame rather than
            // over the whole window: centred, it then sits dead centre above the artifact, and the
            // line beneath it starts where the frame's left edge does.
            float pictureSide = Mathf.Min(viewW, viewH);
            float frameX = VIEW_X + (viewW - pictureSide) * 0.5f - FRAME_INSET;
            float frameW = pictureSide + FRAME_INSET * 2f;

            // Stay clear of the close button: on the narrow character window the frame reaches under
            // it, so the name's box is pulled in symmetrically. It still centres on the frame.
            float frameCentre = frameX + frameW * 0.5f;
            float titleW = Mathf.Min(frameW, (winW - 104f - 12f - frameCentre) * 2f);

            TopLeft(titleText.rectTransform, frameCentre - titleW * 0.5f, 40f, titleW, 62f);
            TopLeft(subtitleText.rectTransform, frameX + 2f, 96f, frameW, 34f);
            TopLeft(closeRect, winW - 104f, 18f, 92f, 92f);

            TopLeft(viewArea, VIEW_X, VIEW_Y, viewW, viewH);
            TopLeft(hintText.rectTransform, VIEW_X, VIEW_Y + viewH + 12f, viewW, 34f);
            lastViewH = viewH;
            if (cabinet) LayoutCabinet(winW, viewH);
            // The clue card and the clue list only ever appear over an artifact, so they keep the wide
            // layout their own contents were built for. The list is centred in the parchment left over
            // beside the picture: laid out from a fixed x it sat 102 px from the frame and only 40 from
            // the window's edge, which read as leaning right.
            if (!portrait)
            {
                TopLeft(cardRoot, VIEW_X + 40f, VIEW_Y + VIEW_H - 260f, VIEW_W - 80f, 240f);

                float frameRight = frameX + frameW;
                float gutter = (winW - frameRight - LIST_W) * 0.5f;
                TopLeft(clueList, frameRight + gutter, LIST_Y, LIST_W, viewH + 46f);
            }

            FitToScreen();
        }

        /// <summary>Display-case placement: the name on its plaque centred at the top, the role on a brass tag under it, the hint on a brass plate under the picture, the coin at the corner.</summary>
        private void LayoutCabinet(float winW, float viewH)
        {
            float cx = winW * 0.5f;
            titleText.ForceMeshUpdate(); subtitleText.ForceMeshUpdate(); hintText.ForceMeshUpdate();
            float plaqueW = Mathf.Clamp(titleText.GetPreferredValues(titleText.text, 4000f, 0f).x + 260f, 560f, winW - 280f);
            TopLeft(titlePlaque.rectTransform, cx - plaqueW * 0.5f, 12f, plaqueW, 88f);
            TopLeft(titleText.rectTransform, cx - (plaqueW - 170f) * 0.5f, 18f, plaqueW - 170f, 76f);

            float tagW = Mathf.Clamp(subtitleText.GetPreferredValues(subtitleText.text, 4000f, 0f).x + 120f, 260f, 560f);
            TopLeft(subtitleTag.rectTransform, cx - tagW * 0.5f, 90f, tagW, 52f);
            TopLeft(subtitleText.rectTransform, cx - (tagW - 70f) * 0.5f, 90f, tagW - 70f, 52f);

            float inner = winW - 2f * VIEW_X;
            float plateW = Mathf.Clamp(hintText.GetPreferredValues(hintText.text, 4000f, 0f).x + 150f, 380f, inner);
            float hintY = VIEW_Y + viewH + FRAME_INSET + 14f + 8f;   // under the picture's brass frame, not behind it
            TopLeft(hintPlate.rectTransform, cx - plateW * 0.5f, hintY, plateW, 52f);
            TopLeft(hintText.rectTransform, cx - (plateW - 80f) * 0.5f, hintY, plateW - 80f, 52f);

            TopLeft(closeRect, winW - 100f, 6f, 108f, 108f);   // the coin overhangs the cabinet's corner
        }

        private void BuildCard()
        {
            cardRoot = NewRect("ClueCard", window);
            TopLeft(cardRoot, VIEW_X + 40f, VIEW_Y + VIEW_H - 260f, VIEW_W - 80f, 240f);
            var shade = cabinet ? NewSliced("Back", cardRoot, art.uiCard, Color.white, 1.2f)
                                : NewSliced("Back", cardRoot, art.cardFill, new Color(1f, 0.98f, 0.92f, 0.98f), 0.9f);
            Stretch(shade.rectTransform);
            if (!cabinet) shade.rectTransform.localScale = new Vector3(1.09f, 1f, 1f);   // tuned in play
            shade.raycastTarget = true;
            var frame = NewSliced("Frame", cardRoot, art.cardFrame, Color.white, 2.4f);
            Stretch(frame.rectTransform, new Vector4(-4f, -4f, -4f, -4f));
            frame.rectTransform.localScale = Vector3.one * 1.15f;          // tuned in play
            if (cabinet) frame.gameObject.SetActive(false);                // the tan card carries its own frame
            cardTitle = NewText("Title", cardRoot, "", 34f, art.ink, light: false);
            TopLeft(cardTitle.rectTransform, 34f, 22f, VIEW_W - 150f, 40f);
            cardTitle.alignment = TextAlignmentOptions.MidlineLeft;
            cardBody = NewText("Body", cardRoot, "", 28f, art.inkSoft, light: false);
            TopLeft(cardBody.rectTransform, 34f, 70f, VIEW_W - 150f, 150f);
            cardBody.alignment = TextAlignmentOptions.TopLeft;
            Fit(cardBody, 22f, 28f, wrap: true);
            var hide = NewImage("Dismiss", cardRoot, art.closeButton, Color.white);
            TopLeft(hide.rectTransform, VIEW_W - 112f, 16f, 64f, 64f);
            hide.raycastTarget = true;
            var hideButton = hide.gameObject.AddComponent<Button>();
            hideButton.transition = Selectable.Transition.None;
            hideButton.onClick.AddListener(HideCard);
            cardRoot.gameObject.SetActive(false);
        }

        private void BuildMarkers()
        {
            foreach (var marker in markers) if (marker.root != null) Destroy(marker.root.gameObject);
            markers.Clear();
            if (!withClues) return;

            foreach (var hotspot in GlossaryModelStage.Instance.Hotspots)
            {
                bool known = GlossaryUnlocks.UnlockAllInEditor || found.Contains(hotspot.clueID);
                var root = NewRect("Marker_" + hotspot.clueID, picture.rectTransform);
                root.sizeDelta = new Vector2(64f, 64f);
                var ring = NewImage("Ring", root, art.badgeSeal != null ? art.badgeSeal : art.pill, Color.white);
                ring.preserveAspect = true;
                Stretch(ring.rectTransform);
                ring.raycastTarget = true;
                var label = NewText("Mark", root, known ? "" : "?", 34f, new Color(0.25f, 0.13f, 0.05f), light: false);
                Stretch(label.rectTransform);
                var button = ring.gameObject.AddComponent<Button>();
                button.transition = Selectable.Transition.None;
                var view = new MarkerView { root = root, ring = ring, label = label, hotspot = hotspot, known = known };
                button.onClick.AddListener(() => ShowCard(view));
                ring.gameObject.AddComponent<GlossaryPressScale>().target = root;
                markers.Add(view);
            }
        }

        private void BuildClueList()
        {
            foreach (var row in clueRows) if (row != null) Destroy(row.gameObject);
            clueRows.Clear();
            clueList.gameObject.SetActive(withClues);
            if (!withClues) return;

            var heading = NewText("Heading", clueList, "Clues", 36f, cabinet ? (Color)new Color32(0xF3, 0xE8, 0xCF, 0xFF) : art.ink, light: cabinet);
            TopLeft(heading.rectTransform, 0f, 0f, LIST_W, 44f);
            heading.alignment = TextAlignmentOptions.MidlineLeft;
            clueRows.Add(heading.rectTransform);   // cleared with the rows, or it stacks up on every open

            float y = 58f;
            foreach (var marker in markers)
            {
                var row = NewRect("Clue_" + marker.hotspot.clueID, clueList);
                TopLeft(row, 0f, y, LIST_W, 84f);
                Image fill;
                TextMeshProUGUI label;
                if (cabinet)
                {
                    // one dark wood nameplate (the Book's entry card): cream words, a brass check seal when examined, a gold padlock when not
                    fill = NewSliced("Fill", row, art.hudAnswer, marker.known ? Color.white : new Color(0.72f, 0.7f, 0.66f, 1f), art.hudAnswer.rect.height / 84f);
                    Stretch(fill.rectTransform);
                    fill.raycastTarget = true;
                    label = NewText("Label", row, marker.known ? marker.hotspot.clueTitle : "Not yet examined",
                        28f, marker.known ? (Color)new Color32(0xF3, 0xE8, 0xCF, 0xFF) : (Color)new Color32(0xB8, 0xA8, 0x8E, 0xFF), light: true);
                    Stretch(label.rectTransform, new Vector4(88f, 6f, 40f, 8f));
                }
                else
                {
                    fill = NewSliced("Fill", row, art.cardFill, marker.known ? Color.white : new Color(0.88f, 0.85f, 0.79f), 1.6f);
                    Stretch(fill.rectTransform, new Vector4(4f, 4f, 4f, 4f));
                    fill.raycastTarget = true;
                    var frame = NewSliced("Frame", row, art.cardFrame, Color.white, 4.4f);
                    Stretch(frame.rectTransform);
                    label = NewText("Label", row, marker.known ? marker.hotspot.clueTitle : "Not yet examined",
                        28f, marker.known ? art.ink : art.inkSoft, light: false);
                    Stretch(label.rectTransform, new Vector4(56f, 6f, 16f, 8f));
                }
                label.alignment = TextAlignmentOptions.MidlineLeft;
                Fit(label, 22f, 28f, wrap: true);
                var mark = NewImage("Mark", row, marker.known ? (cabinet ? art.arMarkerDone : art.checkSeal) : art.lockIcon, Color.white);
                mark.preserveAspect = true;
                mark.rectTransform.anchorMin = mark.rectTransform.anchorMax = new Vector2(0f, 0.5f);
                mark.rectTransform.pivot = new Vector2(0f, 0.5f);
                mark.rectTransform.sizeDelta = cabinet ? new Vector2(42f, 42f) : new Vector2(36f, 36f);
                mark.rectTransform.anchoredPosition = new Vector2(cabinet ? 30f : 14f, 0f);
                var button = fill.gameObject.AddComponent<Button>();
                button.transition = Selectable.Transition.None;
                var captured = marker;
                button.onClick.AddListener(() => ShowCard(captured));
                clueRows.Add(row);
                y += 94f;
            }
        }

        // ─────────────────────────────────────────────────────────── running

        private void Update()
        {
            if (time < 0f) return;
            time += Mathf.Min(Time.unscaledDeltaTime, 1f / 15f);
            FitToScreen();
            if (closing)
            {
                float p = Mathf.Clamp01(time / 0.15f);
                rootGroup.alpha = 1f - p;
                window.localScale = Vector3.one * Mathf.Lerp(1f, 0.95f, p);
                if (p >= 1f) { time = -1f; gameObject.SetActive(false); }
                return;
            }
            Apply(time);
            PlaceMarkers();
        }

        private void Apply(float t)
        {
            float p = Mathf.Clamp01(t / 0.24f);
            rootGroup.alpha = 1f;
            dim.color = new Color(0f, 0f, 0f, DimAlpha * Mathf.Clamp01(p * 2f));
            window.localScale = Vector3.one * Mathf.LerpUnclamped(0.9f, 1f, EaseOutBack(p));
        }

        /// <summary>Keeps every clue mark over its spot on the model, and hides the ones turned away.</summary>
        private void PlaceMarkers()
        {
            if (!withClues) return;
            var stage = GlossaryModelStage.Instance;
            var size = picture.rectTransform.rect.size;
            foreach (var marker in markers)
            {
                if (marker.hotspot == null) continue;
                Vector3 view = stage.ViewportPoint(marker.hotspot.GetWorldPosition());
                bool visible = view.z > 0f && view.x > 0.02f && view.x < 0.98f && view.y > 0.02f && view.y < 0.98f
                               && stage.FacesCamera(marker.hotspot);
                marker.root.gameObject.SetActive(visible);
                if (!visible) continue;
                marker.root.anchoredPosition = new Vector2((view.x - 0.5f) * size.x, (view.y - 0.5f) * size.y);
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 2.2f);
                marker.ring.color = marker.known
                    ? new Color(1f, 0.92f, 0.65f, 0.85f + 0.15f * pulse)
                    : new Color(0.78f, 0.74f, 0.68f, 0.7f + 0.2f * pulse);
            }
        }

        private void ShowCard(MarkerView marker)
        {
            cardRoot.gameObject.SetActive(true);
            cardTitle.text = marker.known ? marker.hotspot.clueTitle : "Not yet examined";
            cardBody.text = marker.known
                ? marker.hotspot.deductionText
                : "Find this clue while inspecting the artifact in a quest, and Simoun's note will be kept here.";
            Play(0.6f);
        }

        private void HideCard() => cardRoot.gameObject.SetActive(false);

        private void FitToScreen()
        {
            var area = ((RectTransform)transform).rect.size;
            if (area.x <= 1f || area.y <= 1f) return;
            float scale = Mathf.Min(1f, (area.x - ScreenMargin * 2f) / (windowSize.x + 40f),
                                        (area.y - ScreenMargin * 2f) / (windowSize.y + 40f));
            fit.localScale = new Vector3(scale, scale, 1f);
        }

        private void Play(float volumeScale)
        {
            if (tick == null) tick = GlossarySfx.Rustle(0.18f);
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

        // ── the drag area over the picture ──

        /// <summary>Turns the model with a finger and zooms with two, or with the mouse wheel on a desktop.</summary>
        private class DragSurface : MonoBehaviour, IDragHandler, IScrollHandler
        {
            public GlossaryModelViewer viewer;
            private float lastPinch;

#if ENABLE_INPUT_SYSTEM
            private void OnEnable() => EnhancedTouchSupport.Enable();
            private void OnDisable() => EnhancedTouchSupport.Disable();

            private int TouchCount => ETouch.activeTouches.Count;
            private Vector2 TouchPosition(int index) => ETouch.activeTouches[index].screenPosition;
#else
            private int TouchCount => Input.touchCount;
            private Vector2 TouchPosition(int index) => Input.GetTouch(index).position;
#endif

            public void OnDrag(PointerEventData eventData)
            {
                if (TouchCount >= 2) { Pinch(); return; }   // two fingers zoom instead of turning
                GlossaryModelStage.Instance.Drag(eventData.delta);
            }

            public void OnScroll(PointerEventData eventData)
            {
                GlossaryModelStage.Instance.Zoom(eventData.scrollDelta.y * 0.1f);
            }

            private void Pinch()
            {
                float distance = Vector2.Distance(TouchPosition(0), TouchPosition(1));
                if (lastPinch > 0f) GlossaryModelStage.Instance.Zoom((distance - lastPinch) * 0.002f);
                lastPinch = distance;
            }

            private void Update()
            {
                if (TouchCount < 2) lastPinch = 0f;
            }
        }
    }
}
