using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Lampara.Achievements;
using Lampara.FX;
using Lampara.Glossary;
using Lampara.UI;

namespace Lampara.Quests
{
    /// <summary>
    /// The way into AR after the briefing: the screen goes black, a carved double door stands in the dark between
    /// two lanterns, its leaves swing open on a warm room, and the camera walks through before the loading screen.
    /// Built from code (low-poly boxes, the colonial palette) far below the level, with its own camera and lights;
    /// the scene's own lights are switched off while it plays, since the scene is left right after.
    ///
    /// The Welcome style (after logging in) is the grander version: a carved arch with the pomegranate-lamp crest,
    /// brass medallions on the leaves, gold dust hanging in the air, two knocks before it opens, light spilling
    /// out across the floor, and the player's name in gold over the closed door.
    /// </summary>
    public class BriefingDoorTransition : MonoBehaviour
    {
        private static readonly Vector3 Origin = new Vector3(0f, -2000f, 0f);
        private static readonly Color Narra = new Color32(0x5C, 0x32, 0x18, 0xFF);
        private static readonly Color Mahogany = new Color32(0x3B, 0x1F, 0x0B, 0xFF);
        private static readonly Color Brass = new Color32(0xD4, 0xAF, 0x37, 0xFF);
        private static readonly Color Stucco = new Color32(0xE5, 0xDF, 0xD3, 0xFF);
        private static readonly Color Stone = new Color32(0x3A, 0x3A, 0x3A, 0xFF);
        private static readonly Color Candle = new Color(1f, 0.70f, 0.40f);

        private enum Style { Briefing, Welcome }
        private Style style = Style.Briefing;

        // Briefing: quick (the player asked for it). Welcome: a beat longer, for the name and the knocks.
        private float OpenStart = 0.25f, OpenTime = 0.9f, WalkStart = 0.6f, WalkTime = 1.05f, FadeAt = 1.8f;
        private float startZ = -7.2f, startY = 1.7f;   // the Welcome door stands back a little further (its arch is taller)
        // The arch of light at the end of the hall; the camera ends 0.2 m from it so it fills every screen shape,
        // and the hand-over to the loading screen uses the same colour (no cut, no black)
        private static readonly Color ArchOpen = new Color(0.95f, 0.72f, 0.45f);
        public static readonly Color ArchLight = new Color(1f, 0.9f, 0.7f);

        private Action onEnd;
        private Camera cam;
        private Transform leftLeaf, rightLeaf;
        private Light inside;
        private Light[] sconces;
        private Material glowMat;
        private AudioSource audioSource;
        private float time = -1f;
        private bool fading, creaked;
        private readonly List<Light> sceneLights = new List<Light>();
        private readonly List<Camera> sceneCameras = new List<Camera>();
        private readonly List<Canvas> sceneCanvases = new List<Canvas>();
        private readonly List<Material> materials = new List<Material>();
        private readonly List<Mesh> meshes = new List<Mesh>();
        private bool fog;
        private UnityEngine.Rendering.AmbientMode ambientMode;
        private Color ambientLight;

        // Welcome style
        private string welcomeKicker, welcomeName;
        private Canvas captionCanvas;
        private CanvasGroup captionGroup;
        private Light spill;
        private Transform[] motes;
        private Vector3[] moteHome;
        private Material moteMat;
        private int knocks;
        private bool chimed;

        /// <summary>Fades to black, plays the door, then runs <paramref name="atEnd"/> under black (load the next scene there).</summary>
        public static void Play(Action atEnd)
        {
            BriefingDoorTransition door = null;
            ScreenFade.Play(null, () =>
            {
                door = new GameObject("BriefingDoor").AddComponent<BriefingDoorTransition>();
                door.onEnd = atEnd;
                door.Build();
            }, () =>
            {
                if (door != null) door.time = 0f;
                else atEnd?.Invoke();
            });
        }

