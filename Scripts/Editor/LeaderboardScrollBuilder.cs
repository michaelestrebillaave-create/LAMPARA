using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Lampara.Achievements;
using Lampara.Lobby;

/// <summary>
/// Builds the Lobby leaderboard scroll as ordinary UI, saves it as a prefab and puts it in LobbyScene, so its look can
/// be edited in the editor (LeaderboardScroll only moves the pieces and fills in the names).
///
/// The look follows the Lobby's other panels (Logros, Quest Map): the red title ribbon, framed parchment cards with
/// medals, dark ink on warm parchment, and some depth - drop shadows, turned rolls with brass bands, aged edges.
///
/// LAMPARA > Lobby > Build Leaderboard Scroll: makes whatever is missing (textures, prefab, the instance in LobbyScene)
/// and never overwrites them. "Rebuild ... (overwrite)" replaces the prefab (asks first). "Redraw ... Textures"
/// rewrites the drawn PNGs in place. Textures: Assets/Game Assets/UI/LeaderboardScroll (replace any PNG with real art,
/// same name, and the prefab keeps using it).
/// </summary>
public static class LeaderboardScrollBuilder
{
    const string TexDir = "Assets/Game Assets/UI/LeaderboardScroll";
    const string PrefabPath = "Assets/Game Prefabs/LeaderboardScroll.prefab";
    const string LobbyPath = "Assets/Scenes/LobbyScene.unity";

    // shape (the component gets the same numbers)
    const float OpenWidth = 760f, RollGap = 64f, RollInset = 30f;
    const float SheetH = 870f, RollW = 64f, RollH = 906f;
    static readonly Color PointsInk = new Color(0.36f, 0.12f, 0.06f);

    [MenuItem("LAMPARA/Lobby/Build Leaderboard Scroll")]
    public static void Build() => Log(Run(false));

    [MenuItem("LAMPARA/Lobby/Redraw Leaderboard Scroll Textures")]
    public static void Redraw()
    {
        if (!EditorUtility.DisplayDialog("Redraw the scroll textures?",
                "Overwrites the drawn PNGs in " + TexDir + " (same files, so the prefab keeps them).", "Redraw", "Cancel")) return;
        Log(RedrawTextures());
    }

    [MenuItem("LAMPARA/Lobby/Rebuild Leaderboard Scroll Prefab (overwrite)")]
    public static void Rebuild()
    {
        if (!EditorUtility.DisplayDialog("Rebuild the leaderboard scroll?",
                "This replaces " + PrefabPath + " with a fresh one. Changes made to the prefab are lost.", "Rebuild", "Cancel")) return;
        Log(Run(true));
    }

    static void Log(string s) => Debug.Log("[LeaderboardScrollBuilder] " + s);

