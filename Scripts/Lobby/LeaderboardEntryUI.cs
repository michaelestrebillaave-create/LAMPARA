using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Handles the UI display of a single leaderboard row entry.
/// Instantiated by LeaderboardManager for each player in the leaderboard data.
/// Shows rank (with medal colors for top 3), player name, email, quest progress,
/// status badge (Active/Suspended/Pending), and a visual progress bar.
/// Used in: LobbyScene leaderboard panel.
/// </summary>
public class LeaderboardEntryUI : MonoBehaviour
{
    /// <summary>Displays the rank number (e.g., "#1", "#2").</summary>
    [Header("UI Components")]
    public TextMeshProUGUI rankText;

    /// <summary>Displays the player's in-game name.</summary>
    public TextMeshProUGUI playerNameText;

    /// <summary>Displays the player's email address.</summary>
    public TextMeshProUGUI emailText;

    /// <summary>Displays quest completion percentage and chapter (e.g., "75% (Ch.2)").</summary>
    public TextMeshProUGUI questProgressText;

    [Tooltip("Optional separate slot for the score. Without one, the score leads the progress line.")]
    public TextMeshProUGUI pointsText;

    /// <summary>Displays the player's account status (ACTIVE, SUSPENDED, PENDING).</summary>
    public TextMeshProUGUI statusText;

    /// <summary>Medal icon whose color changes for top 3 ranks (Gold, Silver, Bronze).</summary>
    public Image rankMedalIcon;

    /// <summary>Fill-type Image that visually represents quest completion as a progress bar (0–1).</summary>
    public Image progressBar;

    /// <summary>Cached reference to the leaderboard entry data for this row.</summary>
    private LeaderboardEntry entry;

    /// <summary>Cached rank position for this row.</summary>
    private int rank;

    /// <summary>
    /// Populates this UI row with data from a LeaderboardEntry.
    /// Sets rank number, medal colors (gold/silver/bronze for top 3), player info,
    /// quest progress text and bar, and color-coded status badge.
    /// Called by LeaderboardManager when building the leaderboard list.
    /// </summary>
    /// <param name="rankPosition">The player's rank position (1-based).</param>
    /// <param name="leaderboardEntry">The data object containing player info.</param>
    public void SetupEntry(int rankPosition, LeaderboardEntry leaderboardEntry)
    {
        entry = leaderboardEntry;
        rank = rankPosition;

        // Set rank display
        if (rankText != null)
        {
            rankText.text = "#" + rank;
        }

        // Apply rank colors (gold, silver, bronze)
        if (rankMedalIcon != null)
        {
            switch (rank)
            {
                case 1:
                    rankMedalIcon.color = new Color(1f, 0.84f, 0f); // Gold
                    if (rankText != null) rankText.color = new Color(1f, 0.84f, 0f);
                    break;
                case 2:
                    rankMedalIcon.color = new Color(0.75f, 0.75f, 0.75f); // Silver
                    if (rankText != null) rankText.color = new Color(0.75f, 0.75f, 0.75f);
                    break;
                case 3:
                    rankMedalIcon.color = new Color(0.80f, 0.50f, 0.20f); // Bronze
                    if (rankText != null) rankText.color = new Color(0.80f, 0.50f, 0.20f);
                    break;
            }
        }

        // Set player information
        if (playerNameText != null)
            playerNameText.text = entry.playerName;

        // The slot is still called emailText in old prefabs; it shows the username now (the server no longer
        // sends emails, Fix_BO).
        if (emailText != null)
            emailText.text = Lampara.Lobby.LeaderboardScrollData.PlainName(entry.username);

        // The score first, since that is what the ranking is built on, then where they have got to.
        // When the scene has no separate slot for it, both share the one line.
        string progress = entry.questProgress + "% (Ch." + entry.chapter + ")";

        if (pointsText != null)
        {
            pointsText.text = entry.PointsLabel + " pts";
            if (questProgressText != null) questProgressText.text = progress;
        }
        else if (questProgressText != null)
        {
            questProgressText.text = entry.PointsLabel + " pts  ·  " + progress;
        }

        // Set status badge
        if (statusText != null)
        {
            statusText.text = Lampara.UI.LamparaUI.Title(entry.status.ToUpper());
            
            // Color code status
            switch (entry.status.ToLower())
            {
                case "active":
                    statusText.color = new Color(0.42f, 0.73f, 0.52f); // Green
                    break;
                case "suspended":
                    statusText.color = new Color(0.88f, 0.24f, 0.24f); // Red
                    break;
                case "pending":
                    statusText.color = new Color(0.91f, 0.73f, 0.30f); // Yellow
                    break;
            }
        }

        // Set progress bar
        if (progressBar != null)
        {
            progressBar.fillAmount = entry.questProgress / 100f;
        }
    }

    /// <summary>
    /// Returns the cached LeaderboardEntry data for external access.
    /// </summary>
    /// <returns>The LeaderboardEntry data associated with this UI row.</returns>
    public LeaderboardEntry GetEntry()
    {
        return entry;
    }
}
