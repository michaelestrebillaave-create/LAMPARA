using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// High-performance procedural Low-Poly Animated Water Body for Unity.
/// Creates a faceted, flat-shaded water surface with dynamic vertex wave motion.
/// Designed for mobile AR performance (single draw call, zero garbage collection per frame).
/// </summary>
[ExecuteAlways]
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class LowPolyWaterBody : MonoBehaviour
{
    [Header("Water Dimensions & Geometry")]
    [Tooltip("Total width (X axis) of the water plane in meters.")]
    [Range(5f, 500f)]
    public float width = 120f;

    [Tooltip("Total length (Z axis) of the water plane in meters.")]
    [Range(5f, 500f)]
    public float length = 120f;

    [Tooltip("Number of grid divisions along X (controls low-poly polygon size).")]
    [Range(4, 80)]
    public int segmentsX = 32;

    [Tooltip("Number of grid divisions along Z (controls low-poly polygon size).")]
    [Range(4, 80)]
    public int segmentsZ = 32;

    [Header("Wave Animation Parameters")]
    [Tooltip("Maximum height (peak-to-trough amplitude) of the waves in meters.")]
    [Range(0.01f, 3f)]
    public float waveHeight = 0.35f;

    [Tooltip("Speed of the wave animation.")]
    [Range(0f, 10f)]
    public float waveSpeed = 1.2f;

    [Tooltip("Frequency / density of the ripples across the surface.")]
    [Range(0.01f, 1f)]
    public float waveFrequency = 0.15f;

    [Tooltip("Direction of the water current (X, Y mapped to horizontal world space).")]
    public Vector2 flowDirection = new Vector2(1f, 0.5f);

    [Tooltip("Secondary micro-ripple intensity for organic water turbulence.")]
    [Range(0f, 1f)]
    public float turbulence = 0.3f;

    [Header("Stylized Colors & Material")]
    public Color deepWaterColor = new Color(0.06f, 0.22f, 0.38f, 0.95f); // Deep Pasig river navy
    public Color shallowWaterColor = new Color(0.18f, 0.65f, 0.62f, 0.95f); // Tropical teal crest

    [Range(0f, 1f)]
    public float smoothness = 0.85f;

    [Range(0f, 1f)]
    public float metallic = 0.1f;

    [Header("Performance (Fix_CW, phone heat)")]
    [Tooltip("Wave rewrites per second in play mode at the High graphics level (Medium x0.75, Low x0.5); none while off screen. It was every frame.")]
    [Range(5f, 60f)]
    public float updatesPerSecond = 20f;

    private float nextUpdate;

    // Internal geometry caches
    private MeshFilter meshFilter;
    private MeshRenderer meshRenderer;
    private Mesh mesh;
    private Vector3[] baseVertices;
    private Vector3[] animatedVertices;
    private int[] triangles;
    private Vector2[] uvs;
    private Color[] vertexColors;

    private int prevSegmentsX;
    private int prevSegmentsZ;
    private float prevWidth;
    private float prevLength;

    private void Awake()
    {
        InitializeComponents();
        GenerateGridMesh();
        EnsureMaterial();
    }

    private void OnEnable()
    {
        InitializeComponents();
        GenerateGridMesh();
        EnsureMaterial();
    }

    private void InitializeComponents()
    {
        if (meshFilter == null) meshFilter = GetComponent<MeshFilter>();
        if (meshRenderer == null) meshRenderer = GetComponent<MeshRenderer>();
    }

    /// <summary>
    /// Generates a flat-shaded triangulated mesh (each triangle has unique vertices for crisp low-poly facet normals).
    /// </summary>
    public void GenerateGridMesh()
    {
        if (meshFilter == null) InitializeComponents();

        segmentsX = Mathf.Clamp(segmentsX, 2, 80);
        segmentsZ = Mathf.Clamp(segmentsZ, 2, 80);

        int quadCount = segmentsX * segmentsZ;
        int triCount = quadCount * 2;
        int vertCount = triCount * 3;

        baseVertices = new Vector3[vertCount];
        animatedVertices = new Vector3[vertCount];
        triangles = new int[vertCount];
        uvs = new Vector2[vertCount];
        vertexColors = new Color[vertCount];

        float stepX = width / segmentsX;
        float stepZ = length / segmentsZ;
        float startX = -width * 0.5f;
        float startZ = -length * 0.5f;

        int vertIndex = 0;

        for (int z = 0; z < segmentsZ; z++)
        {
            for (int x = 0; x < segmentsX; x++)
            {
                Vector3 p0 = new Vector3(startX + x * stepX, 0f, startZ + z * stepZ);
                Vector3 p1 = new Vector3(startX + (x + 1) * stepX, 0f, startZ + z * stepZ);
                Vector3 p2 = new Vector3(startX + x * stepX, 0f, startZ + (z + 1) * stepZ);
                Vector3 p3 = new Vector3(startX + (x + 1) * stepX, 0f, startZ + (z + 1) * stepZ);

                AddTriangle(vertIndex, p0, p2, p1);
                vertIndex += 3;

                AddTriangle(vertIndex, p2, p3, p1);
                vertIndex += 3;
            }
        }

        if (mesh == null)
        {
            mesh = new Mesh();
            mesh.name = "LowPolyWater_Mesh";
        }
        else
        {
            mesh.Clear();
        }

        mesh.vertices = baseVertices;
        mesh.triangles = triangles;
        mesh.uv = uvs;
        mesh.colors = vertexColors;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();

        meshFilter.sharedMesh = mesh;

        prevSegmentsX = segmentsX;
        prevSegmentsZ = segmentsZ;
        prevWidth = width;
        prevLength = length;
    }

    private void AddTriangle(int startIndex, Vector3 v0, Vector3 v1, Vector3 v2)
    {
        baseVertices[startIndex] = v0;
        baseVertices[startIndex + 1] = v1;
        baseVertices[startIndex + 2] = v2;

        animatedVertices[startIndex] = v0;
        animatedVertices[startIndex + 1] = v1;
        animatedVertices[startIndex + 2] = v2;

        triangles[startIndex] = startIndex;
        triangles[startIndex + 1] = startIndex + 1;
        triangles[startIndex + 2] = startIndex + 2;

        uvs[startIndex] = new Vector2(v0.x / width + 0.5f, v0.z / length + 0.5f);
        uvs[startIndex + 1] = new Vector2(v1.x / width + 0.5f, v1.z / length + 0.5f);
        uvs[startIndex + 2] = new Vector2(v2.x / width + 0.5f, v2.z / length + 0.5f);

        vertexColors[startIndex] = deepWaterColor;
        vertexColors[startIndex + 1] = deepWaterColor;
        vertexColors[startIndex + 2] = deepWaterColor;
    }

    private void Update()
    {
        if (segmentsX != prevSegmentsX || segmentsZ != prevSegmentsZ ||
            !Mathf.Approximately(width, prevWidth) || !Mathf.Approximately(length, prevLength) ||
            baseVertices == null || baseVertices.Length == 0)
        {
            GenerateGridMesh();
            EnsureMaterial();
            return;
        }

        // Fix_CW (phone heat): in play mode the waves are rewritten a set number of times a second (20 at High,
        // fewer on lower graphics levels) and not at all while this water is off screen (MQ1 has four of them, and
        // each one rebuilt its 7,776 vertices and normals every frame). The editor preview still runs every frame.
        if (Application.isPlaying)
        {
            if (meshRenderer != null && !meshRenderer.isVisible) return;
            if (Time.time < nextUpdate) return;
            nextUpdate = Time.time + 1f / Mathf.Max(1f, updatesPerSecond * Lampara.Settings.GraphicsQuality.UpdateRateScale);
        }

        AnimateWaterWaves();
    }

    private void AnimateWaterWaves()
    {
        if (baseVertices == null || animatedVertices == null || mesh == null) return;

        float time = (Application.isPlaying ? Time.time : (float)Time.realtimeSinceStartup) * waveSpeed;
        Vector2 flowNorm = flowDirection.normalized;
        float halfWaveHeight = waveHeight * 0.5f;

        for (int i = 0; i < baseVertices.Length; i++)
        {
            Vector3 b = baseVertices[i];

            float directionalCoord = (b.x * flowNorm.x + b.z * flowNorm.y) * waveFrequency;
            float wave1 = Mathf.Sin(directionalCoord + time);

            float crossCoord = (b.x * -flowNorm.y + b.z * flowNorm.x) * (waveFrequency * 1.5f);
            float wave2 = Mathf.Cos(crossCoord + time * 0.8f);

            float noise = Mathf.PerlinNoise(b.x * 0.1f + time * 0.2f, b.z * 0.1f + time * 0.2f) * 2f - 1f;

            float heightOffset = (wave1 * 0.6f + wave2 * 0.4f + noise * turbulence) * halfWaveHeight;

            animatedVertices[i] = new Vector3(b.x, b.y + heightOffset, b.z);

            float crestFactor = Mathf.Clamp01((heightOffset / (halfWaveHeight + 0.001f) + 1f) * 0.5f);
            vertexColors[i] = Color.Lerp(deepWaterColor, shallowWaterColor, crestFactor);
        }

        mesh.vertices = animatedVertices;
        mesh.colors = vertexColors;
        mesh.RecalculateNormals();
    }

    public void EnsureMaterial()
    {
        if (meshRenderer == null) meshRenderer = GetComponent<MeshRenderer>();

        if (meshRenderer.sharedMaterial == null)
        {
            Shader s = Shader.Find("Universal Render Pipeline/Lit") ??
                       Shader.Find("Standard") ??
                       Shader.Find("Mobile/Diffuse");

            Material mat = new Material(s);
            mat.name = "Mat_LowPoly_PasigRiverWater";
            mat.color = deepWaterColor;

            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", smoothness);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);

            meshRenderer.sharedMaterial = mat;
        }
        else
        {
            Material mat = meshRenderer.sharedMaterial;
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", smoothness);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
        }
    }

    private void OnValidate()
    {
        EnsureMaterial();
    }
}
