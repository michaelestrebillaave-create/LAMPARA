// Builds [MAP_ENTRANCE_HarborDesk] - the entrance / title map.
// A harbourmaster's desk at night looking out over a pier, a steamer at anchor,
// a lighthouse and the town lights across the bay.
//
// Style rules (CLAUDE.md s.14): low poly, flat shaded, mobile first, procedural,
// parent named [MAP_...], own lighting, own cinematic camera.
// All lighting is BAKED INTO VERTEX COLOURS so this map adds zero real-time lights
// to the shared scene and cannot bleed onto neighbouring maps.
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using LamparaEH;

public static class EHBuild
{
    public const string MAP_NAME = "[MAP_ENTRANCE_HarborDesk]";
    public static Vector3 WorldOrigin = new Vector3(800f, 0f, 268f);

    const string DIR = "Assets/Game Prefabs/EntranceHarbor";
    const string MESHDIR = DIR + "/Meshes";
    const string MATDIR = DIR + "/Materials";
    const string TEXDIR = DIR + "/Textures";

    // ---- key heights (map local) ----
    const float CAM_Y = 3.00f;
    const float CAM_PITCH = 9.0f;
    const float CAM_FOV = 40f;
    const float WATER_Y = 0f;
    const float PIER_Y = 1.20f;
    const float DESK_Y = 2.77f;

    // ---- pier frame: origin, heading 23.7 deg to the right of the view axis ----
    const float PS = 0.40195f;   // sin 23.7
    const float PC = 0.91572f;   // cos 23.7
    static Vector3 PL(float u, float y, float v)
    {
        return new Vector3(0.35f + u * PS + v * PC, y, 7.24f + u * PC - v * PS);
    }

    // ---- palette (sRGB) ----
    static Color C(int hex)
    {
        return new Color(((hex >> 16) & 255) / 255f, ((hex >> 8) & 255) / 255f, (hex & 255) / 255f);
    }
    static readonly Color SKY_ZENITH = C(0x0A1220);
    static readonly Color SKY_HORIZON = C(0x25395C);
    static readonly Color CLOUD_DARK = C(0x141F35);
    static readonly Color CLOUD_MID = C(0x1C2B45);
    static readonly Color CLOUD_LIT = C(0x263857);
    static readonly Color WATER_DEEP = C(0x0F1D33);
    static readonly Color WATER_MID = C(0x16294A);
    static readonly Color WATER_CREST = C(0x21456E);
    static readonly Color HILL = C(0x14203A);
    static readonly Color TOWN = C(0x101B31);
    static readonly Color WARM_WIN = C(0xFFCB7A);
    static readonly Color WARM_GOLD = C(0xF2B463);
    static readonly Color LAMP_COL = C(0xFFB765);
    static readonly Color PIER_WOOD_A = C(0x4C3A27);
    static readonly Color PIER_WOOD_B = C(0x3F2F1F);
    static readonly Color PIER_WOOD_C = C(0x584429);
    static readonly Color PILING = C(0x2E2318);
    static readonly Color DECK_DARK = C(0x120D08);
    static readonly Color DESK_WOOD_A = C(0x3A2817);
    static readonly Color DESK_WOOD_B = C(0x2C1E10);
    static readonly Color WALL_WOOD = C(0x241A12);
    static readonly Color POST_WOOD = C(0x1A130C);
    static readonly Color PLAQUE_WOOD = C(0x6A4A28);
    static readonly Color ANCHOR_WOOD = C(0x9A7344);
    static readonly Color SPEC_WOOD = C(0xB08650);
    static readonly Color HULL = C(0x111A28);
    static readonly Color HULL_HI = C(0x1C2839);
    static readonly Color SHIPHOUSE = C(0xC6CED5);
    static readonly Color SHIPHOUSE_D = C(0x8F989F);
    static readonly Color FUNNEL = C(0x14161C);
    static readonly Color SMOKE_A = C(0x2A3849);
    static readonly Color SMOKE_B = C(0x1B2634);
    static readonly Color LIGHTHOUSE = C(0x93A3B5);
    static readonly Color LIGHTHOUSE_D = C(0x4E5A6B);
    static readonly Color ROPE = C(0x7A6642);
    static readonly Color TRAP_WOOD = C(0x6A3F22);
    static readonly Color CORRUGATE = C(0x3D4650);

    static Material MatVC, MatChart, MatLetter, MatGlow;
    static Transform Root;
    static List<Mesh> Meshes = new List<Mesh>();
    static System.Text.StringBuilder Log;
    // every additive glow in the map collects here and ships as one transparent draw
    static MB Glow;

    [MenuItem("LAMPARA/Build Entrance Harbor Map")]
    public static void BuildMenu() { Debug.Log(Build()); }

    public static string Build()
    {
        Log = new System.Text.StringBuilder();
        Meshes.Clear();
        EnsureFolders();
        PurgeOldMeshes();
        BuildMaterials();
        SetupLighting();

        // remove a previous build so the command is idempotent
        var old = GameObject.Find(MAP_NAME);
        while (old != null) { Object.DestroyImmediate(old); old = GameObject.Find(MAP_NAME); }

        GameObject rootGo = new GameObject(MAP_NAME);
        rootGo.transform.position = WorldOrigin;
        Root = rootGo.transform;
        Glow = new MB(31415);
        Glow.Emissive = true;
        Glow.Jitter = 0f;

        BuildSky();
        BuildWater();
        BuildHills();
        BuildTown();
        BuildLighthouse();
        BuildShip();
        BuildReflections();
        BuildPier();
        BuildPierProps();
        BuildForegroundStructure();
        BuildChart();
        BuildPlaque();
        BuildSpectacles();
        BuildLetter();
        BuildInkwellQuill();

        GameObject glowGo = Emit("Glow_Layer", Glow, MatGlow);
        if (glowGo != null) glowGo.AddComponent<EHGlowFlicker>();

        BuildCamera();
        AttachAnimators(rootGo);

        foreach (var m in Meshes) AssetDatabase.CreateAsset(m, MESHDIR + "/" + m.name + ".mesh");
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        int tris = 0, rends = 0;
        foreach (var mf in rootGo.GetComponentsInChildren<MeshFilter>(true))
            if (mf.sharedMesh != null) tris += mf.sharedMesh.triangles.Length / 3;
        rends = rootGo.GetComponentsInChildren<MeshRenderer>(true).Length;
        Log.AppendLine("BUILT " + MAP_NAME + " at " + WorldOrigin + "  renderers=" + rends + "  tris=" + tris);
        return Log.ToString();
    }

    // ------------------------------------------------------------------ infra
    static void EnsureFolders()
    {
        string[] parts = { "Assets/Game Prefabs/EntranceHarbor", MESHDIR, MATDIR, TEXDIR };
        if (!AssetDatabase.IsValidFolder("Assets/Game Prefabs")) AssetDatabase.CreateFolder("Assets", "Game Prefabs");
        if (!AssetDatabase.IsValidFolder(parts[0])) AssetDatabase.CreateFolder("Assets/Game Prefabs", "EntranceHarbor");
        if (!AssetDatabase.IsValidFolder(MESHDIR)) AssetDatabase.CreateFolder(parts[0], "Meshes");
        if (!AssetDatabase.IsValidFolder(MATDIR)) AssetDatabase.CreateFolder(parts[0], "Materials");
        if (!AssetDatabase.IsValidFolder(TEXDIR)) AssetDatabase.CreateFolder(parts[0], "Textures");
    }

    static void PurgeOldMeshes()
    {
        string[] guids = AssetDatabase.FindAssets("t:Mesh", new[] { MESHDIR });
        foreach (var g in guids) AssetDatabase.DeleteAsset(AssetDatabase.GUIDToAssetPath(g));
    }

    static Material MakeMat(string name, Texture2D tex)
    {
        Shader sh = Shader.Find("LAMPARA/EH_VertexColorUnlit");
        if (sh == null) sh = Shader.Find("Universal Render Pipeline/Unlit");
        string path = MATDIR + "/" + name + ".mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
        m.shader = sh;
        if (tex != null) m.SetTexture("_BaseMap", tex);
        m.SetColor("_BaseColor", Color.white);
        EditorUtility.SetDirty(m);
        return m;
    }

    static Texture2D SaveTex(Texture2D t, string file)
    {
        string path = TEXDIR + "/" + file + ".png";
        System.IO.File.WriteAllBytes(path, t.EncodeToPNG());
        Object.DestroyImmediate(t);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        TextureImporter ti = AssetImporter.GetAtPath(path) as TextureImporter;
        if (ti != null)
        {
            ti.textureType = TextureImporterType.Default;
            ti.sRGBTexture = true;
            ti.mipmapEnabled = true;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.filterMode = FilterMode.Bilinear;
            ti.anisoLevel = 4;
            ti.maxTextureSize = 1024;
            ti.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static void BuildMaterials()
    {
        Texture2D chart = SaveTex(EHTex.Chart(512, 576, 7), "EH_SeaChart");
        Texture2D letter = SaveTex(EHTex.Letter(512, 512, 19), "EH_Letter");
        MatVC = MakeMat("EH_VertexColor", null);
        MatChart = MakeMat("EH_SeaChart", chart);
        MatLetter = MakeMat("EH_Letter", letter);

        Shader add = Shader.Find("LAMPARA/EH_VertexColorAdditive");
        string gp = MATDIR + "/EH_Glow.mat";
        MatGlow = AssetDatabase.LoadAssetAtPath<Material>(gp);
        if (MatGlow == null) { MatGlow = new Material(add != null ? add : Shader.Find("Universal Render Pipeline/Unlit")); AssetDatabase.CreateAsset(MatGlow, gp); }
        if (add != null) MatGlow.shader = add;
        MatGlow.SetColor("_BaseColor", Color.white);
        MatGlow.SetFloat("_Intensity", 1f);
        MatGlow.renderQueue = 3000;
        EditorUtility.SetDirty(MatGlow);
    }

    static void SetupLighting()
    {
        EHLight.CamPos = new Vector3(0f, CAM_Y, 0f);
        EHLight.Lamps.Clear();
        // Desk oil lamp just out of frame, upper left. Short range on purpose: it should
        // pool on the chart / spectacles / letter and let the deck fall away to near black.
        EHLight.Lamps.Add(new EHLamp(new Vector3(-0.30f, 3.02f, 0.32f), LAMP_COL, 1.55f, 0.86f));
        EHLight.Lamps.Add(new EHLamp(new Vector3(0.16f, 2.97f, 0.44f), LAMP_COL, 0.62f, 0.64f));
        // pier shack lantern
        EHLight.Lamps.Add(new EHLamp(PL(22f, 2.55f, 1.55f), LAMP_COL, 1.55f, 6.0f));
        EHLight.Lamps.Add(new EHLamp(PL(26.5f, 2.30f, 4.10f), LAMP_COL, 0.85f, 4.2f));
        // Broad, very dim cool fill over the near pier. Without it the deck between the
        // desk edge and the shack goes to pure black and reads as a hole in the water.
        EHLight.Lamps.Add(new EHLamp(PL(9f, 7f, 3f), new Color(0.58f, 0.70f, 0.98f), 0.34f, 18f));
    }

    static GameObject Emit(string name, MB mb, Material mat) { return Emit(name, mb, mat, Root); }

    static GameObject Emit(string name, MB mb, Material mat, Transform parent)
    {
        if (mb.TriCount == 0) return null;
        Mesh mesh = mb.Build("EH_" + name);
        Meshes.Add(mesh);
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = Vector3.zero;
        var mf = go.AddComponent<MeshFilter>();
        mf.sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
        mr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        mr.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
        GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic);
        Log.AppendLine("  " + name + ": " + mb.TriCount + " tris");
        return go;
    }

    // Front-facing textured quad. Pass corners as seen from the front.
    static void TexQuad(MB mb, Vector3 bl, Vector3 br, Vector3 tr, Vector3 tl, Color col)
    {
        mb.TriUV(bl, tl, tr, col, new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1));
        mb.TriUV(bl, tr, br, col, new Vector2(0, 0), new Vector2(1, 1), new Vector2(1, 0));
    }