        /// <summary>
        /// The grander door after logging in: "<paramref name="kicker"/>" and the player's name over the closed door,
        /// two knocks, the doors open on the light, and <paramref name="atEnd"/> runs (load the next scene there).
        /// </summary>
        public static void PlayWelcome(string kicker, string playerName, Action atEnd)
        {
            BriefingDoorTransition door = null;
            ScreenFade.Play(null, () =>
            {
                door = new GameObject("WelcomeDoor").AddComponent<BriefingDoorTransition>();
                door.onEnd = atEnd;
                // the name as plain text (the caption reads rich-text tags; valid names never contain < or >)
                door.SetWelcome(kicker, Lampara.Lobby.LeaderboardScrollData.PlainName(playerName));
                door.Build();
            }, () =>
            {
                if (door != null) door.time = 0f;
                else atEnd?.Invoke();
            });
        }

        private void SetWelcome(string kicker, string playerName)
        {
            style = Style.Welcome;
            welcomeKicker = kicker;
            welcomeName = playerName;
            OpenStart = 1.0f; OpenTime = 1.1f; WalkStart = 1.45f; WalkTime = 1.2f; FadeAt = 2.85f;
            startZ = -8.3f; startY = 1.85f;
        }

        private void Build()
        {
            transform.position = Origin;

            // Only the door's own lights: the level (sun, lamps) is switched off while it plays
            foreach (var light in FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (light.enabled && !preview) { light.enabled = false; sceneLights.Add(light); }
            fog = RenderSettings.fog;
            ambientMode = RenderSettings.ambientMode;
            ambientLight = RenderSettings.ambientLight;
            if (!preview) RenderSettings.fog = false;
            if (!preview) RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            if (!preview) RenderSettings.ambientLight = new Color(0.07f, 0.055f, 0.045f);

            var wood = Lit(Narra, 0f, 0.25f);
            var panel = Lit(Mahogany, 0f, 0.3f);
            var brass = Lit(Brass, 0.7f, 0.45f);
            var plaster = Lit(Stucco * 0.8f, 0f, 0.1f);
            var stone = Lit(Stone, 0f, 0.15f);
            var floorInside = Lit(new Color(0.45f, 0.30f, 0.18f), 0f, 0.35f);
            glowMat = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { color = Color.black };
            materials.Add(glowMat);

            // Wall with a 2.7 m × 3.0 m opening; the door plane is z = 0, the camera looks from -z.
            // Big surfaces are finely divided panels: the project lights additional lights per vertex.
            Vector3 right = Vector3.right, up = Vector3.up, fwd = Vector3.forward;
            Panel("Wall_L", new Vector3(-10.35f, 0f, 0f), right * 9f, up * 7f, -fwd, plaster);
            Panel("Wall_R", new Vector3(1.35f, 0f, 0f), right * 9f, up * 7f, -fwd, plaster);
            Panel("Wall_Top", new Vector3(-1.35f, 3.0f, 0f), right * 2.7f, up * 4f, -fwd, plaster);
            Panel("Wainscot_L", new Vector3(-10.35f, 0f, -0.03f), right * 9f, up * 1f, -fwd, wood);
            Panel("Wainscot_R", new Vector3(1.35f, 0f, -0.03f), right * 9f, up * 1f, -fwd, wood);
            Box("Rail_L", new Vector3(-5.85f, 1.02f, -0.05f), new Vector3(9f, 0.06f, 0.08f), panel);
            Box("Rail_R", new Vector3(5.85f, 1.02f, -0.05f), new Vector3(9f, 0.06f, 0.08f), panel);
            Panel("Floor", new Vector3(-10.5f, 0f, -10f), right * 21f, fwd * 10f, up, stone);
            Box("Threshold", new Vector3(0f, 0.06f, 0f), new Vector3(3.1f, 0.12f, 0.8f), stone);

            // Frame: posts, lintel, gold trim and a keystone
            Box("Post_L", new Vector3(-1.5f, 1.6f, -0.05f), new Vector3(0.3f, 3.2f, 0.7f), wood);
            Box("Post_R", new Vector3(1.5f, 1.6f, -0.05f), new Vector3(0.3f, 3.2f, 0.7f), wood);
            Box("Lintel", new Vector3(0f, 3.2f, -0.05f), new Vector3(3.3f, 0.4f, 0.7f), wood);
            Box("Lintel_Trim", new Vector3(0f, 3.0f, -0.41f), new Vector3(3.3f, 0.05f, 0.03f), brass);
            Box("Keystone", new Vector3(0f, 3.25f, -0.44f), new Vector3(0.36f, 0.5f, 0.1f), brass);

            // Leaves hinge on the posts and swing away from the camera
            leftLeaf = Leaf("Leaf_L", -1.35f, 1f, wood, panel, brass);
            rightLeaf = Leaf("Leaf_R", 1.35f, -1f, wood, panel, brass);

            // The room beyond: a short hall, lit warm as the doors part, ending in a glowing arch
            Panel("Hall_L", new Vector3(-1.35f, 0f, 0.3f), fwd * 7f, up * 3f, right, plaster);
            Panel("Hall_R", new Vector3(1.35f, 0f, 0.3f), fwd * 7f, up * 3f, -right, plaster);
            Panel("Hall_Ceiling", new Vector3(-1.35f, 3f, 0.3f), right * 2.7f, fwd * 7f, -up, wood);
            Panel("Hall_Back", new Vector3(-1.35f, 0f, 7.2f), right * 2.7f, up * 3f, -fwd, plaster);
            Panel("Hall_Floor", new Vector3(-1.35f, 0f, 0.3f), right * 2.7f, fwd * 7f, up, floorInside);
            Panel("Hall_Runner", new Vector3(-0.55f, 0.015f, 0.4f), right * 1.1f, fwd * 6.7f, up, Lit(new Color(0.45f, 0.08f, 0.06f), 0f, 0.2f));
            for (int i = 0; i < 3; i++) Box("Hall_Beam_" + i, new Vector3(0f, 2.93f, 1.6f + i * 2f), new Vector3(2.7f, 0.14f, 0.18f), panel);
            var glow = Box("Hall_Arch", new Vector3(0f, 1.25f, 7.18f), new Vector3(1.1f, 2.1f, 0.04f), null);
            glow.GetComponent<Renderer>().sharedMaterial = glowMat;
            Box("Hall_ArchTop", new Vector3(0f, 2.38f, 7.17f), new Vector3(0.75f, 0.22f, 0.04f), null).GetComponent<Renderer>().sharedMaterial = glowMat;
            inside = NewLight("InsideLight", new Vector3(0f, 2.3f, 3.2f), Candle, 0f, 10f);

            // Lanterns either side of the door
            sconces = new Light[2];
            for (int i = 0; i < 2; i++)
            {
                float x = i == 0 ? -2.2f : 2.2f;
                Box("Sconce_Bracket_" + i, new Vector3(x, 2.25f, -0.2f), new Vector3(0.08f, 0.08f, 0.4f), brass);
                Box("Sconce_Cap_" + i, new Vector3(x, 2.3f, -0.42f), new Vector3(0.24f, 0.06f, 0.24f), brass);
                Box("Sconce_Base_" + i, new Vector3(x, 1.93f, -0.42f), new Vector3(0.2f, 0.05f, 0.2f), brass);
                Box("Sconce_Glass_" + i, new Vector3(x, 2.1f, -0.42f), new Vector3(0.18f, 0.3f, 0.18f), Lit(new Color(0.55f, 0.35f, 0.15f), 0f, 0.8f));
                var flame = Box("Sconce_Flame_" + i, new Vector3(x, 2.08f, -0.52f), new Vector3(0.05f, 0.11f, 0.02f), null);
                var flameMat = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { color = new Color(1f, 0.85f, 0.55f) };
                materials.Add(flameMat);
                flame.GetComponent<Renderer>().sharedMaterial = flameMat;
                sconces[i] = NewLight("Sconce_Light_" + i, new Vector3(x, 2.0f, -0.8f), Candle, 1.6f, 5.5f);
            }

            if (style == Style.Welcome) BuildWelcome(wood, panel, brass);

            var camGo = new GameObject("DoorCamera");
            camGo.transform.SetParent(transform, false);
            cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            cam.fieldOfView = 50f;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 30f;
            cam.depth = 60f;
            PlaceCamera(0f);

            if (preview) return;
            // The door fills the screen: the level's cameras are switched off while it plays. Besides saving the
            // phone a hidden render, with a second camera drawing to the screen the overlay UI (the name, the
            // fades) was not drawn at all.
            foreach (var other in Camera.allCameras)
                if (other != cam && other.enabled) { other.enabled = false; sceneCameras.Add(other); }
            // ...and the scene's own screen UI (meters, frames, the login card): only the fades (850), the name
            // (849) and pop-ups above them stay over the door. All of it comes back under the light at the end.
            foreach (var canvas in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                if (canvas.isRootCanvas && canvas.enabled && canvas.sortingOrder < 849 && canvas != captionCanvas)
                { canvas.enabled = false; sceneCanvases.Add(canvas); }
            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            audioSource.spatialBlend = 0f;
            audioSource.ignoreListenerPause = true;
        }

        /// <summary>The Welcome door's extra carving, dust, spill light and the name caption.</summary>
        private void BuildWelcome(Material wood, Material panel, Material brass)
        {
            // a low-poly arch over the lintel: blocks on a half circle, with the lamp crest at its keystone
            const int blocks = 9;
            for (int i = 0; i < blocks; i++)
            {
                float a = Mathf.PI * (i + 0.5f) / blocks;
                var pos = new Vector3(Mathf.Cos(a) * 1.55f, 3.4f + Mathf.Sin(a) * 0.95f, -0.08f);
                var block = Box("Arch_" + i, pos, new Vector3(0.5f, 0.3f, 0.6f), i % 2 == 0 ? wood : panel);
                block.transform.localRotation = Quaternion.Euler(0f, 0f, a * Mathf.Rad2Deg - 90f);
            }
            Box("Arch_Trim", new Vector3(0f, 3.42f, -0.4f), new Vector3(3.2f, 0.05f, 0.03f), brass);
            Disc("Crest", new Vector3(0f, 3.92f, -0.42f), 0.3f, brass);
            Box("Crest_Lamp", new Vector3(0f, 3.9f, -0.47f), new Vector3(0.16f, 0.22f, 0.04f), wood);
            var crestFlame = Box("Crest_Flame", new Vector3(0f, 4.07f, -0.48f), new Vector3(0.05f, 0.1f, 0.02f), null);
            var flameMat = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { color = new Color(1f, 0.85f, 0.5f) };
            materials.Add(flameMat);
            crestFlame.GetComponent<Renderer>().sharedMaterial = flameMat;

            // brass medallions on the two leaves (they swing with them)
            Disc("Medallion_L", new Vector3(0.675f, 1.44f, -0.1f), 0.2f, brass, leftLeaf);
            Disc("Medallion_R", new Vector3(-0.675f, 1.44f, -0.1f), 0.2f, brass, rightLeaf);

            // the light that spills out across the floor as the doors part
            var spillGo = new GameObject("SpillLight");
            spillGo.transform.SetParent(transform, false);
            spillGo.transform.localPosition = new Vector3(0f, 2.6f, 1.2f);
            spillGo.transform.localRotation = Quaternion.LookRotation(new Vector3(0f, -2.6f, -5f));
            spill = spillGo.AddComponent<Light>();
            spill.type = LightType.Spot;
            spill.color = Candle;
            spill.spotAngle = 70f;
            spill.range = 12f;
            spill.intensity = 0f;
            spill.shadows = LightShadows.None;

            // gold dust hanging in the air in front of the door
            moteMat = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { color = new Color(1f, 0.85f, 0.55f) };
            materials.Add(moteMat);
            motes = new Transform[40];
            moteHome = new Vector3[motes.Length];
            var rnd = new System.Random(7);
            for (int i = 0; i < motes.Length; i++)
            {
                moteHome[i] = new Vector3((float)rnd.NextDouble() * 4f - 2f, 0.4f + (float)rnd.NextDouble() * 3f, -0.4f - (float)rnd.NextDouble() * 3.5f);
                var m = Box("Mote_" + i, moteHome[i], Vector3.one * (0.012f + (float)rnd.NextDouble() * 0.014f), null);
                m.GetComponent<Renderer>().sharedMaterial = moteMat;
                motes[i] = m.transform;
            }

            if (preview) return;
            // the name, in gold over the closed door (under the screen fades, so they cover it)
            var go = new GameObject("WelcomeCaption", typeof(RectTransform));
            go.layer = 5;
            go.transform.SetParent(transform, false);
            captionCanvas = go.AddComponent<Canvas>();
            captionCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            captionCanvas.sortingOrder = 849;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 1f;
            captionGroup = go.AddComponent<CanvasGroup>();
            captionGroup.alpha = 0f;
            captionGroup.blocksRaycasts = false;
            var art = AchievementArt.Instance;
            var k = CaptionText(go.transform, Lampara.UI.LamparaUI.Title(welcomeKicker ?? ""), 36f, new Color(0.93f, 0.8f, 0.55f), new Vector2(0f, -270f), art);
            k.characterSpacing = 12f;
            CaptionText(go.transform, welcomeName ?? "", 96f, new Color(1f, 0.84f, 0.42f), new Vector2(0f, -352f), art);
        }

        private TextMeshProUGUI CaptionText(Transform parent, string text, float size, Color color, Vector2 pos, AchievementArt art)
        {
            var go = new GameObject("Text", typeof(RectTransform));
            go.layer = 5;
            var t = go.AddComponent<TextMeshProUGUI>();
            t.transform.SetParent(parent, false);
            t.rectTransform.anchorMin = t.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            t.rectTransform.sizeDelta = new Vector2(1600f, size * 1.4f);
            t.rectTransform.anchoredPosition = pos;
            if (art != null && art.font != null) t.font = art.font;
            if (art != null && art.lightMaterial != null) t.fontSharedMaterial = art.lightMaterial;
            t.fontSize = size;
            t.enableAutoSizing = true;
            t.fontSizeMin = size * 0.5f;
            t.fontSizeMax = size;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.color = color;
            t.alignment = TextAlignmentOptions.Center;
            t.raycastTarget = false;
            t.text = text;
            return t;
        }

        private GameObject Disc(string name, Vector3 pos, float radius, Material mat, Transform parent = null)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            Kill(go.GetComponent<Collider>());
            go.transform.SetParent(parent != null ? parent : transform, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            go.transform.localScale = new Vector3(radius * 2f, 0.02f, radius * 2f);
            var r = go.GetComponent<Renderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.sharedMaterial = mat;
            return go;
        }

        private Transform Leaf(string name, float hingeX, float side, Material wood, Material panel, Material brass)
        {
            var pivot = new GameObject(name).transform;
            pivot.SetParent(transform, false);
            pivot.localPosition = new Vector3(hingeX, 0.12f, 0f);
            // The leaf runs from the hinge towards the middle (side = +1 for the left leaf, -1 for the right)
            Box(name + "_Board", new Vector3(side * 0.675f, 1.44f, 0f), new Vector3(1.35f, 2.88f, 0.1f), wood, pivot);
            Box(name + "_PanelTop", new Vector3(side * 0.675f, 2.15f, -0.065f), new Vector3(0.95f, 1.05f, 0.04f), panel, pivot);
            Box(name + "_PanelLow", new Vector3(side * 0.675f, 0.72f, -0.065f), new Vector3(0.95f, 1.05f, 0.04f), panel, pivot);
            Box(name + "_Strap_A", new Vector3(side * 0.35f, 0.45f, -0.07f), new Vector3(0.7f, 0.07f, 0.03f), brass, pivot);
            Box(name + "_Strap_B", new Vector3(side * 0.35f, 2.45f, -0.07f), new Vector3(0.7f, 0.07f, 0.03f), brass, pivot);
            Box(name + "_Ring", new Vector3(side * 1.18f, 1.35f, -0.09f), new Vector3(0.1f, 0.16f, 0.04f), brass, pivot);
            return pivot;
        }

        private GameObject Box(string name, Vector3 pos, Vector3 size, Material mat, Transform parent = null)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            Kill(go.GetComponent<Collider>());
            go.transform.SetParent(parent != null ? parent : transform, false);
            go.transform.localPosition = pos;
            go.transform.localScale = size;
            var r = go.GetComponent<Renderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            if (mat != null) r.sharedMaterial = mat;
            return go;
        }

        /// <summary>A flat surface from <paramref name="corner"/> along <paramref name="u"/> and <paramref name="v"/>, cut into ~0.4 m cells, facing <paramref name="normal"/>.</summary>
        private GameObject Panel(string name, Vector3 corner, Vector3 u, Vector3 v, Vector3 normal, Material mat, float cell = 0.4f)
        {
            int nx = Mathf.Max(1, Mathf.CeilToInt(u.magnitude / cell)), ny = Mathf.Max(1, Mathf.CeilToInt(v.magnitude / cell));
            var verts = new Vector3[(nx + 1) * (ny + 1)];
            var normals = new Vector3[verts.Length];
            var uvs = new Vector2[verts.Length];
            for (int y = 0; y <= ny; y++)
                for (int x = 0; x <= nx; x++)
                {
                    int i = y * (nx + 1) + x;
                    verts[i] = corner + u * ((float)x / nx) + v * ((float)y / ny);
                    normals[i] = normal;
                    uvs[i] = new Vector2((float)x / nx, (float)y / ny);
                }
            bool flip = Vector3.Dot(Vector3.Cross(u, v), normal) < 0f;
            var tris = new int[nx * ny * 6];
            int t = 0;
            for (int y = 0; y < ny; y++)
                for (int x = 0; x < nx; x++)
                {
                    int a = y * (nx + 1) + x, b = a + 1, c = a + nx + 2, d = a + nx + 1;
                    if (!flip) { tris[t++] = a; tris[t++] = b; tris[t++] = c; tris[t++] = a; tris[t++] = c; tris[t++] = d; }
                    else { tris[t++] = a; tris[t++] = c; tris[t++] = b; tris[t++] = a; tris[t++] = d; tris[t++] = c; }
                }
            var mesh = new Mesh { name = name, vertices = verts, normals = normals, uv = uvs, triangles = tris };
            mesh.RecalculateBounds();
            meshes.Add(mesh);
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go;
        }

        private Light NewLight(string name, Vector3 pos, Color color, float intensity, float range)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = pos;
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = color;
            light.intensity = intensity;
            light.range = range;
            light.shadows = LightShadows.None;
            return light;
        }

