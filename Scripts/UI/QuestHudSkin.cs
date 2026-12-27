using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Lampara.Achievements;
using Lampara.FX;

namespace Lampara.UI
{
    /// <summary>
    /// Fix_DW: the in-quest HUD in the dark wood and brass style (Codex T-017; Mico's picks: dialogue = concept A with B's thin lamp-oil
    /// gauge, pause menu = concept B, results and title card = concept A). Applied at run time to the objects the quest scenes already
    /// have (names under the scene's "Dialogue Canvas"), so every Main Quest and the Tutorial change at once without touching the
    /// scene files: the dialogue band, the speaker's brass name plate, the answer cards (dark wood nameplates; the chosen right answer
    /// turns gold with a check), the suspicion gauge, the pause button, the pause menu (one tan card with four rows), the completion and
    /// Cover Blown boards (the tan notice card with button plates). Without the art (<see cref="AchievementArt.QuestHud"/>) nothing is touched.
    /// </summary>
    public static class QuestHudSkin
    {
        private static AchievementArt Art => AchievementArt.Instance;
        public static bool Active => Art != null && Art.QuestHud;

        public static readonly Color Ink = new Color32(0x3A, 0x28, 0x1A, 0xFF);
        public static readonly Color Cream = new Color32(0xF3, 0xE8, 0xCF, 0xFF);
        public static readonly Color DeepRed = new Color32(0x8B, 0x1A, 0x1A, 0xFF);
        private static readonly HashSet<int> done = new HashSet<int>();
        private static readonly Dictionary<int, Material> lightMats = new Dictionary<int, Material>();   // a card text's own material, kept while it wears the ink one

        // the band's top edge in canvas units (the screen is 1080 high); the answer cards sit above it, the name plate on it
        private const float BandTop = 262f, CardBottom = 305f;

        // the suspicion gauge's thickness: 1 = the first version (42 high). Mico asked for 30-40% thicker (1.35, 57 high), then 40-50% more
        // on top of that (9 Oct): 1.35 x 1.45 = about 1.95 (82 high)
        private const float GaugeThick = 1.95f;

        // Mico tuned these in the editor while playing (9 Oct) and they were read from the live SuspicionPanel; they do not scale with
        // GaugeThick. The lamp at the gauge's left end (anchored middle-left); the fill area inside the tube (offsets from the panel's
        // edges) and the fill bar's height scale.
        private static readonly Vector2 LampSize = new Vector2(40.5f, 81f), LampPos = new Vector2(37.4f, 19.3f);
        private const float LampScale = 1.49f;
        private static readonly Vector2 FillOffsetMin = new Vector2(70.38f, 31.95f), FillOffsetMax = new Vector2(-21.57f, -33.91f);
        private const float FillScaleY = 1.15f;

        /// <summary>How many canvas units one unit of this rect's own space is (the Tutorial's dialogue panel is scaled 1.1).</summary>
        private static float UnitOf(Transform t)
        {
            var canvas = t != null ? t.GetComponentInParent<Canvas>(true) : null;
            float c = canvas != null ? canvas.rootCanvas.transform.lossyScale.y : 1f;
            float u = t != null && c > 0.0001f ? t.lossyScale.y / c : 1f;
            return u > 0.0001f ? u : 1f;
        }

        /// <summary>Skins everything under one "Dialogue Canvas" (once per canvas object).</summary>
        public static void Apply(Transform canvasRoot)
        {
            if (!Active || canvasRoot == null || !done.Add(canvasRoot.GetInstanceID())) return;
            SkinDialogue(canvasRoot.Find("DialoguePanel"));
            SkinGauge(canvasRoot.Find("SuspicionPanel"));
            SkinPauseButton(canvasRoot.Find("Pausebutton"));
            SkinPauseMenu(canvasRoot.Find("PauseMenuPanel"));
            SkinResult(canvasRoot.Find("CompletionPanel"));
            SkinResult(canvasRoot.Find("GameOverPanel"));
            SkinResult(canvasRoot.Find("SuspicionInfoPanel"));        // the Tutorial's explanation card
            SkinSelectionCard(canvasRoot.Find("SelectionMenuPanel")); // the Tutorial's opening card
            SkinTitleCard(canvasRoot.Find("SubquestPanel"));
        }

        // ── the sub-quest title card: a dark wood plaque behind the small main-quest line and the big title ──