    static void FaceQuad(MB mb, Vector3 bl, Vector3 br, Vector3 tr, Vector3 tl, Color col)
    {
        mb.Tri(bl, tl, tr, col);
        mb.Tri(bl, tr, br, col);
    }

    // Quad whose outward side is decided by an interior reference point, so the
    // baked shading normal can never end up pointing into the solid.
    static void OutQuad(MB mb, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 interior, Color col)
    {
        Vector3 centroid = (a + b + c + d) * 0.25f;
        mb.QuadOut(a, b, c, d, centroid - interior, col);
    }

    static void OutTri(MB mb, Vector3 a, Vector3 b, Vector3 c, Vector3 interior, Color col)
    {
        Vector3 centroid = (a + b + c) * (1f / 3f);
        mb.TriOut(a, b, c, centroid - interior, col);
    }

    // ------------------------------------------------------------------- SKY
    static void BuildSky()
    {
        MB mb = new MB(101);
        mb.Emissive = true;
        mb.Jitter = 0.06f;
        float R = 230f;
        Vector3 ctr = new Vector3(0f, -6f, 60f);
        int segs = 28, rings = 9;
        Vector3[,] p = new Vector3[rings + 1, segs];
        for (int i = 0; i <= rings; i++)
        {
            float t = i / (float)rings;
            float elev = Mathf.Lerp(-8f, 90f, t) * Mathf.Deg2Rad;
            float y = Mathf.Sin(elev) * R, rr = Mathf.Cos(elev) * R;
            for (int j = 0; j < segs; j++)
            {
                float th = j / (float)segs * Mathf.PI * 2f;
                p[i, j] = ctr + new Vector3(Mathf.Cos(th) * rr, y, Mathf.Sin(th) * rr);
            }
        }
        for (int i = 0; i < rings; i++)
        {
            float t0 = i / (float)rings;
            Color c0 = Color.Lerp(SKY_HORIZON, SKY_ZENITH, Mathf.SmoothStep(0f, 1f, Mathf.Pow(t0, 0.65f)));
            for (int j = 0; j < segs; j++)
            {
                int j2 = (j + 1) % segs;
                mb.Quad(p[i, j], p[i, j2], p[i + 1, j2], p[i + 1, j], c0);
            }
        }

        // faceted cloud banks hugging the upper sky, heavier to the left and right
        System.Random r = new System.Random(4242);
        for (int k = 0; k < 22; k++)
        {
            float th = Mathf.Lerp(-1.35f, 1.35f, (float)r.NextDouble()) + Mathf.PI * 0.5f;
            float elev = Mathf.Lerp(9f, 46f, (float)r.NextDouble()) * Mathf.Deg2Rad;
            float rad = R * 0.90f;
            Vector3 c = ctr + new Vector3(Mathf.Cos(th) * Mathf.Cos(elev) * rad, Mathf.Sin(elev) * rad, Mathf.Sin(th) * Mathf.Cos(elev) * rad);
            Vector3 nrm = (ctr - c).normalized;
            Vector3 right = Vector3.Normalize(Vector3.Cross(Vector3.up, nrm));
            Vector3 up = Vector3.Cross(nrm, right);
            int puffs = 4 + r.Next(5);
            for (int q = 0; q < puffs; q++)
            {
                float ox = ((float)r.NextDouble() - 0.5f) * 58f;
                float oy = ((float)r.NextDouble() - 0.5f) * 16f;
                float sx = 16f + (float)r.NextDouble() * 30f;
                float sy = 5f + (float)r.NextDouble() * 11f;
                Vector3 cc = c + right * ox + up * oy + nrm * ((float)r.NextDouble() * 6f);
                Color col = r.NextDouble() < 0.35 ? CLOUD_LIT : (r.NextDouble() < 0.5 ? CLOUD_MID : CLOUD_DARK);
                // an angular 5 sided shard reads as a low poly cloud
                Vector3[] v = new Vector3[5];
                for (int s = 0; s < 5; s++)
                {
                    float a = s / 5f * Mathf.PI * 2f + (float)r.NextDouble() * 0.5f;
                    float kx = 0.65f + (float)r.NextDouble() * 0.55f;
                    v[s] = cc + right * (Mathf.Cos(a) * sx * kx) + up * (Mathf.Sin(a) * sy * kx);
                }
                for (int s = 1; s < 4; s++) mb.Tri(v[0], v[s], v[s + 1], col);
            }
        }

        // a scatter of faint stars
        for (int k = 0; k < 70; k++)
        {
            float th = (float)r.NextDouble() * Mathf.PI * 2f;
            float elev = Mathf.Lerp(16f, 80f, (float)r.NextDouble()) * Mathf.Deg2Rad;
            float rad = R * 0.94f;
            Vector3 c = ctr + new Vector3(Mathf.Cos(th) * Mathf.Cos(elev) * rad, Mathf.Sin(elev) * rad, Mathf.Sin(th) * Mathf.Cos(elev) * rad);
            Vector3 nrm = (ctr - c).normalized;
            Vector3 right = Vector3.Normalize(Vector3.Cross(Vector3.up, nrm));
            Vector3 up = Vector3.Cross(nrm, right);
            float s2 = 0.28f + (float)r.NextDouble() * 0.45f;
            Color col = Color.Lerp(C(0x6E86AA), C(0xC6D6EC), (float)r.NextDouble());
            mb.Tri(c + up * s2, c - right * s2 - up * s2 * 0.6f, c + right * s2 - up * s2 * 0.6f, col);
        }

        Emit("Sky_Dome", mb, MatVC);
    }

    // ----------------------------------------------------------------- WATER
    static void BuildWater()
    {
        MB mb = new MB(777);
        mb.Jitter = 0.085f;
        mb.LampScale = 0f;
        int nx = 52, nz = 56;
        float x0 = -200f, x1 = 200f, z0 = -18f, z1 = 275f;
        float[,] hgt = new float[nx + 1, nz + 1];
        Vector3[,] p = new Vector3[nx + 1, nz + 1];
        for (int i = 0; i <= nx; i++)
            for (int j = 0; j <= nz; j++)
            {
                float fx = i / (float)nx, fz = j / (float)nz;
                float x = Mathf.Lerp(x0, x1, fx), z = Mathf.Lerp(z0, z1, fz);
                float hh = (Mathf.PerlinNoise(x * 0.055f, z * 0.055f) - 0.5f) * 0.42f
                         + (Mathf.PerlinNoise(x * 0.17f + 31f, z * 0.17f + 11f) - 0.5f) * 0.16f;
                hgt[i, j] = hh;
                p[i, j] = new Vector3(x, WATER_Y + hh, z);
            }
        for (int i = 0; i < nx; i++)
            for (int j = 0; j < nz; j++)
            {
                float hAvg = (hgt[i, j] + hgt[i + 1, j] + hgt[i + 1, j + 1] + hgt[i, j + 1]) * 0.25f;
                float k = Mathf.InverseLerp(-0.22f, 0.22f, hAvg);
                Color col = Color.Lerp(WATER_DEEP, WATER_MID, k);
                if (k > 0.74f) col = Color.Lerp(col, WATER_CREST, (k - 0.74f) / 0.26f);
                // split the quad on alternating diagonals for a less regular facet pattern
                if (((i + j) & 1) == 0)
                {
                    mb.Tri(p[i, j], p[i, j + 1], p[i + 1, j + 1], col);
                    mb.Tri(p[i, j], p[i + 1, j + 1], p[i + 1, j], col);
                }
                else
                {
                    mb.Tri(p[i, j], p[i, j + 1], p[i + 1, j], col);
                    mb.Tri(p[i + 1, j], p[i, j + 1], p[i + 1, j + 1], col);
                }
            }
        Emit("Water", mb, MatVC);
    }

    // ----------------------------------------------------------------- HILLS
    static void BuildHills()
    {
        MB mb = new MB(313);
        mb.Emissive = true;
        mb.Jitter = 0.05f;
        // Kept deliberately low: tall hills read as a false horizon and swallow the
        // water / sky line, which is the anchor of the whole composition.
        float z = 232f;
        int n = 84;
        float x0 = -220f, x1 = 220f;
        Vector3 prevTop = Vector3.zero, prevBot = Vector3.zero;
        for (int i = 0; i <= n; i++)
        {
            float t = i / (float)n;
            float x = Mathf.Lerp(x0, x1, t);
            float hgt = 1.4f
                + Mathf.PerlinNoise(t * 6.2f, 0.3f) * 4.6f
                + Mathf.PerlinNoise(t * 17f, 4.1f) * 1.8f
                + Mathf.Max(0f, Mathf.Sin(t * 9.3f + 1.1f)) * 2.2f;
            float zz = z + Mathf.PerlinNoise(t * 3f, 9f) * 16f;
            Vector3 top = new Vector3(x, hgt, zz);
            Vector3 bot = new Vector3(x, -0.6f, zz);
            if (i > 0)
            {
                Color col = Color.Lerp(HILL, EHLight.FogColor, EHLight.FogAmount(top) * 0.88f);
                mb.Tri(prevBot, prevTop, top, col);
                mb.Tri(prevBot, top, bot, col);
            }
            prevTop = top; prevBot = bot;
        }
        Emit("Distant_Hills", mb, MatVC);
    }

