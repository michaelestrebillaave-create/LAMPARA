using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Lampara.Achievements;
using Lampara.Glossary;
using Lampara.UI;

namespace Lampara.FX
{
    /// <summary>
    /// Gives the loading screen a purpose: the pomegranate lamp stands over the title with a flame on its crown that
    /// grows as the scene loads (instead of the generic spinner), and a line from the book's world is shown under the
    /// bar: a character or artifact the player has already met (their short introduction only, so nothing is
    /// spoiled), or a fact about the novel. Added automatically to every scene's loading screen.
    /// </summary>
    public class LoadingScreenJuice : MonoBehaviour
    {
        private static readonly string[] BookFacts =
        {
            "El Filibusterismo is the sequel to Noli Me Tángere (1887). Rizal published it in 1891, in Ghent, Belgium.",
            "Rizal dedicated El Filibusterismo to Fathers Gómez, Burgos and Zamora, the three priests executed in 1872.",
            "Rizal's friend Valentín Ventura lent him the money to have the novel printed.",
            "Charles Derbyshire's English translation of 1912 is called The Reign of Greed.",
            "The novel has thirty-nine chapters; this game follows them in twenty sub-quests.",
        };

        public Slider slider;

        private RectTransform lamp, flameOuter, flameMid, flameCore;
        private Image outer, mid, core;
        private TMP_Text kicker, fact;
        private CanvasGroup factGroup;
        private float time, shown;
        private bool built;

        // Fix_DY: the brass look of concept A (the real lamp, the Suspicion meter's tube as the bar, the line on the dark wood plaque,
        // the gold border). Off (the old bronze lamp and flat bar) when any of its art is missing.
        private bool skinned;
        private float flameScale = 1f;
        private float u = 1f;   // canvas units per 1080-high layout unit (the loading screens sit on canvases of different sizes)
        private RectTransform plaqueRt;
        private Image plaqueImg;
        private string plaqueFor;
        private TMP_Text titleText;
        private int titleFitFrames;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            SceneManager.sceneLoaded += (s, m) => Attach();
            Attach();
        }

        private static void Attach()
        {
            foreach (var loader in FindObjectsByType<LevelLoader>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (loader.loadingScreen == null || loader.loadingScreen.GetComponent<LoadingScreenJuice>() != null) continue;
                var juice = loader.loadingScreen.AddComponent<LoadingScreenJuice>();
                juice.slider = loader.slider;
            }
        }

