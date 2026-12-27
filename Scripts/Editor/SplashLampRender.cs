using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// LAMPARA > Splash > Render Lamp Sprites: renders the 3D Pomegranate Lampara (Resources/Artifacts/PomegranateLamp)
/// in a preview scene (no scene is touched) and writes the two images the splash intro uses:
///   Resources/UI/Splash/Splash_Lamp_Glow.png  the ruby glass lit from inside, the gold cage dark in front of it
///                                            (the splash also draws this image in black as the silhouette)
///   Resources/UI/Splash/Splash_Lamp_Rim.png   a thin warm edge of the lamp's outline (the backlight)
/// 768 x 1024 (multiples of 4, so Android compresses them). The glass is found by its red colour; the heart of the
/// glass (where the ember sits) is logged as a fraction of the image and must match SplashIntroController.lampHeart01.
/// </summary>
public static class SplashLampRender
{
    private const string PrefabPath = "Assets/Resources/Artifacts/PomegranateLamp/PomegranateLamp_Artifact.prefab";
    private const string OutDir = "Assets/Resources/UI/Splash";
    private const int W = 768, H = 1024, SS = 2;   // rendered at 2x, then halved (smooth edges)

    [MenuItem("LAMPARA/Splash/Render Lamp Sprites")]
    public static void Menu() => Debug.Log("[SplashLampRender] " + Render());

    public static string Render()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (prefab == null) return "lamp prefab not found: " + PrefabPath;
        Color[] px = RenderModel(prefab);
        if (px == null) return "render failed";

        // ── the glass: red, fairly saturated pixels; its centroid is the heart ──
        var alpha = new float[W * H];
        var glass = new float[W * H];
        double sx = 0, sy = 0, sw = 0; int minY = H, maxY = 0, minX = W, maxX = 0;
        for (int i = 0; i < px.Length; i++)
        {
            var c = px[i];
            alpha[i] = c.a;
            float gr = c.r > 0.01f ? Mathf.Max(c.g, c.b) / c.r : 1f;
            float m = c.a > 0.5f && c.r > 0.12f ? Mathf.Clamp01((0.52f - gr) / 0.16f) : 0f;
            glass[i] = m;
            if (m > 0.5f)
            {
                int x = i % W, y = i / W;
                sx += x * m; sy += y * m; sw += m;
                minX = Mathf.Min(minX, x); maxX = Mathf.Max(maxX, x); minY = Mathf.Min(minY, y); maxY = Mathf.Max(maxY, y);
            }
        }
        if (sw < 100) return "no glass found (red mask empty)";
        Vector2 heart = new Vector2((float)(sx / sw), (float)(sy / sw));
        float radius = 0.5f * Mathf.Max(maxX - minX, maxY - minY);

        // ── glow image ──
        var glow = new Color[W * H];
        for (int i = 0; i < px.Length; i++)
        {
            var c = px[i];
            if (c.a <= 0.001f) { glow[i] = new Color(0, 0, 0, 0); continue; }
            int x = i % W, y = i / W;
            float d = Mathf.Clamp01(Vector2.Distance(new Vector2(x, y), heart) / radius);
            float lum = Mathf.Clamp01((0.3f * c.r + 0.59f * c.g + 0.11f * c.b) * 2.2f);
            // glass lit from inside: hot core, orange, deep ruby at the rim; the texture still shows through
            Color core = new Color(1f, 0.80f, 0.46f), mid = new Color(0.98f, 0.36f, 0.12f), edge = new Color(0.46f, 0.05f, 0.04f);
            Color g = d < 0.45f ? Color.Lerp(core, mid, d / 0.45f) : Color.Lerp(mid, edge, (d - 0.45f) / 0.55f);
            g *= 0.72f + 0.45f * lum;
            // the gold cage: dark against the light, a warm spill where the glass is near
            Color metal = new Color(c.r * 0.42f, c.g * 0.36f, c.b * 0.27f);
            float spill = Mathf.Clamp01(1f - d) * 0.22f;
            metal += new Color(0.95f, 0.45f, 0.14f) * spill * (0.4f + lum);
            Color o = Color.Lerp(metal, g, glass[i]);
            o.a = c.a;
            glow[i] = o;
        }

