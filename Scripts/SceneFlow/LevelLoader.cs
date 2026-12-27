using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Handles asynchronous scene loading with an interactive UI Loading Screen (Slider + Progress Text).
/// Based on the standard Unity loading screen tutorial pattern.
/// </summary>
public class LevelLoader : MonoBehaviour
{
    [Header("Loading Screen UI")]
    [Tooltip("The parent panel of the loading screen")]
    public GameObject loadingScreen;

    [Tooltip("UI Slider used as the progress bar")]
    public Slider slider;

    [Tooltip("Text displaying the loading percentage")]
    public TMP_Text progressText;

    [Header("Settings")]
    [Tooltip("Minimum duration to display loading screen to prevent abrupt visual pops on fast devices")]
    public float minimumLoadTime = 0.6f;

    /// <summary>
    /// Loads a scene by name asynchronously with progress tracking.
    /// </summary>
    /// <summary>True while a load is running: a second tap on a button cannot start another one.</summary>
    public bool IsLoading { get; private set; }

    public void LoadLevel(string sceneName)
    {
        if (IsLoading) { Debug.Log($"[LevelLoader] Already loading; ignored a second request for '{sceneName}'."); return; }
        IsLoading = true;
        StartCoroutine(LoadAsynchronously(sceneName));
    }

    /// <summary>
    /// Loads a scene by build index asynchronously with progress tracking.
    /// </summary>
    public void LoadLevel(int sceneIndex)
    {
        if (IsLoading) return;
        IsLoading = true;
        StartCoroutine(LoadAsynchronouslyIndex(sceneIndex));
    }

    private IEnumerator LoadAsynchronously(string sceneName)
    {
        if (loadingScreen != null)
        {
            loadingScreen.SetActive(true);
        }

        if (slider != null) slider.value = 0f;
        if (progressText != null) progressText.text = "0%";

        // Once per session, on the way into a scene with the Glossary, phones with enough memory also load the
        // Glossary's character models here, so opening the book never stalls (Fix_AY). Other phones load one model
        // per page instead. The models load first (the first half of the bar): a scene load held back with
        // allowSceneActivation = false would keep other background loads from finishing.
        bool models = Lampara.Glossary.GlossaryModelLibrary.ShouldPreloadFor(sceneName);
        float timer = 0f;
        if (models)
        {
            float modelProgress = 0f;
            float start = Time.realtimeSinceStartup;
            var preload = Lampara.Glossary.GlossaryModelLibrary.PreloadAll(p => modelProgress = p);
            while (preload.MoveNext())
            {
                timer += Time.unscaledDeltaTime;
                if (slider != null) slider.value = Mathf.Lerp(slider.value, modelProgress * 0.5f, Time.unscaledDeltaTime * 6f);
                if (progressText != null) progressText.text = ((slider != null ? slider.value : modelProgress * 0.5f) * 100f).ToString("F0") + "%";
                yield return preload.Current;
            }
            Debug.Log($"[LevelLoader] Glossary models preloaded in {Time.realtimeSinceStartup - start:F1} s.");
        }

        AsyncOperation operation = SceneManager.LoadSceneAsync(sceneName);
        operation.allowSceneActivation = false;

        while (operation.progress < 0.9f || timer < minimumLoadTime)
        {
            timer += Time.unscaledDeltaTime;
            float progress = Mathf.Clamp01(operation.progress / 0.9f);
            if (models) progress = 0.5f + progress * 0.5f;

            if (slider != null) slider.value = Mathf.Lerp(slider.value, progress, Time.unscaledDeltaTime * 6f);
            if (progressText != null) progressText.text = (slider != null ? (slider.value * 100f) : (progress * 100f)).ToString("F0") + "%";

            yield return null;
        }

        if (slider != null) slider.value = 1f;
        if (progressText != null) progressText.text = "100%";

        yield return new WaitForSecondsRealtime(0.15f);

        operation.allowSceneActivation = true;
    }

    private IEnumerator LoadAsynchronouslyIndex(int sceneIndex)
    {
        if (loadingScreen != null)
        {
            loadingScreen.SetActive(true);
        }

        if (slider != null) slider.value = 0f;
        if (progressText != null) progressText.text = "0%";

        AsyncOperation operation = SceneManager.LoadSceneAsync(sceneIndex);
        operation.allowSceneActivation = false;

        float timer = 0f;

        while (operation.progress < 0.9f || timer < minimumLoadTime)
        {
            timer += Time.unscaledDeltaTime;
            float progress = Mathf.Clamp01(operation.progress / 0.9f);

            if (slider != null) slider.value = Mathf.Lerp(slider.value, progress, Time.unscaledDeltaTime * 6f);
            if (progressText != null) progressText.text = (slider != null ? (slider.value * 100f) : (progress * 100f)).ToString("F0") + "%";

            yield return null;
        }

        if (slider != null) slider.value = 1f;
        if (progressText != null) progressText.text = "100%";

        yield return new WaitForSecondsRealtime(0.15f);

        operation.allowSceneActivation = true;
    }
}
