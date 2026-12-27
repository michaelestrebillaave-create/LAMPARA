using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
using UnityEngine.Video;
using TMPro;

/// <summary>
/// Maps a reference image name (from the XRReferenceImageLibrary) to a specific artifact prefab.
/// Each entry tells the controller: "When this image is detected, spawn this artifact."
/// </summary>
[System.Serializable]
public class ImageArtifactMapping
{
    /// <summary>Name must exactly match the reference image name in the XRReferenceImageLibrary.</summary>
    [Tooltip("Must exactly match the name in the XRReferenceImageLibrary (e.g., 'Pluma_image').")]
    public string referenceImageName;

    /// <summary>The artifact prefab to spawn when this image is detected. Must have a Collider.</summary>
    [Tooltip("Artifact prefab to spawn on this image. Must have a Collider.")]
    public GameObject artifactPrefab;

    /// <summary>Position offset above the tracked image center (local space). Y = height above image.</summary>
    [Tooltip("Position offset relative to tracked image center. Y = height above image.")]
    public Vector3 localPosition = new Vector3(0f, 0.20f, 0f);

    /// <summary>Uniform scale for this artifact.</summary>
    [Tooltip("Uniform scale for this artifact.")]
    public float scale = 0.12f;
}

/// <summary>
/// Controller for the AR Image Tracking scene (AR_ImageTracking).
/// Uses ARTrackedImageManager to detect physical reference images, then spawns
/// a specific artifact prefab on each tracked image based on the image-to-artifact mapping.
///
/// Gameplay Flow:
/// 1. Player points camera at physical reference images (cards, prints, etc.)
/// 2. ARTrackedImageManager detects each image → its mapped artifact spawns above it
/// 3. Player aims camera at an artifact → SphereCast detects proximity → scan button appears
/// 4. Scanning a WRONG artifact → "Wrong Artifact" panel (dismissable)
/// 5. Scanning the CORRECT artifact → full-screen 2D cutscene plays
/// 6. After cutscene → loads the next scene (configurable, e.g., Tutorial for dialogue)
///
/// This is a standalone scene — it works independently of any quest context.
/// It can optionally set PlayerPrefs flags for quest integration when called from
/// SubQuestSequenceManager or NavigationManager.
///
/// Requires:
/// - ARTrackedImageManager on XR Origin with a configured XRReferenceImageLibrary
/// - Artifact prefabs with Colliders (for raycast detection)
/// - UI Canvas with scan button, wrong artifact panel, cutscene panel, instruction text
/// </summary>
public class ARImageTrackingController : MonoBehaviour
{
    // ==================== AR REFERENCES ====================

    /// <summary>
    /// ARTrackedImageManager component on the XR Origin.
    /// Detects reference images and fires trackedImagesChanged events.
    /// Must have a configured XRReferenceImageLibrary assigned in the Inspector.
    /// </summary>
    [Header("AR References")]
    public ARTrackedImageManager trackedImageManager;

    /// <summary>Main Camera transform inside XR Origin — used for proximity raycasts.</summary>
    public Transform arCamera;

    // ==================== IMAGE-TO-ARTIFACT MAPPING ====================

    /// <summary>
    /// Maps each reference image to its corresponding artifact prefab.
    /// The referenceImageName must exactly match the name in the XRReferenceImageLibrary.
    /// </summary>
    [Header("Image-to-Artifact Mapping")]
    [Tooltip("Each entry maps a reference image name to its artifact prefab.")]
    public ImageArtifactMapping[] imageArtifactMappings;

    /// <summary>
    /// Which mapping index (0, 1, or 2) is the correct artifact.
    /// Scanning this one triggers the cutscene. Scanning the others shows "Wrong Artifact".
    /// </summary>
    [Tooltip("Which mapping index is the correct artifact. Scanning it triggers the cutscene.")]
    public int correctMappingIndex = 0;

    // ==================== WRONG ARTIFACT UI ====================

    /// <summary>Panel shown when the player scans a wrong artifact.</summary>
    [Header("Wrong Artifact UI")]
    [Tooltip("Panel shown when scanning a wrong artifact. Should have a dismiss button.")]
    public GameObject wrongArtifactPanel;

    /// <summary>Text on the wrong artifact panel (e.g., "Wrong artifact! Try scanning another.").</summary>
    public TMP_Text wrongArtifactText;

    // ==================== CORRECT ARTIFACT UI ====================

