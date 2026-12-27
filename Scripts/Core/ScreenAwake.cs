using UnityEngine;
using UnityEngine.SceneManagement;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Keeps the phone's screen on during play. Android dims and then switches the screen off after its
/// timeout (often 30 s) without a touch, which happens in the middle of long dialogue lines, voice-overs,
/// cutscenes and the AR search, when the player is watching rather than tapping.
///
/// Story scenes (prologue, Tutorial, MQ1–7, AR): the screen stays on. Menus (login, Main Menu, Lobby):
/// the phone's own timeout. A phone left untouched for <see cref="IdleLimit"/> seconds in a story scene
/// goes back to its own timeout to save battery; the next touch keeps it awake again.
/// Created on its own at start-up; nothing to set up in a scene.
/// </summary>
public class ScreenAwake : MonoBehaviour
{
    private const float IdleLimit = 600f;   // 10 minutes without a touch

    private static ScreenAwake instance;
    private float lastInput;
    private bool storyScene;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Create()
    {
        if (instance != null) return;
        var go = new GameObject("[ScreenAwake]");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<ScreenAwake>();
    }

    private void OnEnable() => SceneManager.sceneLoaded += OnSceneLoaded;
    private void OnDisable() => SceneManager.sceneLoaded -= OnSceneLoaded;

    private void Start() => OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single) return;
        string n = scene.name;
        storyScene = n.StartsWith("MQ") || n == "Tutorial" || n == "Story Introduction"
                     || n == "SampleScene_TRIAL" || n == "AR_ImageTracking";
        lastInput = Time.unscaledTime;
        Apply();
    }

    private void Update()
    {
        if (Touched()) lastInput = Time.unscaledTime;
        Apply();
    }

    private void Apply()
    {
        bool keepOn = storyScene && Time.unscaledTime - lastInput < IdleLimit;
        int wanted = keepOn ? SleepTimeout.NeverSleep : SleepTimeout.SystemSetting;
        if (Screen.sleepTimeout != wanted) Screen.sleepTimeout = wanted;
    }

    private static bool Touched()
    {
#if ENABLE_INPUT_SYSTEM
        if (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.isPressed) return true;
        if (Mouse.current != null && Mouse.current.leftButton.isPressed) return true;
        if (Keyboard.current != null && Keyboard.current.anyKey.isPressed) return true;
        return false;
#else
        return Input.touchCount > 0 || Input.anyKey;
#endif
    }

    /// <summary>For tests: whether the screen is being kept on right now.</summary>
    public static bool KeepingOn => Screen.sleepTimeout == SleepTimeout.NeverSleep;
}
