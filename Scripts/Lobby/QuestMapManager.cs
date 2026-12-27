using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using TMPro;

/// <summary>
/// Manages the Quest Map UI in the Lobby Scene.
/// Displays 7 Main Quest nodes with lock/unlock/completed states
/// based on the player's current progression in GameManager.
///
/// Each node shows:
/// - Quest title (e.g., "MQ1: The Mask of Simoun")
/// - Chapter range (e.g., "Chapters 1–8")
/// - Lock icon (for unfinished prerequisite MQs)
/// - Completed badge (for finished MQs)
/// - Highlighted styling for the current active MQ
///
/// Usage: Add this component to a GameObject in LobbyScene.
/// Configure the questNodes array in the Inspector with 7 entries.
/// Wire each node's button OnClick to call OnQuestNodeClicked(mainQuestID).
///
/// Used in: LobbyScene only.
/// </summary>
public class QuestMapManager : MonoBehaviour
{
    /// <summary>
    /// Represents a single Main Quest node on the quest map.
    /// </summary>
    [System.Serializable]
    public class QuestNode
    {
        /// <summary>Which Main Quest this node represents (1–7).</summary>
        public int mainQuestID;

        /// <summary>Display title (e.g., "MQ1: The Mask of Simoun").</summary>
        public string questTitle;

        /// <summary>Chapter range display text (e.g., "Chapters 1–8").</summary>
        public string chapterRange;

        /// <summary>Scene name to load when this node is clicked.</summary>
        public string sceneName;

        /// <summary>The Button component for this node.</summary>
        [Header("UI References")]
        public Button nodeButton;

        /// <summary>Lock overlay shown when this MQ is not yet unlocked.</summary>
        public GameObject lockOverlay;

        /// <summary>Completed badge/checkmark shown when this MQ is finished.</summary>
        public GameObject completedBadge;

        /// <summary>Text element showing the quest title on the node.</summary>
        public TMP_Text titleText;

        /// <summary>Text element showing the chapter range on the node.</summary>
        public TMP_Text chapterText;

        /// <summary>Optional big Roman numeral. When set, the title shows only the quest name.</summary>
        public TMP_Text numeralText;

        /// <summary>Optional status line: "In Progress", "Completed" or "Locked".</summary>
        public TMP_Text statusText;

        /// <summary>Optional glow behind the card, shown (and gently pulsing) on the current quest.</summary>
        public Image currentHighlight;

        /// <summary>Optional backing behind the status line, shown only on the current quest.</summary>
        public GameObject currentBadge;

        /// <summary>Optional emblem picture of this quest (Fix_DG); dimmed while the quest is locked.</summary>
        public Image emblemImage;

        /// <summary>Optional round pin the emblem sits in (Fix_DL "Manila Route"); swaps to the locked pin while locked.</summary>
        public Image medallionImage;

        // Authored sizes, captured on the first draw so repeated draws stay stable.
        [System.NonSerialized] public bool statusLayoutKnown;
        [System.NonSerialized] public float statusBoxWidth;
        [System.NonSerialized] public float badgeMinWidth;
    }

    /// <summary>All 7 quest nodes, configured in the Inspector.</summary>
    [Header("Quest Nodes (Configure 7 entries for MQ1–MQ7)")]
    public QuestNode[] questNodes;

    /// <summary>Color for the currently active quest node.</summary>
    [Header("Visual Settings")]
    [Tooltip("Highlight color for the currently active quest node")]
    public Color activeQuestColor = new Color(0.2f, 0.6f, 1f, 1f);

    /// <summary>Color for completed quest nodes.</summary>
    [Tooltip("Color for completed quest nodes")]
    public Color completedQuestColor = new Color(0.3f, 0.8f, 0.3f, 1f);

    /// <summary>Color for locked quest nodes.</summary>
    [Tooltip("Color for locked quest nodes")]
    public Color lockedQuestColor = new Color(0.3f, 0.3f, 0.3f, 0.6f);

    /// <summary>Default color for unlocked but not current quest nodes.</summary>
    [Tooltip("Default color for unlocked quest nodes")]
    public Color defaultQuestColor = new Color(1f, 1f, 1f, 1f);

    [Header("Card Pictures (Fix_DG)")]
    [Tooltip("Card picture of an unlocked quest. With the locked picture also set, cards swap pictures by state " +
             "and are no longer tinted with the colours above.")]
    public Sprite cardSprite;
    [Tooltip("Card picture of a locked quest.")]
    public Sprite lockedCardSprite;
    [Tooltip("Tint of a locked quest's emblem")]
    public Color lockedEmblemColor = new Color(0.55f, 0.48f, 0.40f, 0.45f);

