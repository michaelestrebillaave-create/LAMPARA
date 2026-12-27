using UnityEngine;

/// <summary>
/// Handles the full splash screen fade sequence:
/// 1. Logo fades IN after the scroll animation finishes (timer-based delay).
/// 2. White logo crossfades to color logo after the logo fade-in completes.
/// Attach to any GameObject in the Splash scene, then drag the CanvasGroups into the Inspector slots.
/// Used in: Splash Screen scene — creates a polished brand reveal effect on app launch.
/// </summary>
public class SplashLogoFade : MonoBehaviour
{
    [Header("Logo Fade In (after scroll animation)")]
    /// <summary>Reference to the Logo's CanvasGroup. Fades IN after scroll finishes.</summary>
    public CanvasGroup logo;

    /// <summary>Delay in seconds before the Logo starts fading in (set this to match your scroll animation length).</summary>
    public float logoFadeDelay = 2f;

    /// <summary>Duration in seconds for the Logo fade-in.</summary>
    public float logoFadeDuration = 1.5f;

    [Header("White to Color Crossfade")]
    /// <summary>Reference to the white (initial) logo's CanvasGroup. Fades OUT over time.</summary>
    public CanvasGroup whiteLogo;

    /// <summary>Reference to the color (final) logo's CanvasGroup. Fades IN over time.</summary>
    public CanvasGroup colorLogo;

    /// <summary>Delay in seconds after the logo fade-in completes before the crossfade begins.</summary>
    public float fadeDelay = 1f;

    /// <summary>Duration in seconds for the full crossfade transition from white to color logo.</summary>
    public float fadeDuration = 1.5f;

    /// <summary>Internal timer tracking elapsed time since the script started.</summary>
    private float timer = 0f;

    /// <summary>Tracks when the Logo fade-in completed, so the crossfade delay starts from that point.</summary>
    private float logoFadeEndTime = -1f;

    void Start()
    {
        // Ensure the Logo starts invisible
        if (logo != null)
            logo.alpha = 0f;
    }

    /// <summary>
    /// Called every frame. Runs two sequential phases:
    /// Phase 1: After logoFadeDelay, fade in the Logo.
    /// Phase 2: After the Logo is fully visible + fadeDelay, crossfade white logo to color logo.
    /// </summary>
    void Update()
    {
        timer += Time.deltaTime;

        // Phase 1: Fade in the Logo after scroll animation delay
        if (logo != null && timer >= logoFadeDelay)
        {
            float t = Mathf.Clamp01((timer - logoFadeDelay) / logoFadeDuration);
            logo.alpha = t;

            // Mark when logo fade-in finishes
            if (t >= 1f && logoFadeEndTime < 0f)
                logoFadeEndTime = timer;
        }

        // Phase 2: Crossfade white to color (starts after logo fade-in + fadeDelay)
        if (logoFadeEndTime > 0f && timer >= logoFadeEndTime + fadeDelay)
        {
            float t = Mathf.Clamp01((timer - logoFadeEndTime - fadeDelay) / fadeDuration);
            if (colorLogo != null) colorLogo.alpha = t;           // Fade in color logo
            if (whiteLogo != null) whiteLogo.alpha = 1f - t;      // Fade out white logo
        }
    }
}