        private static void SkinTitleCard(Transform panel)
        {
            if (panel == null || Art.hudTitlePlaque == null) return;
            var plate = AchievementUI.NewSliced("TitlePlaque", panel, Art.hudTitlePlaque, Color.white, 2f);
            plate.transform.SetAsFirstSibling();
            var follow = plate.gameObject.AddComponent<QuestHudTitlePlate>();
            follow.title = panel.Find("SubquestTitle") as RectTransform;
            follow.mainLine = panel.Find("MainQuestLine") as RectTransform;
            plate.rectTransform.sizeDelta = new Vector2(1040f, 220f);
        }

        // ── dialogue ──

        private static void SkinDialogue(Transform dp)
        {
            if (dp == null) return;
            var panel = (RectTransform)dp;
            float panelH = panel.rect.height > 1f ? panel.rect.height : 259f;
            float f = UnitOf(dp);   // canvas units per unit of the panel's own space

            // the band: dark wood with a brass line along its top edge, from just under the screen to BandTop
            var band = dp.Find("Image") as RectTransform;
            if (band != null)
            {
                var img = band.GetComponent<Image>();
                if (img != null) { img.sprite = Art.hudBand; img.type = Image.Type.Simple; img.color = Color.white; img.preserveAspect = false; }
                float h = BandTop + 10f;                              // a little below the screen's foot (canvas units)
                var s = band.localScale;
                band.localScale = new Vector3(s.x, h / (panelH * f), s.z);
                band.anchoredPosition = new Vector2(band.anchoredPosition.x, (BandTop - h * 0.5f) / f - panelH * 0.5f);
            }

            // the speaker's name plate on the band's top edge
            var name = dp.Find("NpcNameText ") ?? dp.Find("NpcNameText");
            if (name != null) StyleNameLabel(name.GetComponent<TMP_Text>());

            // the three answer cards
            foreach (string n in new[] { "OptionAButton", "OptionBButton", "OptionCButton" })
            {
                var b = dp.Find(n);
                if (b != null) StyleCard(b.GetComponent<Button>());
            }
        }

        /// <summary>
        /// The speaker's name: dark ink on a brass plate that sits on the band's top edge and follows the text (it slides in on a new
        /// speaker). Called for the scene's label and, in the Tutorial, for the label it builds itself. Once per label.
        /// </summary>
        public static void StyleNameLabel(TMP_Text nameText)
        {
            if (!Active || nameText == null || Art.hudNamePlate == null) return;
            var dp = nameText.transform.parent;
            if (dp == null || dp.Find("NamePlate") != null) return;
            float panelH = ((RectTransform)dp).rect.height > 1f ? ((RectTransform)dp).rect.height : 259f;
            float f = UnitOf(dp);
            var rt = nameText.rectTransform;
            rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, BandTop / f - panelH * 0.5f);
            nameText.color = Ink;
            if (Art.inkMaterial != null && nameText.font == Art.font) nameText.fontSharedMaterial = Art.inkMaterial;
            var plate = AchievementUI.NewSliced("NamePlate", dp, Art.hudNamePlate, Color.white, 2f);
            plate.rectTransform.sizeDelta = new Vector2(480f, 84f) / f;
            plate.transform.SetSiblingIndex(nameText.transform.GetSiblingIndex());
            var follow = plate.gameObject.AddComponent<QuestHudNamePlate>();
            follow.text = nameText;
            follow.unit = f;
        }

        /// <summary>The y (in the dialogue panel's units) of an answer card's centre, so its foot sits just above the band.</summary>
        public static float CardCentreY(float cardHeight, RectTransform parent)
        {
            float panelH = parent != null && parent.rect.height > 1f ? parent.rect.height : 259f;
            float f = UnitOf(parent);
            return CardBottom / f + cardHeight * 0.5f - panelH * 0.5f;   // the height is already in the panel's units (LayoutChoices works in them)
        }

        /// <summary>Puts a card back to its normal look (a new line shows new answers).</summary>
        public static void StyleCard(Button card)
        {
            if (!Active || card == null) return;
            var img = card.GetComponent<Image>();
            if (img == null) return;
            img.sprite = Art.hudAnswer;
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = 2f;
            img.preserveAspect = false;
            img.color = Color.white;
            var text = card.GetComponentInChildren<TMP_Text>(true);
            if (text != null)
            {
                text.color = Color.white;
                if (lightMats.TryGetValue(text.GetInstanceID(), out var own)) { text.fontSharedMaterial = own; lightMats.Remove(text.GetInstanceID()); }
            }
            var check = card.transform.Find("Check");
            if (check != null) check.gameObject.SetActive(false);
        }