    [Header("Manila Route (Fix_DL)")]
    [Tooltip("The round pin of an open quest (each node's medallionImage).")]
    public Sprite medallionSprite;
    [Tooltip("The round pin of a locked quest.")]
    public Sprite lockedMedallionSprite;
    [Tooltip("The dotted route through the pins; bright up to the current quest.")]
    public QuestMapRoute route;
    [Tooltip("Size of every quest pin (medallion, emblem, plate and its texts) at runtime. Fix_CD: 1.14; Fix_DM: 1.14 x 1.2.")]
    public float nodeScale = 1.14f;

    [Header("Status Line")]
    public Color inProgressTextColor = new Color(0.98f, 0.85f, 0.55f, 1f);
    public Color completedTextColor = new Color(0.24f, 0.30f, 0.08f, 1f);
    public Color lockedTextColor = new Color(0.25f, 0.17f, 0.10f, 1f);
    [Tooltip("Text opacity on locked cards")]
    [Range(0f, 1f)] public float lockedTextAlpha = 0.9f;   // Fix_CD: was 0.75 (locked quests were hard to read)

    [Header("Board Fit")]
    [Tooltip("The board that holds the cards. It is scaled down to fit screens narrower or shorter than its design size.")]
    public RectTransform boardRoot;
    public Vector2 boardDesignSize = new Vector2(1776f, 1000f);
    [Tooltip("Space kept between the board and the screen edges.")]
    public float boardMargin = 24f;

    private Image pulsingHighlight;
    private Vector2 lastBoardArea;

    /// <summary>The Main Quest the map was last drawn for (8 = story finished). The opening animation starts its ripple there.</summary>
    public int CurrentMainQuest { get; private set; }

    /// <summary>The board's fit-to-screen scale (QuestMapPanelAnimator animates on top of it).</summary>
    public float BoardFitScale { get; private set; } = 1f;

    /// <summary>Space kept between the status line and each rounded end of its pill.</summary>
    private const float StatusPadding = 22f;   // Fix_ED: was 30 (the line needs the room at its new size)

    /// <summary>
    /// Records the authored width of a node's status box and pill the first time the node is drawn,
    /// so later redraws size them from the design rather than from whatever the last redraw left.
    /// </summary>
    private static void RememberStatusLayout(QuestNode node)
    {
        if (node.statusLayoutKnown) return;
        node.statusLayoutKnown = true;
        node.statusBoxWidth = node.statusText.rectTransform.rect.width;
        var badgeRect = node.currentBadge != null ? node.currentBadge.GetComponent<RectTransform>() : null;
        node.badgeMinWidth = badgeRect != null ? badgeRect.rect.width : 0f;
    }

    /// <summary>Widens or narrows the pill behind the status line so it hugs the text.</summary>
    private static void FitBadgeToStatus(QuestNode node)
    {
        var badgeRect = node.currentBadge != null ? node.currentBadge.GetComponent<RectTransform>() : null;
        if (badgeRect == null) return;

        node.statusText.ForceMeshUpdate();
        float width = Mathf.Clamp(node.statusText.preferredWidth + StatusPadding * 2f,
                                  node.badgeMinWidth, node.statusBoxWidth);
        badgeRect.sizeDelta = new Vector2(width, badgeRect.sizeDelta.y);
    }

    /// <summary>
    /// Fix_ED: the pins' three lines were 7-10 sp on a phone (small boxes made their auto-size shrink to 14-17 units, then x 1.2). The plate is a little bigger
    /// (300 x 158), the boxes are taller, and each line has a floor of 22-23 units: with the pin scale of 1.2 that is 26-27 units, about 10 sp. A name
    /// of two lines ("Collapse and Consequences") fits the title box.
    /// </summary>
    private void PhoneLayout(QuestNode node)
    {
        var plate = node.nodeButton != null ? node.nodeButton.GetComponent<RectTransform>() : null;
        if (plate != null) plate.sizeDelta = new Vector2(Mathf.Max(plate.sizeDelta.x, 300f), Mathf.Max(plate.sizeDelta.y, 158f));
        PlaceNodeText(node.titleText, new Vector2(274f, 66f), new Vector2(0f, 26f), 23f, 27f, wrap: true);
        PlaceNodeText(node.chapterText, new Vector2(274f, 32f), new Vector2(0f, -16f), 22f, 24f, wrap: false);
        var badge = node.currentBadge != null ? node.currentBadge.GetComponent<RectTransform>() : null;
        if (badge != null) { badge.anchoredPosition = new Vector2(0f, -55f); badge.sizeDelta = new Vector2(badge.sizeDelta.x, 38f); }
        PlaceNodeText(node.statusText, new Vector2(300f, 34f), new Vector2(0f, -56f), 22f, 24f, wrap: false);
        node.statusLayoutKnown = false;   // the status box was just resized: measure it again on the next draw
    }