        private Material Lit(Color color, float metallic, float smoothness)
        {
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Smoothness", smoothness);
            materials.Add(mat);
            return mat;
        }

        private void PlaceCamera(float walk)
        {
            // From 7 m back, a step closer while waiting, then through the doorway and down the hall into the light
            float z = Mathf.Lerp(startZ, 6.95f, walk);
            float y = Mathf.Lerp(startY, 1.25f, walk);    // ends level with the middle of the arch
            cam.transform.localPosition = new Vector3(0f, y, z);
            cam.transform.localRotation = Quaternion.Euler(Mathf.Lerp(-3f, 0f, walk), 0f, 0f);
            cam.fieldOfView = Mathf.Lerp(48f, 40f, walk);
        }

        private static void Kill(UnityEngine.Object o)
        {
            if (Application.isPlaying) Destroy(o); else DestroyImmediate(o);
        }

        /// <summary>Editor preview: builds the door with no fade, sound or light switching, posed at <paramref name="t"/> seconds.</summary>
        public static BriefingDoorTransition BuildPreview(float t, bool welcome = false)
        {
            var door = new GameObject("BriefingDoor_Preview").AddComponent<BriefingDoorTransition>();
            door.preview = true;
            if (welcome) door.SetWelcome("Welcome", "Preview");
            door.Build();
            door.Pose(t);
            return door;
        }

