using UnityEditor;
using UnityEngine;

/// <summary>
/// Editor helpers for testing tutorial tips without clearing all PlayerPrefs.
/// Flags are per player id, so these act on whichever player id is currently in memory
/// (0 when not logged in, 9999 for the editor test admin).
/// </summary>
public static class TutorialTipsMenu
{
    [MenuItem("LAMPARA/Tutorial Tips/Reset Tips (current player)")]
    public static void ResetCurrent()
    {
        TutorialTips.ResetForCurrentPlayer(TutorialTips.AllIds);
        Debug.Log($"[TutorialTips] Reset all tips and 'Skip tips' for player id {AuthManager.playerId}.");
    }

    [MenuItem("LAMPARA/Tutorial Tips/Reset Tips (no login + test admin)")]
    public static void ResetEditorIds()
    {
        int saved = AuthManager.playerId;
        foreach (int id in new[] { 0, 9999 })
        {
            AuthManager.playerId = id;
            TutorialTips.ResetForCurrentPlayer(TutorialTips.AllIds);
        }
        AuthManager.playerId = saved;
        Debug.Log("[TutorialTips] Reset tips for player ids 0 and 9999.");
    }
}
