using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The dotted gold route of the "Manila Route" Quest Map (Fix_DL): small beads along a smooth curve through the quest pins in
/// story order (I to VII). The part already travelled (up to the current quest) is bright; the road ahead is dim.
/// The curve follows the pins' places in the scene, so moving a pin in the editor moves the route with it. The beads are built
/// at runtime under this object (put it under the Grid, before the nodes, so the pins sit on top).
/// </summary>
public class QuestMapRoute : MonoBehaviour
{
    [Tooltip("The pins in story order (I to VII): the route passes through their centres.")]
    public RectTransform[] stops;
    [Tooltip("One bead of the route.")]
    public Sprite bead;
    [Tooltip("Distance between beads (canvas units).")]
    public float spacing = 26f;
    [Tooltip("Bead size (canvas units).")]
    public float beadSize = 14f;
    [Tooltip("The route keeps clear of each pin by this much.")]
    public float clearOfPin = 92f;
    public Color travelled = new Color(0.91f, 0.78f, 0.40f, 1f);
    public Color ahead = new Color(0.79f, 0.66f, 0.42f, 0.32f);

    private readonly List<Image> beads = new List<Image>();
    private readonly List<int> beadSegment = new List<int>();
    private int current = 1;
    private bool built;

    void OnEnable()
    {
        EnsureBuilt();
        Apply(current);
    }

    /// <summary>
    /// Builds the beads once. QuestMapManager calls this when the Lobby loads, while the map is still closed, so the pins are
    /// measured at rest (the opening animation moves them for a moment).
    /// </summary>
    public void EnsureBuilt()
    {
        if (!built) Build();
    }

    /// <summary>Colours the route for the player's current Main Quest (8 = story finished: all travelled).</summary>
    public void Apply(int currentMainQuest)
    {
        current = currentMainQuest;
        if (!built) return;
        for (int i = 0; i < beads.Count; i++)
            beads[i].color = beadSegment[i] + 1 < current ? travelled : ahead;   // segment k joins quest k+1 to k+2
    }

    // ───────────────────────────────────────────────────────── opening animation (Fix_EM)

    /// <summary>Seconds the beads take to appear, quest I to quest VII.</summary>
    public const float RevealLength = 0.75f;
    /// <summary>Seconds the glint takes to run along the travelled part of the road.</summary>
    public const float GlintLength = 0.8f;

    /// <summary>Number of beads on the part already travelled (up to the current quest).</summary>
    public int TravelledCount
    {
        get { int n = 0; for (int i = 0; i < beads.Count; i++) if (beadSegment[i] + 1 < current) n++; return n; }
    }

    /// <summary>
    /// The beads draw themselves from quest I towards quest VII (<paramref name="reveal"/> seconds in, each bead pops in with a small overshoot),
    /// then a bright glint runs along the travelled part to the current quest (<paramref name="glint"/> seconds in). 999 or more = at rest.
    /// </summary>
    public void SetOpening(float reveal, float glint)
    {
        if (!built || beads.Count == 0) return;
        bool rest = reveal >= 999f;
        int trCount = TravelledCount;
        float head = glint < 0f ? -99f : glint / GlintLength * (trCount + 8f) - 4f;   // the glint's position in beads
        for (int i = 0; i < beads.Count; i++)
        {
            var img = beads[i];
            Color baseColor = beadSegment[i] + 1 < current ? travelled : ahead;
            if (rest) { img.color = baseColor; img.rectTransform.localScale = Vector3.one; continue; }
            float n = Mathf.Clamp01((reveal - i / (float)beads.Count * RevealLength) / 0.2f);
            float pop = n <= 0f ? 0f : 1f + 1.7f * Mathf.Pow(n - 1f, 3f) + 0.7f * Mathf.Pow(n - 1f, 2f);   // ease-out-back
            float boost = 0f;
            if (i < trCount) { float d = (i - head) / 3.2f; boost = Mathf.Exp(-d * d); }
            var c = Color.Lerp(baseColor, new Color(1f, 0.96f, 0.78f, 1f), boost * 0.9f);
            c.a = Mathf.Clamp01(Mathf.Max(baseColor.a, boost) * Mathf.Clamp01(n * 1.6f));
            img.color = c;
            img.rectTransform.localScale = Vector3.one * (pop * (1f + 0.55f * boost));
        }
    }

    /// <summary>Rebuilds the beads (after pins were moved).</summary>
    public void Rebuild()
    {
        foreach (var b in beads) if (b != null) Destroy(b.gameObject);
        beads.Clear();
        beadSegment.Clear();
        built = false;
        Build();
        Apply(current);
    }

    private void Build()
    {
        built = true;
        if (stops == null || stops.Length < 2 || bead == null) return;
        var parent = (RectTransform)transform;
        var points = new List<Vector2>();
        foreach (var s in stops) points.Add(LocalCentre(parent, s));

        for (int k = 0; k + 1 < points.Count; k++)
        {
            Vector2 p0 = points[Mathf.Max(0, k - 1)], p1 = points[k], p2 = points[k + 1], p3 = points[Mathf.Min(points.Count - 1, k + 2)];
            // walk the curve finely, dropping a bead every `spacing`, but not inside either pin
            const int Steps = 200;
            Vector2 last = p1;
            float run = spacing * 0.5f;
            for (int i = 1; i <= Steps; i++)
            {
                Vector2 q = CatmullRom(p0, p1, p2, p3, i / (float)Steps);
                run += Vector2.Distance(last, q);
                last = q;
                if (run < spacing) continue;
                run = 0f;
                if (Vector2.Distance(q, p1) < clearOfPin || Vector2.Distance(q, p2) < clearOfPin) continue;
                var go = new GameObject("RouteBead", typeof(RectTransform), typeof(Image));
                go.layer = gameObject.layer;
                var rt = (RectTransform)go.transform;
                rt.SetParent(parent, false);
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(beadSize, beadSize);
                rt.anchoredPosition = q;
                var img = go.GetComponent<Image>();
                img.sprite = bead;
                img.preserveAspect = true;
                img.raycastTarget = false;
                beads.Add(img);
                beadSegment.Add(k);
            }
        }
    }

    private static Vector2 LocalCentre(RectTransform parent, RectTransform stop)
    {
        Vector3 world = stop.TransformPoint(stop.rect.center);
        Vector3 local = parent.InverseTransformPoint(world);
        return new Vector2(local.x, local.y) - parent.rect.center;
    }

    private static Vector2 CatmullRom(Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, float t)
    {
        float t2 = t * t, t3 = t2 * t;
        return 0.5f * (2f * p1 + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
    }
}