        /// <summary>A chosen answer: the right one turns gold with a check and dark text; a slip or a blunder warms or reddens the dark card.</summary>
        public static void OnChosen(Button card, ChoiceFeedback.Kind kind)
        {
            if (!Active || card == null) return;
            var img = card.GetComponent<Image>();
            if (img == null || img.sprite == null) return;
            var text = card.GetComponentInChildren<TMP_Text>(true);
            if (kind == ChoiceFeedback.Kind.Right)
            {
                img.sprite = Art.hudAnswerGold;
                img.color = Color.white;
                if (text != null)
                {
                    text.color = Ink;
                    // dark letters need the ink material (the cards' light one has a dark outline that muddies them)
                    if (Art.inkMaterial != null && text.font == Art.font && text.fontSharedMaterial != Art.inkMaterial)
                    {
                        lightMats[text.GetInstanceID()] = text.fontSharedMaterial;
                        text.fontSharedMaterial = Art.inkMaterial;
                    }
                }
                var rt = (RectTransform)card.transform;
                var check = rt.Find("Check") as RectTransform;
                if (check == null && Art.hudCheck != null)
                {
                    var c = AchievementUI.NewImage("Check", rt, Art.hudCheck, Color.white);
                    c.preserveAspect = true;
                    check = c.rectTransform;
                    check.anchorMin = check.anchorMax = new Vector2(0f, 0.5f);
                }
                if (check != null)
                {
                    float s = Mathf.Max(0.01f, Mathf.Abs(rt.localScale.x));
                    check.gameObject.SetActive(true);
                    check.sizeDelta = new Vector2(52f, 52f) / s;
                    check.anchoredPosition = new Vector2(54f / s, 0f);
                }
            }
            else
            {
                var tint = kind == ChoiceFeedback.Kind.Slip ? new Color(1f, 0.55f, 0.12f) : new Color(0.9f, 0.1f, 0.08f);
                img.color = Color.Lerp(Color.white, tint, 0.55f);
            }
        }

        // ── suspicion gauge (concept B's thin lamp-oil tube) ──

        private static void SkinGauge(Transform gauge)
        {
            if (gauge == null) return;
            var rt = (RectTransform)gauge;
            var back = gauge.GetComponent<Image>();
            if (back == null) return;
            // the scene scales the panel unevenly (0.55 x 0.82): put it at its real size so the caps are not squashed
            var sc = rt.localScale;
            rt.localScale = Vector3.one;
            rt.sizeDelta = new Vector2(570f, 42f * GaugeThick);
            back.sprite = Art.hudGauge;
            back.type = Image.Type.Sliced;
            back.pixelsPerUnitMultiplier = 2f / GaugeThick;   // the caps grow with the height, so they keep their shape
            back.color = Color.white;

            var border = gauge.Find("Border");
            if (border != null) border.gameObject.SetActive(false);

            var area = gauge.Find("Fill Area") as RectTransform;
            if (area != null)
            {
                area.anchorMin = Vector2.zero; area.anchorMax = Vector2.one;
                area.offsetMin = FillOffsetMin;
                area.offsetMax = FillOffsetMax;
                var fill = area.Find("Scaling image bar") as RectTransform;
                if (fill != null)
                {
                    fill.localScale = new Vector3(1f, FillScaleY, 1f);
                    var fi = fill.GetComponent<Image>();
                    if (fi != null) { fi.sprite = Art.hudGaugeFill; fi.type = Image.Type.Sliced; fi.pixelsPerUnitMultiplier = 9f / GaugeThick; }
                }
            }

            // the label keeps its size on screen
            var label = gauge.Find("SuspicionText") as RectTransform;
            if (label != null)
            {
                label.localScale = new Vector3(label.localScale.x * sc.x, label.localScale.y * sc.y, label.localScale.z * sc.y);
                label.anchoredPosition = new Vector2(label.anchoredPosition.x * sc.x, label.anchoredPosition.y * sc.y - 12f);   // 12 lower: the tube is thicker
            }

            if (Art.hudGaugeLamp != null)
            {
                var lamp = AchievementUI.NewImage("Lamp", gauge, Art.hudGaugeLamp, Color.white);
                lamp.preserveAspect = true;
                var l = lamp.rectTransform;
                l.anchorMin = l.anchorMax = new Vector2(0f, 0.5f);
                l.sizeDelta = LampSize;
                l.anchoredPosition = LampPos;
                l.localScale = Vector3.one * LampScale;
            }

            // Fix_FI: the tube reaches into the top-right corner (its tip as far from the screen edge as the Book's ring is from
            // the top-left), keeping its left end and lamp where they were; the label stays centred under it.
            if (rt.anchorMin.x > 0.99f && rt.anchorMax.x > 0.99f)
            {
                float u = UnitOf(gauge.parent);
                float right = -Lampara.Glossary.GlossaryHudButton.CornerGap / u;
                float w = rt.sizeDelta.x, left = rt.anchoredPosition.x - rt.pivot.x * w;
                float nw = Mathf.Max(w, right - left);
                rt.sizeDelta = new Vector2(nw, rt.sizeDelta.y);
                rt.anchoredPosition = new Vector2(left + rt.pivot.x * nw, rt.anchoredPosition.y);
            }
        }

