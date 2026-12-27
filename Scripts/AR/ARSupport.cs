using System;
using System.Collections;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
#if UNITY_ANDROID
using UnityEngine.Android;
#endif

/// <summary>
/// Can this phone run the AR artifact hunt? The beta APK is sideloaded, so it also lands on phones the Play
/// Store would have filtered out. ARSceneController asks here before it starts the AR session:
///
///   Check()          ARCore availability. Offers the "Google Play Services for AR" install when it is missing.
///                    Supported / NeedsInstall (declined or failed) / Unsupported.
///   RequestCamera()  camera permission (AR needs it): Granted / Denied / Blocked (Android will not ask again).
///   OpenAppSettings()  the phone's settings page for LAMPARA, where a blocked camera can be allowed.
///
/// The availability result is kept for the rest of the app run (Retry() clears it after an install).
/// In the Editor AR counts as available; LAMPARA > AR > Simulate ... (EditorPrefs) fakes the other cases.
/// </summary>
public static class ARSupport
{
    public enum Result { Unknown, Supported, NeedsInstall, Unsupported }
    public enum CameraAccess { Granted, Denied, Blocked }

    public static Result State { get; private set; } = Result.Unknown;

    /// <summary>Forget the last answer so Check() asks again (after the player chooses Install).</summary>
    public static void Retry() => State = Result.Unknown;

    /// <summary>Finds out whether AR can run, offering the ARCore install when it is missing.</summary>
    public static IEnumerator Check()
    {
        if (State != Result.Unknown) yield break;
#if UNITY_EDITOR
        string sim = Simulated;
        State = sim == "unsupported" ? Result.Unsupported : sim == "needsinstall" ? Result.NeedsInstall : Result.Supported;
        yield break;
#else
        if (ARSession.state == ARSessionState.None || ARSession.state == ARSessionState.CheckingAvailability)
            yield return ARSession.CheckAvailability();

        if (ARSession.state == ARSessionState.NeedsInstall)
        {
            Debug.Log("[ARSupport] Google Play Services for AR is missing; offering the install.");
            yield return ARSession.Install();
        }

        var s = ARSession.state;
        State = s == ARSessionState.Unsupported ? Result.Unsupported
              : s == ARSessionState.NeedsInstall || s == ARSessionState.Installing ? Result.NeedsInstall
              : Result.Supported;
        Debug.Log("[ARSupport] AR session state " + s + " -> " + State);
#endif
    }

    /// <summary>True if the camera may be used now.</summary>
    public static bool HasCamera
    {
        get
        {
#if UNITY_EDITOR
            return Simulated != "cameradenied";
#elif UNITY_ANDROID
            return Permission.HasUserAuthorizedPermission(Permission.Camera);
#else
            return true;
#endif
        }
    }

    /// <summary>Asks for the camera if it is not allowed yet and reports the answer.</summary>
    public static IEnumerator RequestCamera(Action<CameraAccess> done)
    {
        if (HasCamera) { done(CameraAccess.Granted); yield break; }
#if UNITY_EDITOR
        yield return null;
        done(CameraAccess.Denied);
#elif UNITY_ANDROID
        CameraAccess? answer = null;
        var callbacks = new PermissionCallbacks();
        callbacks.PermissionGranted += _ => answer = CameraAccess.Granted;
        callbacks.PermissionDenied += _ => answer = CameraAccess.Denied;
#pragma warning disable CS0618   // still the only way to tell "denied" from "denied, don't ask again"
        callbacks.PermissionDeniedAndDontAskAgain += _ => answer = CameraAccess.Blocked;
#pragma warning restore CS0618
        Permission.RequestUserPermission(Permission.Camera, callbacks);
        float waited = 0f;
        while (answer == null && waited < 60f) { waited += Time.unscaledDeltaTime; yield return null; }
        done(answer ?? (HasCamera ? CameraAccess.Granted : CameraAccess.Denied));
#else
        yield return null;
        done(CameraAccess.Granted);
#endif
    }

    /// <summary>Opens the phone's settings page for this app (to allow a blocked camera).</summary>
    public static void OpenAppSettings()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        try
        {
            using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
            using (var uriClass = new AndroidJavaClass("android.net.Uri"))
            using (var uri = uriClass.CallStatic<AndroidJavaObject>("fromParts", "package", activity.Call<string>("getPackageName"), null))
            using (var intent = new AndroidJavaObject("android.content.Intent", "android.settings.APPLICATION_DETAILS_SETTINGS", uri))
            {
                intent.Call<AndroidJavaObject>("addFlags", 0x10000000);   // FLAG_ACTIVITY_NEW_TASK
                activity.Call("startActivity", intent);
            }
        }
        catch (Exception e) { Debug.LogWarning("[ARSupport] Could not open the app settings: " + e.Message); }
#else
        Debug.Log("[ARSupport] OpenAppSettings (phone only).");
#endif
    }

#if UNITY_EDITOR
    private const string SimKey = "LAMPARA_SimulateAR";

    /// <summary>Editor only: "" (AR works), "unsupported", "needsinstall" or "cameradenied". Kept in EditorPrefs
    /// so it survives entering Play mode.</summary>
    public static string Simulated
    {
        get => UnityEditor.EditorPrefs.GetString(SimKey, "");
        set => UnityEditor.EditorPrefs.SetString(SimKey, value ?? "");
    }
#endif
}
