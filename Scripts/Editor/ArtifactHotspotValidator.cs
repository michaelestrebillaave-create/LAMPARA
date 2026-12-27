using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Authoring-time checks for artifact clue hotspots.
///
/// The inspection UI gates codex recording behind examining every hotspot, so a
/// hotspot that can never be seen or tapped would block quest progress. There is a
/// runtime failsafe that drops unreachable hotspots and logs a warning, but the point
/// of this validator is to catch the problem on the desk instead of in the field.
///
/// Run from: Tools > LAMPARA > Validate Artifact Hotspots
/// </summary>
public static class ArtifactHotspotValidator
{
    private const string MenuPath = "Tools/LAMPARA/Validate Artifact Hotspots";

    // Defaults from ArtifactHotspot.cs — still present means the clue was never written.
    private const string PlaceholderTitle = "Important Clue";
    private const string PlaceholderDeduction = "An intriguing detail on this artifact.";

    /// <summary>
    /// A hotspot's forward should point outward from the model, because visibility is
    /// decided by how directly that normal faces the camera. Compared in extents-normalised
    /// space (see below), so this stays meaningful on flat artifacts as well as chunky ones.
    /// A negative alignment means the normal points into the model and is always an error;
    /// this band is the "technically outward but grazing" warning.
    /// </summary>
    private const float MinOutwardAlignment = 0.15f;

    [MenuItem(MenuPath)]
    public static void Validate()
    {
        string[] guids = AssetDatabase.FindAssets("t:Prefab");
        var report = new StringBuilder();

        int artifactCount = 0;
        int errorCount = 0;
        int warningCount = 0;

        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null) continue;

            var hotspots = prefab.GetComponentsInChildren<ArtifactHotspot>(true);
            if (hotspots == null || hotspots.Length == 0) continue;

            artifactCount++;
            var issues = new List<string>();
            bool hasError = false;

            // --- Bounds, used for the outward-direction checks -------------------
            Bounds localBounds;
            bool hasBounds = TryComputeLocalBounds(prefab, out localBounds);
            if (!hasBounds)
            {
                issues.Add("WARNING: no MeshFilters found, so hotspot direction could not be checked.");
                warningCount++;
            }

            // --- Per-hotspot checks ----------------------------------------------
            var seenIDs = new Dictionary<string, string>();

            foreach (var h in hotspots)
            {
                string label = h.gameObject.name;

                if (string.IsNullOrEmpty(h.clueID) || string.IsNullOrWhiteSpace(h.clueID))
                {
                    issues.Add($"ERROR: '{label}' has an empty clueID. Saved progress is keyed on it, so it cannot persist.");
                    hasError = true;
                }
                else if (seenIDs.ContainsKey(h.clueID))
                {
                    issues.Add($"ERROR: '{label}' reuses clueID '{h.clueID}' (also on '{seenIDs[h.clueID]}'). Examining one would mark both.");
                    hasError = true;
                }
                else
                {
                    seenIDs[h.clueID] = label;
                }

                if (h.isDiscovered)
                {
                    issues.Add($"WARNING: '{label}' ships with isDiscovered ticked, so it starts already examined.");
                    warningCount++;
                }

                if (h.clueTitle == PlaceholderTitle || string.IsNullOrWhiteSpace(h.clueTitle))
                {
                    issues.Add($"WARNING: '{label}' still has the placeholder clueTitle.");
                    warningCount++;
                }

                if (h.deductionText == PlaceholderDeduction || string.IsNullOrWhiteSpace(h.deductionText))
                {
                    issues.Add($"WARNING: '{label}' still has the placeholder deductionText.");
                    warningCount++;
                }

                if (!hasBounds) continue;

                Vector3 localPos = prefab.transform.InverseTransformPoint(h.transform.position);

                // Measure "outward" in units of the model's own extents rather than raw
                // distance. On a flat artifact like a scroll, a clue near the top edge is
                // far from centre in Y but only millimetres proud in Z — comparing raw
                // offsets would call its perfectly good +Z normal misaligned. Dividing by
                // the extents makes a small offset along a thin axis count as strongly as
                // a large offset along a broad one, which is what a surface normal means.
                Vector3 ext = localBounds.extents;
                Vector3 delta = localPos - localBounds.center;
                Vector3 outward = new Vector3(
                    ext.x > 1e-4f ? delta.x / ext.x : 0f,
                    ext.y > 1e-4f ? delta.y / ext.y : 0f,
                    ext.z > 1e-4f ? delta.z / ext.z : 0f);

                if (outward.sqrMagnitude < 1e-6f)
                {
                    issues.Add($"WARNING: '{label}' sits exactly at the model centre, so its outward direction is undefined.");
                    warningCount++;
                    continue;
                }

                Vector3 forward = prefab.transform.InverseTransformDirection(h.transform.forward);
                float alignment = Vector3.Dot(outward.normalized, forward.normalized);

                if (alignment < 0f)
                {
                    issues.Add($"ERROR: '{label}' faces into the model (alignment {alignment:F2}). It will never become visible — rotate it to face outward.");
                    hasError = true;
                }
                else if (alignment < MinOutwardAlignment)
                {
                    issues.Add($"WARNING: '{label}' normal is nearly edge-on to its outward direction (alignment {alignment:F2}); it may be hard to reveal.");
                    warningCount++;
                }
            }