        // ── rim image: light from above and behind catching the upper edges; faint at the sides, none below ──
        var solid = FillHoles(alpha);
        var eroded = Erode(solid, 3);
        var soft = Blur(Blur(solid, 3), 3);
        var rim = new Color[W * H];
        for (int i = 0; i < rim.Length; i++)
        {
            int x = i % W, y = i / W;   // texture rows start at the bottom
            float edge = Mathf.Clamp01(solid[i] - eroded[i]);
            if (edge <= 0f) { rim[i] = new Color(1f, 0.84f, 0.56f, 0f); continue; }
            float gx = soft[y * W + Mathf.Min(x + 1, W - 1)] - soft[y * W + Mathf.Max(x - 1, 0)];
            float gy = soft[Mathf.Min(y + 1, H - 1) * W + x] - soft[Mathf.Max(y - 1, 0) * W + x];
            float len = Mathf.Sqrt(gx * gx + gy * gy);
            float up = len > 1e-5f ? -gy / len : 0f;          // outward normal's upward part (alpha falls off outward)
            float light = Mathf.Clamp01(1.15f * up - 0.1f);   // upper edges only: nothing on the sides' lower half or the feet
            rim[i] = new Color(1f, 0.84f, 0.56f, Mathf.Clamp01(edge * light));
        }
        var rimA = new float[W * H];
        for (int i = 0; i < rim.Length; i++) rimA[i] = rim[i].a;
        rimA = Blur(rimA, 1);
        for (int i = 0; i < rim.Length; i++) rim[i].a = rimA[i];
        for (int i = 0; i < glow.Length; i++) if (solid[i] > glow[i].a) { var c = glow[i]; if (c.a < 0.01f) c = new Color(0.05f, 0.03f, 0.02f, 0f); c.a = solid[i]; glow[i] = c; }