        private void Build()
        {
            built = true;
            skinned = SkinReady();
            var root = (RectTransform)transform;
            if (skinned) u = Mathf.Max(0.3f, root.rect.height / 1080f);
            var title = transform.Find("TitleText") ? transform.Find("TitleText").GetComponent<TMP_Text>() : GetComponentInChildren<TMP_Text>(true);
            var spinner = transform.Find("Spinner");
            Vector2 lampPos = spinner != null ? ((RectTransform)spinner).anchoredPosition : new Vector2(0f, 215f);
            if (spinner != null) spinner.gameObject.SetActive(false);   // the lamp takes its place

            // the pomegranate lamp with its flame above the crown: the real lamp (lit from inside, as on the splash) in the brass look,
            // else the bronze silhouette
            var lampImg = NewImage("Lamp", root, skinned ? Resources.Load<Sprite>("UI/Splash/Splash_Lamp_Glow") : Resources.Load<Sprite>("Achievements/Icons/lamp"),
                skinned ? Color.white : new Color(0.72f, 0.52f, 0.24f, 1f));
            lamp = lampImg.rectTransform;
            Vector2 lampSize = skinned ? new Vector2(225f, 300f) * u : new Vector2(150f, 150f);
            lamp.sizeDelta = lampSize;
            lamp.anchoredPosition = skinned ? new Vector2(0f, 268f * u) : lampPos + new Vector2(0f, -10f);
            lampImg.preserveAspect = true;
            Vector2 wick = skinned ? lamp.anchoredPosition + new Vector2(0f, lampSize.y * 0.43f)    // just above the crown's opening
                                   : lamp.anchoredPosition + new Vector2(0f, 150f * (0.5f - 25f / 256f));
            flameScale = skinned ? 1.45f * u : 1f;

            outer = NewImage("FlameGlow", root, FXSprites.SoftDot, new Color(1f, 0.55f, 0.15f, 0.35f));
            mid = NewImage("Flame", root, FXSprites.SoftDot, new Color(1f, 0.7f, 0.25f, 0.9f));
            core = NewImage("FlameCore", root, FXSprites.SoftDot, new Color(1f, 0.95f, 0.75f, 1f));
            flameOuter = outer.rectTransform; flameMid = mid.rectTransform; flameCore = core.rectTransform;
            foreach (var f in new[] { flameOuter, flameMid, flameCore }) { f.pivot = new Vector2(0.5f, 0.15f); f.anchoredPosition = wick; }
            outer.transform.SetSiblingIndex(lamp.GetSiblingIndex());   // glow behind the lamp
            if (skinned) { flameOuter.pivot = new Vector2(0.5f, 0.5f); flameOuter.anchoredPosition = lamp.anchoredPosition + new Vector2(0f, 20f * u); }

            // the line from the book, under the bar
            var group = new GameObject("DidYouKnow", typeof(RectTransform));
            group.layer = 5;
            var grt = (RectTransform)group.transform;
            grt.SetParent(root, false);
            grt.anchorMin = grt.anchorMax = new Vector2(0.5f, 0.5f);
            grt.sizeDelta = new Vector2(1300f, 200f);
            grt.anchoredPosition = new Vector2(0f, -280f);
            factGroup = group.AddComponent<CanvasGroup>();
            kicker = NewText("Kicker", grt, 22f, new Color(0.95f, 0.75f, 0.35f), title);
            kicker.rectTransform.anchoredPosition = new Vector2(0f, 60f);
            kicker.rectTransform.sizeDelta = new Vector2(1300f, 36f);
            kicker.characterSpacing = 8f;
            fact = NewText("Line", grt, 28f, new Color(0.93f, 0.88f, 0.78f), title);
            fact.rectTransform.anchoredPosition = new Vector2(0f, -10f);
            fact.rectTransform.sizeDelta = new Vector2(1300f, 110f);
            fact.fontStyle = FontStyles.Italic;
            fact.textWrappingMode = TextWrappingModes.Normal;
            fact.enableAutoSizing = true;
            fact.fontSizeMin = 20f;
            fact.fontSizeMax = 28f;
            if (skinned) ApplySkin(root, title, grt);
            titleText = title;
            // Fix_GV: LAMPARA is the game's mark (TM; never (R) until the name is registered)
            if (title != null && !title.text.Contains("\u2122"))
            {
                int at = title.text.IndexOf("Lampara", System.StringComparison.OrdinalIgnoreCase);
                if (at >= 0) title.text = title.text.Insert(at + 7, "\u2122");
            }
        }

        /// <summary>
        /// Fix_GV: the title's box is 1500 x 2.5 units, wider than a 4:3 screen, so its letters ran past the border there;
        /// narrowed to the screen inside the border, its auto size shrinks the letters instead.
        /// </summary>
        private void FitTitle()
        {
            if (titleText == null) return;
            var root = (RectTransform)transform;
            var trt = (RectTransform)titleText.transform;
            float s = Mathf.Abs(trt.lossyScale.x / Mathf.Max(1e-5f, root.lossyScale.x));
            float max = (root.rect.width - 2f * 110f * u) / s;
            if (trt.sizeDelta.x > max) trt.sizeDelta = new Vector2(max, trt.sizeDelta.y);
        }

        private static bool SkinReady()
        {
            var art = AchievementArt.Instance;
            return art != null && art.QuestHud && art.ArHud
                && Resources.Load<Sprite>("UI/Loading/Loading_Backdrop") != null && Resources.Load<Sprite>("UI/Splash/Splash_Lamp_Glow") != null;
        }

