using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lampara.UI
{
    /// <summary>
    /// The game's shared UI rules (see LAMPARA_Docs/UI_Consistency_Audit): Luminari in title case (its
    /// capital T, N and M are uncial shapes, so all-capital words read badly), one beveled gold for display
    /// headings, a word under every icon button, and the round gold X to close a panel.
    /// </summary>
    public static class LamparaUI
    {
        private static readonly string[] SmallWords = { "a", "an", "and", "at", "by", "de", "del", "for", "in", "of", "on", "or", "the", "to", "y" };

        /// <summary>
        /// "THE QUIAPO FAIR" → "The Quiapo Fair". Text that is not all capitals is returned unchanged, so it is
        /// safe on anything. Roman numerals (I, V, X), "AR" and words with digits keep their letters.
        /// </summary>
        public static string Title(string text)
        {
            if (string.IsNullOrEmpty(text) || text != text.ToUpperInvariant() || text.ToLowerInvariant() == text) return text;
            var sb = new StringBuilder(text.Length);
            bool firstWord = true;
            foreach (var word in text.Split(' '))
            {
                if (sb.Length > 0) sb.Append(' ');
                sb.Append(Word(word, firstWord));
                if (word.Length > 0) firstWord = false;
            }
            return sb.ToString();
        }

        private static string Word(string w, bool first)
        {
            if (w.Length == 0) return w;
            string core = w.Trim('.', ',', '!', '?', ':', ';', '"', '\'', '(', ')', '·');
            if (core.Length == 0) return w;
            if (IsRoman(core) || core == "AR" || core == "3D" || HasDigit(core)) return w;
            string lower = w.ToLowerInvariant();
            if (!first && System.Array.IndexOf(SmallWords, core.ToLowerInvariant()) >= 0) return lower;
            // capital after the start and after a hyphen or apostrophe-less join: "NITRO-GLYCERIN" → "Nitro-Glycerin"
            var chars = lower.ToCharArray();
            bool capNext = true;
            for (int i = 0; i < chars.Length; i++)
            {
                if (char.IsLetter(chars[i])) { if (capNext) chars[i] = char.ToUpperInvariant(chars[i]); capNext = false; }
                else if (chars[i] == '-') capNext = true;
            }
            return new string(chars);
        }

        private static bool IsRoman(string s)
        {
            if (s.Length > 4) return false;
            foreach (char c in s) if (c != 'I' && c != 'V' && c != 'X') return false;
            return true;
        }

        private static bool HasDigit(string s)
        {
            foreach (char c in s) if (char.IsDigit(c)) return true;
            return false;
        }

        // ── display headings ──

        public static readonly Color GoldTop = new Color(1f, 0.9f, 0.6f);
        public static readonly Color GoldBottom = new Color(0.8f, 0.56f, 0.22f);
        public static readonly Color RedTop = new Color(0.86f, 0.22f, 0.16f);
        public static readonly Color RedBottom = new Color(0.52f, 0.07f, 0.05f);

        /// <summary>
        /// The beveled gold of the splash tagline and the chapter cards: a light-to-deep gradient with the dark
        /// edge, bevel and shadow of Resources/UI/Splash/SplashTagline (Luminari only). red = the danger variant.
        /// </summary>
        public static void GoldHeading(TMP_Text t, bool red = false)
        {
            if (t == null) return;
            var mat = Resources.Load<Material>("UI/Splash/SplashTagline");
            if (mat != null && t.font != null && mat.GetTexture(ShaderUtilities.ID_MainTex) == t.font.atlasTexture) t.fontSharedMaterial = mat;
            t.fontStyle &= ~(FontStyles.UpperCase | FontStyles.SmallCaps);
            t.text = Title(t.text);
            t.color = Color.white;
            t.enableVertexGradient = true;
            var top = red ? RedTop : GoldTop;
            var bottom = red ? RedBottom : GoldBottom;
            t.colorGradient = new VertexGradient(top, top, bottom, bottom);
        }

        /// <summary>HUD text over the 3D view (the suspicion label): parchment with the subtitles' dark edge.</summary>
        public static void HudLabel(TMP_Text t)
        {
            if (t == null) return;
            t.color = new Color32(242, 217, 160, 255);
            // on a copy of the material: TMP's outlineWidth setter throws on a text that has not woken up yet
            var src = t.fontSharedMaterial;
            if (src == null || src.name.EndsWith("(HUD)")) return;
            var m = new Material(src) { name = src.name + " (HUD)" };
            m.EnableKeyword(ShaderUtilities.Keyword_Outline);
            m.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.22f);
            m.SetColor(ShaderUtilities.ID_OutlineColor, new Color32(20, 12, 6, 255));
            t.fontSharedMaterial = m;
        }

        // ── dialogue answers ──

        /// <summary>
        /// Lays the shown answer cards out in one row that always fits the screen (16:9, 20:9 and 4:3): as wide as
        /// the screen allows (at most 620 on screen, the original size), 210 tall on screen, with upright
        /// text of 26 px on screen that may shrink to 14. The cards' own scale (1.5 in the quest scenes) is allowed
        /// for. Call it after the answers are filled in and switched on; returns each card's position.
        /// </summary>
        public static Vector2[] LayoutChoices(Button[] cards)
        {
            var shown = new System.Collections.Generic.List<Button>();
            foreach (var b in cards) if (b != null && b.gameObject.activeSelf) shown.Add(b);
            var result = new Vector2[shown.Count];
            if (shown.Count == 0) return result;

            var first = (RectTransform)shown[0].transform;
            var canvas = first.GetComponentInParent<Canvas>();
            if (canvas != null) canvas = canvas.rootCanvas;
            float screenW = canvas != null ? ((RectTransform)canvas.transform).rect.width : 1920f;
            // work in the parent's units (the parent may be scaled too)
            var parent = first.parent as RectTransform;
            if (canvas != null && parent != null && parent.lossyScale.x > 0f)
                screenW *= canvas.transform.lossyScale.x / parent.lossyScale.x;

            // the original card size on screen (460 x 140 at the scenes' 1.5 scale ≈ 620 x 210), close to the edges
            const float margin = 20f, gap = 14f;
            float avail = screenW - 2f * margin;
            // Fix_CC: phones are wider than 16:9 (2400 x 1080 = 2400 canvas units wide), so the cards may grow to 720
            // (was 620) with the art's own proportions; the text gets a bigger range (about 12 sp on a phone).
            float w = Mathf.Min(720f, (avail - gap * (shown.Count - 1)) / shown.Count);   // on-screen width
            float h = w < 500f ? 230f : Mathf.Max(210f, w * 0.34f);                          // narrow screens: a line more
            if (QuestHudSkin.Active) h = w < 500f ? 150f : Mathf.Clamp(w * 0.2f, 120f, 150f);   // Fix_DW: the nameplate cards are low and wide
            // Fix_ED: three cards across a 16:9 screen (and the Tutorial's scaled panel) are under 650 units wide: 24 units taller, so a 60-character answer gets a third line at about 10 sp.
            // On wider phone screens the cards reach 720 and need no more height.
            if (QuestHudSkin.Active && w < 650f) h += 24f;
            float x = -(w + gap) * (shown.Count - 1) * 0.5f;
            float parentW = parent != null ? parent.rect.width : 0f;
            for (int i = 0; i < shown.Count; i++)
            {
                var rt = (RectTransform)shown[i].transform;
                float s = Mathf.Max(0.01f, Mathf.Abs(rt.localScale.x));
                // Fix_ED: how big one of the card's units is on screen (the Tutorial's panel is scaled 1.1 on top of the card's 1.5)
                float onScreen = (canvas != null && canvas.transform.lossyScale.x > 0.0001f) ? Mathf.Max(0.01f, Mathf.Abs(rt.lossyScale.x) / canvas.transform.lossyScale.x) : s;
                rt.sizeDelta = new Vector2(w / s, h / s);
                QuestHudSkin.StyleCard(shown[i]);   // a new line: the card is back to its normal look (Fix_DW)
                // cards are centred on their parent; x follows the parent's centre whatever the anchors
                float anchorX = Mathf.Lerp(rt.anchorMin.x, rt.anchorMax.x, 0.5f);
                float yPos = QuestHudSkin.Active ? QuestHudSkin.CardCentreY(h, parent) : rt.anchoredPosition.y;
                result[i] = new Vector2(x - (anchorX - 0.5f) * parentW, yPos);
                rt.anchoredPosition = result[i];
                x += w + gap;

                var t = shown[i].GetComponentInChildren<TMP_Text>(true);
                if (t == null) continue;
                var trt = t.rectTransform;
                trt.anchorMin = Vector2.zero;
                trt.anchorMax = Vector2.one;
                trt.pivot = new Vector2(0.5f, 0.5f);
                // inside the drawn parchment: clear of the curled ends and of the art's empty top and bottom
                float side = Mathf.Lerp(70f, 58f, Mathf.InverseLerp(620f, 720f, w));   // a little less margin on the wider card
                float topBottom = 46f;
                if (QuestHudSkin.Active) { side = 66f; topBottom = 12f; }   // inside the nameplate: clear of the end diamonds
                trt.offsetMin = new Vector2(side, topBottom) / s;
                trt.offsetMax = new Vector2(-side, -topBottom) / s;
                t.fontStyle &= ~FontStyles.Italic;
                t.enableAutoSizing = true;
                t.fontSizeMax = 32f * Lampara.Settings.GameSettings.TextScale / s;   // Fix_CC: was 26 (a quarter smaller than the first 34); about 12 sp on a phone
                t.fontSizeMin = 26.5f / onScreen;   // Fix_ED: was 18 (a long answer shrank to 7-9 sp): about 10 sp on screen; the longest of the 1,200 answers (68 characters) needs two lines
                t.textWrappingMode = TextWrappingModes.Normal;
                t.overflowMode = TextOverflowModes.Ellipsis;
                t.alignment = TextAlignmentOptions.Center;
                t.ForceMeshUpdate();
                if (t.isTextTruncated) { t.fontSizeMin = 20f / onScreen; t.ForceMeshUpdate(); }   // Fix_GP: longer Filipino answers (up to ~107 chars) step down 25% like LocRunner.Fit instead of cutting off with "..."
            }
            return result;
        }

        /// <summary>The dialogue band behind the speaker's name and line: a darker, steadier brown so the line reads.</summary>
        public static void DialogueBand(Image band)
        {
            if (band == null) return;
            var c = band.color;
            band.color = new Color(c.r, c.g, c.b, Mathf.Max(c.a, 0.86f));
        }

        // ── icon buttons get a word ──

        /// <summary>
        /// Puts a word just under the drawn art of an icon-only button (once), size in on-screen pixels whatever
        /// the button's scale. onDark: parchment text with a dark edge (over the pause dim); otherwise dark ink
        /// (on a parchment or board panel).
        /// </summary>
        public static TextMeshProUGUI Caption(Button button, string word, bool onDark, float size = 36f)
        {
            if (button == null) return null;
            var existing = button.transform.Find("Caption");
            if (existing != null) return existing.GetComponent<TextMeshProUGUI>();
            var rt = (RectTransform)button.transform;
            float s = Mathf.Max(0.01f, Mathf.Abs(rt.localScale.x));
            float bottom = ArtBottom(rt, button.GetComponent<Image>());
            var go = new GameObject("Caption", typeof(RectTransform));
            go.layer = 5;
            var crt = (RectTransform)go.transform;
            crt.SetParent(rt, false);
            crt.anchorMin = crt.anchorMax = new Vector2(0.5f, 0.5f);
            crt.pivot = new Vector2(0.5f, 1f);
            crt.anchoredPosition = new Vector2(0f, bottom - rt.rect.center.y - 6f / s);
            crt.sizeDelta = new Vector2(320f / s, size * 1.4f / s);
            var t = go.AddComponent<TextMeshProUGUI>();
            var art = Lampara.Achievements.AchievementArt.Instance;
            if (art != null && art.font != null) t.font = art.font;
            t.text = word;
            t.fontSize = size / s;
            t.alignment = TextAlignmentOptions.Top;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Overflow;
            t.raycastTarget = false;
            if (onDark)
            {
                t.color = art != null ? art.parchmentText : new Color(0.98f, 0.93f, 0.80f);
                // set outright: a new text under a hidden panel has no material of its own yet
                if (art != null && art.lightMaterial != null) t.fontSharedMaterial = art.lightMaterial;
            }
            else
            {
                t.color = art != null ? art.ink : new Color(0.17f, 0.09f, 0.03f);
                // the panel's own text material (the font's default thins dark ink to grey)
                if (rt.parent != null)
                    foreach (var other in rt.parent.GetComponentsInChildren<TMP_Text>(true))
                        if (other != t && other.font == t.font && other.fontSharedMaterial != null) { t.fontSharedMaterial = other.fontSharedMaterial; break; }
            }
            return t;
        }

        /// <summary>
        /// The lowest drawn point of a button's art in its own rect space: the sprite's opaque outline (Tight mesh
        /// bounds), placed as the Image draws it (preserveAspect fits it inside the rect).
        /// </summary>
        private static float ArtBottom(RectTransform rt, Image img)
        {
            Rect r = rt.rect;
            if (img == null || img.sprite == null) return r.yMin;
            var sp = img.sprite;
            Vector2 px = sp.rect.size;
            if (img.preserveAspect && px.y > 0f && r.height > 0f)
            {
                float a = px.x / px.y;
                if (r.width / r.height > a) { float fw = r.height * a; r = new Rect(r.center.x - fw * 0.5f, r.yMin, fw, r.height); }
                else { float fh = r.width / a; r = new Rect(r.xMin, r.center.y - fh * 0.5f, r.width, fh); }
            }
            float ppu = sp.pixelsPerUnit;
            float fullMin = -sp.pivot.y / ppu, fullH = px.y / ppu;
            // the Tight mesh's vertices hug the opaque art (sprite.bounds is the whole rectangle)
            float minY = float.MaxValue;
            foreach (var v in sp.vertices) minY = Mathf.Min(minY, v.y);
            if (minY == float.MaxValue) minY = fullMin;
            float frac = fullH > 0f ? Mathf.Clamp01((minY - fullMin) / fullH) : 0f;
            return r.yMin + frac * r.height;
        }

        // ── the round gold X ──

        /// <summary>The round gold X in a panel's top-right corner (the same one as Options and the Glossary).</summary>
        public static Button CloseX(RectTransform panel, UnityEngine.Events.UnityAction onClick, float size = 104f, float inset = 18f)
        {
            var art = Lampara.Achievements.AchievementArt.Instance;
            var go = new GameObject("CloseX", typeof(RectTransform), typeof(Image), typeof(Button));
            go.layer = 5;
            var rt = (RectTransform)go.transform;
            rt.SetParent(panel, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1f, 1f);
            rt.anchoredPosition = new Vector2(inset, inset);
            rt.sizeDelta = new Vector2(size, size);
            var img = go.GetComponent<Image>();
            img.sprite = art != null ? art.closeButton : null;
            img.preserveAspect = true;
            var btn = go.GetComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(onClick);
            go.AddComponent<Lampara.Glossary.GlossaryPressScale>().target = rt;
            return btn;
        }
    }
}
