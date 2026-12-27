using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Lampara.Lobby
{
    /// <summary>
    /// The Lobby leaderboard as a scroll tucked into the right edge of the screen.
    ///
    /// Idle: the two rolls peek out of the edge, an arrow nudges left now and then, and a wax seal shows the player's
    /// rank. Drag the roll left (or tap it) and the scroll unrolls: the left roll travels with the finger, turning as
    /// it goes, and the parchment appears behind it; let go past halfway (or flick) and it opens, otherwise it rolls
    /// back. Drag it back, tap the roll or tap outside to roll it up. The top ten are written in, medals stamped on
    /// the first three, and the player's own row stays pinned at the foot.
    ///
    /// The whole scroll is ordinary UI in LobbyScene (prefab Game Prefabs/LeaderboardScroll) so its look can be
    /// changed in the editor; this script only moves the pieces and fills in the names. Rows are copies of
    /// <see cref="rowTemplate"/>. Rankings: <see cref="LeaderboardScrollData"/> (the player portal's list).
    /// </summary>
    public class LeaderboardScroll : MonoBehaviour
    {
        [Header("Pieces (built by LAMPARA > Lobby > Build Leaderboard Scroll; restyle them freely)")]
        public RectTransform anchor;          // right edge of the screen; slides for the entrance and when hidden
        public RectTransform leftRoll;        // travels as the scroll unrolls
        public RectTransform rightRoll;       // stays at the edge
        public RawImage leftRollPaper, rightRollPaper;   // turn as the scroll moves
        public RectTransform sheetMask;       // widens from the right roll to the left roll
        public RectTransform paper;           // the parchment; fixed to the right roll
        public RectTransform sheetShadow;     // soft shadow under the sheet, grows with it
        public RectTransform tab;             // arrow shown while rolled up
        public RectTransform arrow;
        public RectTransform rankSeal;        // wax seal with the player's rank, while rolled up
        public TMP_Text rankSealText;
        public Image catcher;                 // full screen behind the open scroll: dims and closes on a tap
        public RectTransform grip;            // what the finger holds (follows the left roll)

        [Header("List")]
        public ScrollRect list;
        public RectTransform topRowTemplate;  // ranks 1-3: a framed card (Medal, Rank, Name, Points, Highlight)
        public RectTransform rowTemplate;     // ranks 4+: a plain row (Rank, Name, Points, Highlight)
        public TMP_Text titleText, subtitleText;
        public string title = "Clasificación";
        public string subtitle = "Leaderboard";
        public Image tabGlow;                 // breathes while rolled up
        public TMP_Text statusText;
        public RectTransform youRow;          // pinned row: Rank, Name, Points, Of
        public Sprite[] medals = new Sprite[3];   // gold, silver, bronze

        [Header("Shape")]
        public float openWidth = 600f;        // parchment shown when fully open
        public float rollGap = 56f;           // distance between the rolls when rolled up
        public float rollInset = 26f;         // right roll's centre from the screen edge (half of it is off screen)
        public float hiddenOffset = 180f;     // how far it slides out when hidden
        [Range(0f, 1f)] public float dimAlpha = 0.55f;   // darkening behind the open scroll (URP overlays read weaker than the number)

        [Header("Honour Board (Fix_DT: a hanging board that slides in; rollGap 0, no rolls)")]
        public float tabGap = 18f;            // gap between the arrow tab / handle and the open edge (negative = overlaps the board)
        public float sealOffsetX = 0f;        // the rank seal's centre, from the open edge
        public float glowScale = 1f;          // strength of the breathing glow behind the tab
        public bool keepTab = false;          // the handle stays while open, its arrow turns to point right
        public RectTransform chainLeft, chainRight;   // the two chains the board hangs from: they ride the board's edges
        public float boardWidth = 0f;         // > 0 turns the chains on
        public float chainInset = 84f;        // chain centre from the board's side edge
        public float closedPeek = 0f;         // how much of the board stays showing when closed (the wood beside the handle)

        [Header("Timing")]
        public float entranceDelay = 1.3f;    // menu entrance clock: after the book
        public float nudgeEvery = 3.2f;
        public float openSpeed = 11f;
        public int shownRows = 10;

        // state
        private float open, target, hide = 1f, entranceAt = -1f, nudgeClock, velocity;
        private bool dragging, entered, wasSettled = true, needReveal = true;
        private float revealT = -1f;
        private Canvas canvas;
        private readonly List<RectTransform> rows = new List<RectTransform>();
        private int shownVersion = -1, dataVersion;
        private AudioSource audioSource;

        public bool IsOpen => target > 0.5f;
        /// <summary>How far the board is out, 0 closed .. 1 open (the Lobby mail fades while it is out, Fix_FB).</summary>
        public float OpenAmount => open;

        // The scroll can sit inside the Lobby's canvas (under its border): the screen scale is the root canvas's
        private float ScreenScale
        {
            get
            {
                var root = canvas != null ? canvas.rootCanvas : null;
                return root != null && root.scaleFactor > 0f ? root.scaleFactor : 1f;
            }
        }

        private void Awake()
        {
            if (OfflineMode.Active) { gameObject.SetActive(false); return; }   // Fix_HF: no leaderboard in the Offline Edition
            canvas = GetComponentInParent<Canvas>();
            if (rowTemplate != null) rowTemplate.gameObject.SetActive(false);
            if (topRowTemplate != null) topRowTemplate.gameObject.SetActive(false);
            if (catcher != null)
            {
                catcher.raycastTarget = false;
                var trigger = GetOrAdd<EventTrigger>(catcher.gameObject);
                var entry = new EventTrigger.Entry { eventID = EventTriggerType.PointerClick };
                entry.callback.AddListener(_ => { if (IsOpen) Close(); });
                trigger.triggers.Add(entry);
            }
            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            LeaderboardScrollData.Changed += OnDataChanged;
        }

        private void OnDestroy()
        {
            LeaderboardScrollData.Changed -= OnDataChanged;
        }

        private void Start()
        {
            if (titleText != null) { titleText.text = title; titleText.fontSize *= 1.2f; }   // Fix_CD: captions were 9-10 sp on a phone
            if (subtitleText != null) { subtitleText.text = subtitle; subtitleText.fontSize *= 1.2f; }
            PhoneSizes();
            SingleHeading();
            if (!LeaderboardScrollData.Fresh) StartCoroutine(LeaderboardScrollData.Fetch());
            OnDataChanged();
            Apply();
        }

        private void OnDataChanged() { dataVersion++; }

        /// <summary>
        /// Fix_FM: one heading in the text language ("Leaderboard"; LocRunner gives "Clasificación" in Español) instead of
        /// the Spanish title over a small English one: the subtitle is hidden and the title sits in the middle of its plaque.
        /// </summary>
        private void SingleHeading()
        {
            if (titleText == null) return;
            titleText.text = "Leaderboard";
            var sub = subtitleText;
            if (sub == null) foreach (var t in GetComponentsInChildren<TMP_Text>(true)) if (t.name == "Subtitle") { sub = t; break; }
            if (sub == null || sub.transform.parent != titleText.transform.parent) { if (sub != null) sub.gameObject.SetActive(false); return; }
            sub.gameObject.SetActive(false);
            var rt = titleText.rectTransform;
            float h = rt.rect.height;
            rt.anchorMin = new Vector2(rt.anchorMin.x, 0.5f); rt.anchorMax = new Vector2(rt.anchorMax.x, 0.5f);
            rt.pivot = new Vector2(rt.pivot.x, 0.5f);
            rt.sizeDelta = new Vector2(rt.sizeDelta.x, h);
            rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, 0f);
            titleText.alignment = TextAlignmentOptions.Center;
        }

        /// <summary>
        /// Fix_ED: the header's small words were 8-9 sp on a phone: the sub-title under "Clasificacion" and the caption under the plaque are now
        /// about 10-11 sp (their boxes a little taller). Found by name, so the prefab and the builder stay as they are.
        /// </summary>
        private void PhoneSizes()
        {
            foreach (var t in GetComponentsInChildren<TMP_Text>(true))
            {
                if (t.name == "Subtitle")
                {
                    t.enableAutoSizing = true; t.fontSizeMin = 26f; t.fontSizeMax = 27f; t.fontSize = 27f;
                    var rt = t.rectTransform; rt.offsetMin = new Vector2(rt.offsetMin.x, Mathf.Min(rt.offsetMin.y, 12f));
                }
                else if (t.name == "Caption")
                {
                    t.enableAutoSizing = true; t.fontSizeMin = 27f; t.fontSizeMax = 29f; t.fontSize = 29f;
                    var rt = t.rectTransform; rt.sizeDelta = new Vector2(rt.sizeDelta.x, Mathf.Max(rt.sizeDelta.y, 42f));
                }
            }
        }

        // ── input (from LeaderboardScrollHandle) ──

        private bool Usable => entered && hide < 0.05f;

        public void DragBegin(PointerEventData e)
        {
            if (!Usable) return;
            dragging = true;
            velocity = 0f;
            if (target < 0.5f) OnOpening();
        }

        public void DragMove(PointerEventData e)
        {
            if (!dragging) return;
            float scale = ScreenScale;
            float d = -e.delta.x / scale / Mathf.Max(1f, openWidth - closedPeek);          // left = open
            open = Mathf.Clamp01(open + d);
            float dt = Mathf.Max(Time.unscaledDeltaTime, 1f / 120f);
            velocity = Mathf.Lerp(velocity, d / dt, 0.5f);
        }

        public void DragEnd(PointerEventData e)
        {
            if (!dragging) return;
            dragging = false;
            bool opening = velocity > 1.2f || (velocity > -1.2f && open > 0.5f);
            target = opening ? 1f : 0f;
            wasSettled = false;
            if (!opening) PlayRustle(0.25f);
        }

        public void Tap()
        {
            if (!Usable) return;
            if (IsOpen) Close(); else Open();
        }

        public void Open()
        {
            if (target > 0.5f) return;
            target = 1f;
            wasSettled = false;
            OnOpening();
        }

        public void Close()
        {
            if (target < 0.5f) return;
            target = 0f;
            wasSettled = false;
            PlayRustle(0.25f);
        }

        private void OnOpening()
        {
            PlayRustle(0.4f);
            if (!LeaderboardScrollData.Fresh && !LeaderboardScrollData.Loading) StartCoroutine(LeaderboardScrollData.Fetch());
            needReveal = true;
        }

        private void PlayRustle(float volume)
        {
            var clip = Lampara.Glossary.GlossarySfx.Rustle(0.35f);
            if (clip != null) Lampara.FX.JuiceAudio.Play(clip, volume);
        }

        // ── every frame ──

        private void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 1f / 15f);

            // come in after the menu (and the book); step aside while a panel covers the menu
            if (!entered)
            {
                bool lobbyAnimating = FindFirstObjectByType<LobbyMenuAnimator>() != null;
                bool due = !lobbyAnimating || LobbyMenuAnimator.EntranceFinished || LobbyMenuAnimator.EntranceClock >= entranceDelay;
                if (due) { entered = true; entranceAt = Time.unscaledTime; }
            }
            bool covered = LobbyMenuAnimator.Covered || Lampara.Glossary.GlossaryService.IsOpen
                           || Lampara.Achievements.AchievementsPanel.IsOpen || Lampara.Settings.SettingsPanel.IsOpen;
            if (covered && target > 0f) { target = 0f; dragging = false; }
            float hideTarget = !entered || covered ? 1f : 0f;
            // out quickly (a panel or the loading screen is coming up), in gently (entrance, panel closed)
            hide = Mathf.MoveTowards(hide, hideTarget, dt / (hideTarget > hide ? 0.15f : 0.45f));

            // settle towards open / closed
            if (!dragging)
            {
                open = Mathf.Lerp(open, target, 1f - Mathf.Exp(-openSpeed * dt));
                if (Mathf.Abs(open - target) < 0.002f)
                {
                    open = target;
                    if (!wasSettled)
                    {
                        wasSettled = true;
                        var clip = target > 0.5f ? Lampara.FX.JuiceSfx.Landing() : null;
                        if (clip != null) Lampara.FX.JuiceAudio.Play(clip, 0.25f);
                    }
                }
            }

            // idle nudge while rolled up
            float peek = 0f;
            if (Usable && !dragging && target < 0.5f && open < 0.01f)
            {
                nudgeClock += dt;
                float n = nudgeClock % nudgeEvery;
                if (n < 0.7f) peek = Mathf.Sin(n / 0.7f * Mathf.PI) * (n < 0.35f ? 1f : 0.6f);
            }
            else nudgeClock = 0f;

            // write the rows in once the scroll is (nearly) open
            if (dataVersion != shownVersion) { Populate(); shownVersion = dataVersion; needReveal = true; }
            if (needReveal && open > 0.85f) { needReveal = false; revealT = 0f; StartReveal(); }
            if (revealT >= 0f) { revealT += dt; RevealRows(); if (revealT > 2f) revealT = -1f; }

            Apply(peek);
        }

        private void Apply(float peek = 0f)
        {
            if (anchor == null) return;
            float scale = ScreenScale;
            float safeRight = (Screen.width - Screen.safeArea.xMax) / scale;
            float hideEase = hide * hide * (3f - 2f * hide);
            anchor.anchoredPosition = new Vector2(-safeRight + hideOffsetEase(hideEase), 0f);
            var anchorGroup = GetOrAdd<CanvasGroup>(anchor.gameObject);
            anchorGroup.alpha = 1f - hide;
            anchorGroup.blocksRaycasts = hide < 0.05f;

            float shown = closedPeek + (openWidth - closedPeek) * open;
            float rightX = -rollInset;
            float leftX = rightX - rollGap - shown - peek * 14f;
            if (rightRoll != null) rightRoll.anchoredPosition = new Vector2(rightX, rightRoll.anchoredPosition.y);
            if (leftRoll != null) leftRoll.anchoredPosition = new Vector2(leftX, leftRoll.anchoredPosition.y);
            if (sheetMask != null)
            {
                sheetMask.anchoredPosition = new Vector2(rightX, sheetMask.anchoredPosition.y);
                sheetMask.sizeDelta = new Vector2(rollGap + shown + peek * 14f, sheetMask.sizeDelta.y);
            }
            if (sheetShadow != null)
            {
                sheetShadow.anchoredPosition = new Vector2(rightX + 12f, sheetShadow.anchoredPosition.y);
                sheetShadow.sizeDelta = new Vector2(rollGap + shown + 70f, sheetShadow.sizeDelta.y);
            }

            // the rolls turn with the paper
            float circumference = Mathf.PI * (leftRoll != null ? leftRoll.rect.width : 50f);
            float turn = (leftX - rightX) / Mathf.Max(1f, circumference);
            if (leftRollPaper != null) leftRollPaper.uvRect = new Rect(turn, 0f, 1f, 1f);
            if (rightRollPaper != null) rightRollPaper.uvRect = new Rect(-turn * 0.6f, 0f, 1f, 1f);

            float closedLook = Mathf.Clamp01(1f - open * 6f);
            if (tabGlow != null)
            {
                float breathe = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 2.2f);
                tabGlow.color = new Color(1f, 0.78f, 0.35f, (0.25f + 0.45f * breathe + 0.3f * peek) * closedLook * glowScale);
            }
            if (tab != null)
            {
                tab.anchoredPosition = new Vector2(leftX - tabGap - (keepTab ? 0f : peek * 22f), tab.anchoredPosition.y);   // the board's handle moves with the board, so no gap opens in the nudge
                SetAlpha(tab, keepTab ? 1f : closedLook);
                if (keepTab && arrow != null)
                {
                    var s = arrow.localScale;
                    arrow.localScale = new Vector3(Mathf.Lerp(1f, -1f, Mathf.SmoothStep(0f, 1f, open)), s.y, 1f);
                }
            }
            if (rankSeal != null)
            {
                rankSeal.anchoredPosition = new Vector2(leftX + sealOffsetX, rankSeal.anchoredPosition.y);
                SetAlpha(rankSeal, closedLook * (rankSealText != null && rankSealText.text.Length > 0 ? 1f : 0f));
            }
            if (grip != null) grip.anchoredPosition = new Vector2(leftX, grip.anchoredPosition.y);
            if (boardWidth > 0f)
            {
                // a chain shows only where the board is (the sliver left when closed has none)
                if (chainLeft != null)
                {
                    float x = leftX + chainInset;
                    chainLeft.gameObject.SetActive(x < rightX - 12f);
                    chainLeft.anchoredPosition = new Vector2(x, chainLeft.anchoredPosition.y);
                }
                if (chainRight != null)
                {
                    float x = leftX + boardWidth - chainInset;
                    chainRight.gameObject.SetActive(x < rightX - 12f);
                    chainRight.anchoredPosition = new Vector2(x, chainRight.anchoredPosition.y);
                }
            }

            if (catcher != null)
            {
                catcher.color = new Color(0f, 0f, 0f, dimAlpha * open);
                catcher.raycastTarget = open > 0.5f && !dragging;
            }
        }

        private float hideOffsetEase(float h) => h * hiddenOffset;

        // a missing component is not a true null in the editor, so no "??" with components here
        private static T GetOrAdd<T>(GameObject go) where T : Component
        {
            var c = go.GetComponent<T>();
            return c != null ? c : go.AddComponent<T>();
        }

        private static void SetAlpha(RectTransform rt, float a)
        {
            var g = GetOrAdd<CanvasGroup>(rt.gameObject);
            g.alpha = a;
            g.blocksRaycasts = a > 0.5f;
        }

        // ── rows ──

        private void Populate()
        {
            var data = DemoMode.Active ? null : LeaderboardScrollData.Rankings;
            if (statusText != null)
            {
                string s = "";
                if (data == null && LeaderboardScrollData.Loading) s = "Unrolling the records...";
                else if (data == null && LeaderboardScrollData.LastFailed) s = "The records could not be reached.\nTry again in a moment.";
                else if (data != null && data.Count == 0) s = "No one has been ranked yet.";
                else if (data != null && LeaderboardScrollData.LastFailed) s = "";
                if (DemoMode.Active) s = "Offline Demo · Rankings live in the online game";
                statusText.text = s;
                statusText.gameObject.SetActive(s.Length > 0);
            }
            if (rowTemplate == null) return;
            int count = data == null ? 0 : Mathf.Min(shownRows, data.Count);
            while (rows.Count < count)
            {
                var template = rows.Count < 3 && topRowTemplate != null ? topRowTemplate : rowTemplate;
                var r = Instantiate(template, rowTemplate.parent);
                r.name = "Row " + (rows.Count + 1);
                rows.Add(r);
            }
            var me = LeaderboardScrollData.Me();
            for (int i = 0; i < rows.Count; i++)
            {
                var row = rows[i];
                bool on = i < count;
                row.gameObject.SetActive(on);
                if (!on) continue;
                var e = data[i];
                bool medal = e.rank >= 1 && e.rank <= 3 && medals != null && medals.Length >= e.rank && medals[e.rank - 1] != null;
                SetText(row, "Rank", e.rank.ToString());
                SetText(row, "Name", LeaderboardScrollData.DisplayName(e));
                SetText(row, "Points", e.points.ToString("N0"));
                var medalImg = row.Find("Medal") != null ? row.Find("Medal").GetComponent<Image>() : null;
                if (medalImg != null) { medalImg.gameObject.SetActive(medal); if (medal) medalImg.sprite = medals[e.rank - 1]; }
                var hl = row.Find("Highlight");
                if (hl != null) hl.gameObject.SetActive(me != null && e.playerId == me.playerId);
                var cg = GetOrAdd<CanvasGroup>(row.gameObject);
                cg.alpha = open > 0.85f ? 1f : 0f;
            }

            // the player's own row and the seal
            if (youRow != null)
            {
                youRow.gameObject.SetActive(data != null);
                if (me != null)
                {
                    SetText(youRow, "Rank", "#" + me.rank);
                    SetText(youRow, "Name", LeaderboardScrollData.DisplayName(me));
                    SetText(youRow, "Points", me.points.ToString("N0"));
                    SetText(youRow, "Of", "Your place, of " + LeaderboardScrollData.TotalPlayers + " players");
                }
                else if (LeaderboardScrollData.UnderReview)
                {
                    // flagged by the server's anti-cheat (Fix_BO): still playing and saving, just not ranked for now
                    SetText(youRow, "Rank", "#-");
                    SetText(youRow, "Name", "Under Review");
                    SetText(youRow, "Points", "");
                    SetText(youRow, "Of", "Being checked · keep playing");
                }
                else
                {
                    SetText(youRow, "Rank", "#-");
                    SetText(youRow, "Name", "Not ranked yet");
                    SetText(youRow, "Points", "");
                    SetText(youRow, "Of", "");
                }
            }
            if (rankSealText != null) rankSealText.text = me != null ? "#" + me.rank : "";
            if (list != null) list.verticalNormalizedPosition = 1f;
        }

        private static void SetText(RectTransform row, string child, string text)
        {
            var t = row.Find(child);
            var tmp = t != null ? t.GetComponent<TMP_Text>() : null;
            if (tmp != null) tmp.text = text;
        }

        private void StartReveal()
        {
            foreach (var r in rows)
            {
                if (!r.gameObject.activeSelf) continue;
                var cg = GetOrAdd<CanvasGroup>(r.gameObject);
                cg.alpha = 0f;
            }
            var data = LeaderboardScrollData.Rankings;
            if (data == null) return;
            for (int i = 0; i < rows.Count && i < data.Count; i++)
            {
                var pts = rows[i].Find("Points");
                var tmp = pts != null ? pts.GetComponent<TMP_Text>() : null;
                if (tmp != null && rows[i].gameObject.activeSelf) Lampara.FX.UIJuice.CountUp(tmp, data[i].points, "{0:N0}", 0.7f, 0.1f + i * 0.07f);
            }
        }

        private void RevealRows()
        {
            for (int i = 0; i < rows.Count; i++)
            {
                var r = rows[i];
                if (!r.gameObject.activeSelf) continue;
                float p = Mathf.Clamp01((revealT - i * 0.07f) / 0.35f);
                var cg = r.GetComponent<CanvasGroup>();
                if (cg != null) cg.alpha = p;
                var medal = r.Find("Medal");
                if (medal != null && medal.gameObject.activeSelf)
                {
                    float s = p < 1f ? Mathf.LerpUnclamped(1.6f, 1f, Lampara.Achievements.AchievementUI.EaseOutBack(p)) : 1f;
                    medal.localScale = new Vector3(s, s, 1f);
                }
            }
        }
    }
}
