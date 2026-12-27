using System;
using System.IO;
using UnityEditor;
using UnityEngine;

public static class ArtifactPivotAuditor
{
    [MenuItem("Tools/LAMPARA/Audit All Artifact Pivots")]
    public static void Audit()
    {
        string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Resources/Artifacts" });
        Debug.Log($"=== AUDITING {guids.Length} ARTIFACT PREFABS ===");
        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null) continue;

            var renderers = prefab.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) continue;

            var hotspots = prefab.GetComponentsInChildren<ArtifactHotspot>(true);
            
            // Calculate visual bounds in prefab local space
            Bounds combinedBounds = new Bounds();
            bool hasBounds = false;

            foreach (var mf in prefab.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                Bounds mb = mf.sharedMesh.bounds;
                Vector3 c = mb.center;
                Vector3 e = mb.extents;

                for (int i = 0; i < 8; i++)
                {
                    Vector3 corner = c + new Vector3(
                        (i & 1) == 0 ? -e.x : e.x,
                        (i & 2) == 0 ? -e.y : e.y,
                        (i & 4) == 0 ? -e.z : e.z);

                    Vector3 local = prefab.transform.InverseTransformPoint(mf.transform.TransformPoint(corner));
                    if (!hasBounds) { combinedBounds = new Bounds(local, Vector3.zero); hasBounds = true; }
                    else { combinedBounds.Encapsulate(local); }
                }
            }

            if (!hasBounds)
            {
                foreach (var r in renderers)
                {
                    Vector3 local = prefab.transform.InverseTransformPoint(r.bounds.center);
                    if (!hasBounds) { combinedBounds = new Bounds(local, r.bounds.size); hasBounds = true; }
                    else { combinedBounds.Encapsulate(new Bounds(local, r.bounds.size)); }
                }
            }

            Vector3 center = combinedBounds.center;
            Vector3 size = combinedBounds.size;
            float maxDim = Mathf.Max(size.x, size.y, size.z);
            float distFromZero = center.magnitude;

            Debug.Log($"[ArtifactAudit] '{prefab.name}' (Hotspots: {hotspots.Length}) | Center: {center.ToString("F3")} | Size: {size.ToString("F3")} | PivotOffset: {distFromZero:F3}m (CenterY: {center.y:F3})");
        }
    }
}