    private static void PlaceNodeText(TMP_Text t, Vector2 size, Vector2 pos, float min, float max, bool wrap)
    {
        if (t == null) return;
        var rt = t.rectTransform;
        rt.sizeDelta = size;
        rt.anchoredPosition = pos;
        t.enableAutoSizing = true;
        t.fontSizeMax = max;
        t.fontSizeMin = min;
        t.fontSize = max;
        t.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
        t.overflowMode = TextOverflowModes.Ellipsis;
    }

    /// <summary>Enables TMP auto-size (designer size becomes the max) so node text stays inside its box.</summary>
    private static void FitToNode(TMP_Text text, float minSize, bool wrap)
    {
        if (text.enableAutoSizing) return;
        text.fontSizeMax = text.fontSize;
        text.fontSizeMin = Mathf.Min(minSize, text.fontSize);
        text.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
        text.enableAutoSizing = true;
        text.overflowMode = TextOverflowModes.Ellipsis;
    }

    /// <summary>
    /// Initializes the quest map by reading player progress from GameManager
    /// and setting each node's visual state (locked, current, completed).
    /// </summary>
    void Start()
    {
        if (questNodes == null || questNodes.Length == 0)
        {
            Debug.LogWarning("[QuestMapManager] No quest nodes configured!");
            return;
        }
        // Fix_CD: the cards (and their 8 sp labels) are 14% bigger; the board has room between them
        foreach (var n in questNodes)
            if (n != null && n.nodeButton != null) { PhoneLayout(n); n.nodeButton.transform.localScale *= nodeScale; }
        // Fix_DL: the route is measured now, with the pins at rest and at their final size (the map is still closed)
        if (route != null) route.EnsureBuilt();

        int currentMQ = 1;
        if (GameManager.Instance != null && GameManager.Instance.currentData != null)
        {
            currentMQ = GameManager.Instance.currentData.currentMainQuest;
        }

        Debug.Log($"[QuestMapManager] Player is at MQ{currentMQ}. Updating quest map...");
        ApplyProgress(currentMQ);
        WireReplayButtons();
    }

    // ── progress from the server ──
    // A session resumed with Remember Me skips the login handler, so when the Lobby opens GameManager still holds the
    // default progress (MQ1, SQ1) until LobbyManager's /auth/me reply arrives. The map used to draw once in Start and
    // never again, so it showed a new account's map until the player went into a quest and back.

    /// <summary>The account whose progress has been loaded from the server this session (0 = not yet).</summary>
    public static int SyncedPlayerId { get; private set; }

    /// <summary>True once the current account's progress has come from the server this session.</summary>
    public static bool ProgressSynced =>
        SyncedPlayerId > 0 && GameManager.Instance != null && GameManager.Instance.currentData != null &&
        GameManager.Instance.currentData.playerID == SyncedPlayerId;