        /// <summary>The brass look: warm backdrop, gold border, gold title, the tube bar, the plaque under the kicker.</summary>
        private void ApplySkin(RectTransform root, TMP_Text title, RectTransform group)
        {
            var art = AchievementArt.Instance;

            var rootImg = root.GetComponent<Image>();
            if (rootImg != null)
            {
                rootImg.sprite = Resources.Load<Sprite>("UI/Loading/Loading_Backdrop");
                rootImg.type = Image.Type.Simple;
                rootImg.color = Color.white;
                rootImg.preserveAspect = false;
            }

            // the thin gold screen border at the very edge (the same sprite and scale as every other screen)
            var lib = Resources.Load<Lampara.Quests.CutsceneLibrary>("Cutscenes/CutsceneLibrary");
            if (lib != null && lib.border != null && !Lampara.UI.ScreenBorderOverlay.Showing)   // Fix_FD: the overlay draws it on top
            {
                var border = NewImage("Border", root, lib.border, Color.white);
                var brt = border.rectTransform;
                brt.anchorMin = Vector2.zero; brt.anchorMax = Vector2.one;
                brt.offsetMin = brt.offsetMax = Vector2.zero;
                brt.localScale = new Vector3(1.02f, 1.02f, 1f);
                border.transform.SetAsLastSibling();
            }

            if (title != null)
            {
                LamparaUI.GoldHeading(title);
                Place((RectTransform)title.transform, new Vector2(0f, 52f * u), new Vector2(1500f, 70f), 2.5f * u);
            }
            var progress = transform.Find("ProgressText");
            if (progress != null)
            {
                var pt = progress.GetComponent<TMP_Text>();
                if (pt != null) pt.color = new Color32(0xF3, 0xE8, 0xCF, 0xFF);
                Place((RectTransform)progress, new Vector2(0f, -140f * u), new Vector2(200f, 40f), 2.5f * u);
            }
            if (slider != null) Place((RectTransform)slider.transform, new Vector2(0f, -54f * u), new Vector2(600f, 34f), 2.5f * u);
            SkinSlider(art);
            Place(group, new Vector2(0f, -288f * u), group.sizeDelta, u);

            // the line on the dark wood plaque, the kicker above it
            plaqueImg = NewImage("Plaque", group, art.arPlaque, Color.white);
            plaqueRt = plaqueImg.rectTransform;
            plaqueRt.sizeDelta = new Vector2(1100f, 110f);
            plaqueRt.anchoredPosition = fact.rectTransform.anchoredPosition;
            plaqueImg.transform.SetAsFirstSibling();
            kicker.rectTransform.anchoredPosition = new Vector2(0f, 88f);
            fact.color = new Color32(0xF3, 0xE8, 0xCF, 0xFF);
        }