    // ------------------------------------------------------------------ TOWN
    static void BuildTown()
    {
        MB mb = new MB(555);
        mb.Emissive = true;
        mb.Jitter = 0.05f;
        MB win = new MB(556);
        win.Emissive = true;
        win.Jitter = 0.16f;
        System.Random r = new System.Random(8181);

        for (int i = 0; i < 120; i++)
        {
            float x = Mathf.Lerp(-60f, 190f, (float)r.NextDouble());
            float z = Mathf.Lerp(148f, 178f, (float)r.NextDouble());
            float w = 2.5f + (float)r.NextDouble() * 7f;
            float d = 2.5f + (float)r.NextDouble() * 6f;
            float h = 2.0f + (float)r.NextDouble() * 7.5f;
            Vector3 c = new Vector3(x, h * 0.5f, z);
            float fog = EHLight.FogAmount(c);
            Color col = Color.Lerp(TOWN, EHLight.FogColor, fog * 0.86f);
            mb.Box(c, new Vector3(w, h, d), col);
            // simple hip roof
            if (r.NextDouble() < 0.55)
            {
                Vector3 a0 = new Vector3(x - w * 0.5f, h, z - d * 0.5f);
                Vector3 b0 = new Vector3(x + w * 0.5f, h, z - d * 0.5f);
                Vector3 c0 = new Vector3(x + w * 0.5f, h, z + d * 0.5f);
                Vector3 d0 = new Vector3(x - w * 0.5f, h, z + d * 0.5f);
                Vector3 apex = new Vector3(x, h + 0.35f + (float)r.NextDouble() * 1.6f, z);
                Color rc = Color.Lerp(col * 0.86f, EHLight.FogColor, fog * 0.86f);
                mb.Tri(a0, apex, b0, rc); mb.Tri(b0, apex, c0, rc);
                mb.Tri(c0, apex, d0, rc); mb.Tri(d0, apex, a0, rc);
            }
            // warm windows facing the camera
            int nw = r.Next(0, 4);
            for (int k = 0; k < nw; k++)
            {
                float wx = x + ((float)r.NextDouble() - 0.5f) * w * 0.75f;
                float wy = 0.7f + (float)r.NextDouble() * (h - 1.2f);
                float zz = z - d * 0.5f - 0.05f;
                float s = 0.22f + (float)r.NextDouble() * 0.30f;
                Color wc = Color.Lerp(WARM_WIN, EHLight.FogColor, fog * 0.55f);
                FaceQuad(win,
                    new Vector3(wx - s, wy - s, zz), new Vector3(wx + s, wy - s, zz),
                    new Vector3(wx + s, wy + s, zz), new Vector3(wx - s, wy + s, zz), wc);
            }
        }
        Emit("Town_Silhouette", mb, MatVC);
        Emit("Town_Lights", win, MatVC);
    }

    // ----------------------------------------------------------- LIGHTHOUSE
    static void BuildLighthouse()
    {
        MB mb = new MB(191);
        mb.Emissive = true;
        mb.Jitter = 0.045f;
        Vector3 b = new Vector3(90f, 0f, 150f);
        float fog = EHLight.FogAmount(b + Vector3.up * 8f);
        Color body = Color.Lerp(LIGHTHOUSE, EHLight.FogColor, fog * 0.80f);
        Color dark = Color.Lerp(LIGHTHOUSE_D, EHLight.FogColor, fog * 0.80f);

        // rocky base
        mb.Prism(b + Vector3.up * -0.8f, b + Vector3.up * 1.4f, 2.6f, 1.9f, 7, dark, dark, false, true, 0.2f);
        // slender tapered tower
        mb.Prism(b + Vector3.up * 1.2f, b + Vector3.up * 12.4f, 1.55f, 0.95f, 9, body, body, false, false, 0f);
        // a couple of banded courses
        mb.Prism(b + Vector3.up * 5.2f, b + Vector3.up * 6.4f, 1.34f, 1.28f, 9, dark * 1.15f, dark, false, false, 0f);
        // gallery
        mb.Prism(b + Vector3.up * 12.4f, b + Vector3.up * 13.0f, 1.42f, 1.42f, 9, dark, dark, false, true, 0f);
        // lamp room (bright)
        Color lamp = Color.Lerp(C(0xFFE3A8), EHLight.FogColor, fog * 0.25f);
        mb.Prism(b + Vector3.up * 13.0f, b + Vector3.up * 14.5f, 0.86f, 0.86f, 8, lamp, lamp, false, false, 0f);
        // cap
        mb.Prism(b + Vector3.up * 14.5f, b + Vector3.up * 15.6f, 1.0f, 0.10f, 8, dark, dark, true, true, 0f);
        Emit("Lighthouse", mb, MatVC);

        // soft additive halo around the lamp
        Glow.Glow(b + Vector3.up * 13.75f, EHLight.CamPos, 3.2f, C(0x4A3A20), 10);
        Glow.Glow(b + Vector3.up * 13.75f, EHLight.CamPos, 1.3f, C(0x7A6234), 10);
    }

    // ------------------------------------------------------------------ SHIP
    static void BuildShip()
    {
        MB mb = new MB(2024);
        mb.Jitter = 0.05f;
        mb.LampScale = 0f;
        MB win = new MB(2025);
        win.Emissive = true;
        win.Jitter = 0.10f;

        Vector3 org = new Vector3(13.3f, 0f, 100f);
        Quaternion yaw = Quaternion.Euler(0f, -9f, 0f);
        System.Func<float, float, float, Vector3> S = (x, y, z) => org + yaw * new Vector3(x, y, z);

        float L = 26.5f, halfL = L * 0.5f, beam = 3.1f;

        // ---- hull: tapered box with a raked bow ----
        float[] stations = { -halfL, -halfL * 0.78f, -halfL * 0.45f, 0f, halfL * 0.45f, halfL * 0.78f, halfL };
        float[] widths = { 0.10f, 0.52f, 0.90f, 1.00f, 0.95f, 0.72f, 0.26f };
        float yBot = -1.35f, yDeck = 1.80f;
        for (int i = 0; i + 1 < stations.Length; i++)
        {
            float xa = stations[i], xb = stations[i + 1];
            float wa = widths[i] * beam, wb = widths[i + 1] * beam;
            // sides
            FaceQuad(mb, S(xa, yBot, -wa), S(xb, yBot, -wb), S(xb, yDeck, -wb), S(xa, yDeck, -wa), HULL);
            FaceQuad(mb, S(xb, yBot, wb), S(xa, yBot, wa), S(xa, yDeck, wa), S(xb, yDeck, wb), HULL);
            // bottom
            FaceQuad(mb, S(xa, yBot, wa), S(xb, yBot, wb), S(xb, yBot, -wb), S(xa, yBot, -wa), HULL * 0.75f);
            // deck
            FaceQuad(mb, S(xa, yDeck, -wa), S(xb, yDeck, -wb), S(xb, yDeck, wb), S(xa, yDeck, wa), HULL_HI);
            // bulwark rail
            FaceQuad(mb, S(xa, yDeck, -wa), S(xb, yDeck, -wb), S(xb, yDeck + 0.55f, -wb), S(xa, yDeck + 0.55f, -wa), HULL_HI * 0.9f);
            FaceQuad(mb, S(xb, yDeck, wb), S(xa, yDeck, wa), S(xa, yDeck + 0.55f, wa), S(xb, yDeck + 0.55f, wb), HULL_HI * 0.9f);
        }
        // raked stem
        mb.Tri(S(-halfL, yBot, 0f), S(-halfL, yDeck + 0.6f, 0f), S(-halfL * 0.78f, yDeck, -widths[1] * beam), HULL);
        mb.Tri(S(-halfL, yBot, 0f), S(-halfL * 0.78f, yDeck, widths[1] * beam), S(-halfL, yDeck + 0.6f, 0f), HULL);
        // transom (outward is aft, +x in ship space)
        mb.QuadOut(S(halfL, yBot, widths[6] * beam), S(halfL, yBot, -widths[6] * beam),
                   S(halfL, yDeck + 0.5f, -widths[6] * beam), S(halfL, yDeck + 0.5f, widths[6] * beam),
                   yaw * Vector3.right, HULL);

        // ---- deckhouse, two levels ----
        mb.Box(S(1.2f, yDeck + 1.30f, 0f), new Vector3(10.5f, 2.60f, 5.0f), yaw, SHIPHOUSE);
        mb.Box(S(1.6f, yDeck + 2.95f, 0f), new Vector3(6.6f, 1.70f, 4.2f), yaw, SHIPHOUSE);
        mb.Box(S(1.6f, yDeck + 3.92f, 0f), new Vector3(7.2f, 0.24f, 4.7f), yaw, SHIPHOUSE_D);
        mb.Box(S(1.2f, yDeck + 2.68f, 0f), new Vector3(11.1f, 0.22f, 5.6f), yaw, SHIPHOUSE_D);
        // wheelhouse
        mb.Box(S(-1.9f, yDeck + 4.55f, 0f), new Vector3(2.8f, 1.35f, 3.1f), yaw, SHIPHOUSE);

        // ---- lit windows ----
        float fogShip = EHLight.FogAmount(org + Vector3.up * 3f);
        Color wc = Color.Lerp(WARM_WIN, EHLight.FogColor, fogShip * 0.45f);
        for (int i = 0; i < 7; i++)
        {
            float x = -3.2f + i * 1.15f;
            FaceQuad(win, S(x - 0.34f, yDeck + 0.85f, -2.55f), S(x + 0.34f, yDeck + 0.85f, -2.55f),
                          S(x + 0.34f, yDeck + 1.62f, -2.55f), S(x - 0.34f, yDeck + 1.62f, -2.55f), wc);
        }
        for (int i = 0; i < 4; i++)
        {
            float x = -1.1f + i * 1.45f;
            FaceQuad(win, S(x - 0.30f, yDeck + 2.55f, -2.15f), S(x + 0.30f, yDeck + 2.55f, -2.15f),
                          S(x + 0.30f, yDeck + 3.25f, -2.15f), S(x - 0.30f, yDeck + 3.25f, -2.15f), wc);
        }
        FaceQuad(win, S(-2.9f, yDeck + 4.25f, -1.58f), S(-0.9f, yDeck + 4.25f, -1.58f),
                      S(-0.9f, yDeck + 5.00f, -1.58f), S(-2.9f, yDeck + 5.00f, -1.58f), wc * 0.85f);
        // portholes along the hull
        for (int i = 0; i < 8; i++)
        {
            float x = -7.5f + i * 1.9f;
            FaceQuad(win, S(x - 0.16f, yDeck - 0.62f, -2.95f), S(x + 0.16f, yDeck - 0.62f, -2.95f),
                          S(x + 0.16f, yDeck - 0.30f, -2.95f), S(x - 0.16f, yDeck - 0.30f, -2.95f), wc * 0.72f);
        }

        // ---- funnel ----
        mb.Prism(S(2.2f, yDeck + 1.4f, 0f), S(2.9f, 12.3f, 0f), 1.05f, 0.92f, 9, FUNNEL, FUNNEL, false, false, 0f);
        mb.Prism(S(2.82f, 10.9f, 0f), S(2.88f, 11.8f, 0f), 0.98f, 0.98f, 9, C(0x4A1F1C), C(0x4A1F1C), false, false, 0f);
        // steam pipe alongside
        mb.Prism(S(4.2f, yDeck + 1.0f, 0.9f), S(4.4f, 9.4f, 0.9f), 0.18f, 0.16f, 6, FUNNEL, FUNNEL, false, false, 0f);

        // ---- masts, yards, rigging ----
        Vector3 mFore = S(-8.6f, yDeck, 0f), mForeTop = S(-8.9f, 14.4f, 0f);
        Vector3 mAft = S(8.4f, yDeck, 0f), mAftTop = S(8.7f, 13.2f, 0f);
        mb.Prism(mFore, mForeTop, 0.19f, 0.08f, 6, FUNNEL, FUNNEL, false, true, 0f);
        mb.Prism(mAft, mAftTop, 0.17f, 0.07f, 6, FUNNEL, FUNNEL, false, true, 0f);
        mb.Prism(S(-8.75f, 11.1f, -2.9f), S(-8.75f, 11.1f, 2.9f), 0.075f, 6, FUNNEL);
        mb.Prism(S(8.55f, 10.2f, -2.4f), S(8.55f, 10.2f, 2.4f), 0.065f, 6, FUNNEL);
        // stays
        mb.Prism(mForeTop, S(2.6f, 11.6f, 0f), 0.035f, 5, FUNNEL);
        mb.Prism(mAftTop, S(3.4f, 11.6f, 0f), 0.035f, 5, FUNNEL);
        mb.Prism(mForeTop, S(-halfL + 0.4f, yDeck + 0.9f, 0f), 0.035f, 5, FUNNEL);
        mb.Prism(mAftTop, S(halfL - 0.4f, yDeck + 0.9f, 0f), 0.035f, 5, FUNNEL);

        // ---- container so the whole vessel can bob as one ----
        GameObject shipRoot = new GameObject("Ship");
        shipRoot.transform.SetParent(Root, false);
        var bob = shipRoot.AddComponent<EHPivotMotion>();
        bob.pivot = org;
        bob.bobAmplitude = 0.16f;
        bob.bobSpeed = 0.48f;
        bob.rollDegrees = 1.05f;
        bob.rollSpeed = 0.37f;
        bob.pitchDegrees = 0.40f;
        bob.pitchSpeed = 0.29f;

        Emit("Ship_Steamer", mb, MatVC, shipRoot.transform);
        Emit("Ship_Lights", win, MatVC, shipRoot.transform);

        // ---- ensign at the foremast, as its own mesh so it can snap in the wind ----
        MB fg = new MB(2027);
        fg.LampScale = 0f;
        Color flagA = Color.Lerp(C(0x8A2B2B), EHLight.FogColor, fogShip * 0.6f);
        Color flagB = Color.Lerp(C(0xC9C3B6), EHLight.FogColor, fogShip * 0.6f);
        Vector3 hoist = S(-8.88f, 12.55f, 0.05f);
        int fseg = 5;
        for (int i = 0; i < fseg; i++)
        {
            float t0 = i / (float)fseg, t1 = (i + 1) / (float)fseg;
            Vector3 b0 = S(-8.88f + 2.0f * t0, 12.55f - 0.10f * t0, 0.05f);
            Vector3 b1 = S(-8.88f + 2.0f * t1, 12.55f - 0.10f * t1, 0.05f);
            Vector3 t0u = b0 + Vector3.up * 0.66f;
            Vector3 t1u = b1 + Vector3.up * 0.66f;
            fg.QuadOut(b0, b1, t1u, t0u, Vector3.back, i == 0 ? flagB : flagA);
        }
        GameObject flagGo = Emit("Ship_Ensign", fg, MatVC, shipRoot.transform);
        if (flagGo != null)
        {
            var fw = flagGo.AddComponent<EHFlagWave>();
            fw.hoistX = hoist.x;
            fw.span = 2.0f;
            fw.amplitude = 0.20f;
            fw.speed = 4.0f;
        }

        // ---- smoke plume: independent puffs that rise, swell and fade ----
        // Additive, so fading to black genuinely dissolves them into the night sky.
        Vector3 fTop = S(2.9f, 12.5f, 0f);
        int puffs = 9;
        for (int i = 0; i < puffs; i++)
        {
            MB sm = new MB(2100 + i);
            sm.Emissive = true;
            sm.Jitter = 0.14f;
            Color col = Color.Lerp(SMOKE_B, SMOKE_A, 0.55f);
            col = Color.Lerp(col, EHLight.FogColor, EHLight.FogAmount(fTop) * 0.55f) * 0.95f;
            sm.Blob(Vector3.zero, new Vector3(1.25f, 0.85f, 1.0f), 7, 3, 0.34f, col, 900 + i);
            GameObject pg = Emit("Smoke_Puff_" + i, sm, MatGlow, shipRoot.transform);
            if (pg == null) continue;
            var pf = pg.AddComponent<EHSmokePuff>();
            pf.origin = fTop;
            pf.drift = new Vector3(-0.62f, 1.30f, -0.26f);
            pf.lifetime = 11f;
            pf.offset = i * (11f / puffs);
            pf.startScale = 0.55f;
            pf.endScale = 4.2f;
            pf.spin = 6f + i;
            // Static preview pose so the plume reads correctly in the editor too - the
            // component only drives the transform once play mode starts.
            float t0 = i / (float)puffs;
            pg.transform.localPosition = pf.origin + pf.drift * (t0 * pf.lifetime);
            float s0 = Mathf.Lerp(pf.startScale, pf.endScale, t0);
            pg.transform.localScale = new Vector3(s0, s0 * 0.82f, s0);
            GameObjectUtility.SetStaticEditorFlags(pg, 0);
        }
    }

