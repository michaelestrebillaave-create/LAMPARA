using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Shows the quest NPCs (NPCPerformer) standing in their idle pose in the Scene view, instead of the
/// A/T-pose they were exported in, so scenes can be arranged by eye.
///
/// It uses Unity's animation preview mode (the same one the Animation window uses): the pose is only
/// shown, never written into the scene. Preview stops by itself before Play, before a scene is saved and
/// before a build, then comes back. Moving or turning an NPC while the preview is on is kept.
///
/// Toggle: LAMPARA > NPCs > Idle Pose in Scene View (on by default).
/// </summary>
[InitializeOnLoad]
public static class NPCIdlePosePreview
{
    private const string PrefKey = "LAMPARA_NPCIdlePosePreview";
    private const string MenuPath = "LAMPARA/NPCs/Idle Pose in Scene View";

    private static AnimationModeDriver driver;
    private static double nextRefresh;
    private static bool refreshQueued;

    /// <summary>How many times the pose has been sampled this session (for checking it is not re-sampling in a loop).</summary>
    public static int RefreshCount { get; private set; }

    public static bool Enabled
    {
        get => EditorPrefs.GetBool(PrefKey, true);
        set => EditorPrefs.SetBool(PrefKey, value);
    }

    static NPCIdlePosePreview()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.ExitingEditMode) Stop();
            else if (state == PlayModeStateChange.EnteredEditMode) Queue();
        };
        EditorSceneManager.sceneSaving += (scene, path) => Stop();
        EditorSceneManager.sceneSaved += scene => Queue();
        EditorSceneManager.sceneOpened += (scene, mode) => Queue();
        EditorSceneManager.sceneClosed += scene => Queue();
        EditorApplication.hierarchyChanged += Queue;
        AssemblyReloadEvents.beforeAssemblyReload += Stop;
        EditorApplication.update += Tick;
        Queue();
    }

    [MenuItem(MenuPath)]
    private static void Toggle()
    {
        Enabled = !Enabled;
        if (Enabled) Refresh(); else Stop();
    }

    [MenuItem(MenuPath, true)]
    private static bool ToggleValidate()
    {
        Menu.SetChecked(MenuPath, Enabled);
        return !EditorApplication.isPlayingOrWillChangePlaymode;
    }

    private static void Queue()
    {
        refreshQueued = true;
        nextRefresh = EditorApplication.timeSinceStartup + 0.4;
    }

    private static void Tick()
    {
        if (!refreshQueued || EditorApplication.timeSinceStartup < nextRefresh) return;
        refreshQueued = false;
        Refresh();
    }

    private static bool CanPreview =>
        Enabled && !EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling && !BuildPipeline.isBuildingPlayer;

    /// <summary>Samples every NPC's idle at its first frame.</summary>
    public static void Refresh()
    {
        if (!CanPreview) { Stop(); return; }

        var performers = new List<NPCPerformer>();
        foreach (var p in Object.FindObjectsByType<NPCPerformer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            if (p != null && !EditorUtility.IsPersistent(p)) performers.Add(p);
        if (performers.Count == 0) { Stop(); return; }

        if (driver == null)
        {
            driver = ScriptableObject.CreateInstance<AnimationModeDriver>();
            driver.hideFlags = HideFlags.HideAndDontSave;
            driver.name = "NPCIdlePosePreview";
        }

        // Where the NPCs stand is theirs, whatever the preview did
        var roots = Snapshot(performers);
        if (!AnimationMode.InAnimationMode(driver)) AnimationMode.StartAnimationMode(driver);

        AnimationMode.BeginSampling();
        try
        {
            foreach (var p in performers)
            {
                var animator = p.GetComponent<Animator>();
                if (animator == null || !animator.isHuman || animator.runtimeAnimatorController == null) continue;
                var clip = FindClip(animator.runtimeAnimatorController, p.idleState);
                if (clip != null) AnimationMode.SampleAnimationClip(p.gameObject, clip, 0f);
            }
        }
        finally
        {
            AnimationMode.EndSampling();
        }
        Restore(roots);
        RefreshCount++;
        SceneView.RepaintAll();
    }

    /// <summary>Leaves the preview, keeping any move the user made to an NPC while it was on.</summary>
    public static void Stop()
    {
        if (driver == null || !AnimationMode.InAnimationMode(driver)) return;
        var performers = new List<NPCPerformer>();
        foreach (var p in Object.FindObjectsByType<NPCPerformer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (p != null && !EditorUtility.IsPersistent(p)) performers.Add(p);
        var roots = Snapshot(performers);
        AnimationMode.StopAnimationMode(driver);
        Restore(roots);
        SceneView.RepaintAll();
    }

    private static AnimationClip FindClip(RuntimeAnimatorController controller, string name)
    {
        foreach (var c in controller.animationClips)
            if (c != null && c.name == name) return c;
        return null;
    }

    private struct Pose { public Transform t; public Vector3 p; public Quaternion r; public Vector3 s; }

    private static List<Pose> Snapshot(List<NPCPerformer> performers)
    {
        var list = new List<Pose>(performers.Count);
        foreach (var p in performers)
        {
            if (p == null) continue;
            var t = p.transform;
            list.Add(new Pose { t = t, p = t.localPosition, r = t.localRotation, s = t.localScale });
        }
        return list;
    }

    private static void Restore(List<Pose> poses)
    {
        foreach (var x in poses)
        {
            if (x.t == null) continue;
            if (x.t.localPosition != x.p) x.t.localPosition = x.p;
            if (x.t.localRotation != x.r) x.t.localRotation = x.r;
            if (x.t.localScale != x.s) x.t.localScale = x.s;
        }
    }

    /// <summary>A build reads the scenes as saved; make sure no preview is running while it does.</summary>
    private class StopBeforeBuild : IPreprocessBuildWithReport
    {
        public int callbackOrder => -1000;
        public void OnPreprocessBuild(BuildReport report) => Stop();
    }
}