    /// <summary>Panel shown when the player scans the correct artifact.</summary>
    [Header("Correct Artifact UI")]
    [Tooltip("Panel shown when scanning the correct artifact. Should have a Continue button wired to OnCorrectPanelContinue().")]
    public GameObject correctArtifactPanel;

    /// <summary>Text on the correct artifact panel (e.g., "Correct! You found the artifact!").</summary>
    public TMP_Text correctArtifactText;

    // ==================== CUTSCENE (CORRECT SCAN) ====================

    /// <summary>Full-screen panel used for the cutscene sequence.</summary>
    [Header("Cutscene (On Correct Scan)")]
    [Tooltip("Full-screen panel for the cutscene.")]
    public GameObject cutscenePanel;

    [Tooltip("The RawImage component inside the CutscenePanel that will display the video.")]
    public RawImage cutsceneRawImage;

    [Header("Dynamic Cutscenes")]
    [Tooltip("List of specific cutscenes to play based on where the player came from or what they scanned. The first matching one will play.")]
    public List<ARCutsceneMapping> dynamicCutscenes;

    [Header("Default Cutscene (Fallback)")]
    [Tooltip("The VideoClip to play if no dynamic cutscene above matches.")]
    public VideoClip cutsceneVideoClip;

    // ==================== SCAN UI ====================

    /// <summary>Scan button shown when the player is aiming at an artifact within range.</summary>
    [Header("Scan UI")]
    public GameObject scanButton;

    /// <summary>Instruction text guiding the player through phases.</summary>
    public TMP_Text instructionText;

    /// <summary>Scanning animation prompt shown while waiting for image detection.</summary>
    public GameObject scanPrompt;

    // ==================== NAVIGATION ====================

    /// <summary>
    /// Scene to load after the cutscene completes (e.g., "Tutorial" for dialogue).
    /// Leave empty to stay in the current scene after cutscene.
    /// </summary>
    [Header("Navigation")]
    [Tooltip("Scene to load after cutscene. Leave empty to stay in current scene.")]
    public string nextSceneName = "Tutorial";

    /// <summary>Fallback return scene if nextSceneName is empty.</summary>
    public string returnSceneName = "Tutorial";

    [Header("Loading Screen Reference")]
    public LevelLoader levelLoader;

    // ==================== SETTINGS ====================

    /// <summary>Maximum distance (meters) from which the player can scan an artifact.</summary>
    [Header("Settings")]
    [Tooltip("Maximum scan distance in meters.")]
    public float scanRange = 3f;

    /// <summary>Radius of the SphereCast (wider = more forgiving aim).</summary>
    [Tooltip("SphereCast radius (wider = more forgiving aim).")]
    public float sphereCastRadius = 0.15f;

#if UNITY_EDITOR
    [Header("=== EDITOR TESTING ===")]
    [Tooltip("Check this box in the Inspector while playing to skip AR gameplay and simulate scanning the correct artifact.")]
    public bool skipARGameplay = false;
#endif

    // ==================== PRIVATE STATE ====================

    /// <summary>Maps reference image GUIDs to their spawned artifact GameObjects.</summary>
    private Dictionary<Guid, GameObject> spawnedArtifactsByImage = new Dictionary<Guid, GameObject>();

    /// <summary>Maps reference image GUIDs to their ImageArtifactMapping index (built at Start from library).</summary>
    private Dictionary<Guid, int> guidToMappingIndex = new Dictionary<Guid, int>();

    /// <summary>Tracks which mapping indices have already been spawned (prevents duplicates).</summary>
    private HashSet<int> spawnedMappingIndices = new HashSet<int>();

    /// <summary>Set of TrackableIds that have been fully processed (spawned or discarded).</summary>
    private HashSet<UnityEngine.XR.ARSubsystems.TrackableId> processedTrackableIds = new HashSet<UnityEngine.XR.ARSubsystems.TrackableId>();

    /// <summary>Ghost trackables waiting for their GUID to resolve. Value = frame count waiting.</summary>
    private Dictionary<UnityEngine.XR.ARSubsystems.TrackableId, int> pendingGhostTrackables = new Dictionary<UnityEngine.XR.ARSubsystems.TrackableId, int>();

    /// <summary>Max frames to wait for a ghost trackable's GUID to resolve before discarding.</summary>
    private const int GHOST_MAX_WAIT_FRAMES = 120; // ~2 seconds at 60fps

    /// <summary>List of all spawned artifact GameObjects for cleanup.</summary>
    private List<GameObject> allSpawnedArtifacts = new List<GameObject>();

    /// <summary>Total number of artifacts that have been spawned so far.</summary>
    private int artifactsSpawnedCount = 0;