    /// <summary>Makes what is missing. Returns what it did.</summary>
    public static string Run(bool overwritePrefab)
    {
        var sb = new System.Text.StringBuilder();
        var art = AchievementArt.Instance;
        if (art == null) return "AchievementArt not found";
        EnsureTextures(sb);

        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (prefab == null || overwritePrefab)
        {
            var root = BuildHierarchy(art);
            prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            sb.AppendLine((overwritePrefab ? "rebuilt " : "made ") + PrefabPath);
        }
        else sb.AppendLine("prefab exists, kept");

        var lobby = SceneManager.GetSceneByPath(LobbyPath);
        bool opened = !lobby.isLoaded;
        if (!opened && lobby.isDirty) return sb + "LobbyScene is open with unsaved changes: save it, then run this again";
        if (opened) lobby = EditorSceneManager.OpenScene(LobbyPath, OpenSceneMode.Additive);
        try
        {
            bool has = false;
            foreach (var r in lobby.GetRootGameObjects()) if (r.GetComponentInChildren<LeaderboardScroll>(true) != null) has = true;
            if (!has)
            {
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, lobby);
                inst.name = "LeaderboardScroll";
                PlaceUnderBorder(inst, lobby);
                EditorSceneManager.MarkSceneDirty(lobby);
                EditorSceneManager.SaveScene(lobby);
                sb.AppendLine("added to LobbyScene (root: LeaderboardScroll) and saved");
            }
            else sb.AppendLine("LobbyScene already has it");
        }
        finally { if (opened) EditorSceneManager.CloseScene(lobby, true); }
        return sb.ToString();
    }

    /// <summary>Puts the scroll inside the Lobby's canvas just under its border (UniversalBG), so the border is drawn
    /// over the scroll while the menu buttons stay under it and the Quest Map, loading screen and book stay above.</summary>
    public static bool PlaceUnderBorder(GameObject scroll, Scene lobby)
    {
        Transform border = null;
        foreach (var r in lobby.GetRootGameObjects())
        {
            var t = r.transform.Find("UniversalBG");
            if (t != null && t.GetComponentInParent<Canvas>() != null) { border = t; break; }
        }
        if (border == null) return false;
        Undo.SetTransformParent(scroll.transform, border.parent, "Put the leaderboard scroll under the Lobby border");
        scroll.transform.SetSiblingIndex(border.GetSiblingIndex());   // just before the border = drawn under it
        var rt = (RectTransform)scroll.transform;
        Undo.RecordObject(rt, "Stretch the leaderboard scroll");
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
        rt.localScale = Vector3.one;
        var canvas = scroll.GetComponent<Canvas>();
        if (canvas != null) { Undo.RecordObject(canvas, "Scroll canvas follows the Lobby order"); canvas.overrideSorting = false; }
        return true;
    }

    // ── textures ──

    static (string name, Texture2D tex, bool sprite)[] Drawn() => new (string, Texture2D, bool)[] {
        ("RollPaper", LeaderboardScrollSprites.RollPaper, false),
        ("RollShade", LeaderboardScrollSprites.RollShade.texture, true),
        ("RodEnd", LeaderboardScrollSprites.RodEnd.texture, true),
        ("Knob", LeaderboardScrollSprites.Knob.texture, true),
        ("Band", LeaderboardScrollSprites.Band.texture, true),
        ("CurlShadow", LeaderboardScrollSprites.CurlShadow.texture, true),
        ("PaperAge", LeaderboardScrollSprites.Age.texture, true),
        ("Arrow", Lampara.FX.FXSprites.Arrow.texture, true),
        ("Seal", Lampara.Glossary.HaloSprites.Dot.texture, true),
    };

    static void EnsureTextures(System.Text.StringBuilder sb)
    {
        Directory.CreateDirectory(TexDir);
        foreach (var d in Drawn()) Save(d.name, d.tex, d.sprite, sb, overwrite: false);
        AssetDatabase.Refresh();
    }

    /// <summary>Writes the drawn textures over the existing PNGs (same asset, same GUID).</summary>
    public static string RedrawTextures()
    {
        var sb = new System.Text.StringBuilder();
        foreach (var d in Drawn()) if (d.name != "Arrow" && d.name != "Seal") Save(d.name, d.tex, d.sprite, sb, overwrite: true);
        return sb.ToString();
    }

    static void Save(string name, Texture2D tex, bool sprite, System.Text.StringBuilder sb, bool overwrite)
    {
        string path = TexDir + "/" + name + ".png";
        bool exists = File.Exists(path);
        if (exists && !overwrite) return;   // keep art someone put there
        File.WriteAllBytes(path, Readable(tex).EncodeToPNG());
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        if (!exists)
        {
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.textureType = sprite ? TextureImporterType.Sprite : TextureImporterType.Default;
            if (sprite) imp.spriteImportMode = SpriteImportMode.Single;
            imp.wrapMode = sprite ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            imp.alphaIsTransparency = true;
            imp.mipmapEnabled = !sprite;
            imp.SaveAndReimport();
        }
        sb.AppendLine((exists ? "redrew " : "texture ") + path);
    }

    /// <summary>The code-drawn textures are made non-readable to save memory: copy one through a render texture.</summary>
    static Texture2D Readable(Texture2D src)
    {
        var rt = RenderTexture.GetTemporary(src.width, src.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        Graphics.Blit(src, rt);
        var prev = RenderTexture.active;
        RenderTexture.active = rt;
        var copy = new Texture2D(src.width, src.height, TextureFormat.RGBA32, false);
        copy.ReadPixels(new UnityEngine.Rect(0, 0, src.width, src.height), 0, 0);
        copy.Apply();
        RenderTexture.active = prev;
        RenderTexture.ReleaseTemporary(rt);
        return copy;
    }

    static Sprite Spr(string name) => AssetDatabase.LoadAssetAtPath<Sprite>(TexDir + "/" + name + ".png");
    static Texture2D Tex(string name) => AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + "/" + name + ".png");

    // ── helpers ──

    static RectTransform Rect(string name, Transform parent, Vector2 anchor, Vector2 pivot, Vector2 size, Vector2 pos)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = 5;
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = pivot;
        rt.sizeDelta = size;
        rt.anchoredPosition = pos;
        return rt;
    }

    static Image Img(string name, Transform parent, Sprite sprite, Color color, Vector2 anchor, Vector2 pivot, Vector2 size, Vector2 pos, bool raycast = false)
    {
        var rt = Rect(name, parent, anchor, pivot, size, pos);
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        img.raycastTarget = raycast;
        return img;
    }

    static Image Sliced(string name, Transform parent, Sprite sprite, Color color, float ppu)
    {
        var img = Img(name, parent, sprite, color, Vector2.zero, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        img.type = Image.Type.Sliced;
        img.pixelsPerUnitMultiplier = ppu;
        StretchIn(img.rectTransform, 0, 0, 0, 0);
        return img;
    }

    static void StretchIn(RectTransform rt, float l, float t, float r, float b)
    {
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(l, b); rt.offsetMax = new Vector2(-r, -t);
    }

    static TextMeshProUGUI Text(string name, Transform parent, string text, float size, Color color, TextAlignmentOptions align, bool light = false)
    {
        var t = AchievementUI.NewText(name, parent, text, size, color, light);
        t.alignment = align;
        t.raycastTarget = false;
        t.enableAutoSizing = false;
        t.overflowMode = TextOverflowModes.Ellipsis;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        return t;
    }

    static void TopBand(RectTransform rt, float top, float height, float inset = 0f)
    {
        rt.anchorMin = new Vector2(0f, 1f); rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.offsetMin = new Vector2(inset, -top - height); rt.offsetMax = new Vector2(-inset, -top);
    }

    static void LeftBox(RectTransform rt, float left, float width)
    {
        rt.anchorMin = new Vector2(0f, 0f); rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 0.5f);
        rt.offsetMin = new Vector2(left, 0f); rt.offsetMax = new Vector2(left + width, 0f);
    }

    static void Between(RectTransform rt, float left, float right)
    {
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(left, 0f); rt.offsetMax = new Vector2(-right, 0f);
    }

    static void RightBox(RectTransform rt, float right, float width)
    {
        rt.anchorMin = new Vector2(1f, 0f); rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(1f, 0.5f);
        rt.sizeDelta = new Vector2(width, 0f); rt.anchoredPosition = new Vector2(-right, 0f);
    }

    static Image Shadow(string name, Transform parent, Sprite glow, Vector2 anchor, Vector2 pivot, Vector2 size, Vector2 pos, float alpha)
    {
        var img = Img(name, parent, glow, new Color(0f, 0f, 0f, alpha), anchor, pivot, size, pos);
        img.type = Image.Type.Sliced;
        img.pixelsPerUnitMultiplier = 0.6f;
        return img;
    }

    static RectTransform Roll(string name, Transform parent, float x, AchievementArt art)
    {
        var roll = Rect(name, parent, new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(RollW, RollH), new Vector2(x, 0f));
        var shadow = Shadow("Shadow", roll, art.glow, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(RollW + 46f, RollH + 70f), new Vector2(-10f, -16f), 0.55f);
        // rod ends and gold knobs, top and bottom
        Img("RodTop", roll, Spr("RodEnd"), Color.white, new Vector2(0.5f, 1f), new Vector2(0.5f, 0f), new Vector2(26f, 30f), Vector2.zero);
        Img("KnobTop", roll, Spr("Knob"), Color.white, new Vector2(0.5f, 1f), new Vector2(0.5f, 0f), new Vector2(58f, 38f), new Vector2(0f, 24f));
        Img("RodBottom", roll, Spr("RodEnd"), Color.white, new Vector2(0.5f, 0f), new Vector2(0.5f, 1f), new Vector2(26f, 30f), Vector2.zero);
        Img("KnobBottom", roll, Spr("Knob"), Color.white, new Vector2(0.5f, 0f), new Vector2(0.5f, 1f), new Vector2(58f, 38f), new Vector2(0f, -24f));
        var paper = Rect("Paper", roll, Vector2.zero, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        StretchIn(paper, 0, 0, 0, 0);
        var raw = paper.gameObject.AddComponent<RawImage>();
        raw.texture = Tex("RollPaper");
        raw.raycastTarget = false;
        // brass bands near each end
        Img("BandTop", roll, Spr("Band"), Color.white, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(RollW + 4f, 16f), new Vector2(0f, -14f));
        Img("BandBottom", roll, Spr("Band"), Color.white, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(RollW + 4f, 16f), new Vector2(0f, 14f));
        var shade = Img("Shade", roll, Spr("RollShade"), Color.white, Vector2.zero, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        StretchIn(shade.rectTransform, 0, 0, 0, 0);
        return roll;
    }

    // ── the scroll ──

    static GameObject BuildHierarchy(AchievementArt art)
    {
        if (Board("LB_Board") != null) return BuildBoard(art);   // Fix_DT: the Honour Board (Codex's T-013 sprites)
        var root = new GameObject("LeaderboardScroll", typeof(RectTransform));
        root.layer = 5;
        var canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 30;   // over the Lobby menu; steps aside (fades) while a panel or the loading screen is up
        var scaler = root.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 1f;
        root.AddComponent<GraphicRaycaster>();
        var scroll = root.AddComponent<LeaderboardScroll>();

        var catcher = Img("Catcher", root.transform, null, new Color(0f, 0f, 0f, 0f), Vector2.zero, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, true);
        StretchIn(catcher.rectTransform, 0, 0, 0, 0);
        catcher.raycastTarget = false;

        var anchor = Rect("Anchor", root.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), Vector2.zero, Vector2.zero);

        // shadow under the unrolled sheet (sized with it at runtime)
        var sheetShadow = Shadow("SheetShadow", anchor, art.glow, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(RollGap + 60f, SheetH + 70f), new Vector2(-RollInset + 10f, -20f), 0.6f);

        // the sheet: a mask that widens from the right roll to the left roll, with the parchment fixed inside it
        var mask = Rect("SheetMask", anchor, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(RollGap, SheetH), new Vector2(-RollInset, 0f));
        mask.gameObject.AddComponent<RectMask2D>();
        float paperW = OpenWidth + RollGap;
        var paperImg = Img("Paper", mask, art.cardFill, new Color(0.97f, 0.9f, 0.76f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(paperW, SheetH), Vector2.zero);
        paperImg.type = Image.Type.Sliced;
        paperImg.pixelsPerUnitMultiplier = 0.8f;
        var paper = paperImg.rectTransform;
        // age, light from above, and the paper's edges
        var agedImg = Img("Age", paper, Spr("PaperAge"), Color.white, Vector2.zero, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        StretchIn(agedImg.rectTransform, 0, 0, 0, 0);
        if (art.wash != null)
        {
            var light = Img("TopLight", paper, art.wash, new Color(1f, 1f, 1f, 0.5f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(paperW * 0.85f, 360f), new Vector2(0f, 30f));
            light.type = Image.Type.Sliced;
        }
        foreach (var (n, isTop) in new[] { ("EdgeTop", true), ("EdgeBottom", false) })
        {
            var edge = Img(n, paper, null, new Color(0.3f, 0.17f, 0.06f, 0.55f), new Vector2(0.5f, isTop ? 1f : 0f), new Vector2(0.5f, isTop ? 1f : 0f), new Vector2(0f, 3f), Vector2.zero);
            edge.rectTransform.anchorMin = new Vector2(0f, isTop ? 1f : 0f); edge.rectTransform.anchorMax = new Vector2(1f, isTop ? 1f : 0f);
            edge.rectTransform.sizeDelta = new Vector2(0f, 3f);
        }

        // content, inside the part of the paper that shows between the rolls when open
        var content = Rect("Content", paper, Vector2.zero, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        StretchIn(content, RollGap * 0.5f + 34f, 22f, RollGap * 0.5f + 34f, 24f);

        // title ribbon, as on the Logros panel: the sprite at its own shape (760x228 there, 540x162 here) and the
        // Logros insets scaled to it, so both lines sit inside the red band; auto-size keeps long words inside
        var ribbon = Img("TitleRibbon", content, art.titleRibbon, Color.white, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(540f, 162f), Vector2.zero);
        var title = Text("Title", ribbon.rectTransform, "Clasificación", 50f, art.gold, TextAlignmentOptions.Center, light: true);
        StretchIn(title.rectTransform, 107f, 21f, 107f, 82f);
        title.enableAutoSizing = true; title.fontSizeMin = 30f; title.fontSizeMax = 50f;
        title.overflowMode = TextOverflowModes.Overflow;
        var subtitle = Text("Subtitle", ribbon.rectTransform, "Leaderboard", 23f, art.parchmentText, TextAlignmentOptions.Center, light: true);
        subtitle.fontStyle = FontStyles.Italic;
        StretchIn(subtitle.rectTransform, 128f, 75f, 128f, 55f);
        subtitle.enableAutoSizing = true; subtitle.fontSizeMin = 18f; subtitle.fontSizeMax = 23f;
        subtitle.overflowMode = TextOverflowModes.Overflow;
        var caption = Text("Caption", content, "The top ten by points", 26f, art.inkSoft, TextAlignmentOptions.Center);
        caption.fontStyle = FontStyles.Italic;
        caption.overflowMode = TextOverflowModes.Overflow;
        TopBand(caption.rectTransform, 158f, 44f);
        var rule = Img("Rule", content, null, art.goldRule, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(460f, 2f), new Vector2(0f, -202f));
        if (art.diamond != null)
        {
            Img("DiamondL", content, art.diamond, Color.white, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(22f, 22f), new Vector2(-240f, -203f));
            Img("DiamondR", content, art.diamond, Color.white, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(22f, 22f), new Vector2(240f, -203f));
        }

        // the list
        var listRt = Rect("List", content, Vector2.zero, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        StretchIn(listRt, 0f, 222f, 0f, 124f);
        var sr = listRt.gameObject.AddComponent<ScrollRect>();
        sr.horizontal = false;
        sr.movementType = ScrollRect.MovementType.Elastic;
        sr.scrollSensitivity = 40f;
        var viewport = Rect("Viewport", listRt, Vector2.zero, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        StretchIn(viewport, 0, 0, 0, 0);
        viewport.gameObject.AddComponent<RectMask2D>().softness = new Vector2Int(0, 18);
        var vpImg = viewport.gameObject.AddComponent<Image>();
        vpImg.color = new Color(0f, 0f, 0f, 0f);
        sr.viewport = viewport;
        var rowsRt = Rect("Rows", viewport, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, Vector2.zero);
        rowsRt.anchorMin = new Vector2(0f, 1f); rowsRt.anchorMax = new Vector2(1f, 1f);
        rowsRt.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        var vlg = rowsRt.gameObject.AddComponent<VerticalLayoutGroup>();
        vlg.childControlWidth = vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true; vlg.childForceExpandHeight = false;
        vlg.spacing = 6f;
        vlg.padding = new RectOffset(4, 4, 4, 8);
        sr.content = rowsRt;

        // ranks 1-3: framed cards with the medal, as on the Logros panel
        var top = Rect("TopRowTemplate", rowsRt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, 88f), Vector2.zero);
        var tle = top.gameObject.AddComponent<LayoutElement>();
        tle.preferredHeight = tle.minHeight = 88f;
        Sliced("Card", top, art.cardFill, Color.white, 1.2f);
        var thl = Sliced("Highlight", top, null, new Color(art.goldRule.r, art.goldRule.g, art.goldRule.b, 0.25f), 1f);
        StretchIn(thl.rectTransform, 8, 8, 8, 8);
        thl.gameObject.SetActive(false);
        Sliced("Frame", top, art.cardFrame, Color.white, 4.4f);
        var medal = Img("Medal", top, art.medalGold, Color.white, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(66f, 66f), new Vector2(54f, 0f));
        medal.preserveAspect = true;
        var trank = Text("Rank", top, "1", 30f, art.ink, TextAlignmentOptions.Center);
        LeftBox(trank.rectTransform, 22f, 64f);
        var tname = Text("Name", top, "username", 40f, art.ink, TextAlignmentOptions.MidlineLeft);
        Between(tname.rectTransform, 104f, 200f);
        var tpts = Text("Points", top, "0", 40f, PointsInk, TextAlignmentOptions.MidlineRight);
        RightBox(tpts.rectTransform, 30f, 180f);

        // ranks 4+: plain rows
        var row = Rect("RowTemplate", rowsRt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, 58f), Vector2.zero);
        var le = row.gameObject.AddComponent<LayoutElement>();
        le.preferredHeight = le.minHeight = 58f;
        var hl = Sliced("Highlight", row, null, new Color(art.goldRule.r, art.goldRule.g, art.goldRule.b, 0.22f), 1f);
        hl.gameObject.SetActive(false);
        var rank = Text("Rank", row, "4", 32f, art.inkSoft, TextAlignmentOptions.MidlineRight);
        LeftBox(rank.rectTransform, 12f, 64f);
        if (art.diamond != null) Img("Diamond", row, art.diamond, Color.white, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(16f, 16f), new Vector2(92f, 0f));
        var name = Text("Name", row, "username", 34f, art.ink, TextAlignmentOptions.MidlineLeft);
        Between(name.rectTransform, 112f, 200f);
        var pts = Text("Points", row, "0", 34f, PointsInk, TextAlignmentOptions.MidlineRight);
        RightBox(pts.rectTransform, 30f, 180f);
        var div = Img("Divider", row, null, new Color(art.goldRule.r, art.goldRule.g, art.goldRule.b, 0.5f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 2f), Vector2.zero);
        div.rectTransform.anchorMin = new Vector2(0.03f, 0f); div.rectTransform.anchorMax = new Vector2(0.97f, 0f);
        div.rectTransform.sizeDelta = new Vector2(0f, 2f);

        var status = Text("Status", content, "", 30f, art.inkSoft, TextAlignmentOptions.Center);
        status.fontStyle = FontStyles.Italic;
        status.textWrappingMode = TextWrappingModes.Normal;
        StretchIn(status.rectTransform, 20f, 280f, 20f, 300f);

        // the player's own row, pinned at the foot: a framed gold card with the rank on a seal
        var you = Rect("YouRow", content, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero, Vector2.zero);
        you.anchorMin = new Vector2(0f, 0f); you.anchorMax = new Vector2(1f, 0f);
        you.pivot = new Vector2(0.5f, 0f);
        you.sizeDelta = new Vector2(0f, 104f); you.anchoredPosition = new Vector2(0f, 2f);
        Sliced("Card", you, art.cardFill, Color.white, 1.2f);
        var wash = Sliced("Wash", you, null, new Color(art.goldRule.r, art.goldRule.g, art.goldRule.b, 0.3f), 1f);
        StretchIn(wash.rectTransform, 8, 8, 8, 8);
        Sliced("Frame", you, art.cardFrame, Color.white, 4.4f);
        var seal = Img("Seal", you, art.badgeSeal != null ? art.badgeSeal : Spr("Seal"), art.badgeSeal != null ? Color.white : new Color(0.6f, 0.1f, 0.08f),
                       new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(84f, 84f), new Vector2(62f, 0f));
        seal.preserveAspect = true;
        var yRank = Text("Rank", you, "#-", 28f, art.parchmentText, TextAlignmentOptions.Center, light: true);
        LeftBox(yRank.rectTransform, 20f, 84f);
        var yName = Text("Name", you, "You", 34f, art.ink, TextAlignmentOptions.BottomLeft);
        yName.rectTransform.anchorMin = new Vector2(0f, 0.5f); yName.rectTransform.anchorMax = new Vector2(1f, 1f);
        yName.rectTransform.offsetMin = new Vector2(120f, -10f); yName.rectTransform.offsetMax = new Vector2(-200f, 0f);
        var yOf = Text("Of", you, "", 22f, art.inkSoft, TextAlignmentOptions.TopLeft);
        yOf.fontStyle = FontStyles.Italic;
        yOf.rectTransform.anchorMin = new Vector2(0f, 0f); yOf.rectTransform.anchorMax = new Vector2(1f, 0.5f);
        yOf.rectTransform.offsetMin = new Vector2(120f, 4f); yOf.rectTransform.offsetMax = new Vector2(-200f, -8f);
        var yPts = Text("Points", you, "", 40f, PointsInk, TextAlignmentOptions.MidlineRight);
        RightBox(yPts.rectTransform, 30f, 180f);

        // the curl shadows go over the paper at both rolls
        var curlL = Img("CurlShadowLeft", mask, Spr("CurlShadow"), Color.white, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(64f, SheetH), Vector2.zero);
        var curlR = Img("CurlShadowRight", mask, Spr("CurlShadow"), Color.white, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(64f, SheetH), Vector2.zero);
        curlR.rectTransform.localScale = new Vector3(-1f, 1f, 1f);

        // the rolls (right one stays at the edge, left one travels)
        var rightRoll = Roll("RightRoll", anchor, -RollInset, art);
        var leftRoll = Roll("LeftRoll", anchor, -RollInset - RollGap, art);

        // arrow tab, shown while rolled up
        var tab = Rect("Tab", anchor, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(110f, 190f), new Vector2(-RollInset - RollGap - 20f, 0f));
        var tabGlow = Img("Glow", tab, art.glow, new Color(1f, 0.78f, 0.35f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(150f, 150f), new Vector2(0f, 24f));
        tabGlow.type = Image.Type.Sliced;
        var pill = Img("Pill", tab, art.pill, Color.white, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(86f, 86f), new Vector2(0f, 24f));
        pill.type = Image.Type.Sliced;
        var arrow = Img("Arrow", tab, Spr("Arrow"), art.gold, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(58f, 58f), new Vector2(-4f, 24f));
        arrow.rectTransform.localEulerAngles = new Vector3(0f, 0f, 180f);   // points left: pull me out
        var tabLabel = Text("Label", tab, "Leaderboard", 24f, art.parchmentText, TextAlignmentOptions.Center, light: true);
        tabLabel.rectTransform.anchorMin = new Vector2(0.5f, 0f); tabLabel.rectTransform.anchorMax = new Vector2(0.5f, 0f);
        tabLabel.rectTransform.pivot = new Vector2(0.5f, 0f); tabLabel.rectTransform.sizeDelta = new Vector2(180f, 34f); tabLabel.rectTransform.anchoredPosition = new Vector2(0f, 12f);
        tabLabel.overflowMode = TextOverflowModes.Overflow;

        // wax seal with the player's rank
        var rankSeal = Rect("RankSeal", anchor, new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(84f, 84f), new Vector2(-RollInset - RollGap, 300f));
        var sealImg = Img("Seal", rankSeal, art.badgeSeal != null ? art.badgeSeal : Spr("Seal"), art.badgeSeal != null ? Color.white : new Color(0.6f, 0.1f, 0.08f),
                          Vector2.zero, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        StretchIn(sealImg.rectTransform, 0, 0, 0, 0);
        sealImg.preserveAspect = true;
        var sealText = Text("Rank", rankSeal, "#-", 26f, art.parchmentText, TextAlignmentOptions.Center, light: true);
        StretchIn(sealText.rectTransform, 0, 0, 0, 2);

        // what the finger holds: the left roll, and the tab while rolled up
        var grip = Img("Grip", anchor, null, new Color(0f, 0f, 0f, 0f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(200f, RollH + 80f), new Vector2(-RollInset - RollGap, 0f), true);
        grip.gameObject.AddComponent<LeaderboardScrollHandle>().scroll = scroll;

        // wire the component
        scroll.anchor = anchor;
        scroll.leftRoll = leftRoll; scroll.rightRoll = rightRoll;
        scroll.leftRollPaper = leftRoll.Find("Paper").GetComponent<RawImage>();
        scroll.rightRollPaper = rightRoll.Find("Paper").GetComponent<RawImage>();
        scroll.sheetMask = mask; scroll.paper = paper; scroll.sheetShadow = sheetShadow.rectTransform;
        scroll.tab = tab; scroll.arrow = arrow.rectTransform; scroll.tabGlow = tabGlow;
        scroll.rankSeal = rankSeal; scroll.rankSealText = sealText;
        scroll.catcher = catcher; scroll.grip = grip.rectTransform;
        scroll.list = sr; scroll.topRowTemplate = top; scroll.rowTemplate = row; scroll.statusText = status; scroll.youRow = you;
        scroll.titleText = title; scroll.subtitleText = subtitle;
        scroll.medals = new[] { art.medalGold, art.medalSilver, art.medalBronze };
        scroll.openWidth = OpenWidth; scroll.rollGap = RollGap; scroll.rollInset = RollInset;
        return root;
    }

    // ── the Honour Board (Fix_DT): a dark wooden board hung on two chains that slides in from the right edge ──

    const string BoardDir = "Assets/Game UI/LeaderboardBoard";
    const float BoardW = 700f, BoardH = 960f, BoardInset = 6f, BoardPad = 60f;   // the wood tucks under the Lobby border (no gap at 16:9 or 20:9)
    static Sprite Board(string name) => AssetDatabase.LoadAssetAtPath<Sprite>(BoardDir + "/" + name + ".png");
    static readonly Color Cream = new Color32(0xF3, 0xE8, 0xCF, 255), SoftCream = new Color32(0xC9, 0xB4, 0x8A, 255);
    static readonly Color BoardGold = new Color32(0xE8, 0xC7, 0x66, 255), BoardInk = new Color32(0x3A, 0x28, 0x1A, 255), BoardInkSoft = new Color32(0x5E, 0x45, 0x24, 255);

    static TextMeshProUGUI BText(string name, Transform parent, string text, float size, Color color, TextAlignmentOptions align, bool light)
    {
        var t = Text(name, parent, text, size, color, align, light);
        t.overflowMode = TextOverflowModes.Overflow;   // a box shorter than the line height would drop the text (TMP)
        return t;
    }

    static GameObject BuildBoard(AchievementArt art)
    {
        var root = new GameObject("LeaderboardScroll", typeof(RectTransform));
        root.layer = 5;
        var canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 30;
        var scaler = root.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 1f;
        root.AddComponent<GraphicRaycaster>();
        var scroll = root.AddComponent<LeaderboardScroll>();

        var catcher = Img("Catcher", root.transform, null, new Color(0f, 0f, 0f, 0f), Vector2.zero, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, true);
        StretchIn(catcher.rectTransform, 0, 0, 0, 0);
        catcher.raycastTarget = false;

        var anchor = Rect("Anchor", root.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), Vector2.zero, Vector2.zero);
        var sheetShadow = Shadow("SheetShadow", anchor, art.glow, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(BoardW + 60f, BoardH + 70f), new Vector2(-BoardInset + 10f, -20f), 0.4f);

        // the board: a mask from the open edge to the screen edge; the board hangs from the mask's left edge, so it slides in
        var mask = Rect("SheetMask", anchor, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(BoardW, BoardH), new Vector2(-BoardInset, 0f));
        mask.gameObject.AddComponent<RectMask2D>();
        var boardImg = Img("Paper", mask, Board("LB_Board"), Color.white, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(BoardW, BoardH), Vector2.zero);
        boardImg.type = Image.Type.Sliced;
        boardImg.pixelsPerUnitMultiplier = 1052f / BoardW;
        var paper = boardImg.rectTransform;

        float cw = BoardW - 2f * BoardPad;     // content width
        var content = Rect("Content", paper, Vector2.zero, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        StretchIn(content, BoardPad, 52f, BoardPad, 52f);

        // title plaque, caption and rule
        var plaque = Img("TitleRibbon", content, Board("LB_TitlePlaque"), Color.white, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(500f, 134f), Vector2.zero);
        plaque.preserveAspect = true;
        var title = BText("Title", plaque.rectTransform, "Clasificación", 44f, BoardGold, TextAlignmentOptions.Center, true);
        StretchIn(title.rectTransform, 60f, 22f, 60f, 62f);
        title.enableAutoSizing = true; title.fontSizeMin = 28f; title.fontSizeMax = 44f;
        var subtitle = BText("Subtitle", plaque.rectTransform, "Leaderboard", 22f, Cream, TextAlignmentOptions.Center, true);
        StretchIn(subtitle.rectTransform, 100f, 80f, 100f, 24f);
        subtitle.enableAutoSizing = true; subtitle.fontSizeMin = 16f; subtitle.fontSizeMax = 22f;
        var caption = BText("Caption", content, "The top ten by points", 24f, SoftCream, TextAlignmentOptions.Center, true);
        caption.fontStyle = FontStyles.Italic;
        TopBand(caption.rectTransform, 142f, 36f);
        var rule = Img("Rule", content, Board("LB_HeaderRule"), Color.white, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(460f, 28f), new Vector2(0f, -184f));
        rule.preserveAspect = true;

        // the list
        var listRt = Rect("List", content, Vector2.zero, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        StretchIn(listRt, 0f, 222f, 0f, 122f);
        var sr = listRt.gameObject.AddComponent<ScrollRect>();
        sr.horizontal = false;
        sr.movementType = ScrollRect.MovementType.Elastic;
        sr.scrollSensitivity = 40f;
        var viewport = Rect("Viewport", listRt, Vector2.zero, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        StretchIn(viewport, 0, 0, 0, 0);
        viewport.gameObject.AddComponent<RectMask2D>().softness = new Vector2Int(0, 12);
        var vpImg = viewport.gameObject.AddComponent<Image>();
        vpImg.color = new Color(0f, 0f, 0f, 0f);
        sr.viewport = viewport;
        var rowsRt = Rect("Rows", viewport, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, Vector2.zero);
        rowsRt.anchorMin = new Vector2(0f, 1f); rowsRt.anchorMax = new Vector2(1f, 1f);
        rowsRt.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        var vlg = rowsRt.gameObject.AddComponent<VerticalLayoutGroup>();
        vlg.childControlWidth = vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true; vlg.childForceExpandHeight = false;
        vlg.spacing = 2f;
        vlg.padding = new RectOffset(0, 0, 2, 2);
        sr.content = rowsRt;

        // ranks 1-3: raised brass-edged plates with the medal
        var top = Rect("TopRowTemplate", rowsRt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, 70f), Vector2.zero);
        var tle = top.gameObject.AddComponent<LayoutElement>();
        tle.preferredHeight = tle.minHeight = 70f;
        var plate = Sliced("Card", top, Board("LB_TopPlate"), Color.white, 1240f / cw);
        var thl = Sliced("Highlight", top, null, new Color(BoardGold.r, BoardGold.g, BoardGold.b, 0.15f), 1f);
        StretchIn(thl.rectTransform, 10, 8, 10, 8);
        thl.gameObject.SetActive(false);
        var medal = Img("Medal", top, Board("LB_Medal_Gold"), Color.white, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(60f, 60f), new Vector2(46f, 0f));
        medal.preserveAspect = true;
        var trank = BText("Rank", top, "1", 28f, BoardInk, TextAlignmentOptions.Center, false);
        LeftBox(trank.rectTransform, 16f, 60f);
        var tname = BText("Name", top, "username", 34f, Cream, TextAlignmentOptions.MidlineLeft, true);
        Between(tname.rectTransform, 92f, 190f);
        var tpts = BText("Points", top, "0", 34f, BoardGold, TextAlignmentOptions.MidlineRight, true);
        RightBox(tpts.rectTransform, 30f, 170f);

        // ranks 4+: plain rows with a fine brass line
        var row = Rect("RowTemplate", rowsRt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, 40f), Vector2.zero);
        var le = row.gameObject.AddComponent<LayoutElement>();
        le.preferredHeight = le.minHeight = 40f;
        var hl = Sliced("Highlight", row, null, new Color(BoardGold.r, BoardGold.g, BoardGold.b, 0.15f), 1f);
        hl.gameObject.SetActive(false);
        var rank = BText("Rank", row, "4", 28f, SoftCream, TextAlignmentOptions.Center, true);
        LeftBox(rank.rectTransform, 16f, 60f);
        var name = BText("Name", row, "username", 30f, Cream, TextAlignmentOptions.MidlineLeft, true);
        Between(name.rectTransform, 92f, 190f);
        var pts = BText("Points", row, "0", 30f, BoardGold, TextAlignmentOptions.MidlineRight, true);
        RightBox(pts.rectTransform, 30f, 170f);
        var div = Img("Divider", row, Board("LB_RowDivider"), Color.white, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 4f), Vector2.zero);
        div.rectTransform.anchorMin = new Vector2(0.02f, 0f); div.rectTransform.anchorMax = new Vector2(0.98f, 0f);
        div.rectTransform.sizeDelta = new Vector2(0f, 4f);

        var status = BText("Status", content, "", 28f, SoftCream, TextAlignmentOptions.Center, true);
        status.fontStyle = FontStyles.Italic;
        status.textWrappingMode = TextWrappingModes.Normal;
        StretchIn(status.rectTransform, 20f, 280f, 20f, 300f);

        // the player's own row, pinned at the foot: the gold plaque
        var you = Rect("YouRow", content, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero, Vector2.zero);
        you.anchorMin = new Vector2(0f, 0f); you.anchorMax = new Vector2(1f, 0f);
        you.pivot = new Vector2(0.5f, 0f);
        you.sizeDelta = new Vector2(0f, 100f); you.anchoredPosition = Vector2.zero;
        Sliced("Card", you, Board("LB_YouPlaque"), Color.white, 1240f / cw);
        var yRank = BText("Rank", you, "#-", 32f, BoardInk, TextAlignmentOptions.Center, false);
        yRank.fontStyle = FontStyles.Bold;
        LeftBox(yRank.rectTransform, 54f, 96f);
        var yName = BText("Name", you, "You", 32f, BoardInk, TextAlignmentOptions.BottomLeft, false);
        yName.rectTransform.anchorMin = new Vector2(0f, 0.5f); yName.rectTransform.anchorMax = new Vector2(1f, 1f);
        yName.rectTransform.offsetMin = new Vector2(160f, -6f); yName.rectTransform.offsetMax = new Vector2(-190f, -6f);
        var yOf = BText("Of", you, "", 20f, BoardInkSoft, TextAlignmentOptions.TopLeft, false);
        yOf.fontStyle = FontStyles.Italic;
        yOf.rectTransform.anchorMin = new Vector2(0f, 0f); yOf.rectTransform.anchorMax = new Vector2(1f, 0.5f);
        yOf.rectTransform.offsetMin = new Vector2(160f, 8f); yOf.rectTransform.offsetMax = new Vector2(-190f, -2f);
        var yPts = BText("Points", you, "", 34f, BoardInk, TextAlignmentOptions.MidlineRight, false);
        RightBox(yPts.rectTransform, 58f, 140f);

        // the two chains the board hangs from (they ride the board's edges; the component moves them)
        float chainY = BoardH * 0.5f - 22f;
        var chainL = Img("ChainLeft", anchor, Board("LB_Chain"), Color.white, new Vector2(1f, 0.5f), new Vector2(0.5f, 0f), new Vector2(40f, 162f), new Vector2(-BoardInset - BoardW + 84f, chainY));
        var chainR = Img("ChainRight", anchor, Board("LB_Chain"), Color.white, new Vector2(1f, 0.5f), new Vector2(0.5f, 0f), new Vector2(40f, 162f), new Vector2(-BoardInset - 84f, chainY));

        // the handle on the board's left edge: a brass tab with an arrow; the finger holds it
        var tab = Rect("Tab", anchor, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(72f, 168f), new Vector2(-BoardInset + 4f, 0f));
        var tabGlow = Img("Glow", tab, art.glow, new Color(1f, 0.78f, 0.35f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(120f, 216f), Vector2.zero);
        tabGlow.type = Image.Type.Sliced;
        var handle = Img("Handle", tab, Board("LB_Handle"), Color.white, Vector2.zero, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        StretchIn(handle.rectTransform, 0, 0, 0, 0);
        var arrow = Img("Arrow", tab, Board("LB_Arrow"), Color.white, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(30f, 45f), new Vector2(2f, 0f));
        var grip = Img("Grip", tab, null, new Color(0f, 0f, 0f, 0f), Vector2.zero, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, true);
        StretchIn(grip.rectTransform, -26f, -26f, 0f, -26f);
        grip.gameObject.AddComponent<LeaderboardScrollHandle>().scroll = scroll;

        // wax seal with the player's rank, over the handle while closed
        var rankSeal = Rect("RankSeal", anchor, new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(84f, 84f), new Vector2(-BoardInset - 36f, 142f));
        var sealImg = Img("Seal", rankSeal, Board("LB_Seal"), Color.white, Vector2.zero, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        StretchIn(sealImg.rectTransform, 0, 0, 0, 0);
        sealImg.preserveAspect = true;
        var sealText = BText("Rank", rankSeal, "#-", 26f, Cream, TextAlignmentOptions.Center, true);
        StretchIn(sealText.rectTransform, 0, 0, 0, 2);

        // wire the component
        scroll.anchor = anchor;
        scroll.sheetMask = mask; scroll.paper = paper; scroll.sheetShadow = sheetShadow.rectTransform;
        scroll.tab = tab; scroll.arrow = arrow.rectTransform; scroll.tabGlow = tabGlow;
        scroll.rankSeal = rankSeal; scroll.rankSealText = sealText;
        scroll.catcher = catcher; scroll.grip = null;
        scroll.list = sr; scroll.topRowTemplate = top; scroll.rowTemplate = row; scroll.statusText = status; scroll.youRow = you;
        scroll.titleText = title; scroll.subtitleText = subtitle;
        scroll.medals = new[] { Board("LB_Medal_Gold"), Board("LB_Medal_Silver"), Board("LB_Medal_Bronze") };
        scroll.openWidth = BoardW; scroll.rollGap = 0f; scroll.rollInset = BoardInset;
        scroll.tabGap = -4f; scroll.sealOffsetX = -36f; scroll.glowScale = 0.35f; scroll.keepTab = true;
        scroll.chainLeft = chainL.rectTransform; scroll.chainRight = chainR.rectTransform;
        scroll.boardWidth = BoardW; scroll.chainInset = 84f; scroll.closedPeek = 46f;   // a sliver of the wood shows beside the handle when closed
        return root;
    }
}