        // ── pause button ──

        /// <summary>The round brass pause button (the Tutorial builds its own and calls this too).</summary>
        public static void SkinPauseButton(Transform go)
        {
            if (go == null) return;
            var img = go.GetComponent<Image>();
            var btn = go.GetComponent<Button>();
            if (img == null) return;
            var rt = (RectTransform)go;
            img.sprite = Art.hudPause;
            img.type = Image.Type.Simple;
            img.preserveAspect = true;
            img.color = Color.white;
            rt.sizeDelta = new Vector2(136f, 136f);
            rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, -62f);
            if (btn != null && Art.hudPausePressed != null)
            {
                btn.transition = Selectable.Transition.SpriteSwap;
                btn.targetGraphic = img;
                btn.spriteState = new SpriteState { pressedSprite = Art.hudPausePressed };
            }
        }

        // ── pause menu (concept B: one tan card, four rows) ──

        private static void SkinPauseMenu(Transform panel)
        {
            if (panel != null && Art.PauseRound) { SkinPauseRound(panel); return; }
            if (panel == null || !Art.PauseRows || Art.uiCard == null) return;
            var prt = (RectTransform)panel;
            var card = AchievementUI.NewRect("MenuCard", prt);
            card.sizeDelta = new Vector2(900f, 620f);
            card.anchoredPosition = new Vector2(0f, -10f);
            UiCard.Back(card);

            var order = new[] { ("Resume", "Resume", Art.hudIconResume), ("Save", "Save", Art.hudIconSave), ("Setting", "Options", Art.hudIconOptions), ("Quit", "Quit", Art.hudIconQuit) };
            float y = 195f;
            foreach (var (objName, word, icon) in order)
            {
                var orig = panel.Find(objName);
                var origBtn = orig != null ? orig.GetComponent<Button>() : null;
                if (origBtn == null) { y -= 130f; continue; }
                // the old round button stays (its click and script still do the work) but is not drawn
                var oi = orig.GetComponent<Image>(); if (oi != null) { oi.enabled = false; oi.raycastTarget = false; }
                var cap = orig.Find("Caption"); if (cap != null) cap.gameObject.SetActive(false);

                bool hot = objName == "Resume";
                var row = AchievementUI.NewSliced("Row_" + objName, card, hot ? Art.hudMenuRowHot : Art.hudMenuRow, Color.white, 2f);
                row.rectTransform.sizeDelta = new Vector2(760f, 104f);
                row.rectTransform.anchoredPosition = new Vector2(0f, y);
                row.raycastTarget = true;
                var b = row.gameObject.AddComponent<Button>();
                b.targetGraphic = row;
                b.transition = Selectable.Transition.SpriteSwap;
                b.spriteState = new SpriteState { highlightedSprite = Art.hudMenuRowHot, pressedSprite = Art.hudMenuRowHot, selectedSprite = hot ? Art.hudMenuRowHot : Art.hudMenuRow };
                var captured = origBtn;
                b.onClick.AddListener(() => captured.onClick.Invoke());
                var ic = AchievementUI.NewImage("Icon", row.transform, icon, Color.white);
                ic.preserveAspect = true;
                ic.rectTransform.sizeDelta = new Vector2(64f, 64f);
                ic.rectTransform.anchoredPosition = new Vector2(-300f, 0f);
                var t = AchievementUI.NewText("Label", row.transform, word, 54f, Ink, light: false);
                t.alignment = TextAlignmentOptions.MidlineLeft;
                var trt = t.rectTransform;
                trt.sizeDelta = new Vector2(480f, 90f);
                trt.anchoredPosition = new Vector2(10f, 4f);
                y -= 130f;
            }
        }

        /// <summary>
        /// Fix_EA: the earlier concept (Codex T-016 A, asked for by Mico's members, 9 Oct): the scene's four buttons (Resume / Save / Setting / Quit,
        /// already laid out in a row) become round gold buttons with a dark icon and the word under each; their clicks and scripts stay.
        /// </summary>
        private static void SkinPauseRound(Transform panel)
        {
            // Fix_EL (Mico: the pause menu should be centred): the answer cards are hidden while it is up, so it sits at the exact middle of the screen
            if (panel.GetComponent<QuestHudPauseVeil>() == null) panel.gameObject.AddComponent<QuestHudPauseVeil>();
            if (panel.GetComponent<QuestHudResumeFx>() == null) panel.gameObject.AddComponent<QuestHudResumeFx>();   // Fix_EM: Resume presses, flares, the rest sink
            var order = new[] { ("Resume", Art.hudIconResume), ("Save", Art.hudIconSave), ("Setting", Art.hudIconOptions), ("Quit", Art.hudIconQuit) };
            int slot = 0;
            foreach (var (objName, icon) in order)
            {
                var orig = panel.Find(objName) as RectTransform;
                if (orig == null) continue;
                var img = orig.GetComponent<Image>();
                var btn = orig.GetComponent<Button>();
                if (img != null)
                {
                    img.enabled = true; img.raycastTarget = true;
                    img.sprite = Art.hudPauseRound; img.type = Image.Type.Simple; img.preserveAspect = true; img.color = Color.white;
                }
                orig.anchorMin = orig.anchorMax = orig.pivot = new Vector2(0.5f, 0.5f);   // from the screen's centre, whatever the scene had
                orig.sizeDelta = new Vector2(PauseRoundSize, PauseRoundSize);
                orig.anchoredPosition = new Vector2((slot - 1.5f) * PauseRoundPitch, PauseRoundY);   // four buttons, evenly spaced either side of the middle
                slot++;
                if (btn != null && img != null)
                {
                    btn.transition = Selectable.Transition.SpriteSwap;
                    btn.targetGraphic = img;
                    btn.spriteState = new SpriteState { pressedSprite = Art.hudPauseRoundPressed, highlightedSprite = Art.hudPauseRound, selectedSprite = Art.hudPauseRound };
                }
                var iconT = orig.Find("Icon") as RectTransform;
                if (iconT == null)
                {
                    var ic = AchievementUI.NewImage("Icon", orig, icon, Color.white);
                    ic.preserveAspect = true; ic.raycastTarget = false;
                    iconT = ic.rectTransform;
                }
                iconT.anchorMin = iconT.anchorMax = iconT.pivot = new Vector2(0.5f, 0.5f);
                iconT.sizeDelta = new Vector2(PauseIconSize, PauseIconSize);
                iconT.anchoredPosition = Vector2.zero;
                var cap = orig.Find("Caption") as RectTransform;
                if (cap != null)
                {
                    cap.gameObject.SetActive(true);
                    cap.anchorMin = cap.anchorMax = cap.pivot = new Vector2(0.5f, 0.5f);
                    cap.sizeDelta = new Vector2(360f, 70f);
                    cap.anchoredPosition = new Vector2(0f, -PauseRoundSize * 0.5f - 34f);
                    var ct = cap.GetComponent<TMP_Text>();
                    if (ct != null) { ct.fontSize = 54f; ct.color = Cream; }
                }
            }
        }

        /// <summary>True when the round pause buttons can be built (their art is set).</summary>
        public static bool RoundPauseReady => Art != null && Art.PauseRound;

        /// <summary>
        /// Fix_EC: one round gold pause button with its dark icon and the word under it, built in code (the Tutorial's pause menu: the same buttons as the
        /// main quests). <paramref name="icon"/> is "resume", "save", "options" or "quit"; <paramref name="x"/> is the offset from the screen's centre.
        /// </summary>
        public static Button BuildRoundButton(Transform parent, string name, string word, string icon, UnityEngine.Events.UnityAction onClick, float x)
        {
            if (!RoundPauseReady) return null;
            var rt = AchievementUI.NewRect(name, parent);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(PauseRoundSize, PauseRoundSize);
            rt.anchoredPosition = new Vector2(x, PauseRoundY);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = Art.hudPauseRound; img.type = Image.Type.Simple; img.preserveAspect = true; img.color = Color.white;
            var btn = rt.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.transition = Selectable.Transition.SpriteSwap;
            btn.spriteState = new SpriteState { pressedSprite = Art.hudPauseRoundPressed, highlightedSprite = Art.hudPauseRound, selectedSprite = Art.hudPauseRound };
            btn.onClick.AddListener(onClick);

            Sprite sprite = icon == "save" ? Art.hudIconSave : icon == "options" ? Art.hudIconOptions : icon == "quit" ? Art.hudIconQuit : Art.hudIconResume;
            var ic = AchievementUI.NewImage("Icon", rt, sprite, Color.white);
            ic.preserveAspect = true; ic.raycastTarget = false;
            ic.rectTransform.anchorMin = ic.rectTransform.anchorMax = ic.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            ic.rectTransform.sizeDelta = new Vector2(PauseIconSize, PauseIconSize);
            ic.rectTransform.anchoredPosition = Vector2.zero;

            var cap = AchievementUI.NewText("Caption", rt, word, 54f, Cream, light: true);
            cap.alignment = TextAlignmentOptions.Center;
            cap.raycastTarget = false;
            cap.rectTransform.anchorMin = cap.rectTransform.anchorMax = cap.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            cap.rectTransform.sizeDelta = new Vector2(360f, 70f);
            cap.rectTransform.anchoredPosition = new Vector2(0f, -PauseRoundSize * 0.5f - 34f);
            rt.gameObject.AddComponent<Lampara.Glossary.GlossaryPressScale>().target = rt;
            return btn;
        }

        // the round pause buttons (canvas units of a 1080-high screen): as in the concept, a row at the middle of the screen, the word under each
        // Fix_EL: Y 160 -> 35 puts the middle of the button + its word on the middle of the screen (Fix_EC had raised it to 160 to clear the answer cards; they are hidden while paused now)
        private const float PauseRoundSize = 250f, PauseRoundY = 35f, PauseRoundPitch = 350f, PauseIconSize = 124f;

        // ── completion and Cover Blown boards (concept A: the tan notice card with button plates) ──

        // A result board is told apart by its children: the main quests' completion (SubQuestTitleText), Cover Blown (RetryButton),
        // the Tutorial's completion (FinishButton) and its explanation card (CloseSuspicionInfoButton).
        private static void SkinResult(Transform panel)
        {
            if (panel == null || Art.uiCard == null || !ButtonPlate.Ready) return;
            var rt = (RectTransform)panel;
            var back = panel.GetComponent<Image>();
            if (back != null) { back.sprite = Art.uiCard; back.type = Image.Type.Sliced; back.pixelsPerUnitMultiplier = 1.2f; back.color = Color.white; back.preserveAspect = false; }
            rt.sizeDelta = new Vector2(760f, 460f);
            rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, -40f);

            if (panel.Find("SubQuestTitleText") != null)
            {
                var heading = AchievementUI.NewText("Heading", panel, "Sub Quest Complete", 60f, Ink, light: false);
                heading.rectTransform.sizeDelta = new Vector2(660f, 90f);
                heading.rectTransform.anchoredPosition = new Vector2(0f, 150f);
                Place(panel.Find("SubQuestTitleText"), 0f, 40f, 640f, 120f, 1f, 40f, Ink, false);
                PlateButton(panel.Find("BacktoLobbyButton"), -175f, -135f, 300f, 100f, primary: false, "Lobby");
                PlateButton(panel.Find("ContinueButton"), 175f, -135f, 300f, 100f, primary: true, "Continue");
            }
            else if (panel.Find("RetryButton") != null)
            {
                Place(panel.Find("TitleText"), 0f, 135f, 640f, 90f, 1f, 64f, DeepRed, false);
                Place(panel.Find("DescriptionText"), 0f, 20f, 620f, 150f, 1f, 36f, Ink, true);
                var retry = panel.Find("RetryButton") as RectTransform;
                if (retry != null) { retry.sizeDelta = new Vector2(330f, 100f); retry.anchoredPosition = new Vector2(0f, -140f); }
            }
            else
            {
                // the Tutorial's completion board and its suspicion explanation: dark title, ink words, one plate button
                Place(panel.Find("TitleText"), 0f, 135f, 640f, 90f, 1f, 64f, Ink, false);
                Place(panel.Find("DescriptionText"), 0f, 0f, 640f, 180f, 1f, 34f, Ink, true);
                PlateButton(panel.Find("FinishButton") ?? panel.Find("CloseSuspicionInfoButton"), 0f, -150f, 330f, 100f, primary: true, null);
            }
        }

        // ── the Tutorial's opening card ("Tutorial" + Understood): the tan card instead of the old parchment board ──

        private static void SkinSelectionCard(Transform panel)
        {
            if (panel == null || Art.uiCard == null || !ButtonPlate.Ready) return;
            var board = panel.Find("Image");
            var bi = board != null ? board.GetComponent<Image>() : null;
            if (bi != null)
            {
                bi.sprite = Art.uiCard; bi.type = Image.Type.Sliced; bi.pixelsPerUnitMultiplier = 1.2f; bi.color = Color.white; bi.preserveAspect = false;
                var br = (RectTransform)board;
                br.anchorMin = br.anchorMax = new Vector2(0.5f, 0.5f);
                br.localScale = Vector3.one;
                br.sizeDelta = new Vector2(820f, 480f);
                br.anchoredPosition = new Vector2(0f, 0f);
            }
            Place(panel.Find("PromptText"), 0f, 80f, 700f, 130f, 1f, 80f, Ink, false);
            PlateButton(panel.Find("ARButton"), 0f, -120f, 360f, 104f, primary: true, null);
        }

        private static void Place(Transform t, float x, float y, float w, float h, float scale, float maxFont, Color color, bool wrap)
        {
            if (t == null) return;
            var r = (RectTransform)t;
            r.localScale = new Vector3(scale, scale, scale);
            r.sizeDelta = new Vector2(w, h);
            r.anchoredPosition = new Vector2(x, y);
            var tx = t.GetComponent<TMP_Text>();
            if (tx == null) return;
            tx.enableVertexGradient = false;
            tx.color = color;
            if (Art.inkMaterial != null && tx.font == Art.font) tx.fontSharedMaterial = Art.inkMaterial;
            tx.margin = Vector4.zero;   // the Tutorial's texts carry text margins that shrink a title to its minimum or widen a paragraph past its box
            tx.enableAutoSizing = true;
            tx.fontSizeMax = maxFont;
            tx.fontSizeMin = Mathf.Min(18f, maxFont);
            tx.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            tx.overflowMode = TextOverflowModes.Overflow;
            tx.alignment = TextAlignmentOptions.Center;
        }

        private static void PlateButton(Transform t, float x, float y, float w, float h, bool primary, string word)
        {
            if (t == null) return;
            var r = (RectTransform)t;
            r.localScale = Vector3.one;
            r.sizeDelta = new Vector2(w, h);
            r.anchoredPosition = new Vector2(x, y);
            var img = t.GetComponent<Image>();
            var cap = t.Find("Caption");
            TMP_Text label = cap != null ? cap.GetComponent<TMP_Text>() : null;
            if (label == null) label = t.Find("Text (TMP)") != null ? t.Find("Text (TMP)").GetComponent<TMP_Text>() : null;   // the Tutorial's buttons keep their own word
            if (label == null) label = AchievementUI.NewText("Caption", t, word ?? "", 40f, Ink, light: false);
            var lr = label.rectTransform;
            lr.anchorMin = Vector2.zero; lr.anchorMax = Vector2.one; lr.pivot = new Vector2(0.5f, 0.5f);
            lr.offsetMin = new Vector2(10f, 6f); lr.offsetMax = new Vector2(-10f, -6f);
            lr.localScale = Vector3.one;
            if (word != null) label.text = word;
            label.fontSize = 40f;
            label.alignment = TextAlignmentOptions.Center;
            label.gameObject.SetActive(true);
            if (img != null) { img.preserveAspect = false; ButtonPlate.Style(img, label, primary); }
            if (primary && Art.inkMaterial != null && label.font == Art.font) label.fontSharedMaterial = Art.inkMaterial;
        }
    }
}