        Directory.CreateDirectory(OutDir);
        string glowPath = OutDir + "/Splash_Lamp_Glow.png", rimPath = OutDir + "/Splash_Lamp_Rim.png";
        Save(glow, glowPath);
        Save(rim, rimPath);
        AssetDatabase.Refresh();
        Import(glowPath); Import(rimPath);
        // uv of the heart (0,0 = bottom-left, like a sprite pivot)
        Vector2 heart01 = new Vector2(heart.x / W, heart.y / H);
        return $"written {glowPath} and {rimPath}; glass heart at ({heart01.x:0.000}, {heart01.y:0.000}) of the image, glass radius {radius / H:0.000} of its height";
    }

    private static Color[] RenderModel(GameObject prefab)
    {
        var scene = EditorSceneManager.NewPreviewScene();
        try
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.Euler(0f, 0f, 0f));
            foreach (var mb in go.GetComponentsInChildren<MonoBehaviour>(true)) mb.enabled = false;
            var rs = go.GetComponentsInChildren<Renderer>(true);
            if (rs.Length == 0) return null;
            Bounds b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);

            var camGo = new GameObject("SplashLampCam");
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(camGo, scene);
            var cam = camGo.AddComponent<Camera>();
            cam.scene = scene;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            cam.orthographic = true;
            cam.aspect = (float)W / H;
            cam.orthographicSize = Mathf.Max(b.size.y * 0.5f, b.size.x * 0.5f / cam.aspect) * 1.05f;
            cam.transform.position = b.center + Quaternion.Euler(6f, 0f, 0f) * new Vector3(0f, 0f, -b.size.magnitude * 3f);
            cam.transform.LookAt(b.center);
            cam.nearClipPlane = 0.01f; cam.farClipPlane = b.size.magnitude * 8f;

            AddLight(scene, "Key", new Vector3(28f, -30f, 0f), new Color(1f, 0.86f, 0.66f), 1.35f);
            AddLight(scene, "Fill", new Vector3(12f, 50f, 0f), new Color(1f, 0.8f, 0.6f), 0.45f);
            AddLight(scene, "Top", new Vector3(80f, 0f, 0f), new Color(1f, 0.9f, 0.75f), 0.35f);

            var rt = new RenderTexture(W * SS, H * SS, 24, RenderTextureFormat.ARGB32) { antiAliasing = 8 };
            cam.targetTexture = rt;
            cam.Render();
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var big = new Texture2D(W * SS, H * SS, TextureFormat.RGBA32, false);
            big.ReadPixels(new Rect(0, 0, W * SS, H * SS), 0, 0);
            big.Apply();
            RenderTexture.active = prev;
            cam.targetTexture = null;
            Object.DestroyImmediate(rt);

            // halve (box filter, alpha-weighted colour)
            var src = big.GetPixels();
            Object.DestroyImmediate(big);
            var outPx = new Color[W * H];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    Color acc = Color.clear; float aw = 0f, a = 0f;
                    for (int dy = 0; dy < SS; dy++)
                        for (int dx = 0; dx < SS; dx++)
                        {
                            var c = src[(y * SS + dy) * W * SS + x * SS + dx];
                            acc += c * c.a; aw += c.a; a += c.a;
                        }
                    Color o = aw > 0f ? acc / aw : Color.clear;
                    o.a = a / (SS * SS);
                    outPx[y * W + x] = o;
                }
            return outPx;
        }
        finally { EditorSceneManager.ClosePreviewScene(scene); }
    }

    private static void AddLight(UnityEngine.SceneManagement.Scene scene, string name, Vector3 euler, Color color, float intensity)
    {
        var l = new GameObject(name);
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(l, scene);
        var light = l.AddComponent<Light>();
        light.type = LightType.Directional;
        light.color = color;
        light.intensity = intensity;
        l.transform.rotation = Quaternion.Euler(euler);
    }

    /// <summary>The outline with any enclosed gaps (small holes in the model) filled.</summary>
    private static float[] FillHoles(float[] a)
    {
        var outside = new bool[a.Length];
        var stack = new System.Collections.Generic.Stack<int>();
        for (int x = 0; x < W; x++) { stack.Push(x); stack.Push((H - 1) * W + x); }
        for (int y = 0; y < H; y++) { stack.Push(y * W); stack.Push(y * W + W - 1); }
        while (stack.Count > 0)
        {
            int i = stack.Pop();
            if (outside[i] || a[i] > 0.5f) continue;
            outside[i] = true;
            int x = i % W, y = i / W;
            if (x > 0) stack.Push(i - 1); if (x < W - 1) stack.Push(i + 1);
            if (y > 0) stack.Push(i - W); if (y < H - 1) stack.Push(i + W);
        }
        var o = new float[a.Length];
        for (int i = 0; i < a.Length; i++) o[i] = outside[i] || a[i] > 0.5f ? a[i] : 1f;   // only enclosed gaps are filled
        return o;
    }

    private static float[] Erode(float[] a, int r)
    {
        var tmp = new float[a.Length]; var o = new float[a.Length];
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                float m = 1f;
                for (int k = -r; k <= r; k++) { int xx = Mathf.Clamp(x + k, 0, W - 1); m = Mathf.Min(m, a[y * W + xx]); }
                tmp[y * W + x] = m;
            }
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                float m = 1f;
                for (int k = -r; k <= r; k++) { int yy = Mathf.Clamp(y + k, 0, H - 1); m = Mathf.Min(m, tmp[yy * W + x]); }
                o[y * W + x] = m;
            }
        return o;
    }

    private static float[] Blur(float[] a, int r)
    {
        var tmp = new float[a.Length]; var o = new float[a.Length]; float n = 2 * r + 1;
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                float s = 0f;
                for (int k = -r; k <= r; k++) s += a[y * W + Mathf.Clamp(x + k, 0, W - 1)];
                tmp[y * W + x] = s / n;
            }
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                float s = 0f;
                for (int k = -r; k <= r; k++) s += tmp[Mathf.Clamp(y + k, 0, H - 1) * W + x];
                o[y * W + x] = s / n;
            }
        return o;
    }

    private static void Save(Color[] px, string path)
    {
        var tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
        tex.SetPixels(px);
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
    }

    private static void Import(string path)
    {
        var imp = AssetImporter.GetAtPath(path) as TextureImporter;
        if (imp == null) return;
        imp.textureType = TextureImporterType.Sprite;
        imp.spriteImportMode = SpriteImportMode.Single;
        imp.alphaIsTransparency = true;
        imp.mipmapEnabled = false;
        imp.maxTextureSize = 1024;
        imp.textureCompression = TextureImporterCompression.CompressedHQ;
        imp.SaveAndReimport();
    }
}