    // ------------------------------------------------- WATER LIGHT REFLECTIONS
    static void BuildReflections()
    {
        MB mb = new MB(606);
        mb.Emissive = true;
        mb.Jitter = 0.14f;
        System.Random r = new System.Random(31337);

        Vector3 shipBase = new Vector3(13.3f, 0f, 100f);
        // The reflection column lies on the line from the camera to the ship. Shards need a
        // LONG run in Z: near the horizon a metre of depth is a fraction of a pixel, so a
        // screen-readable glint is a streak drawn toward the viewer, not a small patch.
        for (int i = 0; i < 92; i++)
        {
            // even spread along the sight line so the column runs from the hull down
            // toward the viewer instead of bunching into a single bright band
            float t = Mathf.Lerp(0.30f, 0.995f, (float)r.NextDouble());
            Vector3 c = new Vector3(shipBase.x * t, 0.05f, shipBase.z * t);
            float dist = Vector3.Distance(c, EHLight.CamPos);
            c += new Vector3(((float)r.NextDouble() - 0.5f) * dist * 0.038f, 0f, ((float)r.NextDouble() - 0.5f) * dist * 0.20f);
            float w = dist * (0.010f + (float)r.NextDouble() * 0.020f);
            float d = dist * (0.060f + (float)r.NextDouble() * 0.130f);
            // nearer glints are dimmer so the column reads as a tapering trail, not a slab
            float bright = (0.30f + (float)r.NextDouble() * 0.58f) * Mathf.Lerp(0.45f, 1f, t);
            Color col = Color.Lerp(C(0x6E5030), WARM_GOLD, bright);
            col = Color.Lerp(col, C(0xFFE8BE), Mathf.Max(0f, bright - 0.72f) * 2.4f);
            float sk = ((float)r.NextDouble() - 0.5f) * w * 1.4f;
            mb.Tri(c + new Vector3(-w, 0, -d * 0.45f), c + new Vector3(sk, 0, d), c + new Vector3(w, 0, -d * 0.45f), col);
            if (r.NextDouble() < 0.5)
                mb.Tri(c + new Vector3(-w * 0.55f, 0, d * 0.9f), c + new Vector3(w * 0.62f, 0, d * 0.8f),
                       c + new Vector3(sk * 0.5f, 0, -d * 0.7f), col * 0.72f);
            // the brightest few also get an additive sparkle so they truly glitter
            if (bright > 0.86f) Glow.Glow(c + Vector3.up * 0.03f, EHLight.CamPos, w * 2.2f, C(0x6A4E24), 8);
        }
        // faint reflections under the town and the lighthouse
        for (int i = 0; i < 60; i++)
        {
            float x = Mathf.Lerp(-50f, 180f, (float)r.NextDouble());
            float z = Mathf.Lerp(112f, 148f, (float)r.NextDouble());
            Vector3 c = new Vector3(x, 0.04f, z);
            float w = 0.7f + (float)r.NextDouble() * 2.2f;
            float d = 6f + (float)r.NextDouble() * 16f;
            Color col = Color.Lerp(C(0x4A3A24), C(0x8A6E3E), (float)r.NextDouble());
            col = Color.Lerp(col, EHLight.FogColor, EHLight.FogAmount(c) * 0.60f);
            mb.Tri(c + new Vector3(-w, 0, -d * 0.4f), c + new Vector3(0, 0, d), c + new Vector3(w, 0, -d * 0.4f), col);
        }
        Emit("Water_Reflections", mb, MatVC);
    }