        public Camera PreviewCamera => cam;
        private bool preview;

        private void Update()
        {
            if (time < 0f) return;
            time += Mathf.Min(Time.unscaledDeltaTime, 1f / 30f);
            Pose(time);

            if (!fading && time >= FadeAt)
            {
                fading = true;
                ScreenFade.Play(null, () =>
                {
                    Restore();
                    var action = onEnd;
                    onEnd = null;
                    action?.Invoke();
                    Destroy(gameObject);
                }, null, ArchLight);
            }
        }

        private void Pose(float time)
        {
            // Doors: a slow start, then they swing wide (ease in-out) with a creak and the latch
            float open = Mathf.Clamp01((time - OpenStart) / OpenTime);
            float eased = open * open * (3f - 2f * open);
            leftLeaf.localRotation = Quaternion.Euler(0f, -100f * eased, 0f);
            rightLeaf.localRotation = Quaternion.Euler(0f, 100f * eased, 0f);
            if (!preview && !creaked && time >= OpenStart - 0.08f)
            {
                creaked = true;
                var latch = GlossarySfx.Clasp();
                if (latch != null) audioSource.PlayOneShot(latch, 0.8f);
                var creak = GlossarySfx.Creak(0.8f);
                if (creak != null) audioSource.PlayOneShot(creak, 1f);
                Haptics.Pulse(Haptics.Pattern.Light);
            }

            // The room beyond warms up as the gap widens (kept amber and dim: no flash)
            float walk = Mathf.Clamp01((time - WalkStart) / WalkTime);
            glowMat.color = Color.Lerp(Color.Lerp(Color.black, ArchOpen, eased), ArchLight, walk * walk);
            inside.intensity = Mathf.Lerp(0f, 5f, eased);
            float flicker = 1f + 0.08f * Mathf.Sin(time * 13f) + 0.05f * Mathf.Sin(time * 29f);
            foreach (var s in sconces) s.intensity = 1.6f * flicker;

            // Walk towards the door, speeding up into the doorway
            // A quick rush: slow off the mark, fast through the doorway, arriving at the light (held there until the hand-over)
            PlaceCamera(0.04f * Mathf.Clamp01(time / WalkStart) + 0.96f * Mathf.Pow(walk, 2.2f));

            // a chime as the light fills the view (Fix_HC: both doors; it was the welcome door's only)
            if (!preview && !chimed && walk > 0.8f)
            {
                chimed = true;
                JuiceAudio.Play(JuiceSfx.Chime(), 0.7f);
            }

            if (style == Style.Welcome) PoseWelcome(time, eased, walk);
        }

