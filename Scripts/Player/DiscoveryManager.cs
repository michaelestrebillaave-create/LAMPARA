using TMPro;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Manages the in-scene discovery gameplay for Sub Quest 3+ (discovery-based quests).
/// Uses raycasting from the active camera to detect when the player is looking at
/// a "Lampara"-tagged artifact within scan range, then shows a scan button.
///
/// Flow: Player explores with joystick → looks at artifact → scan button appears →
/// player taps scan → codex panel opens with lore text → player closes codex →
/// onCodexClosed event fires → SubQuestSequenceManager continues the quest sequence.
///
/// Optimized for mobile: raycasts only every 3rd frame and skips when inactive.
/// Used in: Main Quest scenes during discovery mode sub-quests (SQ3, SQ4, SQ5).
/// </summary>
public class DiscoveryManager : MonoBehaviour
{
    /// <summary>Reference to the AR camera transform (optional, used if AR mode is active).</summary>
    [Header("Cameras")]
    public Transform arCamera;

    /// <summary>Reference to the joystick/third-person camera transform (primary camera for discovery).</summary>
    public Transform joystickCamera;

    /// <summary>UI button that appears when the player is looking at a Lampara artifact within range.</summary>
    [Header("UI Elements")]
    public GameObject scanButton;

    /// <summary>Panel that displays the artifact's codex information (thought, mastery, entry).</summary>
    public GameObject codexPanel;

    /// <summary>Text displaying Simoun's in-character thought about the artifact.</summary>
    [Header("Codex Text Slots")]
    public TMP_Text thoughtText;

    /// <summary>Text displaying the codex mastery reward message (e.g., "+5%").</summary>
    public TMP_Text masteryText;

    /// <summary>Text displaying the historical codex entry about the artifact.</summary>
    public TMP_Text entryText;

    /// <summary>
    /// Event fired when the player closes the codex panel. Listened to by
    /// SubQuestSequenceManager.OnCodexClosed() to continue the quest sequence
    /// (e.g., show post-discovery cutscenes → completion panel).
    /// </summary>
    [Header("Events")]
    public UnityEvent onCodexClosed;

    /// <summary>Maximum distance (in units) from which the player can detect and scan the artifact.</summary>
    private float scanRange = 4f;

    /// <summary>Flag that stops all raycasting once the codex has been opened (prevents re-scanning).</summary>
    private bool codexUnlocked = false;

    /// <summary>
    /// Initializes default codex text (Tutorial fallback values).
    /// These are overridden by SetCodexContent() when called by SubQuestSequenceManager
    /// with quest-specific content before the discovery segment begins.
    /// </summary>
    void Start()
    {
        // Set default Tutorial text (will be overridden by SetCodexContent if called)
        if (thoughtText) thoughtText.text = "\"This is not just a lamp. It is the heart of my revenge. Within these walls of gold and glass lies the fire that will consume the greed of the friars and the arrogance of the government. Soon, the wedding will turn into a funeral.\"";
        if (masteryText) masteryText.text = "Codex Mastery Increased: +5%";
        if (entryText) entryText.text = "Entry Unlocked: The Nitro-Glycerin Lamp. Historically, Simoun's lamp symbolizes the explosive anger of a people pushed too far.";
    }
    
    /// <summary>
    /// Called every frame. Performs a raycast from the active camera to detect if the player
    /// is looking at a "Lampara"-tagged object within scanRange.
    /// Optimized for mobile: only raycasts every 3rd frame and skips if joystick camera is inactive.
    /// Shows the scan button when aimed at the artifact, hides it otherwise.
    /// </summary>
    void Update()
    {
        // Stop scanning once codex has been unlocked
        if (codexUnlocked) return;

        // Throttle: only raycast every 3rd frame (saves CPU on mobile)
        if (Time.frameCount % 3 != 0) return;

        // Only run during Joystick mode — skip when joystickCamera is inactive (AR mode or menu)
        if (joystickCamera == null || !joystickCamera.gameObject.activeInHierarchy)
            return;

        // 1. Determine which camera is currently turned on (null-safe for when arCamera is not assigned)
        Transform activeCamera = (arCamera != null && arCamera.gameObject.activeInHierarchy) ? arCamera : joystickCamera;

        // 2. Shoot an invisible laser forward from the center of that camera
        Ray ray = new Ray(activeCamera.position, activeCamera.forward);
        RaycastHit hit;

        // 3. If the laser hits something within our scan range...
        if (Physics.Raycast(ray, out hit, scanRange))
        {
            // 4. And that something has the "Lampara" tag...
            if (hit.collider.CompareTag("Lampara"))
            {
                if (scanButton != null) scanButton.SetActive(true); // Show the button!
                return;
            }
        }

        // 5. If we look away or are too far, hide the button
        if (scanButton != null) scanButton.SetActive(false);
    }

    /// <summary>
    /// Sets the codex panel's text content dynamically from SubQuestSequenceManager.
    /// Called before the discovery segment begins to inject quest-specific artifact lore.
    /// </summary>
    /// <param name="thought">Simoun's in-character thought text.</param>
    /// <param name="mastery">Codex mastery reward text.</param>
    /// <param name="entry">Historical codex entry text.</param>
    public void SetCodexContent(string thought, string mastery, string entry)
    {
        if (thoughtText != null) { FitText(thoughtText, 16f); thoughtText.text = thought; }
        if (masteryText != null) { FitText(masteryText, 20f); masteryText.text = mastery; }
        if (entryText != null) { FitText(entryText, 16f); entryText.text = entry; }
    }

    /// <summary>Lets long codex text shrink inside its box instead of running into the next block.</summary>
    private static void FitText(TMP_Text text, float minSize)
    {
        if (text.enableAutoSizing) return;
        text.fontSizeMax = text.fontSize;
        text.fontSizeMin = Mathf.Min(minSize, text.fontSize);
        text.textWrappingMode = TextWrappingModes.Normal;
        text.enableAutoSizing = true;
        text.overflowMode = TextOverflowModes.Ellipsis;
    }

    /// <summary>
    /// Called by the Scan Button's OnClick event. Opens the codex panel and stops all raycasting.
    /// The codex text should already be populated via SetCodexContent() before this is called.
    /// </summary>
    public void UnlockCodex()
    {
        codexUnlocked = true; // Stop the raycast loop

        // FR5: the player found this quest's artifact
        if (GameManager.Instance != null) GameManager.Instance.RegisterArtifactDiscovered();

        if (scanButton != null) scanButton.SetActive(false);
        if (codexPanel != null) codexPanel.SetActive(true);
        // Codex text is already set via SetCodexContent() — no hardcoded text here
    }

    /// <summary>
    /// Called by the Close Codex Button's OnClick event. Hides the codex panel and fires
    /// the onCodexClosed event, which notifies SubQuestSequenceManager to continue
    /// the quest sequence (post-discovery cutscenes → completion panel).
    /// </summary>
    public void CloseCodex()
    {
        if (codexPanel != null) codexPanel.SetActive(false);
        onCodexClosed?.Invoke(); // Notify listeners (e.g., SubQuestSequenceManager.OnCodexClosed)
    }
}
