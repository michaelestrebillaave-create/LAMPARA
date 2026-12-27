using System;
using UnityEngine;

/// <summary>
/// One coach-mark tip: what to highlight, and what to say about it.
/// </summary>
public class CoachStep
{
    /// <summary>Stable id used for the "already seen" flag. Never rename a shipped id.</summary>
    public string id;
    public string title;
    public string body;

    /// <summary>
    /// Returns the screen-pixel rect to spotlight, re-evaluated every frame so the hole
    /// follows animated UI. Null (or a null result) means no hole and no arrow: the card
    /// is simply centred on a dimmed screen.
    /// </summary>
    public Func<Rect?> target;

    /// <summary>Show even if this tip was seen before. Still honours "Skip tips".</summary>
    public bool showEveryTime;

    public CoachStep(string id, string title, string body, Func<Rect?> target = null)
    {
        this.id = id;
        this.title = title;
        this.body = body;
        this.target = target;
    }

    /// <summary>
    /// Spotlight the union of the given RectTransforms (inactive or null ones are ignored).
    /// Works for Screen Space Overlay and Screen Space Camera canvases.
    /// </summary>
    public static Func<Rect?> Rects(params RectTransform[] rects)
    {
        return () =>
        {
            bool any = false;
            Rect union = default;
            foreach (var rt in rects)
            {
                if (rt == null || !rt.gameObject.activeInHierarchy) continue;
                Rect r = ScreenRect(rt);
                if (r.width <= 0f || r.height <= 0f) continue;
                if (!any) { union = r; any = true; }
                else union = Rect.MinMaxRect(Mathf.Min(union.xMin, r.xMin), Mathf.Min(union.yMin, r.yMin),
                                             Mathf.Max(union.xMax, r.xMax), Mathf.Max(union.yMax, r.yMax));
            }
            return any ? union : (Rect?)null;
        };
    }

    /// <summary>Screen-pixel rect of a UI element.</summary>
    public static Rect ScreenRect(RectTransform rt)
    {
        var corners = new Vector3[4];
        rt.GetWorldCorners(corners);
        Canvas canvas = rt.GetComponentInParent<Canvas>();
        Camera cam = null;
        if (canvas != null && canvas.rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay)
            cam = canvas.rootCanvas.worldCamera;
        Vector2 a = RectTransformUtility.WorldToScreenPoint(cam, corners[0]);
        Vector2 b = RectTransformUtility.WorldToScreenPoint(cam, corners[2]);
        return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
    }
}

/// <summary>
/// Remembers which tutorial tips a player has already seen, and whether they chose
/// "Skip tips". Stored on the device in PlayerPrefs, keyed by the logged-in player's
/// id so two accounts on one phone keep separate progress. No backend involved:
/// the backend's has_completed_tutorial already stops a finished tutorial from
/// replaying, so these flags only matter for mid-tutorial restarts.
/// </summary>
public static class TutorialTips
{
    private const string PREFIX = "TUT_TIP_";

    private static string PlayerKey => AuthManager.playerId.ToString();

    public static bool SkipAll
    {
        get => PlayerPrefs.GetInt(PREFIX + PlayerKey + "_SKIP_ALL", 0) == 1;
        set { PlayerPrefs.SetInt(PREFIX + PlayerKey + "_SKIP_ALL", value ? 1 : 0); PlayerPrefs.Save(); }
    }

    public static bool HasSeen(string id) => PlayerPrefs.GetInt(PREFIX + PlayerKey + "_" + id, 0) == 1;

    public static void MarkSeen(string id)
    {
        DemoMode.TrackKey(PREFIX + PlayerKey + "_" + id);
        PlayerPrefs.SetInt(PREFIX + PlayerKey + "_" + id, 1);
        PlayerPrefs.Save();
    }

    /// <summary>True if this step would actually appear right now.</summary>
    public static bool WillShow(CoachStep step)
    {
        if (step == null || SkipAll) return false;
        return step.showEveryTime || !HasSeen(step.id);
    }

    /// <summary>Clears seen flags and the skip choice for the given ids (current player).</summary>
    public static void ResetForCurrentPlayer(params string[] ids)
    {
        foreach (var id in ids) PlayerPrefs.DeleteKey(PREFIX + PlayerKey + "_" + id);
        PlayerPrefs.DeleteKey(PREFIX + PlayerKey + "_SKIP_ALL");
        PlayerPrefs.Save();
    }

    /// <summary>Every tip id the tutorial uses. Keep in sync when adding tips.</summary>
    public static readonly string[] AllIds =
    {
        "suspicion_meter", "dialogue_box", "dialogue_choices",
        "choice_correct", "choice_wrong", "choice_streak", "cover_blown_soft", "glossary_book",
        "ar_briefing", "ar_scan", "ar_leave", "ar_search", "ar_approach", "ar_rescan", "ar_scan_button", "ar_inspect", "ar_codex",
        "pause_menu"
    };
}
