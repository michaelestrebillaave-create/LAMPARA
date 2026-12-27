using UnityEngine;
using System.Collections;

/// <summary>
/// Auto-transitions to another scene after a configurable delay.
/// Attach to a GameObject in any scene that needs a timed redirect (e.g., splash screen, story cutscenes).
/// Uses SceneFader for a smooth fade-to-black transition if one exists in the scene;
/// otherwise falls back to an instant scene load.
/// Used in: Splash Screen → Story Scene, Story Scene → Tutorial/Lobby.
/// </summary>
public class Transition : MonoBehaviour
{
    /// <summary>How many seconds to wait before triggering the scene transition.</summary>
    [Header("Transition Settings")]
    public float timeToWait = 5f;

    /// <summary>
    /// The exact name of the target scene to load (must match the scene name in Build Settings).
    /// This value can be overridden at runtime by other scripts (e.g., StoryManager redirects
    /// to LobbyScene if the tutorial is already completed).
    /// </summary>
    public string nextSceneName;

    /// <summary>
    /// Called once when the scene starts. Immediately begins the countdown coroutine
    /// that will transition to the next scene after timeToWait seconds.
    /// </summary>
    void Start()
    {
        StartCoroutine(TransitionAfterDelay());
    }

    /// <summary>
    /// Coroutine that waits for the specified delay, then transitions to the target scene.
    /// Attempts to use a SceneFader for a smooth fade-to-black effect.
    /// Falls back to a direct SceneManager.LoadScene() call if no fader is present.
    /// </summary>
    IEnumerator TransitionAfterDelay()
    {
        yield return new WaitForSecondsRealtime(timeToWait);

        SceneFader fader = FindAnyObjectByType<SceneFader>();
        if (fader != null) fader.FadeToScene(nextSceneName);
        else UnityEngine.SceneManagement.SceneManager.LoadScene(nextSceneName);
        Debug.Log("Transitioning to: " + nextSceneName);
    }
}