    /// <summary>Whether the correct artifact has been found (stops all scanning).</summary>
    private bool correctFound = false;

    /// <summary>Whether the cutscene is currently playing.</summary>
    private bool cutscenePlaying = false;

    /// <summary>The ARTrackableArtifact component the player is currently aiming at (null if none).</summary>
    private ARTrackableArtifact currentlyAimedArtifact = null;

    private string cachedReturnScene = "";
    private string cachedArtifactPath = "";

    private void CacheAndClearHandOffState()
    {
        cachedReturnScene = PlayerPrefs.GetString("AR_RETURN_SCENE", "");
        cachedArtifactPath = PlayerPrefs.GetString("AR_ARTIFACT_PATH", "");

        PlayerPrefs.DeleteKey("AR_RETURN_SCENE");
        PlayerPrefs.DeleteKey("AR_ARTIFACT_PATH");
        PlayerPrefs.DeleteKey("AR_CODEX_THOUGHT");
        PlayerPrefs.DeleteKey("AR_CODEX_MASTERY");
        PlayerPrefs.DeleteKey("AR_CODEX_ENTRY");
        PlayerPrefs.DeleteKey("AR_MAIN_QUEST");
        PlayerPrefs.DeleteKey("AR_SUB_QUEST");
        PlayerPrefs.Save();
        Debug.Log($"[ARImageTracking] Hand-off state cached (ReturnScene: '{cachedReturnScene}', Artifact: '{cachedArtifactPath}') and PlayerPrefs keys purged on entry.");
    }

    // ==================== LIFECYCLE ====================

    /// <summary>
    /// Initializes the scene: hides all UI panels, shows scanning instruction.
    /// </summary>
    void Start()
    {
        CacheAndClearHandOffState();

        // Hide all interactive UI at start
        if (scanButton != null) scanButton.SetActive(false);
        if (wrongArtifactPanel != null) wrongArtifactPanel.SetActive(false);
        if (cutscenePanel != null) cutscenePanel.SetActive(false);
        
        if (cutsceneRawImage != null)
        {
            cutsceneRawImage.gameObject.SetActive(true);
        }

        // Show scanning instruction
        if (instructionText != null)
        {
            instructionText.gameObject.SetActive(true);
            instructionText.text = "Point your camera at the images to scan.";
        }

        // Build GUID-to-mapping lookup from the reference image library
        BuildGuidMappingLookup();

        Debug.Log("[ARImageTracking] Scene started. Waiting for image detection...");
    }

    /// <summary>
    /// Builds a lookup dictionary that maps each reference image's GUID to its
    /// corresponding index in the imageArtifactMappings array.
    /// </summary>
    private void BuildGuidMappingLookup()
    {
        if (trackedImageManager == null || imageArtifactMappings == null) return;

        var library = trackedImageManager.referenceLibrary;
        if (library == null)
        {
            Debug.LogError("[ARImageTracking] No reference library assigned to ARTrackedImageManager!");
            return;
        }

        Debug.Log($"[ARImageTracking] Building GUID lookup: library has {library.count} images, mappings has {imageArtifactMappings.Length} entries.");

        for (int libIdx = 0; libIdx < library.count; libIdx++)
        {
            XRReferenceImage refImage = library[libIdx];
            string libImageName = refImage.name;
            Guid libImageGuid = refImage.guid;

            for (int mapIdx = 0; mapIdx < imageArtifactMappings.Length; mapIdx++)
            {
                if (imageArtifactMappings[mapIdx] != null &&
                    imageArtifactMappings[mapIdx].referenceImageName == libImageName)
                {
                    guidToMappingIndex[libImageGuid] = mapIdx;
                    Debug.Log($"[ARImageTracking]   Linked GUID {libImageGuid} ('{libImageName}') -> Mapping[{mapIdx}] (prefab: {imageArtifactMappings[mapIdx].artifactPrefab?.name})");
                    break;
                }
            }
        }

        Debug.Log($"[ARImageTracking] GUID lookup complete. {guidToMappingIndex.Count} mappings linked.");
    }

    /// <summary>
    /// Removed: The deprecated trackedImagesChanged event is broken in AR Foundation 6.0.
    /// Using polling via Update() instead.
    /// </summary>
    void OnEnable() { }
    void OnDisable() { }