        private void PoseWelcome(float time, float eased, float walk)
        {
            // two knocks on the closed door, then the latch
            if (!preview && knocks < 2 && time >= 0.3f + knocks * 0.28f)
            {
                knocks++;
                JuiceAudio.Play(JuiceSfx.Landing(), 0.9f, knocks == 1 ? 1f : 0.92f);
                Haptics.Pulse(Haptics.Pattern.Light);
            }
            if (spill != null) spill.intensity = Mathf.Lerp(0f, 6f, eased);

            // the dust drifts and twinkles, brighter once the light is on it
            if (motes != null)
            {
                float glow = Mathf.Lerp(0.35f, 1f, eased);
                moteMat.color = new Color(1f * glow, 0.85f * glow, 0.55f * glow);
                for (int i = 0; i < motes.Length; i++)
                {
                    var h = moteHome[i];
                    motes[i].localPosition = h + new Vector3(Mathf.Sin(time * 0.5f + i) * 0.08f, Mathf.Sin(time * 0.35f + i * 1.7f) * 0.1f + time * 0.03f, 0f);
                    motes[i].localRotation = Quaternion.Euler(time * 40f + i * 20f, time * 55f + i * 11f, 0f);
                }
            }

            // the name: fades in over the closed door, leaves as the doors open
            if (captionGroup != null)
            {
                float fadeIn = Mathf.Clamp01((time - 0.1f) / 0.4f);
                float fadeOut = 1f - Mathf.Clamp01((time - (OpenStart + 0.15f)) / 0.45f);
                captionGroup.alpha = fadeIn * fadeOut;
                captionCanvas.transform.localScale = Vector3.one;
            }
        }

        private void Restore()
        {
            if (preview) return;
            foreach (var light in sceneLights) if (light != null) light.enabled = true;
            sceneLights.Clear();
            foreach (var c in sceneCameras) if (c != null) c.enabled = true;
            sceneCameras.Clear();
            foreach (var c in sceneCanvases) if (c != null) c.enabled = true;
            sceneCanvases.Clear();
            RenderSettings.fog = fog;
            RenderSettings.ambientMode = ambientMode;
            RenderSettings.ambientLight = ambientLight;
        }

        private void OnDestroy()
        {
            Restore();
            foreach (var m in materials) if (m != null) Kill(m);
            foreach (var m in meshes) if (m != null) Kill(m);
        }
    }
}
