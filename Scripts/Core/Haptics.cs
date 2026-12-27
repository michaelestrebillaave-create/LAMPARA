using UnityEngine;

/// <summary>
/// Short tactile feedback for gameplay moments, so touch works as a feedback channel
/// while the player is looking through the AR camera rather than at the UI.
///
/// Unity's own <c>Handheld.Vibrate()</c> is a fixed ~500ms buzz with no amplitude
/// control, which is far too heavy for something like tapping a clue. This calls
/// Android's Vibrator service directly so each pattern gets a real duration, and
/// falls back to a plain timed vibrate below API 26.
///
/// Every call is a no-op in the Editor and on non-Android platforms, and any
/// failure (no vibrator hardware, missing VIBRATE permission) is caught and logged
/// once rather than thrown, so gameplay never depends on haptics succeeding.
///
/// NOTE: requires <c>android.permission.VIBRATE</c> in the Android manifest.
/// Without it the first Vibrate throws a SecurityException, which is swallowed
/// here and disables further attempts.
/// </summary>
public static class Haptics
{
    /// <summary>Feedback weights, ordered from lightest to heaviest.</summary>
    public enum Pattern
    {
        /// <summary>UI acknowledgement — a tap landed on something.</summary>
        Light,
        /// <summary>A meaningful discovery, e.g. a clue hotspot opened.</summary>
        Medium,
        /// <summary>A milestone, e.g. all clues found or the codex recorded.</summary>
        Heavy,
        /// <summary>A refusal or penalty, e.g. a blocked action or rising suspicion.</summary>
        Failure
    }

    /// <summary>PlayerPrefs key backing the player-facing on/off setting.</summary>
    public const string PrefsKey = "Lampara_HapticsEnabled";

    /// <summary>Minimum gap between pulses, so rapid taps cannot chain into a rattle.</summary>
    private const float MinInterval = 0.05f;

    private static float lastPulseTime = -10f;

    // Explicitly initialised: on non-Android builds nothing assigns this, and an
    // implicit default would raise CS0649.
    private static bool unavailable = false;

    /// <summary>
    /// Player-facing toggle. Defaults to on; persists across sessions.
    /// </summary>
    public static bool Enabled
    {
        get { return PlayerPrefs.GetInt(PrefsKey, 1) == 1; }
        set
        {
            PlayerPrefs.SetInt(PrefsKey, value ? 1 : 0);
            PlayerPrefs.Save();
        }
    }

    /// <summary>
    /// Fires a short vibration for the given pattern. Safe to call from anywhere;
    /// silently does nothing when haptics are off, unsupported, or rate-limited.
    /// </summary>
    public static void Pulse(Pattern pattern = Pattern.Light)
    {
        if (unavailable || !Enabled) return;

        // Rate limit on unscaled time so pausing the game does not stall feedback.
        if (Time.unscaledTime - lastPulseTime < MinInterval) return;
        lastPulseTime = Time.unscaledTime;

        int milliseconds;
        int amplitude;
        switch (pattern)
        {
            case Pattern.Medium:
                milliseconds = 25; amplitude = 150; break;
            case Pattern.Heavy:
                milliseconds = 45; amplitude = 220; break;
            case Pattern.Failure:
                milliseconds = 70; amplitude = 255; break;
            default:
                milliseconds = 12; amplitude = 90; break;
        }

        Vibrate(milliseconds, amplitude);
    }

#if UNITY_ANDROID && !UNITY_EDITOR
    private static AndroidJavaObject vibrator;
    private static AndroidJavaClass vibrationEffectClass;
    private static int sdkInt;
    private static bool initialised;

    private static void EnsureInitialised()
    {
        if (initialised) return;
        initialised = true;

        try
        {
            using (var version = new AndroidJavaClass("android.os.Build$VERSION"))
            {
                sdkInt = version.GetStatic<int>("SDK_INT");
            }

            using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
            {
                // Context.VIBRATOR_SERVICE
                vibrator = activity.Call<AndroidJavaObject>("getSystemService", "vibrator");
            }

            if (vibrator == null || !vibrator.Call<bool>("hasVibrator"))
            {
                unavailable = true;
                vibrator = null;
                return;
            }

            // VibrationEffect (amplitude control) exists from Android 8.0 / API 26.
            if (sdkInt >= 26)
            {
                vibrationEffectClass = new AndroidJavaClass("android.os.VibrationEffect");
            }
        }
        catch (System.Exception e)
        {
            Debug.LogWarning($"[Haptics] Vibrator unavailable, disabling haptics: {e.Message}");
            unavailable = true;
            vibrator = null;
        }
    }

    private static void Vibrate(int milliseconds, int amplitude)
    {
        EnsureInitialised();
        if (unavailable || vibrator == null) return;

        try
        {
            if (sdkInt >= 26 && vibrationEffectClass != null)
            {
                using (var effect = vibrationEffectClass.CallStatic<AndroidJavaObject>(
                           "createOneShot", (long)milliseconds, amplitude))
                {
                    vibrator.Call("vibrate", effect);
                }
            }
            else
            {
                vibrator.Call("vibrate", (long)milliseconds);
            }
        }
        catch (System.Exception e)
        {
            // Most likely a missing android.permission.VIBRATE. Report once, then stop trying.
            Debug.LogWarning($"[Haptics] Vibrate failed, disabling haptics: {e.Message}");
            unavailable = true;
        }
    }
#else
    /// <summary>Editor and non-Android builds have no vibrator; calls are ignored.</summary>
    private static void Vibrate(int milliseconds, int amplitude)
    {
    }
#endif
}