    /// <summary>
    /// Cleanup: Releases any active RenderTexture to prevent GPU memory leaks.
    /// This runs even if the cutscene coroutine is interrupted by scene unload.
    /// </summary>
    void OnDestroy()
    {
        if (_activeVideoRT != null)
        {
            _activeVideoRT.Release();
            Destroy(_activeVideoRT);
            _activeVideoRT = null;
            Debug.Log("[ARImageTracking] Cleaned up RenderTexture in OnDestroy.");
        }
    }

    /// <summary>Tracks the currently active video RenderTexture for safe cleanup.</summary>
    private RenderTexture _activeVideoRT;

    /// <summary>
    /// Called every frame. Polls tracked images for new detections, manages
    /// artifact visibility based on tracking state, and performs SphereCast
    /// scanning when artifacts are visible.
    /// </summary>
    void Update()
    {
        // Stop all scanning once correct artifact is found or cutscene is playing
        if (correctFound || cutscenePlaying) return;

#if UNITY_EDITOR
        // ── EDITOR SKIP: tick the "Skip AR Gameplay" checkbox in the Inspector ──
        if (skipARGameplay)
        {
            skipARGameplay = false;
            Debug.Log("[ARImageTracking] *** EDITOR SKIP ACTIVATED *** Simulating correct artifact scan...");
            SkipToCorrectArtifact();
            return;
        }
#endif

        // Poll for tracked images (replaces broken trackedImagesChanged event)
        PollTrackedImages();

        // Only scan when at least one artifact has been spawned
        if (artifactsSpawnedCount == 0) return;

        // Don't scan while wrong artifact panel is visible
        if (wrongArtifactPanel != null && wrongArtifactPanel.activeSelf) return;

        CheckArtifactProximity();
    }

    /// <summary>
    /// Skips the entire AR image tracking gameplay and simulates
    /// scanning the correct artifact. Triggers the cutscene → scene transition flow.
    /// Available in Editor via checkbox and at runtime for test admin.
    /// </summary>
    private void SkipToCorrectArtifact()
    {
        correctFound = true;

        // Hide scanning UI
        if (scanButton != null) scanButton.SetActive(false);
        if (scanPrompt != null) scanPrompt.SetActive(false);
        if (instructionText != null) instructionText.gameObject.SetActive(false);

        // Show the correct artifact panel instead of skipping the cutscene entirely
        if (correctArtifactPanel != null)
        {
            correctArtifactPanel.SetActive(true);
            if (correctArtifactText != null)
                correctArtifactText.text = "Correct! You found the artifact!";
        }
        else
        {
            // No panel assigned — transition immediately
            Debug.LogWarning("[ARImageTracking] No correctArtifactPanel assigned. Transitioning immediately.");
            StartCoroutine(PlayCutsceneSequence());
        }
    }

    // ==================== IMAGE TRACKING (POLLING) ====================

