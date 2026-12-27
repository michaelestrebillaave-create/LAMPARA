using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Lampara.Achievements;
using Lampara.Settings;

namespace Lampara.UI
{
    /// <summary>
    /// Fix_GX: the fun-fact card (<see cref="Lampara.Quests.FunFacts"/>): a plain dark panel with a thin gold line that slides in on the right, under the
    /// suspicion meter (the dialogue shots keep the speaker's face in the middle; a first version under the pause button covered it),
    /// "Fun Fact" over the gold title and the cream text, and goes after a reading time. It never stops the dialogue and never takes
    /// a tap (taps go on to the dialogue). It waits while a place card or a mini 3D scene is on screen, hides while the game is
    /// paused (the pause menu sits under it) and its clock stops then. One card at a time: a new fact replaces the old one.
    /// </summary>
    public class FunFactCard : MonoBehaviour
    {
        private const float Width = 620f;
        private const float TopY = -248f;          // under the suspicion meter and its "Suspicion" label, with a gap
        private const float RightX = -74f;         // the HUD's corner line (Fix_FI)
        private const float SlideX = 60f;
        private const float MaxWait = 25f;         // a fact that cannot show within this time is dropped (it is still kept in the Book)

        private static FunFactCard current;
        public static bool Showing => current != null && current.group != null && current.group.alpha > 0.05f;
        public static string ShownTitle => current != null && current.title != null ? current.title.text : "";

        private CanvasGroup group;
        private RectTransform card;
        private TextMeshProUGUI kicker, title, body;
        private float waited, shown, hold, alpha;
        private bool started;

        public static void Show(string titleText, string bodyText)
        {
            if (current != null) Destroy(current.gameObject);
            var go = new GameObject("FunFactCard", typeof(RectTransform));
            go.layer = 5;
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 30;   // over the dialogue (10) and the mini-scene bars (5), under the Book (500) and every notice card
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 1f;
            go.AddComponent<LocSkip>();   // already translated
            current = go.AddComponent<FunFactCard>();
            current.Build(titleText, bodyText);
        }

        private void Build(string titleText, string bodyText)
        {
            group = gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.blocksRaycasts = false;
            group.interactable = false;

            card = new GameObject("Card", typeof(RectTransform)).GetComponent<RectTransform>();
            card.gameObject.layer = 5;
            card.SetParent(transform, false);
            card.anchorMin = card.anchorMax = new Vector2(1f, 1f);
            card.pivot = new Vector2(1f, 1f);
            // the board (Mico: simple): a plain dark panel, a thin gold line round it, a fainter inner line with a small diamond at each corner
            var edge = card.gameObject.AddComponent<Image>();
            edge.raycastTarget = false;
            edge.color = new Color(0.83f, 0.66f, 0.32f, 0.85f);
            var fill = new GameObject("Fill", typeof(RectTransform)).AddComponent<Image>();
            fill.gameObject.layer = 5;
            fill.transform.SetParent(card, false);
            fill.raycastTarget = false;
            fill.color = new Color(0.10f, 0.07f, 0.045f, 0.92f);
            var frt = fill.rectTransform;
            frt.anchorMin = Vector2.zero; frt.anchorMax = Vector2.one;
            frt.offsetMin = new Vector2(2f, 2f); frt.offsetMax = new Vector2(-2f, -2f);
            const float inset = 8f;
            var line = new Color(0.83f, 0.66f, 0.32f, 0.45f);
            Edge("InnerTop", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(inset, -inset - 1f), new Vector2(-inset, -inset), line);
            Edge("InnerBottom", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(inset, inset), new Vector2(-inset, inset + 1f), line);
            Edge("InnerLeft", new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(inset, inset), new Vector2(inset + 1f, -inset), line);
            Edge("InnerRight", new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(-inset - 1f, inset), new Vector2(-inset, -inset), line);
            var gold = new Color(0.86f, 0.69f, 0.34f, 0.95f);
            foreach (var c in new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) })
            {
                var d = Edge("Corner", c, c, Vector2.zero, Vector2.zero, gold);
                d.rectTransform.sizeDelta = new Vector2(9f, 9f);
                d.rectTransform.anchoredPosition = new Vector2(c.x > 0f ? -inset : inset, c.y > 0f ? -inset : inset);
                d.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            }