        private static void Place(RectTransform rt, Vector2 pos, Vector2 size, float scale)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = size;
            rt.anchoredPosition = pos;
            rt.localScale = new Vector3(scale, scale, 1f);
        }

        /// <summary>
        /// The Suspicion meter's thin brass tube as the progress bar (same proportions as the numbers Mico tuned for it: the fill area
        /// inset from the caps, the fill a little taller than its slot, the little lamp at the left end), the fill gold.
        /// </summary>
        private void SkinSlider(AchievementArt art)
        {
            if (slider == null) return;
            var rt = (RectTransform)slider.transform;
            float h = Mathf.Max(8f, rt.rect.height);   // 34 (shown at 2.5x)
            var bg = slider.transform.Find("Background");
            var bgImg = bg != null ? bg.GetComponent<Image>() : null;
            if (bgImg != null)
            {
                bgImg.sprite = art.hudGauge;
                bgImg.type = Image.Type.Sliced;
                bgImg.pixelsPerUnitMultiplier = art.hudGauge.rect.height / h;
                bgImg.color = Color.white;
            }
            var area = slider.transform.Find("Fill Area") as RectTransform;
            float slot = h * (1f - 0.39f - 0.414f);   // the fill's slot inside the tube
            if (area != null)
            {
                area.anchorMin = Vector2.zero; area.anchorMax = Vector2.one;
                area.offsetMin = new Vector2(0.858f * h, 0.39f * h);
                area.offsetMax = new Vector2(-0.263f * h, -0.414f * h);
            }
            var fill = slider.fillRect != null ? slider.fillRect.GetComponent<Image>() : null;
            if (fill != null)
            {
                fill.rectTransform.localScale = new Vector3(1f, 1.15f, 1f);
                fill.sprite = art.hudGaugeFill;
                fill.type = Image.Type.Sliced;
                fill.pixelsPerUnitMultiplier = art.hudGaugeFill.rect.height / Mathf.Max(2f, slot * 1.15f);
                fill.color = new Color(0.96f, 0.76f, 0.30f, 1f);
            }
            if (art.hudGaugeLamp != null)
            {
                var lampIcon = NewImage("GaugeLamp", rt, art.hudGaugeLamp, Color.white);
                lampIcon.preserveAspect = true;
                var l = lampIcon.rectTransform;
                l.anchorMin = l.anchorMax = new Vector2(0f, 0.5f);
                float f = h / 82f;   // the Suspicion meter's lamp, scaled to this tube's height
                l.sizeDelta = new Vector2(60.3f, 120.7f) * f;
                l.anchoredPosition = new Vector2(37.4f, 19.3f) * f;
            }
        }

        private Image NewImage(string name, RectTransform parent, Sprite sprite, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = 5;
            var img = go.AddComponent<Image>();
            img.transform.SetParent(parent, false);
            img.rectTransform.anchorMin = img.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        private TMP_Text NewText(string name, RectTransform parent, float size, Color color, TMP_Text styleFrom)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = 5;
            var t = go.AddComponent<TextMeshProUGUI>();
            t.transform.SetParent(parent, false);
            t.rectTransform.anchorMin = t.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            if (styleFrom != null) { t.font = styleFrom.font; t.fontSharedMaterial = styleFrom.fontSharedMaterial; }
            t.fontSize = size;
            t.color = color;
            t.alignment = TextAlignmentOptions.Center;
            t.raycastTarget = false;
            return t;
        }

        private void OnEnable()
        {
            if (!built) Build();
            time = 0f;
            shown = 0f;
            PickLine();
            factGroup.alpha = 0f;
            titleFitFrames = 2;   // once the canvas has its size
        }

        private void PickLine()
        {
            var lines = new List<KeyValuePair<string, string>>();
            try
            {
                var db = GlossaryData.Database;
                if (db != null)
                {
                    foreach (var c in db.characters)
                        if (!string.IsNullOrEmpty(c.shortIntro) && GlossaryUnlocks.IsCharacterUnlocked(c))
                            lines.Add(new KeyValuePair<string, string>(c.displayName, c.shortIntro));
                    foreach (var a in db.artifacts)
                        if (!string.IsNullOrEmpty(a.description) && GlossaryUnlocks.IsArtifactUnlocked(a))
                            lines.Add(new KeyValuePair<string, string>(a.displayName, a.description));
                }
            }
            catch (System.Exception) { /* the book facts are enough */ }
            // the facts about the novel stay in the mix (about one draw in three once the book fills up)
            int extra = Mathf.Max(BookFacts.Length, lines.Count / 2);
            int pick = Random.Range(0, lines.Count + extra);
            if (pick < lines.Count)
            {
                kicker.text = "From the Book  ·  " + lines[pick].Key;
                fact.text = lines[pick].Value;
            }
            else
            {
                kicker.text = "Did You Know?";
                fact.text = BookFacts[Random.Range(0, BookFacts.Length)];
            }
        }

        private void Update()
        {
            float dt = FXRunner.Dt;
            time += dt;
            float progress = slider != null ? slider.value : Mathf.Clamp01(time / 2f);
            float grow = Mathf.Lerp(0.45f, 1f, progress);
            float flicker = 1f + 0.12f * (Mathf.PerlinNoise(time * 7f, 0.3f) - 0.5f) + 0.06f * Mathf.Sin(time * 23f);
            float sway = (Mathf.PerlinNoise(0.7f, time * 3f) - 0.5f) * 8f;
            flameOuter.sizeDelta = new Vector2(230f, 230f) * grow * flicker * flameScale;
            flameMid.sizeDelta = new Vector2(48f, 86f) * grow * flicker * flameScale;
            flameCore.sizeDelta = new Vector2(22f, 42f) * grow * (2f - flicker) * flameScale;
            flameMid.localRotation = Quaternion.Euler(0f, 0f, sway);
            flameCore.localRotation = Quaternion.Euler(0f, 0f, sway * 0.6f);
            outer.color = new Color(1f, 0.55f, 0.15f, 0.22f + 0.2f * progress);
            if (titleFitFrames > 0 && --titleFitFrames == 0) FitTitle();

            // the line fades in after a moment, so a very short load does not flash it
            shown += dt;
            factGroup.alpha = Mathf.Clamp01((shown - 0.25f) / 0.4f);

            // the plaque is as wide as the line needs (the mesh is measured when the line changes)
            if (skinned && plaqueRt != null && fact != null)
            {
                if (fact.text != plaqueFor) { plaqueFor = fact.text; fact.ForceMeshUpdate(); }
                float w = Mathf.Clamp(fact.renderedWidth + 240f, 760f, 1360f);
                float ph = Mathf.Clamp(fact.renderedHeight + 60f, 104f, 190f);
                plaqueRt.sizeDelta = new Vector2(w, ph);
                plaqueRt.anchoredPosition = fact.rectTransform.anchoredPosition;
                ArHudSkin.Plaque(plaqueImg, ph);
            }
        }
    }
}
