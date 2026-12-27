using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Fix_CX (phone heat): merges the still scenery of the loaded quest scene into combined meshes when it loads
/// (runtime static batching, StaticBatchingUtility.Combine), so thousands of small pieces stop being thousands of draw
/// calls. Tutorial 7,573 -> 1,099 draw calls in the editor. Done at runtime, not in the build, so the APK does not grow
/// (build-time batching would add ~140 MB of merged meshes) and only the rooms kept for this load use memory.
///
/// Merged: every active MeshRenderer of a scenery root (no NPCs, player, UI, cameras or quest logic in it) whose mesh is
/// readable and whose object and parents carry nothing that could move it: only Transform, MeshFilter, Renderer,
/// Collider, Light, LODGroup, Terrain (MQ1's steamer sits under an old empty Terrain) and URP's light/camera data are allowed. So the rivers, the harbour animators, animated
/// props and the player are left alone. Merged objects can still be switched on and off, just never moved.
/// Quest scenes call <see cref="Combine"/> after RoomScope; the Tutorial is merged when it loads.
/// </summary>
public static class SceneryBatcher
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Hook()
    {
        SceneManager.sceneLoaded += (scene, mode) => { if (scene.name == "Tutorial") Debug.Log("[SceneryBatcher] " + Combine(scene)); };
        var active = SceneManager.GetActiveScene();
        if (active.name == "Tutorial") Debug.Log("[SceneryBatcher] " + Combine(active));
    }

    private static readonly HashSet<int> done = new HashSet<int>();

    public static string Combine(Scene scene)
    {
        if (!scene.IsValid() || !scene.isLoaded) return "no scene";
        if (!done.Add(scene.handle)) return "already merged";
        var watch = System.Diagnostics.Stopwatch.StartNew();
        int merged = 0, unreadable = 0, moving = 0;
        var list = new List<GameObject>();
        foreach (var root in scene.GetRootGameObjects())
        {
            if (!root.activeInHierarchy || !IsScenery(root)) continue;
            list.Clear();
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>(false))
            {
                if (!r.enabled || r.isPartOfStaticBatch) continue;
                var mf = r.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                if (!mf.sharedMesh.isReadable) { unreadable++; continue; }
                if (MayMove(r.transform)) { moving++; continue; }
                list.Add(r.gameObject);
            }
            if (list.Count < 2) continue;
            StaticBatchingUtility.Combine(list.ToArray(), root);
            merged += list.Count;
        }
        return $"{scene.name}: merged {merged} pieces in {watch.ElapsedMilliseconds} ms (left alone: {moving} that may move, {unreadable} unreadable meshes)";
    }

    /// <summary>A top-level object that is scenery: no NPCs, player, UI, active cameras or quest logic in it.</summary>
    private static bool IsScenery(GameObject root)
    {
        if (root.GetComponentInChildren<NPCPerformer>(true) != null) return false;
        if (root.GetComponentInChildren<CharacterController>(true) != null) return false;
        if (root.GetComponentInChildren<SubQuestSequenceManager>(true) != null) return false;
        if (root.GetComponentInChildren<MainQuestDialogueManager>(true) != null) return false;
        if (root.GetComponentInChildren<AudioListener>(true) != null) return false;
        foreach (var c in root.GetComponentsInChildren<Camera>(false)) if (c.enabled) return false;
        foreach (var c in root.GetComponentsInChildren<Canvas>(false)) if (c.enabled && c.renderMode != RenderMode.WorldSpace) return false;
        return true;
    }

    /// <summary>True when the object or a parent has anything beyond plain scenery components (a script, an animator...).</summary>
    private static bool MayMove(Transform t)
    {
        for (var p = t; p != null; p = p.parent)
            foreach (var c in p.GetComponents<Component>())
            {
                if (c == null || c is Transform || c is MeshFilter || c is Renderer || c is Collider || c is Light || c is LODGroup || c is Terrain) continue;
                if (c.GetType().Name.StartsWith("UniversalAdditional")) continue;
                return true;
            }
        return false;
    }
}
