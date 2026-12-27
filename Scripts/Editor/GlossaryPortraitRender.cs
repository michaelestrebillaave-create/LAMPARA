using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Lampara.Glossary;

/// <summary>
/// LAMPARA > Glossary > Render Character Portraits (Fix_BU): takes a head-and-shoulders picture of every
/// character's 3D model (the same model, facing and material override the Book's 3D view uses) in a preview scene,
/// on a transparent background, and writes Resources/Glossary/Portraits/Card_{id}.png (256 x 256). The Book's
/// left-hand list shows these in the round portrait next to each name (GlossaryData.LoadCardPortrait); the right-hand
/// page is not touched. Re-run after a character's model changes. No open scene is touched.
/// Only characters with a model of their own get a picture: the ones that share a group's stand-in (the Mentioned
/// Characters all use one generic man, women included) keep their old portrait, as do the ones with a picture of
/// their own (the Talking Head).
/// </summary>
public static class GlossaryPortraitRender
{
    private const string OutDir = "Assets/Resources/Glossary/Portraits";
    private const int Size = 256, SS = 2;

    [MenuItem("LAMPARA/Glossary/Render Character Portraits")]
    public static void Menu() => Debug.Log("[GlossaryPortraitRender] " + Render(null));

    /// <param name="onlyId">Render just this character (null = all).</param>
    public static string Render(string onlyId)
    {
        GlossaryData.ClearCache();
        if (!GlossaryData.Load()) return "glossary data failed to load";
        Directory.CreateDirectory(OutDir);
        var log = new StringBuilder();
        int done = 0, missing = 0;
        foreach (var c in GlossaryData.Database.characters)
        {
            if (!string.IsNullOrEmpty(onlyId) && c.id != onlyId) continue;
            if (!HasOwnModel(c)) { missing++; log.Append(c.id).Append("(no model of its own) "); continue; }
            var prefab = GlossaryModelLibrary.ModelFor(c);
            if (prefab == null) { missing++; log.Append(c.id).Append("(no model) "); continue; }
            string path = $"{OutDir}/Card_{c.id}.png";
            var tex = RenderBust(prefab, GlossaryModelLibrary.MaterialFor(c), GlossaryModelLibrary.FacingYawFor(prefab), out string note);
            if (tex == null) { missing++; log.Append(c.id).Append("(").Append(note).Append(") "); continue; }
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            done++;
        }
        AssetDatabase.Refresh();
        foreach (var f in Directory.GetFiles(OutDir, "Card_*.png")) Import(f.Replace('\\', '/'));
        AssetDatabase.SaveAssets();
        return $"rendered {done}, skipped {missing}: {log}";
    }

    /// <summary>True when the model library lists this character by id (its own model, not its group's).</summary>
    private static bool HasOwnModel(CharacterEntry c)
    {
        var library = GlossaryModelLibrary.Instance;
        if (library == null) return false;
        foreach (var e in library.characters)
            if (e != null && e.HasModel && string.Equals(e.id, c.id, System.StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    private static Texture2D RenderBust(GameObject prefab, Material overrideMat, float facingYaw, out string note)
    {
        note = "";
        var scene = EditorSceneManager.NewPreviewScene();
        try
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.Euler(0f, facingYaw, 0f));
            foreach (var mb in go.GetComponentsInChildren<MonoBehaviour>(true)) mb.enabled = false;
            var rs = go.GetComponentsInChildren<Renderer>(true);
            if (rs.Length == 0) { note = "no renderers"; return null; }
            if (overrideMat != null)
                foreach (var r in rs)
                {
                    var mats = r.sharedMaterials;
                    for (int i = 0; i < mats.Length; i++) mats[i] = overrideMat;
                    r.sharedMaterials = mats;
                }
            Bounds b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            float height = b.size.y;

            // the head: the Humanoid head bone (found up the hierarchy, like the Tutorial camera); else the top of the mesh
            Vector3 head;
            Transform headBone = null;
            for (Transform t = go.transform; t != null && headBone == null; t = t.parent)
            {
                var a = t.GetComponent<Animator>();
                if (a != null && a.avatar != null && a.avatar.isHuman) headBone = a.GetBoneTransform(HumanBodyBones.Head);
            }
            if (headBone == null)
            {
                var a = go.GetComponentInChildren<Animator>(true);
                if (a != null && a.avatar != null && a.avatar.isHuman) headBone = a.GetBoneTransform(HumanBodyBones.Head);
            }
            if (headBone != null) head = headBone.position;
            else { head = new Vector3(b.center.x, b.max.y - 0.14f * height, b.center.z); note = "no head bone, estimated"; }

            // a bust: the head and the top of the chest. The window is ~0.26 of the character's height, centred a
            // little below the head so the face sits in the upper half and the shoulders are in.
            // (the Head bone sits at the neck: the face is ~0.04 of the height above it, the crown ~0.09)
            float window = Mathf.Max(0.33f * height, 0.29f);
            Vector3 focus = head + Vector3.down * (0.005f * height);
            Vector3 front = go.transform.forward;

            var camGo = new GameObject("PortraitCam");
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(camGo, scene);
            var cam = camGo.AddComponent<Camera>();
            cam.scene = scene;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            cam.fieldOfView = 24f;
            cam.aspect = 1f;
            float dist = (window * 0.5f) / Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            cam.transform.position = focus + front * dist;
            cam.transform.LookAt(focus);
            cam.nearClipPlane = 0.02f; cam.farClipPlane = dist + height * 2f;

            AddLight(scene, "Key", new Vector3(30f, 150f, 0f), new Color(1f, 0.88f, 0.7f), 1.25f);
            AddLight(scene, "Fill", new Vector3(15f, -60f, 0f), new Color(0.9f, 0.85f, 0.8f), 0.55f);
            AddLight(scene, "Top", new Vector3(75f, 0f, 0f), new Color(1f, 0.95f, 0.85f), 0.3f);

            var rt = new RenderTexture(Size * SS, Size * SS, 24, RenderTextureFormat.ARGB32) { antiAliasing = 8 };
            cam.targetTexture = rt;
            cam.Render();
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var big = new Texture2D(Size * SS, Size * SS, TextureFormat.RGBA32, false);
            big.ReadPixels(new Rect(0, 0, Size * SS, Size * SS), 0, 0);
            big.Apply();
            RenderTexture.active = prev;
            cam.targetTexture = null;
            rt.Release(); Object.DestroyImmediate(rt);

            // halve it (2x2 average) for smooth edges, keeping the alpha
            var small = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
            var src = big.GetPixels();
            var dst = new Color[Size * Size];
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    Color s = src[(2 * y) * Size * 2 + 2 * x] + src[(2 * y) * Size * 2 + 2 * x + 1] + src[(2 * y + 1) * Size * 2 + 2 * x] + src[(2 * y + 1) * Size * 2 + 2 * x + 1];
                    dst[y * Size + x] = s * 0.25f;
                }
            small.SetPixels(dst);
            small.Apply();
            Object.DestroyImmediate(big);
            return small;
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

    private static void Import(string path)
    {
        var ti = AssetImporter.GetAtPath(path) as TextureImporter;
        if (ti == null) return;
        bool changed = ti.textureType != TextureImporterType.Sprite || ti.mipmapEnabled || !ti.alphaIsTransparency || ti.maxTextureSize != 256;
        if (changed)
        {
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.mipmapEnabled = false;
            ti.alphaIsTransparency = true;
            ti.maxTextureSize = 256;
            ti.filterMode = FilterMode.Bilinear;
            ti.SaveAndReimport();
        }
    }
}