    // ------------------------------------------------------------------ PIER
    static void BuildPier()
    {
        MB mb = new MB(1234);
        mb.Jitter = 0.055f;
        float u0 = -7f, u1 = 70f, width = 6.0f;

        // dark under-deck so the plank gaps read black
        FaceQuad(mb, PL(u0, PIER_Y - 0.05f, 0f), PL(u0, PIER_Y - 0.05f, width),
                     PL(u1, PIER_Y - 0.05f, width), PL(u1, PIER_Y - 0.05f, 0f), DECK_DARK);

        // planks running along the pier, split into segments so facets vary with distance
        int nPlank = 20;
        float pw = width / nPlank;
        float[] cuts = { -7f, -4f, -1f, 2f, 5f, 8f, 11f, 14.5f, 18f, 22f, 26f, 30f, 35f, 40f, 46f, 52f, 60f, 70f };
        for (int i = 0; i < nPlank; i++)
        {
            float va = i * pw + 0.018f, vb = (i + 1) * pw - 0.018f;
            Color baseCol = (i % 2 == 0) ? PIER_WOOD_A : PIER_WOOD_B;
            if (i % 5 == 3) baseCol = Color.Lerp(baseCol, C(0x54402B), 0.55f);
            for (int j = 0; j + 1 < cuts.Length; j++)
            {
                float a = cuts[j], b = cuts[j + 1];
                FaceQuad(mb, PL(a, PIER_Y, va), PL(a, PIER_Y, vb), PL(b, PIER_Y, vb), PL(b, PIER_Y, va), baseCol);
            }
        }

        // edge stringers
        for (int s = 0; s < 2; s++)
        {
            float v = s == 0 ? -0.09f : width + 0.09f;
            for (int j = 0; j + 1 < cuts.Length; j++)
            {
                float a = cuts[j], b = cuts[j + 1];
                // outer face - outward hint keeps both sides shaded correctly
                Vector3 outward = PL(0f, 0f, v) - PL(0f, 0f, width * 0.5f);
                mb.QuadOut(PL(a, PIER_Y - 0.42f, v), PL(b, PIER_Y - 0.42f, v), PL(b, PIER_Y, v), PL(a, PIER_Y, v),
                    outward, s == 0 ? PIER_WOOD_B : PIER_WOOD_B * 0.8f);
                // top cap
                float vi = s == 0 ? 0f : width;
                FaceQuad(mb, PL(a, PIER_Y + 0.02f, Mathf.Min(v, vi)), PL(a, PIER_Y + 0.02f, Mathf.Max(v, vi)),
                             PL(b, PIER_Y + 0.02f, Mathf.Max(v, vi)), PL(b, PIER_Y + 0.02f, Mathf.Min(v, vi)), PIER_WOOD_A * 0.9f);
            }
        }

        // Pilings along the left edge - the row we read against the water. Kept low above
        // the deck and closely spaced so they recede as a line rather than as stray posts.
        // Start at u=2: nearer than that the deck is hidden behind the desk edge, so a
        // piling there reads as a black block floating in open water.
        for (float u = 2f; u < 70f; u += 1.9f)
        {
            float jitter = Mathf.PerlinNoise(u * 0.37f, 2.1f) * 0.18f - 0.09f;
            Vector3 bot = PL(u, -0.75f, -0.20f + jitter);
            Vector3 top = PL(u + jitter * 0.4f, PIER_Y + 0.24f + Mathf.PerlinNoise(u * 0.51f, 7f) * 0.20f, -0.20f + jitter);
            float rad = 0.155f + Mathf.PerlinNoise(u * 0.8f, 3f) * 0.045f;
            mb.Prism(bot, top, rad * 1.14f, rad, 7, PILING, PILING * 1.30f, false, true, u * 0.4f);
            // waterline collar - a touch of foam / weed catching the moon
            if (u > -2f && u < 46f)
                mb.Prism(PL(u, 0.02f, -0.20f + jitter), PL(u, 0.20f, -0.20f + jitter),
                         rad * 1.30f, rad * 1.10f, 7, C(0x1B2436), C(0x1B2436), false, false, u * 0.4f);
        }
        // right edge pilings (mostly read as silhouette)
        for (float u = 2f; u < 70f; u += 4.4f)
        {
            Vector3 bot = PL(u, -0.7f, width + 0.22f);
            Vector3 top = PL(u, PIER_Y + 0.42f, width + 0.22f);
            mb.Prism(bot, top, 0.20f, 0.175f, 7, PILING, PILING * 1.2f, false, true, u * 0.3f);
        }
        // cross bracing under the deck
        for (float u = 2f; u < 66f; u += 5.4f)
        {
            Vector3 a = PL(u, PIER_Y - 0.30f, -0.22f);
            Vector3 b = PL(u, PIER_Y - 0.30f, width + 0.22f);
            mb.Prism(a, b, 0.10f, 5, PILING * 1.1f);
        }
        Emit("Pier_Deck", mb, MatVC);
    }

    // ------------------------------------------------------------ PIER PROPS
    static void BuildPierProps()
    {
        MB mb = new MB(4321);
        mb.Jitter = 0.055f;
        MB gl = new MB(4322);
        gl.Emissive = true;
        gl.Jitter = 0.12f;

        Color shackWall = C(0x2E2317);
        Color shackWallD = C(0x231A11);
        Color shackRoof = C(0x1C1710);

        // ---------- shack 1, the lit one ----------
        Shack(mb, gl, 22f, 1.55f, 3.3f, 3.1f, 2.55f, 1.05f, shackWall, shackWallD, shackRoof, true);
        // ---------- shed 2, corrugated mono-pitch ----------
        Shed(mb, gl, 26.8f, 4.15f, 3.7f, 3.2f, 2.30f, shackWall, CORRUGATE);
        // ---------- a third, far shed to build up the skyline ----------
        Shack(mb, gl, 40f, 4.6f, 2.9f, 2.7f, 2.15f, 0.85f, shackWallD, shackWallD, shackRoof, false);

        // ---------- lobster / crab traps ----------
        TrapStack(mb, 6.4f, 3.35f, 3, 11);
        TrapStack(mb, 8.1f, 4.55f, 2, 23);
        TrapStack(mb, 9.7f, 2.95f, 2, 37);
        TrapStack(mb, 12.6f, 4.95f, 3, 51);

        // ---------- crates & barrels ----------
        mb.Box(PL(15.4f, PIER_Y + 0.32f, 2.45f), new Vector3(0.62f, 0.62f, 0.62f), Quaternion.Euler(0, 23.7f + 12f, 0), C(0x43301C));
        mb.Box(PL(16.2f, PIER_Y + 0.30f, 3.10f), new Vector3(0.58f, 0.58f, 0.58f), Quaternion.Euler(0, 23.7f - 8f, 0), C(0x3A2917));
        mb.Prism(PL(18.3f, PIER_Y, 1.35f), PL(18.3f, PIER_Y + 0.78f, 1.35f), 0.30f, 0.26f, 8, C(0x4A3320), C(0x5A402A), false, true, 0f);
        mb.Prism(PL(19.1f, PIER_Y, 1.95f), PL(19.1f, PIER_Y + 0.74f, 1.95f), 0.28f, 0.25f, 8, C(0x402C1B), C(0x50371F), false, true, 0f);

        // ---------- coiled rope in the near corner ----------
        Vector3 rc = PL(1.1f, PIER_Y + 0.035f, 3.6f);
        for (int i = 0; i < 3; i++)
            mb.Torus(rc + Vector3.up * (i * 0.045f), Vector3.up, 0.40f - i * 0.085f, 0.042f, 16, 5, Color.Lerp(ROPE, ROPE * 0.7f, i / 3f));
        Vector3 rc2 = PL(3.6f, PIER_Y + 0.03f, 5.0f);
        for (int i = 0; i < 2; i++)
            mb.Torus(rc2 + Vector3.up * (i * 0.04f), Vector3.up, 0.30f - i * 0.07f, 0.036f, 14, 5, ROPE * 0.85f);

        // ---------- bollards ----------
        for (int i = 0; i < 3; i++)
        {
            float u = 5.5f + i * 9f;
            mb.Prism(PL(u, PIER_Y, 0.42f), PL(u, PIER_Y + 0.42f, 0.42f), 0.13f, 0.15f, 7, C(0x1C1510), C(0x2A2018), false, true, 0f);
        }

        Emit("Pier_Props", mb, MatVC);
        Emit("Pier_Lights", gl, MatVC);
    }

    static void Shack(MB mb, MB gl, float u, float v, float w, float d, float wallH, float roofH,
                      Color wall, Color wallD, Color roof, bool lit)
    {
        float y0 = PIER_Y;
        float hw = w * 0.5f, hd = d * 0.5f;
        Vector3 p00 = PL(u - hd, y0, v - hw), p10 = PL(u + hd, y0, v - hw);
        Vector3 p11 = PL(u + hd, y0, v + hw), p01 = PL(u - hd, y0, v + hw);
        Vector3 q00 = p00 + Vector3.up * wallH, q10 = p10 + Vector3.up * wallH;
        Vector3 q11 = p11 + Vector3.up * wallH, q01 = p01 + Vector3.up * wallH;

        Vector3 inside = PL(u, y0 + wallH * 0.5f, v);
        OutQuad(mb, p00, p01, q01, q00, inside, wall);    // -u : the wall the camera sees
        OutQuad(mb, p10, p11, q11, q10, inside, wallD);   // +u
        OutQuad(mb, p00, p10, q10, q00, inside, wallD);   // -v
        OutQuad(mb, p01, p11, q11, q01, inside, wallD);   // +v

        // gable roof: ridge runs along the pier axis so the gable end faces the camera
        Vector3 ridgeA = PL(u - hd, y0 + wallH + roofH, v);
        Vector3 ridgeB = PL(u + hd, y0 + wallH + roofH, v);
        Vector3 e00 = q00 + (q00 - q01).normalized * 0.22f + Vector3.up * -0.03f;
        Vector3 e10 = q10 + (q10 - q11).normalized * 0.22f + Vector3.up * -0.03f;
        Vector3 e01 = q01 + (q01 - q00).normalized * 0.22f + Vector3.up * -0.03f;
        Vector3 e11 = q11 + (q11 - q10).normalized * 0.22f + Vector3.up * -0.03f;
        OutQuad(mb, e00, e10, ridgeB, ridgeA, inside, roof);
        OutQuad(mb, e01, e11, ridgeB, ridgeA, inside, roof * 0.85f);
        OutTri(mb, q00, ridgeA, q01, inside, wallD);
        OutTri(mb, q10, ridgeB, q11, inside, wallD);

        // corner posts
        mb.Prism(p00, q00, 0.075f, 5, wallD * 0.8f);
        mb.Prism(p10, q10, 0.075f, 5, wallD * 0.8f);
        mb.Prism(p01, q01, 0.075f, 5, wallD * 0.8f);
        mb.Prism(p11, q11, 0.075f, 5, wallD * 0.8f);

        if (lit)
        {
            // warm window on the -u wall, the one square to the camera
            Vector3 n = (p00 - p10).normalized;
            Vector3 along = (p01 - p00).normalized;
            Vector3 wc = (p00 + p01) * 0.5f + Vector3.up * (wallH * 0.55f) + n * 0.02f;
            float ww = 0.52f, wh = 0.62f;
            gl.QuadOut(wc - along * ww - Vector3.up * wh, wc + along * ww - Vector3.up * wh,
                       wc + along * ww + Vector3.up * wh, wc - along * ww + Vector3.up * wh, n, C(0xFFC878));
            // window frame just behind the glow
            mb.QuadOut(wc - along * (ww + 0.07f) - Vector3.up * (wh + 0.07f) - n * 0.012f,
                       wc + along * (ww + 0.07f) - Vector3.up * (wh + 0.07f) - n * 0.012f,
                       wc + along * (ww + 0.07f) + Vector3.up * (wh + 0.07f) - n * 0.012f,
                       wc - along * (ww + 0.07f) + Vector3.up * (wh + 0.07f) - n * 0.012f, n, wallD * 0.7f);

            // hanging lantern on the corner bracket
            Vector3 lp = PL(u - hd - 0.35f, y0 + wallH + 0.05f, v - hw + 0.12f);
            mb.Prism(lp, lp + Vector3.up * 0.30f, 0.02f, 4, wallD);
            Vector3 lb = lp + Vector3.down * 0.26f;
            mb.Prism(lb + Vector3.down * 0.06f, lb + Vector3.up * 0.06f, 0.075f, 0.075f, 6, C(0x2A2118), C(0x2A2118), true, true, 0f);
            gl.Prism(lb + Vector3.down * 0.055f, lb + Vector3.up * 0.055f, 0.062f, 0.062f, 6, C(0xFFD08A), C(0xFFD08A), false, false, 0f);
            // soft additive halo + a wash on the deck below
            Glow.Glow(lb, EHLight.CamPos, 1.15f, C(0x6A5026), 12);
            Glow.Glow(lb, EHLight.CamPos, 0.42f, C(0xA8813C), 10);
            Glow.Glow((p00 + p01) * 0.5f + Vector3.up * (wallH * 0.55f) + (p00 - p10).normalized * 0.05f,
                      EHLight.CamPos, 1.5f, C(0x4A3618), 12);
        }
    }