            // --- Pivot offset ------------------------------------------------------
            if (hasBounds)
            {
                float pivotOffset = localBounds.center.magnitude;
                float modelSize = Mathf.Max(localBounds.size.x, localBounds.size.y, localBounds.size.z);
                if (modelSize > 0.001f && pivotOffset > modelSize * 0.5f)
                {
                    issues.Add($"WARNING: pivot sits {pivotOffset:F2} from the visual centre (model size {modelSize:F2}). Handled at runtime, but worth re-centring.");
                    warningCount++;
                }
            }

            if (hasError) errorCount++;

            if (issues.Count > 0)
            {
                report.AppendLine($"\n--- {prefab.name}  ({hotspots.Length} hotspot(s))");
                report.AppendLine($"    {path}");
                foreach (string issue in issues) report.AppendLine($"    {issue}");
            }
        }

        // --- Summary --------------------------------------------------------------
        string header = $"[ArtifactHotspotValidator] Scanned {artifactCount} artifact prefab(s): " +
                        $"{errorCount} with errors, {warningCount} warning(s).";

        if (report.Length == 0)
        {
            Debug.Log(header + "\nNo problems found.");
        }
        else if (errorCount > 0)
        {
            Debug.LogError(header + report);
        }
        else
        {
            Debug.LogWarning(header + report);
        }
    }

    /// <summary>
    /// Combined mesh bounds expressed in the prefab root's local space. Renderer.bounds is
    /// unreliable on an unopened prefab asset, so this transforms each mesh's own bounds
    /// corners instead.
    /// </summary>
    private static bool TryComputeLocalBounds(GameObject root, out Bounds bounds)
    {
        bounds = new Bounds();
        bool found = false;

        foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
        {
            if (mf.sharedMesh == null) continue;

            Bounds meshBounds = mf.sharedMesh.bounds;
            Vector3 c = meshBounds.center;
            Vector3 e = meshBounds.extents;

            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = c + new Vector3(
                    (i & 1) == 0 ? -e.x : e.x,
                    (i & 2) == 0 ? -e.y : e.y,
                    (i & 4) == 0 ? -e.z : e.z);

                Vector3 local = root.transform.InverseTransformPoint(mf.transform.TransformPoint(corner));

                if (!found)
                {
                    bounds = new Bounds(local, Vector3.zero);
                    found = true;
                }
                else
                {
                    bounds.Encapsulate(local);
                }
            }
        }

        return found;
    }
}
