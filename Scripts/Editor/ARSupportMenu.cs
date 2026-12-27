using UnityEditor;

/// <summary>LAMPARA > AR > Simulate ...: makes the AR scene behave in Play mode as it would on a phone without
/// AR, without Google Play Services for AR, or with the camera denied (ARSupport.Simulated, kept in EditorPrefs).</summary>
public static class ARSupportMenu
{
    private const string Root = "LAMPARA/AR/Simulate: ";

    [MenuItem(Root + "AR Works (normal)", false, 300)] private static void None() => ARSupport.Simulated = "";
    [MenuItem(Root + "Phone Without AR", false, 301)] private static void Unsupported() => ARSupport.Simulated = "unsupported";
    [MenuItem(Root + "AR Not Installed", false, 302)] private static void NeedsInstall() => ARSupport.Simulated = "needsinstall";
    [MenuItem(Root + "Camera Denied", false, 303)] private static void CameraDenied() => ARSupport.Simulated = "cameradenied";

    [MenuItem(Root + "AR Works (normal)", true)] private static bool NoneCheck() { Menu.SetChecked(Root + "AR Works (normal)", ARSupport.Simulated == ""); return true; }
    [MenuItem(Root + "Phone Without AR", true)] private static bool UnsupportedCheck() { Menu.SetChecked(Root + "Phone Without AR", ARSupport.Simulated == "unsupported"); return true; }
    [MenuItem(Root + "AR Not Installed", true)] private static bool NeedsInstallCheck() { Menu.SetChecked(Root + "AR Not Installed", ARSupport.Simulated == "needsinstall"); return true; }
    [MenuItem(Root + "Camera Denied", true)] private static bool CameraDeniedCheck() { Menu.SetChecked(Root + "Camera Denied", ARSupport.Simulated == "cameradenied"); return true; }
}