    static void Shed(MB mb, MB gl, float u, float v, float w, float d, float wallH, Color wall, Color roof)
    {
        float y0 = PIER_Y, hw = w * 0.5f, hd = d * 0.5f;
        Vector3 p00 = PL(u - hd, y0, v - hw), p10 = PL(u + hd, y0, v - hw);
        Vector3 p11 = PL(u + hd, y0, v + hw), p01 = PL(u - hd, y0, v + hw);
        float lowH = wallH, highH = wallH + 0.75f;
        Vector3 q00 = p00 + Vector3.up * lowH, q10 = p10 + Vector3.up * lowH;
        Vector3 q11 = p11 + Vector3.up * highH, q01 = p01 + Vector3.up * highH;
        Vector3 inside = PL(u, y0 + wallH * 0.5f, v);
        OutQuad(mb, p00, p01, q01, q00, inside, wall);        // -u, camera facing
        OutQuad(mb, p10, p11, q11, q10, inside, wall * 0.85f); // +u
        OutQuad(mb, p00, p10, q10, q00, inside, wall * 0.9f);  // -v
        OutQuad(mb, p01, p11, q11, q01, inside, wall * 0.8f);  // +v
        // corrugated roof: alternating ridge strips
        int ribs = 9;
        for (int i = 0; i < ribs; i++)
        {
            float t0 = i / (float)ribs, t1 = (i + 1) / (float)ribs;
            Vector3 a0 = Vector3.Lerp(q00, q01, t0), a1 = Vector3.Lerp(q00, q01, t1);
            Vector3 b0 = Vector3.Lerp(q10, q11, t0), b1 = Vector3.Lerp(q10, q11, t1);
            float lift = (i % 2 == 0) ? 0.055f : 0f;
            Vector3 up = Vector3.up * lift;
            Color c = (i % 2 == 0) ? roof : roof * 0.72f;
            OutQuad(mb, a0 + up, b0 + up, b1 + up, a1 + up, inside, c);
        }
        // overhang lip
        OutQuad(mb, q00, q10, q10 + Vector3.up * -0.12f, q00 + Vector3.up * -0.12f, inside, roof * 0.6f);
    }

    static void TrapStack(MB mb, float u, float v, int n, int seed)
    {
        System.Random r = new System.Random(seed);
        float tw = 0.74f, td = 0.52f, th = 0.34f;
        for (int i = 0; i < n; i++)
        {
            float y = PIER_Y + 0.02f + i * (th + 0.02f);
            float rot = 23.7f + ((float)r.NextDouble() - 0.5f) * 26f;
            Quaternion q = Quaternion.Euler(0f, rot, 0f);
            Vector3 c = PL(u + ((float)r.NextDouble() - 0.5f) * 0.10f, y + th * 0.5f, v + ((float)r.NextDouble() - 0.5f) * 0.10f);
            Color wood = Color.Lerp(TRAP_WOOD, C(0x4A2A15), (float)r.NextDouble());
            // frame: 4 uprights + top/bottom rails + slats, reads as a lattice pot
            float hw = tw * 0.5f, hd = td * 0.5f, hh = th * 0.5f;
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                    mb.Box(c + q * new Vector3(sx * hw, 0f, sz * hd), new Vector3(0.055f, th, 0.055f), q, wood * 0.8f);
            for (int sy = -1; sy <= 1; sy += 2)
            {
                mb.Box(c + q * new Vector3(0f, sy * hh, -hd), new Vector3(tw, 0.05f, 0.05f), q, wood);
                mb.Box(c + q * new Vector3(0f, sy * hh, hd), new Vector3(tw, 0.05f, 0.05f), q, wood);
                mb.Box(c + q * new Vector3(-hw, sy * hh, 0f), new Vector3(0.05f, 0.05f, td), q, wood);
                mb.Box(c + q * new Vector3(hw, sy * hh, 0f), new Vector3(0.05f, 0.05f, td), q, wood);
            }
            for (int s = 0; s < 4; s++)
            {
                float t = -hw + tw * (s + 0.5f) / 4f;
                mb.Box(c + q * new Vector3(t, 0f, -hd), new Vector3(0.035f, th * 0.9f, 0.035f), q, wood * 0.9f);
            }
            mb.Box(c + q * new Vector3(0f, hh - 0.01f, 0f), new Vector3(tw * 0.92f, 0.03f, td * 0.9f), q, wood * 0.55f);
        }
    }

    // ------------------------------------------------- FOREGROUND STRUCTURE
    static void BuildForegroundStructure()
    {
        MB mb = new MB(9001);
        mb.Jitter = 0.045f;

        // ---- desk / dock house floor: planks running toward the camera ----
        float zNear = -1.35f, zFar = 1.05f;
        float xL = -1.45f, xR = 1.35f;
        int planks = 20;
        float pw = (xR - xL) / planks;
        float[] cuts = { -1.35f, -0.95f, -0.6f, -0.32f, -0.08f, 0.14f, 0.34f, 0.52f, 0.7f, 0.88f, 1.05f };
        // dark substrate for the gaps
        FaceQuad(mb, new Vector3(xL, DESK_Y - 0.012f, zNear), new Vector3(xR, DESK_Y - 0.012f, zNear),
                     new Vector3(xR, DESK_Y - 0.012f, zFar), new Vector3(xL, DESK_Y - 0.012f, zFar), DECK_DARK);
        for (int i = 0; i < planks; i++)
        {
            float a = xL + i * pw + 0.006f, b = xL + (i + 1) * pw - 0.006f;
            Color col = (i % 2 == 0) ? DESK_WOOD_A : DESK_WOOD_B;
            if (i % 7 == 2) col = Color.Lerp(col, C(0x54401F), 0.5f);
            if (i % 5 == 1) col = Color.Lerp(col, C(0x2A1B0D), 0.4f);
            for (int j = 0; j + 1 < cuts.Length; j++)
                FaceQuad(mb, new Vector3(a, DESK_Y, cuts[j]), new Vector3(b, DESK_Y, cuts[j]),
                             new Vector3(b, DESK_Y, cuts[j + 1]), new Vector3(a, DESK_Y, cuts[j + 1]), col);
        }
        // far edge fascia + a nosing board (faces back toward the camera)
        mb.QuadOut(new Vector3(xL, DESK_Y - 0.14f, zFar), new Vector3(xR, DESK_Y - 0.14f, zFar),
                   new Vector3(xR, DESK_Y, zFar), new Vector3(xL, DESK_Y, zFar),
                   Vector3.back, DESK_WOOD_B * 0.55f);
        mb.Box(new Vector3((xL + xR) * 0.5f, DESK_Y + 0.008f, zFar - 0.035f), new Vector3(xR - xL, 0.02f, 0.07f), DESK_WOOD_A * 0.78f);

        // ---- back wall: dark vertical boards ----
        float wallZ = 0.95f, wallZb = 1.10f;
        float wxL = -1.05f, wxR = -0.095f;
        float wy0 = 2.30f, wy1 = 3.55f;
        int boards = 11;
        float bw = (wxR - wxL) / boards;
        for (int i = 0; i < boards; i++)
        {
            float a = wxL + i * bw, b = wxL + (i + 1) * bw - 0.004f;
            Color col = Color.Lerp(WALL_WOOD, WALL_WOOD * (i % 3 == 0 ? 0.72f : 1.22f), 0.55f);
            FaceQuad(mb, new Vector3(a, wy0, wallZ), new Vector3(b, wy0, wallZ),
                         new Vector3(b, wy1, wallZ), new Vector3(a, wy1, wallZ), col);
        }
        // wall body so nothing shows through from the side
        mb.Box(new Vector3((wxL + wxR) * 0.5f, (wy0 + wy1) * 0.5f, (wallZ + wallZb) * 0.5f),
               new Vector3(wxR - wxL, wy1 - wy0, wallZb - wallZ), WALL_WOOD * 0.7f);
        // horizontal rail across the wall
        mb.Box(new Vector3((wxL + wxR) * 0.5f, 2.415f, wallZ - 0.012f), new Vector3(wxR - wxL, 0.055f, 0.024f), WALL_WOOD * 0.8f);

        // ---- heavy corner post that splits the frame ----
        float pxL = -0.252f, pxR = -0.082f, pz0 = 0.795f, pz1 = 0.985f;
        mb.Box(new Vector3((pxL + pxR) * 0.5f, 2.86f, (pz0 + pz1) * 0.5f),
               new Vector3(pxR - pxL, 1.30f, pz1 - pz0), POST_WOOD);
        // chamfered highlight strip down the camera-facing left edge
        mb.Box(new Vector3(pxL + 0.012f, 2.86f, pz0 - 0.003f), new Vector3(0.022f, 1.30f, 0.006f), POST_WOOD * 1.7f);
        // post cap + base
        mb.Box(new Vector3((pxL + pxR) * 0.5f, 3.50f, (pz0 + pz1) * 0.5f), new Vector3(pxR - pxL + 0.03f, 0.035f, pz1 - pz0 + 0.03f), POST_WOOD * 1.3f);
        mb.Box(new Vector3((pxL + pxR) * 0.5f, DESK_Y + 0.025f, (pz0 + pz1) * 0.5f), new Vector3(pxR - pxL + 0.035f, 0.05f, pz1 - pz0 + 0.035f), POST_WOOD * 1.25f);

        Emit("Foreground_Structure", mb, MatVC);

        // Warm pool of lamplight on the desk and a wash up the chart wall. These are the
        // pieces that flicker at runtime and make the foreground feel candle-lit.
        Glow.GlowOriented(new Vector3(-0.18f, DESK_Y + 0.004f, 0.48f), Vector3.up, 0.44f, 0.36f, C(0x241A0A), 16);
        Glow.GlowOriented(new Vector3(0.06f, DESK_Y + 0.003f, 0.50f), Vector3.up, 0.24f, 0.19f, C(0x33240F), 14);
        Glow.GlowOriented(new Vector3(-0.55f, 2.97f, wallZ - 0.004f), Vector3.back, 0.30f, 0.34f, C(0x33240F), 14);
        Glow.GlowOriented(new Vector3(-0.17f, 3.06f, pz0 - 0.004f), Vector3.back, 0.13f, 0.15f, C(0x2E2210), 12);
    }