    /// <summary>
    /// Polls ARTrackedImageManager.trackables each frame to detect new images
    /// and manage artifact visibility.
    ///
    /// ARCore sometimes sends "ghost" trackables with empty GUID/name before
    /// sending the real trackable with proper data. To handle this:
    /// - Ghost trackables are deferred (not spawned) and re-checked each frame.
    /// - Only trackables with valid GUID or name are used for spawning.
    /// - A spawnedMappingIndices set prevents any artifact from spawning twice.
    /// </summary>
    private void PollTrackedImages()
    {
        if (trackedImageManager == null) return;

        foreach (var trackedImage in trackedImageManager.trackables)
        {
            var trackableId = trackedImage.trackableId;

            // Skip fully processed trackables (already spawned or discarded)
            if (processedTrackableIds.Contains(trackableId))
            {
                // Update visibility of already-spawned artifact
                UpdateArtifactVisibility(trackedImage);
                continue;
            }

            // Skip if not actively tracking
            if (trackedImage.trackingState == TrackingState.None) continue;

            Guid refGuid = trackedImage.referenceImage.guid;
            string refName = trackedImage.referenceImage.name;

            // ---- Try to identify which image this is ----
            int mappingIndex = -1;

            // Method 1: GUID-based lookup (most reliable)
            if (refGuid != Guid.Empty && guidToMappingIndex.ContainsKey(refGuid))
            {
                mappingIndex = guidToMappingIndex[refGuid];
            }
            // Method 2: Name-based lookup (fallback)
            else if (!string.IsNullOrEmpty(refName))
            {
                Guid matchedGuid = FindGuidByName(refName);
                if (matchedGuid != Guid.Empty && guidToMappingIndex.ContainsKey(matchedGuid))
                {
                    mappingIndex = guidToMappingIndex[matchedGuid];
                    refGuid = matchedGuid; // Use the library GUID for tracking
                }
            }

            // ---- Spawn or defer ----
            if (mappingIndex >= 0)
            {
                // We identified the image! Mark as processed.
                processedTrackableIds.Add(trackableId);
                pendingGhostTrackables.Remove(trackableId); // In case it was pending

                Debug.Log($"[ARImageTracking] IDENTIFIED IMAGE | TrackableId: {trackableId} | GUID: {refGuid} | Name: '{refName}' | Mapping[{mappingIndex}] ('{imageArtifactMappings[mappingIndex].referenceImageName}')");

                // Only spawn if this mapping hasn't been spawned yet
                if (!spawnedMappingIndices.Contains(mappingIndex))
                {
                    SpawnArtifactForImage(trackedImage, refGuid);
                }
                else
                {
                    Debug.Log($"[ARImageTracking] Mapping[{mappingIndex}] already spawned. Skipping duplicate trackable.");
                }
            }
            else
            {
                // Ghost trackable — empty GUID and name. Defer and re-check later.
                if (!pendingGhostTrackables.ContainsKey(trackableId))
                {
                    pendingGhostTrackables[trackableId] = 0;
                    Debug.Log($"[ARImageTracking] GHOST TRACKABLE detected (empty GUID/name). Deferring TrackableId: {trackableId}");
                }

                pendingGhostTrackables[trackableId]++;

                // After waiting too long, discard the ghost
                if (pendingGhostTrackables[trackableId] >= GHOST_MAX_WAIT_FRAMES)
                {
                    Debug.Log($"[ARImageTracking] Ghost TrackableId {trackableId} timed out after {GHOST_MAX_WAIT_FRAMES} frames. Discarding (no artifact spawned).");
                    processedTrackableIds.Add(trackableId);
                    pendingGhostTrackables.Remove(trackableId);
                }
            }
        }
    }

    /// <summary>
    /// Updates the visibility of a spawned artifact based on its parent tracked image's state.
    /// </summary>
    private void UpdateArtifactVisibility(ARTrackedImage trackedImage)
    {
        foreach (var kvp in spawnedArtifactsByImage)
        {
            GameObject artifact = kvp.Value;
            if (artifact != null && artifact.transform.parent == trackedImage.transform)
            {
                artifact.SetActive(trackedImage.trackingState == TrackingState.Tracking);
                break;
            }
        }
    }

    /// <summary>
    /// Finds a GUID in the guidToMappingIndex dictionary by searching for a matching name.
    /// </summary>
    private Guid FindGuidByName(string name)
    {
        foreach (var kvp in guidToMappingIndex)
        {
            int mapIdx = kvp.Value;
            if (imageArtifactMappings[mapIdx].referenceImageName == name)
                return kvp.Key;
        }
        return Guid.Empty;
    }

    /// <summary>
    /// Spawns a single artifact for a specific tracked image based on the GUID-to-mapping lookup.
    /// </summary>
    private void SpawnArtifactForImage(ARTrackedImage trackedImage, Guid imageGuid)
    {
        if (imageArtifactMappings == null || imageArtifactMappings.Length == 0)
        {
            Debug.LogError("[ARImageTracking] No image-to-artifact mappings configured!");
            return;
        }

        // Use GUID lookup to find the correct mapping
        if (!guidToMappingIndex.ContainsKey(imageGuid))
        {
            Debug.LogWarning($"[ARImageTracking] No GUID mapping found for GUID {imageGuid}. Skipping.");
            return;
        }

        int mappingIndex = guidToMappingIndex[imageGuid];
        ImageArtifactMapping mapping = imageArtifactMappings[mappingIndex];

        if (mapping.artifactPrefab == null)
        {
            Debug.LogWarning($"[ARImageTracking] Mapping[{mappingIndex}] ('{mapping.referenceImageName}') has no prefab assigned. Skipping.");
            return;
        }

        Debug.Log($"[ARImageTracking] Spawning '{mapping.artifactPrefab.name}' for '{mapping.referenceImageName}' (Mapping[{mappingIndex}])...");

        // Calculate world position from tracked image + local offset
        Vector3 worldPos = trackedImage.transform.TransformPoint(mapping.localPosition);

        // Spawn the artifact (preserves the prefab's own rotation)
        GameObject artifact = Instantiate(mapping.artifactPrefab, worldPos, mapping.artifactPrefab.transform.rotation);

        // Apply scale
        artifact.transform.localScale = Vector3.one * mapping.scale;

        // Parent to the tracked image so it follows tracking updates
        artifact.transform.SetParent(trackedImage.transform);

        // Add the identifier component
        ARTrackableArtifact tracker = artifact.AddComponent<ARTrackableArtifact>();
        tracker.artifactIndex = mappingIndex;
        tracker.isCorrect = (mappingIndex == correctMappingIndex);
        tracker.hasBeenScanned = false;

        // Track the spawned artifact by GUID and mapping index
        spawnedArtifactsByImage[imageGuid] = artifact;
        spawnedMappingIndices.Add(mappingIndex);
        allSpawnedArtifacts.Add(artifact);
        artifactsSpawnedCount++;

        Debug.Log($"[ARImageTracking] ✓ Spawned '{mapping.artifactPrefab.name}' for '{mapping.referenceImageName}' (correct={tracker.isCorrect})");

        // Hide scanning prompt after first artifact spawns
        if (scanPrompt != null) scanPrompt.SetActive(false);

        // Update instruction text
        if (instructionText != null)
            instructionText.text = "Artifacts appeared! Look at one and scan it.";
    }