            var art = AchievementArt.Instance;
            var font = art != null ? art.font : null;
            kicker = Text("Kicker", Loc.T("Fun Fact"), 23f, ArHudSkin.SoftCream, font);
            kicker.characterSpacing = 6f;
            title = Text("Title", titleText, 33f, new Color32(0xF2, 0xC4, 0x6A, 0xFF), font);
            body = Text("Body", bodyText, 27f, ArHudSkin.Cream, font);
            body.textWrappingMode = TextWrappingModes.Normal;

            // lay out: kicker, title, a short gold rule, the text, each as tall as it needs; the board follows
            float inner = Width - 64f;
            float y = -26f;
            y = Lay(kicker, inner, y, 2f);
            y = Lay(title, inner, y, 8f);
            var rule = new GameObject("Rule", typeof(RectTransform)).AddComponent<Image>();
            rule.gameObject.layer = 5;
            rule.transform.SetParent(card, false);
            rule.raycastTarget = false;
            rule.color = new Color(0.83f, 0.66f, 0.32f, 0.55f);
            var rrt = rule.rectTransform;
            rrt.anchorMin = rrt.anchorMax = new Vector2(0.5f, 1f);
            rrt.pivot = new Vector2(0.5f, 1f);
            rrt.sizeDelta = new Vector2(Width * 0.42f, 2f);
            rrt.anchoredPosition = new Vector2(0f, y);
            y -= 12f;
            y = Lay(body, inner, y, 0f);
            float height = -y + 28f;
            card.sizeDelta = new Vector2(Width, height);
            card.anchoredPosition = new Vector2(RightX + SlideX, TopY);
            hold = Mathf.Clamp(4.5f + bodyText.Length / 28f, 6f, 11f);   // time to read it
        }

        /// <summary>A plain coloured rect on the card (the border's lines and corner diamonds).</summary>
        private Image Edge(string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax, Color color)
        {
            var img = new GameObject(name, typeof(RectTransform)).AddComponent<Image>();
            img.gameObject.layer = 5;
            img.transform.SetParent(card, false);
            img.raycastTarget = false;
            img.color = color;
            var rt = img.rectTransform;
            rt.anchorMin = anchorMin; rt.anchorMax = anchorMax;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = offsetMin; rt.offsetMax = offsetMax;
            return img;
        }

        private TextMeshProUGUI Text(string name, string text, float size, Color color, TMP_FontAsset font)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = 5;
            go.transform.SetParent(card, false);
            var t = go.AddComponent<TextMeshProUGUI>();
            if (font != null) t.font = font;
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = TextAlignmentOptions.Center;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.raycastTarget = false;
            return t;
        }

        private static float Lay(TextMeshProUGUI t, float width, float y, float gap)
        {
            var rt = t.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            if (t.textWrappingMode == TextWrappingModes.NoWrap)
            {
                float w = t.GetPreferredValues(t.text).x;
                if (w > width) t.fontSize *= width / w;   // a long title is drawn a little smaller
            }
            float h = t.GetPreferredValues(t.text, width, 0f).y;
            rt.sizeDelta = new Vector2(width, h);
            rt.anchoredPosition = new Vector2(0f, y);
            return y - h - gap;
        }

        private static bool SomethingElseOnScreen =>
            Lampara.Quests.LineBeats.Playing || ScreenFade.IsBusy || ScreenFade.Cover > 0.05f;

        private void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            bool paused = PauseService.IsPaused || Time.timeScale <= 0f;
            if (!started)
            {
                if (SomethingElseOnScreen || paused)
                {
                    waited += dt;
                    if (waited > MaxWait) Destroy(gameObject);
                    return;
                }
                started = true;
                Lampara.FX.JuiceAudio.Play(Lampara.FX.JuiceSfx.QuillTick(), 0.6f, 1.1f);
            }
            bool hide = paused || Lampara.Quests.LineBeats.Playing;
            if (!hide) shown += dt;
            float target = hide || shown > hold ? 0f : 1f;
            alpha = Mathf.MoveTowards(alpha, target, dt / (target > alpha ? 0.35f : 0.45f));
            group.alpha = alpha;
            float slide = 1f - Mathf.SmoothStep(0f, 1f, alpha);
            card.anchoredPosition = new Vector2(RightX + SlideX * slide, TopY);
            if (shown > hold && alpha <= 0f) Destroy(gameObject);
        }

        private void OnDestroy() { if (current == this) current = null; }
    }
}