    /// <summary>LobbyManager calls this when the server's progress has been copied into GameManager:
    /// remembers it and redraws every quest map in the scene.</summary>
    public static void MarkSynced(int playerId)
    {
        SyncedPlayerId = playerId;
        foreach (var map in FindObjectsByType<QuestMapManager>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            map.Refresh();
    }

    /// <summary>Redraws the nodes from GameManager's current progress.</summary>
    public void Refresh()
    {
        if (questNodes == null || questNodes.Length == 0) return;
        int currentMQ = GameManager.Instance != null && GameManager.Instance.currentData != null
            ? GameManager.Instance.currentData.currentMainQuest : 1;
        ApplyProgress(Mathf.Max(1, currentMQ));
    }

    /// <summary>
    /// Completed cards open the replay picker. The cards had no click handler in the scene, so it is added here;
    /// the in-progress and locked cards keep doing nothing (the Lobby's Start button continues the story).
    /// </summary>
    private void WireReplayButtons()
    {
        foreach (var node in questNodes)
        {
            if (node.nodeButton == null) continue;
            int id = node.mainQuestID;
            node.nodeButton.onClick.AddListener(() =>
            {
                int currentMQ = GameManager.Instance != null && GameManager.Instance.currentData != null
                    ? GameManager.Instance.currentData.currentMainQuest : 1;
                if (id < currentMQ) OnQuestNodeClicked(id);
            });
        }
    }

    /// <summary>Keeps the board inside the screen and pulses the current quest's glow.</summary>
    void LateUpdate()
    {
        FitBoard();

        if (pulsingHighlight != null && pulsingHighlight.gameObject.activeInHierarchy)
        {
            var c = pulsingHighlight.color;
            c.a = 0.35f + 0.25f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 2.4f));   // Fix_DL: subtler (was 0.6-1.0)
            pulsingHighlight.color = c;
        }
    }

    /// <summary>Scales the board down (never up) so it fits the screen with a margin on every side.</summary>
    private void FitBoard()
    {
        if (boardRoot == null || boardRoot.parent == null || !boardRoot.gameObject.activeInHierarchy) return;
        var area = ((RectTransform)boardRoot.parent).rect.size;
        if (area == lastBoardArea) return;
        lastBoardArea = area;
        float scale = Mathf.Min(1f,
            (area.x - boardMargin * 2f) / boardDesignSize.x,
            (area.y - boardMargin * 2f) / boardDesignSize.y);
        boardRoot.sizeDelta = boardDesignSize;
        boardRoot.localScale = new Vector3(scale, scale, 1f);
        BoardFitScale = scale;
    }

    /// <summary>
    /// Sets every node's look from the player's current Main Quest: earlier quests are completed,
    /// the current one is in progress, later ones are locked.
    /// </summary>
    public void ApplyProgress(int currentMQ)
    {
        CurrentMainQuest = currentMQ;
        if (route != null) route.Apply(currentMQ);   // Fix_DL: travelled part bright, the road ahead dim
        pulsingHighlight = null;

        foreach (var node in questNodes)
        {
            bool unlocked = node.mainQuestID <= currentMQ;
            bool completed = !DemoMode.Active && node.mainQuestID < currentMQ;
            bool isCurrent = node.mainQuestID == currentMQ;

            // Set lock/complete badges
            if (node.lockOverlay != null) node.lockOverlay.SetActive(!unlocked);
            if (node.completedBadge != null) node.completedBadge.SetActive(completed);
            if (node.currentHighlight != null)
            {
                node.currentHighlight.gameObject.SetActive(isCurrent);
                if (isCurrent) pulsingHighlight = node.currentHighlight;
            }
            if (node.currentBadge != null) node.currentBadge.SetActive(isCurrent);

            // Set button interactability
            if (node.nodeButton != null) node.nodeButton.interactable = unlocked;

            // Set text — same "II: Power and Education" structure as the in-quest titles,
            // shrunk to fit the node so long names never spill onto neighbouring nodes.
            // With a separate numeral, the title keeps only the name.
            string fullTitle = QuestLabels.MainQuest(node.mainQuestID, node.questTitle);
            if (node.numeralText != null)
            {
                node.numeralText.text = QuestLabels.ToRoman(node.mainQuestID);
                node.numeralText.alpha = unlocked ? 1f : lockedTextAlpha;
                int split = fullTitle.IndexOf(": ");
                if (split >= 0) fullTitle = fullTitle.Substring(split + 2);
            }
            if (node.titleText != null)
            {
                FitToNode(node.titleText, 14f, true);
                node.titleText.text = fullTitle;
                node.titleText.alpha = unlocked ? 1f : lockedTextAlpha;
            }
            if (node.chapterText != null)
            {
                FitToNode(node.chapterText, 16f, false);
                node.chapterText.text = node.chapterRange;
                node.chapterText.alpha = unlocked ? 1f : lockedTextAlpha;
            }
            if (node.statusText != null)
            {
                // The status line now carries a sub-quest count, so it is measured inside the pill's
                // inner width and allowed to shrink, and the pill is then sized to the line. That way
                // the text never sits on the pill's border, whatever sub-quest the player is on.
                RememberStatusLayout(node);
                var statusRect = node.statusText.rectTransform;
                statusRect.sizeDelta = new Vector2(node.statusBoxWidth - StatusPadding * 2f, statusRect.sizeDelta.y);
                FitToNode(node.statusText, 12f, false);
                node.statusText.text = DemoMode.Active ? "" : isCurrent ? InProgressLabel(node.mainQuestID) : completed ? "Completed · Replay" : "Locked";
                node.statusText.color = isCurrent ? inProgressTextColor : completed ? completedTextColor : lockedTextColor;
                if (!unlocked) node.statusText.alpha = lockedTextAlpha;
                if (isCurrent) FitBadgeToStatus(node);
            }

            // Apply visual styling based on state
            Image buttonImage = node.nodeButton != null ? node.nodeButton.GetComponent<Image>() : null;
            if (node.emblemImage != null) node.emblemImage.color = unlocked ? Color.white : lockedEmblemColor;
            if (node.medallionImage != null && medallionSprite != null && lockedMedallionSprite != null)
                node.medallionImage.sprite = unlocked ? medallionSprite : lockedMedallionSprite;   // Fix_DL
            if (buttonImage != null && cardSprite != null && lockedCardSprite != null)
            {
                // Fix_DG: the dark card pictures carry the state themselves (locked = dull bronze frame).
                buttonImage.sprite = unlocked ? cardSprite : lockedCardSprite;
                buttonImage.color = Color.white;
            }
            else if (buttonImage != null)
            {
                if (!unlocked)
                    buttonImage.color = lockedQuestColor;
                else if (isCurrent)
                    buttonImage.color = activeQuestColor;
                else if (completed)
                    buttonImage.color = completedQuestColor;
                else
                    buttonImage.color = defaultQuestColor;
            }
        }
    }

    /// <summary>
    /// "In Progress · III.2 of 4": where the player actually stands inside the quest they are on, so the map
    /// answers "which sub-quest am I on?" without starting it.
    /// </summary>
    private static string InProgressLabel(int mainQuest)
    {
        var data = GameManager.Instance != null ? GameManager.Instance.currentData : null;
        int subQuest = data != null ? Mathf.Max(1, data.currentSubQuest) : 1;
        int total = Lampara.Quests.QuestCatalog.SubQuestNames(mainQuest).Count;
        string indicator = QuestLabels.SubQuestIndicator(mainQuest, subQuest);
        return total > 0 ? $"In Progress · {indicator} of {total}" : $"In Progress · {indicator}";
    }

    /// <summary>
    /// Called when a quest node is clicked. Loads the corresponding MQ scene.
    /// Only allows loading if the quest is unlocked (mainQuestID <= currentMainQuest).
    /// A completed quest opens the replay picker instead: the player picks a sub-quest and plays it
    /// again without saving anything (Lampara.Quests.QuestReplay).
    /// </summary>
    /// <param name="mainQuestID">The Main Quest number to load (1–7).</param>
    public void OnQuestNodeClicked(int mainQuestID)
    {
        int currentMQ = 1;
        if (GameManager.Instance != null && GameManager.Instance.currentData != null)
        {
            currentMQ = GameManager.Instance.currentData.currentMainQuest;
        }

        // Safety check: don't allow loading locked quests
        if (mainQuestID > currentMQ)
        {
            Debug.LogWarning($"[QuestMapManager] MQ{mainQuestID} is locked! Player is at MQ{currentMQ}.");
            return;
        }

        // Find the matching node
        QuestNode targetNode = null;
        foreach (var node in questNodes)
        {
            if (node.mainQuestID == mainQuestID)
            {
                targetNode = node;
                break;
            }
        }

        if (targetNode == null || string.IsNullOrEmpty(targetNode.sceneName))
        {
            Debug.LogError($"[QuestMapManager] No scene configured for MQ{mainQuestID}!");
            return;
        }

        // A completed quest is replayed: the picker starts a replay session that saves nothing.
        // (Loading it directly used to run with saving on, which could move the player's real progress.)
        if (mainQuestID < currentMQ)
        {
            string title = QuestLabels.MainQuest(targetNode.mainQuestID, targetNode.questTitle);
            if (!Lampara.Quests.QuestReplayPicker.Show(mainQuestID, title, targetNode.sceneName))
                Debug.LogWarning($"[QuestMapManager] Replay picker unavailable for MQ{mainQuestID}.");
            return;
        }
        else
        {
            // Set resuming flag for current quest
            bool hasProgress = mainQuestID == currentMQ && 
                GameManager.Instance != null && 
                GameManager.Instance.currentData != null && 
                GameManager.Instance.currentData.currentSubQuest > 1;
            PlayerPrefs.SetInt("IS_RESUMING", hasProgress ? 1 : 0);
            PlayerPrefs.DeleteKey("IS_REPLAYING");
        }
        PlayerPrefs.Save();
        Lampara.Quests.QuestReplay.End();

        Debug.Log($"[QuestMapManager] Loading MQ{mainQuestID}: {targetNode.sceneName}");
        SceneManager.LoadScene(targetNode.sceneName);
    }
}
