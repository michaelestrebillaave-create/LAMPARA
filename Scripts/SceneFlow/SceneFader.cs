using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Provides smooth fade-to-black and fade-from-black transitions between scenes.
/// Attach to a persistent Canvas with a full-screen black Image overlay.
/// On scene load, automatically fades IN (black → clear). When FadeToScene() is called,
/// fades OUT (clear → black) and then loads the target scene.
///
/// Used by: Transition.cs, NavigationManager, SubQuestSequenceManager — any script
/// that needs a polished scene change instead of an abrupt cut.
///
/// Setup: Create a Canvas with a full-screen Image (color: black, alpha: 1).
/// Drag the Image into the fadeImage slot. The script handles the rest.
/// </summary>
public class SceneFader : MonoBehaviour
{
    /// <summary>The full-screen UI Image used as the fade overlay. Must be solid black.</summary>
    [Header("Fader Settings")]
    public Image fadeImage;

    /// <summary>
    /// Duration of the fade animation in seconds.
    /// Controls both fade-in (scene load) and fade-out (scene exit) speed.
    /// </summary>
    public float fadeSpeed = 1f; // How fast the fade happens (1 second)

    private bool isFading = false;

    /// <summary>
    /// Called on scene load. Starts the fade-in effect (black → transparent)
    /// so the scene appears to smoothly reveal itself.
    /// </summary>
    void Start()
    {
        // Whenever a scene loads, start by fading IN (Black to Clear)
        StartCoroutine(FadeInCoroutine());
    }

    /// <summary>
    /// Public entry point for triggering a scene transition with a fade-out effect.
    /// Call this from any script instead of SceneManager.LoadScene() for a smooth transition.
    /// </summary>
    /// <param name="sceneName">The name of the target scene to load (must be in Build Settings).</param>
    public void FadeToScene(string sceneName)
    {
        if (isFading) return;
        StartCoroutine(FadeOutAndLoadCoroutine(sceneName));
    }

    /// <summary>
    /// Coroutine: Fades the overlay from fully opaque (black) to fully transparent (clear).
    /// Disables the fade Image GameObject after completion so it doesn't block UI interactions.
    /// </summary>
    private IEnumerator FadeInCoroutine()
    {
        if (fadeImage == null) yield break;

        fadeImage.gameObject.SetActive(true);
        Color c = fadeImage.color;
        c.a = 1f; // Start fully black
        fadeImage.color = c;

        // Gradually reduce the alpha to 0 (Clear) using unscaledDeltaTime to ignore timeScale pauses
        while (c.a > 0f)
        {
            c.a -= Time.unscaledDeltaTime / Mathf.Max(0.01f, fadeSpeed);
            fadeImage.color = c;
            yield return null;
        }

        // Turn off the image so players can click buttons behind it
        fadeImage.gameObject.SetActive(false);
    }

    /// <summary>
    /// Coroutine: Fades the overlay from fully transparent to fully opaque (black),
    /// then loads the specified scene once the screen is completely covered.
    /// This ensures players never see a jarring instant scene switch.
    /// </summary>
    /// <param name="sceneName">The scene to load after the fade completes.</param>
    private IEnumerator FadeOutAndLoadCoroutine(string sceneName)
    {
        if (fadeImage == null)
        {
            SceneManager.LoadScene(sceneName);
            yield break;
        }

        isFading = true;
        fadeImage.gameObject.SetActive(true);
        Color c = fadeImage.color;
        c.a = 0f; // Start clear
        fadeImage.color = c;

        // Gradually increase the alpha to 1 (Black) using unscaledDeltaTime
        while (c.a < 1f)
        {
            c.a += Time.unscaledDeltaTime / Mathf.Max(0.01f, fadeSpeed);
            fadeImage.color = c;
            yield return null;
        }

        // The screen is entirely black now! Safe to load the next scene.
        SceneManager.LoadScene(sceneName);
    }
}