    // ----------------------------------------------------------------- CHART
    static void BuildChart()
    {
        MB backing = new MB(9101);
        backing.Jitter = 0.03f;
        float x0 = -0.815f, x1 = -0.285f, y0 = 2.635f, y1 = 3.245f, z = 0.9455f;
        // backing board + a curled top edge
        backing.Box(new Vector3((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, 0.962f),
                    new Vector3(x1 - x0 + 0.012f, y1 - y0 + 0.012f, 0.014f), C(0x2A2016));
        // four pins
        foreach (var p in new[] { new Vector2(x0 + 0.022f, y1 - 0.022f), new Vector2(x1 - 0.022f, y1 - 0.022f),
                                  new Vector2(x0 + 0.022f, y0 + 0.022f), new Vector2(x1 - 0.022f, y0 + 0.022f) })
            backing.Prism(new Vector3(p.x, p.y, z - 0.004f), new Vector3(p.x, p.y, z - 0.014f), 0.006f, 6, C(0x6A5A3A));
        Emit("Chart_Backing", backing, MatVC);

        MB mb = new MB(9102);
        mb.Jitter = 0.018f;
        TexQuad(mb, new Vector3(x0, y0, z), new Vector3(x1, y0, z), new Vector3(x1, y1, z), new Vector3(x0, y1, z), Color.white);
        Emit("Chart_SeaMap", mb, MatChart);
    }

    // ---------------------------------------------------------------- PLAQUE
    static void BuildPlaque()
    {
        MB mb = new MB(9201);
        mb.Jitter = 0.035f;
        float x0 = -0.228f, x1 = -0.108f, y0 = 2.968f, y1 = 3.140f, zf = 0.782f;
        float cx = (x0 + x1) * 0.5f, cy = (y0 + y1) * 0.5f;

        // board with a slight bevel
        mb.Box(new Vector3(cx, cy, 0.789f), new Vector3(x1 - x0, y1 - y0, 0.016f), PLAQUE_WOOD);
        mb.Box(new Vector3(cx, cy, 0.7845f), new Vector3(x1 - x0 - 0.016f, y1 - y0 - 0.016f, 0.008f), PLAQUE_WOOD * 1.18f);

        // ---- carved anchor in lighter wood, in relief on the board ----
        float z = zf - 0.006f;
        Color a = ANCHOR_WOOD;
        Color aD = ANCHOR_WOOD * 0.72f;
        float shankTop = cy + 0.054f, shankBot = cy - 0.050f;

        // ring
        mb.Torus(new Vector3(cx, shankTop + 0.013f, z), Vector3.forward, 0.0115f, 0.0035f, 10, 4, a);
        // shank
        mb.Box(new Vector3(cx, (shankTop + shankBot) * 0.5f, z), new Vector3(0.0095f, shankTop - shankBot, 0.009f), a);
        // stock: a tapered cross bar with small turned-up caps, not floating blocks
        mb.Prism(new Vector3(cx - 0.034f, shankTop - 0.011f, z), new Vector3(cx + 0.034f, shankTop - 0.011f, z),
                 0.0032f, 0.0032f, 6, aD, aD, true, true, 0f);
        mb.Box(new Vector3(cx, shankTop - 0.011f, z), new Vector3(0.020f, 0.0075f, 0.0085f), aD * 1.1f);
        mb.Prism(new Vector3(cx - 0.034f, shankTop - 0.016f, z), new Vector3(cx - 0.034f, shankTop - 0.004f, z), 0.0042f, 6, aD);
        mb.Prism(new Vector3(cx + 0.034f, shankTop - 0.016f, z), new Vector3(cx + 0.034f, shankTop - 0.004f, z), 0.0042f, 6, aD);
        // crown arms, curving up and out
        Vector3 crown = new Vector3(cx, shankBot + 0.026f, z);
        mb.TorusArc(crown, Vector3.forward, 0.031f, 0.0048f, Mathf.PI * 1.03f, Mathf.PI * 1.50f, 7, 4, a);
        mb.TorusArc(crown, Vector3.forward, 0.031f, 0.0048f, Mathf.PI * 1.50f, Mathf.PI * 1.97f, 7, 4, a);
        // flukes: proper triangular palms on the tips of the arms
        Vector3 fl = crown + new Vector3(-0.0305f, 0.0045f, 0f);
        Vector3 fr = crown + new Vector3(0.0305f, 0.0045f, 0f);
        mb.Box(fl + new Vector3(-0.001f, 0.009f, 0.0015f), new Vector3(0.014f, 0.022f, 0.0065f), Quaternion.Euler(0, 0, 20f), a * 0.94f);
        mb.Box(fr + new Vector3(0.001f, 0.009f, 0.0015f), new Vector3(0.014f, 0.022f, 0.0065f), Quaternion.Euler(0, 0, -20f), a * 0.94f);
        mb.Tri(fl + new Vector3(-0.009f, 0.019f, -0.004f), fl + new Vector3(0.006f, 0.016f, -0.004f), fl + new Vector3(-0.003f, 0.001f, -0.004f), a * 1.08f);
        mb.Tri(fr + new Vector3(0.009f, 0.019f, -0.004f), fr + new Vector3(0.003f, 0.001f, -0.004f), fr + new Vector3(-0.006f, 0.016f, -0.004f), a * 1.08f);

        Emit("Anchor_Plaque", mb, MatVC);
    }

    // ----------------------------------------------------------- SPECTACLES
    static void BuildSpectacles()
    {
        MB mb = new MB(9301);
        mb.Jitter = 0.04f;
        // Pushed outboard so the desk props frame the centred menu column symmetrically
        // instead of crowding it. Mirrors INKWELL cx about screen centre at 16:9.
        float cx = -0.240f, cz = 0.620f;
        float y = DESK_Y;
        Color w = SPEC_WOOD;
        Color wd = SPEC_WOOD * 0.70f;

        // turned pedestal: octagonal foot, collar, tapered column
        mb.Prism(new Vector3(cx, y, cz), new Vector3(cx, y + 0.012f, cz), 0.047f, 0.043f, 8, w, w * 1.12f, false, true, 0.2f);
        mb.Prism(new Vector3(cx, y + 0.012f, cz), new Vector3(cx, y + 0.022f, cz), 0.036f, 0.026f, 8, wd, wd, false, true, 0.2f);
        mb.Prism(new Vector3(cx, y + 0.022f, cz), new Vector3(cx, y + 0.052f, cz), 0.019f, 0.013f, 8, w, w, false, false, 0.2f);
        mb.Prism(new Vector3(cx, y + 0.052f, cz), new Vector3(cx, y + 0.064f, cz), 0.021f, 0.017f, 8, wd, wd, false, false, 0.2f);
        mb.Prism(new Vector3(cx, y + 0.064f, cz), new Vector3(cx, y + 0.086f, cz), 0.013f, 0.011f, 8, w, w, false, false, 0.2f);

        // decorative leaf finial rising behind the lenses
        float fz = cz + 0.022f;
        Vector3 fb = new Vector3(cx, y + 0.080f, fz);
        Vector3 ftip = new Vector3(cx, y + 0.212f, fz);
        Vector3 fl = new Vector3(cx - 0.0155f, y + 0.136f, fz);
        Vector3 fr = new Vector3(cx + 0.0155f, y + 0.136f, fz);
        // shaded explicitly rather than by normal: it faces away from the lamp and would
        // otherwise render as a black spike sitting between the lenses
        mb.Tri(fb, fl, ftip, w * 1.35f); mb.Tri(fb, ftip, fr, w * 1.15f);
        mb.Tri(fb, ftip, fl, w * 1.20f); mb.Tri(fb, fr, ftip, w * 1.05f);
        // a central spine rib so the leaf reads as carved, not as a flat card
        mb.Box(new Vector3(cx, y + 0.142f, fz + 0.005f), new Vector3(0.007f, 0.124f, 0.007f), w * 1.25f);

        // cross arm carrying the lenses
        mb.Box(new Vector3(cx, y + 0.092f, cz), new Vector3(0.100f, 0.008f, 0.010f), wd);

        // ---- the spectacles themselves ----
        float lensY = y + 0.122f;
        float lensR = 0.0335f, wire = 0.0046f;
        float sep = 0.0395f;
        Vector3 nrm = new Vector3(0f, 0.30f, -0.954f); // tilted slightly back toward the camera
        mb.Torus(new Vector3(cx - sep, lensY, cz), nrm, lensR, wire, 16, 5, w * 1.25f);
        mb.Torus(new Vector3(cx + sep, lensY, cz), nrm, lensR, wire, 16, 5, w * 1.25f);
        // bridge
        mb.Box(new Vector3(cx, lensY + 0.006f, cz - 0.002f), new Vector3(sep * 2f - lensR * 1.2f, 0.0055f, 0.0055f), Quaternion.Euler(-6f, 0, 0), w * 1.1f);
        mb.Box(new Vector3(cx, lensY - 0.004f, cz - 0.001f), new Vector3(sep * 2f - lensR * 1.5f, 0.004f, 0.004f), Quaternion.Euler(-6f, 0, 0), w * 0.95f);
        // temple arms sweeping back
        mb.Prism(new Vector3(cx - sep - lensR, lensY + 0.004f, cz),
                 new Vector3(cx - sep - lensR - 0.016f, lensY + 0.008f, cz + 0.042f), 0.0035f, 5, w);
        mb.Prism(new Vector3(cx + sep + lensR, lensY + 0.004f, cz),
                 new Vector3(cx + sep + lensR + 0.016f, lensY + 0.008f, cz + 0.042f), 0.0035f, 5, w);
        // The lenses stay OPEN - in the reference you read the wall straight through them.
        // Only a thin crescent catches the lamp along the lower rim of each lens.
        for (int s = -1; s <= 1; s += 2)
        {
            Vector3 c = new Vector3(cx + s * sep, lensY, cz);
            Vector3 n = nrm.normalized;
            Vector3 u = Vector3.Normalize(Vector3.Cross(Vector3.up, n));
            Vector3 v = Vector3.Cross(n, u);
            for (int i = 0; i < 5; i++)
            {
                float a0 = Mathf.Lerp(3.5f, 5.6f, i / 5f), a1 = Mathf.Lerp(3.5f, 5.6f, (i + 1) / 5f);
                Vector3 p0 = c + u * (Mathf.Cos(a0) * lensR) + v * (Mathf.Sin(a0) * lensR);
                Vector3 p1 = c + u * (Mathf.Cos(a1) * lensR) + v * (Mathf.Sin(a1) * lensR);
                Glow.TriGrad(p0 - n * 0.003f, p1 - n * 0.003f,
                             Vector3.Lerp(p0, p1, 0.5f) - n * 0.003f + (c - Vector3.Lerp(p0, p1, 0.5f)).normalized * lensR * 0.42f,
                             C(0x5A4426), C(0x5A4426), Color.black);
            }
        }
        Emit("Spectacles_Stand", mb, MatVC);
    }

    // ---------------------------------------------------------------- LETTER
    static void BuildLetter()
    {
        MB mb = new MB(9401);
        mb.Jitter = 0.012f;
        mb.LampScale = 1f;
        Vector3 c = new Vector3(0.005f, DESK_Y + 0.0035f, 0.510f);
        float hw = 0.104f, hd = 0.098f;
        Quaternion q = Quaternion.Euler(0f, -6.5f, 0f);
        // a 3x3 grid so the sheet can curl slightly at the near corners
        int n = 3;
        Vector3[,] p = new Vector3[n + 1, n + 1];
        for (int i = 0; i <= n; i++)
            for (int j = 0; j <= n; j++)
            {
                float fx = i / (float)n, fz = j / (float)n;
                float lx = Mathf.Lerp(-hw, hw, fx), lz = Mathf.Lerp(-hd, hd, fz);
                float curl = Mathf.Pow(Mathf.Max(0f, 1f - fz * 1.8f), 2f) * 0.006f
                           + Mathf.Pow(Mathf.Abs(fx * 2f - 1f), 3f) * 0.004f;
                p[i, j] = c + q * new Vector3(lx, curl, lz);
            }
        for (int i = 0; i < n; i++)
            for (int j = 0; j < n; j++)
            {
                float u0 = i / (float)n, u1 = (i + 1) / (float)n;
                float v0 = j / (float)n, v1 = (j + 1) / (float)n;
                mb.TriUV(p[i, j], p[i, j + 1], p[i + 1, j + 1], Color.white,
                         new Vector2(u0, v0), new Vector2(u0, v1), new Vector2(u1, v1));
                mb.TriUV(p[i, j], p[i + 1, j + 1], p[i + 1, j], Color.white,
                         new Vector2(u0, v0), new Vector2(u1, v1), new Vector2(u1, v0));
            }
        Emit("Letter_Parchment", mb, MatLetter);
    }

    // ----------------------------------------------------------- INK & QUILL
    static void BuildInkwellQuill()
    {
        MB mb = new MB(9501);
        mb.Jitter = 0.045f;
        // Mirrors SPECTACLES cx about screen centre. The +0.021 on z folds in the manual
        // nudge that had been living as a prefab-instance override.
        float cx = 0.2255f, cz = 0.573f, y = DESK_Y;
        Color glassD = C(0x161E2C);
        Color glassL = C(0x2C3C55);

        // faceted cut-glass inkwell
        mb.Prism(new Vector3(cx, y + 0.001f, cz), new Vector3(cx, y + 0.030f, cz), 0.034f, 0.030f, 8, glassD, glassL, false, false, 0.3f);
        mb.Prism(new Vector3(cx, y + 0.030f, cz), new Vector3(cx, y + 0.040f, cz), 0.030f, 0.019f, 8, glassL, glassL, false, false, 0.3f);
        mb.Prism(new Vector3(cx, y + 0.040f, cz), new Vector3(cx, y + 0.050f, cz), 0.016f, 0.017f, 8, glassD * 1.3f, C(0x101A28), false, true, 0.3f);
        // a highlight facet catching the lamp
        mb.Tri(new Vector3(cx - 0.030f, y + 0.004f, cz - 0.018f), new Vector3(cx - 0.012f, y + 0.004f, cz - 0.032f),
               new Vector3(cx - 0.022f, y + 0.029f, cz - 0.026f), C(0x53698A));
        Glow.Glow(new Vector3(cx - 0.024f, y + 0.020f, cz - 0.028f), EHLight.CamPos, 0.020f, C(0x2E3A4E), 8);

        // ---- quill ----
        Vector3 qa = new Vector3(cx + 0.004f, y + 0.036f, cz + 0.002f);
        Vector3 qb = new Vector3(cx - 0.028f, y + 0.186f, cz + 0.030f);
        Color shaft = C(0xD9C9A6);
        mb.Prism(qa, qb, 0.0032f, 0.0022f, 5, shaft, shaft, true, true, 0f);

        // feather vanes: overlapping flat barbs along the upper shaft
        Vector3 dir = (qb - qa).normalized;
        Vector3 side = Vector3.Normalize(Vector3.Cross(dir, new Vector3(0f, 0f, -1f)));
        Vector3 face = Vector3.Cross(side, dir);
        Color vane = C(0xBFAC86);
        Color vaneD = C(0x8E7E60);
        int barbs = 17;
        for (int i = 0; i < barbs; i++)
        {
            float t0 = Mathf.Lerp(0.30f, 0.985f, i / (float)barbs);
            float t1 = Mathf.Lerp(0.30f, 0.985f, (i + 1.9f) / barbs);
            float env0 = Mathf.Sin(Mathf.Clamp01((t0 - 0.30f) / 0.685f) * Mathf.PI);
            float env1 = Mathf.Sin(Mathf.Clamp01((t1 - 0.30f) / 0.685f) * Mathf.PI);
            Vector3 a0 = Vector3.Lerp(qa, qb, t0);
            Vector3 a1 = Vector3.Lerp(qa, qb, t1);
            float w0 = 0.0165f * env0 + 0.0016f, w1 = 0.0165f * env1 + 0.0016f;
            Color cc = (i % 2 == 0) ? vane : vaneD;
            // left vane
            mb.Tri(a0, a1, a1 - side * w1 + face * 0.0015f, cc);
            mb.Tri(a0, a1 - side * w1 + face * 0.0015f, a0 - side * w0 + face * 0.0015f, cc);
            mb.Tri(a0, a0 - side * w0 - face * 0.0015f, a1 - side * w1 - face * 0.0015f, cc * 0.78f);
            mb.Tri(a0, a1 - side * w1 - face * 0.0015f, a1, cc * 0.78f);
            // right vane, a touch narrower
            float r0 = w0 * 0.62f, r1 = w1 * 0.62f;
            mb.Tri(a0, a0 + side * r0 + face * 0.0015f, a1 + side * r1 + face * 0.0015f, cc * 0.92f);
            mb.Tri(a0, a1 + side * r1 + face * 0.0015f, a1, cc * 0.92f);
            mb.Tri(a0, a1, a1 + side * r1 - face * 0.0015f, cc * 0.72f);
            mb.Tri(a0, a1 + side * r1 - face * 0.0015f, a0 + side * r0 - face * 0.0015f, cc * 0.72f);
        }
        Emit("Inkwell_Quill", mb, MatVC);
    }

    // ------------------------------------------------------------- ANIMATION
    // Play-mode only. Nothing here writes to the baked .mesh assets.
    static void AttachAnimators(GameObject rootGo)
    {
        Transform water = rootGo.transform.Find("Water");
        if (water != null)
        {
            var w = water.gameObject.AddComponent<EHWaterWaves>();
            // Fix_CV: a calmer harbour (was 0.34 / 0.50 / 15 Hz; players found the water "awkward and buggy");
            // Fix_CW: 20/s at High (Fix_CV had 30), scaled down on lower graphics levels by EHMeshAnim (phone heat)
            w.waveHeight = 0.24f;
            w.waveSpeed = 0.42f;
            w.updatesPerSecond = 20f;
            w.falloffDistance = 145f;
            // an animated mesh can never be part of a static batch
            GameObjectUtility.SetStaticEditorFlags(water.gameObject, 0);
        }

        Transform refl = rootGo.transform.Find("Water_Reflections");
        if (refl != null)
        {
            var s = refl.gameObject.AddComponent<EHReflectionShimmer>();
            // Fix_CV: a gentle sway, soft twinkle, and riding the water surface (was 18 Hz, drift 1.5 m);
            // Fix_CW: 30/s at High (Fix_CV had 60), scaled down on lower graphics levels (phone heat)
            s.updatesPerSecond = 30f;
            s.driftSpeed = 0.35f;
            s.driftAmount = 0.35f;
            s.twinkleSpeed = 1.2f;
            s.twinkleDepth = 0.22f;
            if (water != null) s.water = water.GetComponent<EHWaterWaves>();
            GameObjectUtility.SetStaticEditorFlags(refl.gameObject, 0);
        }

        Transform sky = rootGo.transform.Find("Sky_Dome");
        if (sky != null)
        {
            var sp = sky.gameObject.AddComponent<EHPivotSpin>();
            sp.pivot = new Vector3(0f, -6f, 60f);
            sp.degreesPerSecond = 0.10f;
            GameObjectUtility.SetStaticEditorFlags(sky.gameObject, 0);
        }

        // Anything that moves, or is driven by a property block, must leave the static batch.
        Transform ship = rootGo.transform.Find("Ship");
        if (ship != null)
            foreach (var t in ship.GetComponentsInChildren<Transform>(true))
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);

        Transform glow = rootGo.transform.Find("Glow_Layer");
        if (glow != null) GameObjectUtility.SetStaticEditorFlags(glow.gameObject, 0);

        foreach (var mf in rootGo.GetComponentsInChildren<MeshFilter>(true))
            if (mf.GetComponent<EHMeshAnim>() != null || mf.GetComponent<EHSmokePuff>() != null)
                GameObjectUtility.SetStaticEditorFlags(mf.gameObject, 0);

        Log.AppendLine("  animators: water swell, glint shimmer, sky drift, ship bob, ensign, smoke, lamp flicker");
    }

    // ---------------------------------------------------------------- CAMERA
    static void BuildCamera()
    {
        GameObject go = new GameObject(MAP_NAME + "_Cinematic_Cam");
        go.transform.SetParent(Root, false);
        go.transform.localPosition = new Vector3(0f, CAM_Y, 0f);
        go.transform.localRotation = Quaternion.Euler(CAM_PITCH, 0f, 0f);
        Camera cam = go.AddComponent<Camera>();
        cam.fieldOfView = CAM_FOV;
        cam.nearClipPlane = 0.02f;
        cam.farClipPlane = 600f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = SKY_ZENITH;
        cam.depth = -40f;
        cam.enabled = false;   // framing reference only - never renders in game
        Log.AppendLine("  cinematic cam: fov " + CAM_FOV + " pitch " + CAM_PITCH);
    }
}
