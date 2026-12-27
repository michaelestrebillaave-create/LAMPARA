using UnityEngine;

/// <summary>
/// Lightweight identifier component attached to each artifact spawned by
/// ARImageTrackingController at runtime.
///
/// Purpose:
/// - Lets the raycast system identify WHICH specific artifact the player scanned
///   (since all 3 share the same tag for detection).
/// - Stores whether this artifact is the "correct" one for the current quest.
/// - Tracks whether the player has already scanned this artifact (prevents re-scanning).
///
/// This component is added via AddComponent at spawn time — it is NOT placed on
/// prefabs in the Inspector. ARImageTrackingController sets the fields after spawning.
/// </summary>
public class ARTrackableArtifact : MonoBehaviour
{
    /// <summary>Index of this artifact in the spawn array (0, 1, or 2).</summary>
    [HideInInspector]
    public int artifactIndex;

    /// <summary>Whether this is the correct artifact to scan. Set at spawn time by the controller.</summary>
    [HideInInspector]
    public bool isCorrect;

    /// <summary>
    /// Whether the player has already attempted to scan this artifact.
    /// Set to true after a wrong scan to prevent repeated "Wrong!" popups on the same object.
    /// </summary>
    [HideInInspector]
    public bool hasBeenScanned;
}
