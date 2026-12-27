using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Centralized authority for pausing and unpausing the game via Time.timeScale.
/// Solves race conditions where multiple systems (GameOver, Dialogue, PauseMenu)
/// independently manipulate Time.timeScale.
/// </summary>
public static class PauseService
{
    private static readonly HashSet<string> activePauseReasons = new HashSet<string>();
    private static readonly HashSet<string> audioPauseReasons = new HashSet<string>();

    /// <summary>Returns true if the game is currently paused by any system.</summary>
    public static bool IsPaused => activePauseReasons.Count > 0;

    /// <summary>
    /// Requests a game pause with an identifying reason key.
    /// Sets Time.timeScale = 0f.
    /// </summary>
    /// <param name="reason">Descriptive identifier (e.g. "GameOver", "TutorialGameOver", "PauseMenu").</param>
    public static void RequestPause(string reason) => RequestPause(reason, false);

    /// <summary>
    /// Requests a game pause. With pauseAudio, every AudioSource is paused as well (AudioListener.pause):
    /// timeScale does not stop audio, so voice lines and music would otherwise keep playing.
    /// Sources flagged ignoreListenerPause (e.g. the glossary book's page sounds) keep playing.
    /// </summary>
    public static void RequestPause(string reason, bool pauseAudio)
    {
        if (string.IsNullOrEmpty(reason)) reason = "Default";

        if (activePauseReasons.Add(reason))
        {
            Time.timeScale = 0f;
            Debug.Log($"[PauseService] Pause requested by '{reason}'. Active pause count: {activePauseReasons.Count}");
        }
        if (pauseAudio && audioPauseReasons.Add(reason)) AudioListener.pause = true;
    }

    /// <summary>
    /// Releases a pause request for the given reason.
    /// Restores Time.timeScale = 1f only when ALL active pause reasons have been cleared.
    /// </summary>
    /// <param name="reason">Descriptive identifier passed to RequestPause.</param>
    public static void ReleasePause(string reason)
    {
        if (string.IsNullOrEmpty(reason)) reason = "Default";

        if (audioPauseReasons.Remove(reason) && audioPauseReasons.Count == 0) AudioListener.pause = false;

        if (activePauseReasons.Remove(reason))
        {
            Debug.Log($"[PauseService] Pause released by '{reason}'. Remaining pause count: {activePauseReasons.Count}");

            if (activePauseReasons.Count == 0)
            {
                Time.timeScale = 1f;
                Debug.Log("[PauseService] All pauses cleared. Time.timeScale restored to 1f.");
            }
        }
    }

    /// <summary>
    /// Forcibly clears all active pause reasons and sets Time.timeScale to 1f.
    /// Useful on scene transitions or level reloads.
    /// </summary>
    public static void ForceReset()
    {
        activePauseReasons.Clear();
        audioPauseReasons.Clear();
        AudioListener.pause = false;
        Time.timeScale = 1f;
        Debug.Log("[PauseService] ForceReset called. Time.timeScale reset to 1f.");
    }
}