    // ==================== RAYCAST SCANNING ====================

    /// <summary>
    /// Uses SphereCast from the AR camera to detect if the player is aiming at
    /// any spawned artifact within scanRange. Checks the hit object and its parents
    /// for an ARTrackableArtifact component.
    /// Shows the scan button when aimed at an unscanned artifact.
    /// </summary>
    private void CheckArtifactProximity()
    {
        if (arCamera == null) return;

        Ray ray = new Ray(arCamera.position, arCamera.forward);
        RaycastHit hit;

        if (Physics.SphereCast(ray, sphereCastRadius, out hit, scanRange, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            // Walk up the hierarchy to find an ARTrackableArtifact component
            ARTrackableArtifact artifact = FindArtifactInHierarchy(hit.transform);

            if (artifact != null)
            {
                currentlyAimedArtifact = artifact;
                if (scanButton != null) scanButton.SetActive(true);
                return;
            }
        }

        // Not aiming at any artifact
        currentlyAimedArtifact = null;
        if (scanButton != null) scanButton.SetActive(false);
    }

    /// <summary>
    /// Walks up the transform hierarchy from the hit point to find an ARTrackableArtifact component.
    /// Handles cases where child colliders are hit but the component is on a parent.
    /// </summary>
    private ARTrackableArtifact FindArtifactInHierarchy(Transform current)
    {
        while (current != null)
        {
            ARTrackableArtifact artifact = current.GetComponent<ARTrackableArtifact>();
            if (artifact != null) return artifact;
            current = current.parent;
        }
        return null;
    }

    // ==================== SCAN ACTIONS ====================

    /// <summary>
    /// Called by the Scan Button's OnClick event.
    /// Checks whether the currently aimed artifact is correct or wrong.
    /// Wrong → shows "Wrong Artifact" panel.
    /// Correct → triggers cutscene sequence.
    /// </summary>
    public void OnScanButtonPressed()
    {
        if (currentlyAimedArtifact == null) return;
        if (scanButton != null) scanButton.SetActive(false);

        if (currentlyAimedArtifact.isCorrect)
        {
            // CORRECT ARTIFACT — show success panel, wait for player to tap Continue
            Debug.Log($"[ARImageTracking] Correct artifact scanned! (index {currentlyAimedArtifact.artifactIndex})");
            correctFound = true;

            // FR5: the player found this quest's artifact
            if (GameManager.Instance != null) GameManager.Instance.RegisterArtifactDiscovered();

            if (instructionText != null)
                instructionText.gameObject.SetActive(false);
            if (scanPrompt != null)
                scanPrompt.SetActive(false);

            // Show the correct artifact panel
            if (correctArtifactPanel != null)
            {
                correctArtifactPanel.SetActive(true);
                if (correctArtifactText != null)
                    correctArtifactText.text = "Correct! You found the artifact!";
            }
            else
            {
                // No panel assigned — transition immediately
                Debug.LogWarning("[ARImageTracking] No correctArtifactPanel assigned. Transitioning immediately.");
                OnCutsceneComplete();
            }
        }
        else
        {
            // WRONG ARTIFACT
            Debug.Log($"[ARImageTracking] Wrong artifact scanned (index {currentlyAimedArtifact.artifactIndex})");
            currentlyAimedArtifact.hasBeenScanned = true;
            ShowWrongArtifactPanel();
        }
    }

    /// <summary>
    /// Displays the "Wrong Artifact" panel with a message.
    /// The panel should have a dismiss button wired to DismissWrongPanel().
    /// </summary>
    private void ShowWrongArtifactPanel()
    {
        if (wrongArtifactPanel != null)
        {
            wrongArtifactPanel.SetActive(true);

            if (wrongArtifactText != null)
                wrongArtifactText.text = "Wrong artifact!\nTry scanning another one.";
        }
    }

    /// <summary>
    /// Called by the dismiss button on the Wrong Artifact panel.
    /// Hides the panel and lets the player continue scanning.
    /// </summary>
    public void DismissWrongPanel()
    {
        if (wrongArtifactPanel != null)
            wrongArtifactPanel.SetActive(false);
    }

    /// <summary>
    /// Called by the Continue button on the Correct Artifact panel.
    /// Hides the panel and transitions back to the previous scene.
    /// Wire this to the Continue button's OnClick event in the Inspector.
    /// </summary>
    public void OnCorrectPanelContinue()
    {
        if (correctArtifactPanel != null)
            correctArtifactPanel.SetActive(false);

        Debug.Log("[ARImageTracking] Player confirmed correct artifact. Playing cutscene...");
        StartCoroutine(PlayCutsceneSequence());
    }

    // ==================== CUTSCENE ====================

    /// <summary>
    /// Coroutine: Plays the full-screen cutscene video sequence.
    /// </summary>
    private IEnumerator PlayCutsceneSequence()
    {
        cutscenePlaying = true;
        Debug.Log("[ARImageTracking] Starting cutscene video...");

        // Hide all artifacts during cutscene
        foreach (var artifact in allSpawnedArtifacts)
        {
            if (artifact != null) artifact.SetActive(false);
        }

        // Show the cutscene panel
        if (cutscenePanel != null) cutscenePanel.SetActive(true);

        VideoClip clipToPlay = GetCutsceneToPlay();

        if (clipToPlay != null && cutsceneRawImage != null)
        {
            // Create RenderTexture matching screen resolution
            int width = Screen.width;
            int height = Screen.height;
            // Store in class field so OnDestroy can release it if coroutine is interrupted
            _activeVideoRT = new RenderTexture(width, height, 0);
            _activeVideoRT.Create();
            RenderTexture videoRenderTexture = _activeVideoRT;

            // Set up VideoPlayer
            VideoPlayer videoPlayer = gameObject.AddComponent<VideoPlayer>();
            videoPlayer.clip = clipToPlay;
            videoPlayer.renderMode = VideoRenderMode.RenderTexture;
            videoPlayer.targetTexture = videoRenderTexture;
            videoPlayer.audioOutputMode = VideoAudioOutputMode.Direct;
            videoPlayer.isLooping = false;
            videoPlayer.playOnAwake = false;

            // Assign the RenderTexture to the RawImage
            cutsceneRawImage.texture = videoRenderTexture;

            // Show loading screen while cutscene video prepares
            if (levelLoader != null && levelLoader.loadingScreen != null)
            {
                levelLoader.loadingScreen.SetActive(true);
                if (levelLoader.slider != null) levelLoader.slider.value = 0.2f;
                if (levelLoader.progressText != null) levelLoader.progressText.text = "Loading...";
            }

            // Prepare the video with error handler and timeout safety
            bool videoError = false;
            videoPlayer.errorReceived += (vp, msg) => {
                videoError = true;
                Debug.LogWarning($"[ARImageTrackingController] Video error: {msg}");
            };
            videoPlayer.Prepare();
            float prepTimer = 0f;
            while (!videoPlayer.isPrepared && !videoError && prepTimer < 8f)
            {
                prepTimer += Time.deltaTime;
                if (levelLoader != null && levelLoader.slider != null)
                {
                    levelLoader.slider.value = Mathf.Lerp(0.2f, 0.95f, prepTimer / 1.5f);
                    if (levelLoader.progressText != null)
                        levelLoader.progressText.text = $"{(int)(levelLoader.slider.value * 100f)}%";
                }
                yield return null;
            }

            if (videoError || !videoPlayer.isPrepared)
            {
                Debug.LogWarning("[ARImageTrackingController] Video failed to prepare or timed out. Skipping cutscene.");
                if (levelLoader != null && levelLoader.loadingScreen != null)
                    levelLoader.loadingScreen.SetActive(false);
                if (videoRenderTexture != null) { videoRenderTexture.Release(); Destroy(videoRenderTexture); }
                Destroy(videoPlayer);
                yield break;
            }

            if (levelLoader != null && levelLoader.loadingScreen != null)
            {
                if (levelLoader.slider != null) levelLoader.slider.value = 1f;
                if (levelLoader.progressText != null) levelLoader.progressText.text = "100%";
                yield return new WaitForSecondsRealtime(0.15f);
                levelLoader.loadingScreen.SetActive(false);
            }

            // Play!
            videoPlayer.Play();

            // Wait until the video finishes
            bool hasStartedPlaying = false;
            while (true)
            {
                if (videoPlayer.isPlaying)
                    hasStartedPlaying = true;

                if (hasStartedPlaying && !videoPlayer.isPlaying)
                    break; // Video finished

                yield return null;
            }

            // Clean up
            videoPlayer.Stop();
            Destroy(videoPlayer);
            if (videoRenderTexture != null)
            {
                videoRenderTexture.Release();
                Destroy(videoRenderTexture);
                _activeVideoRT = null; // Clear class reference after cleanup
            }
        }
        else
        {
            Debug.LogWarning("[ARImageTracking] No VideoClip resolved or RawImage missing. Skipping cutscene.");
            yield return new WaitForSeconds(0.5f);
        }

        // Cutscene complete
        Debug.Log("[ARImageTracking] Cutscene complete.");
        OnCutsceneComplete();
    }

    /// <summary>
    /// Determines which video clip to play based on the originating scene and artifact path.
    /// </summary>
    private VideoClip GetCutsceneToPlay()
    {
        string returnScene = !string.IsNullOrEmpty(cachedReturnScene) ? cachedReturnScene : PlayerPrefs.GetString("AR_RETURN_SCENE", "");
        string artifactPath = !string.IsNullOrEmpty(cachedArtifactPath) ? cachedArtifactPath : PlayerPrefs.GetString("AR_ARTIFACT_PATH", "");

        if (dynamicCutscenes != null)
        {
            foreach (var mapping in dynamicCutscenes)
            {
                // If the field is empty, it acts as a wildcard (matches anything).
                bool matchScene = string.IsNullOrEmpty(mapping.fromSceneName) || mapping.fromSceneName == returnScene;
                bool matchArtifact = string.IsNullOrEmpty(mapping.artifactPath) || mapping.artifactPath == artifactPath;

                if (matchScene && matchArtifact && mapping.videoClip != null)
                {
                    Debug.Log($"[ARImageTracking] Matched dynamic cutscene for Scene: '{returnScene}' / Artifact: '{artifactPath}'");
                    return mapping.videoClip;
                }
            }
        }
        
        Debug.Log("[ARImageTracking] No dynamic cutscene matched. Using default fallback video.");
        return cutsceneVideoClip;
    }

    /// <summary>
    /// Called after the cutscene sequence finishes.
    /// Sets PlayerPrefs flags for quest integration (if applicable),
    /// cleans up spawned artifacts, and loads the next scene.
    /// </summary>
    private void OnCutsceneComplete()
    {
        // Set completion flag for quest integration (read by NavigationManager/SubQuestSequenceManager)
        PlayerPrefs.SetInt("AR_CODEX_COMPLETED", 1);
        PlayerPrefs.Save();

        // Clean up spawned artifacts
        foreach (var artifact in allSpawnedArtifacts)
        {
            if (artifact != null) Destroy(artifact);
        }
        allSpawnedArtifacts.Clear();
        spawnedArtifactsByImage.Clear();

        // Determine which scene to load next
        // Priority: cachedReturnScene → PlayerPrefs AR_RETURN_SCENE → nextSceneName → returnSceneName
        string targetScene = !string.IsNullOrEmpty(cachedReturnScene) ? cachedReturnScene : PlayerPrefs.GetString("AR_RETURN_SCENE", "");

        if (string.IsNullOrEmpty(targetScene))
        {
            targetScene = !string.IsNullOrEmpty(nextSceneName) ? nextSceneName : returnSceneName;
        }

        Debug.Log("[ARImageTracking] Navigating to: " + targetScene);

        if (!string.IsNullOrEmpty(targetScene))
        {
            LoadSceneWithLoader(targetScene);
        }
        else
        {
            Debug.LogWarning("[ARImageTracking] No next scene configured! Staying in current scene.");
            cutscenePlaying = false;
        }
    }

    private void LoadSceneWithLoader(string sceneName)
    {
        if (levelLoader != null)
        {
            levelLoader.LoadLevel(sceneName);
        }
        else
        {
            SceneManager.LoadScene(sceneName);
        }
    }
}
