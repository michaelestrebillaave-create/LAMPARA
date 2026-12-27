using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Lampara.FX;
using Lampara.Settings;

namespace Lampara.Quests
{
    /// <summary>
    /// Fix_GJ: after an artifact is found in AR, it is covered in dust. Swiping a finger over it wipes the dust away
    /// (a soft rustle, a little dust at the finger); once about 70% is clear the rest blows off and Scan appears.
    /// The dust sits over the artifact's screen rectangle and only shows while the player is looking at it in range.
    /// Hunt-only: nothing is saved.
    /// </summary>
    public sealed class ARDustWipe : MonoBehaviour, IPointerDownHandler, IDragHandler
    {
        const int Size = 128;
        const float Brush = 0.15f, ClearAt = 0.3f;
        Texture2D dust;
        Color32[] pixels;
        float total, remaining, rustleAt, burstAt, hintTime, fadeOut = -1f;
        RawImage image;
        RectTransform rt, hint, label;
        Canvas canvas;
        Func<Rect?> screenRect;
        bool shown = true;

        public bool Cleared { get; private set; }

        public static ARDustWipe Begin(Canvas canvas, Func<Rect?> screenRect, TMP_FontAsset font)
        {
            if (canvas == null) return null;
            var go = new GameObject("ARDustWipe", typeof(RectTransform));
            go.layer = 5;
            var wipe = go.AddComponent<ARDustWipe>();
            wipe.canvas = canvas.rootCanvas; wipe.screenRect = screenRect;
            wipe.rt = (RectTransform)go.transform;
            wipe.rt.SetParent(wipe.canvas.transform, false);
            wipe.rt.anchorMin = wipe.rt.anchorMax = new Vector2(0.5f, 0.5f);
            wipe.Build(font);
            wipe.SetShown(false);
            return wipe;
        }

        void Build(TMP_FontAsset font)
        {
            dust = new Texture2D(Size, Size, TextureFormat.RGBA32, false) { name = "AR_Dust_Runtime", wrapMode = TextureWrapMode.Clamp };
            pixels = new Color32[Size * Size];
            var rnd = new System.Random(7);
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    float dx = (x + 0.5f) / Size * 2f - 1f, dy = (y + 0.5f) / Size * 2f - 1f;
                    float edge = Mathf.Clamp01((1f - Mathf.Sqrt(dx * dx + dy * dy)) / 0.35f);   // a soft cloud, not a square
                    float grain = 0.78f + (float)rnd.NextDouble() * 0.22f;
                    float blotch = 0.85f + 0.15f * Mathf.Sin(x * 0.21f + Mathf.Sin(y * 0.13f) * 2f) * Mathf.Cos(y * 0.17f);
                    float tone = (float)rnd.NextDouble() * 0.08f;
                    byte a = (byte)(Mathf.Clamp01(edge * grain * blotch) * 245f);
                    pixels[y * Size + x] = new Color32((byte)((0.56f + tone) * 255f), (byte)((0.48f + tone) * 255f), (byte)((0.38f + tone) * 255f), a);
                    total += a;
                }
            remaining = total;
            dust.SetPixels32(pixels); dust.Apply(false, false);
            image = gameObject.AddComponent<RawImage>(); image.texture = dust; image.raycastTarget = true;

            var plaque = new GameObject("WipeLabel", typeof(RectTransform), typeof(Image)); plaque.layer = 5;
            label = (RectTransform)plaque.transform; label.SetParent(rt, false);
            label.anchorMin = label.anchorMax = new Vector2(0.5f, 0f); label.pivot = new Vector2(0.5f, 1f);
            label.anchoredPosition = new Vector2(0f, -10f); label.sizeDelta = new Vector2(330f, 58f);
            var plaqueImage = plaque.GetComponent<Image>(); plaqueImage.raycastTarget = false;
            Lampara.UI.ArHudSkin.Plaque(plaqueImage, 58f);
            var textGo = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI)); textGo.layer = 5;
            var text = textGo.GetComponent<TextMeshProUGUI>(); text.rectTransform.SetParent(label, false);
            text.rectTransform.anchorMin = Vector2.zero; text.rectTransform.anchorMax = Vector2.one;
            text.rectTransform.offsetMin = new Vector2(20f, 4f); text.rectTransform.offsetMax = new Vector2(-20f, -4f);
            text.font = font != null ? font : TMP_Settings.defaultFontAsset; text.fontSize = 30f; text.enableAutoSizing = true; text.fontSizeMin = 22f; text.fontSizeMax = 30f;
            text.alignment = TextAlignmentOptions.Center; text.color = Lampara.UI.ArHudSkin.Cream; text.raycastTarget = false;
            text.text = Loc.T("Wipe the Dust");

            var finger = new GameObject("SwipeHint", typeof(RectTransform), typeof(Image)); finger.layer = 5;
            hint = (RectTransform)finger.transform; hint.SetParent(rt, false); hint.sizeDelta = Vector2.one * 70f;
            var fi = finger.GetComponent<Image>(); fi.sprite = FXSprites.SoftDot; fi.color = new Color(1f, 0.97f, 0.88f, 0.75f); fi.raycastTarget = false;
        }

        public void SetShown(bool on)
        {
            if (Cleared && fadeOut < 0f) on = false;
            if (shown == on) return;
            shown = on; image.enabled = on; label.gameObject.SetActive(on); hint.gameObject.SetActive(on);
            if (on) hintTime = 0f;
        }

        void LateUpdate()
        {
            if (fadeOut >= 0f)
            {
                fadeOut += Time.deltaTime;
                float k = 1f - Mathf.Clamp01(fadeOut / 0.35f);
                image.color = new Color(1f, 1f, 1f, k); rt.localScale = Vector3.one * (1f + 0.15f * (1f - k));
                if (k <= 0f) { fadeOut = -1f; SetShown(false); }
            }
            Rect? r = screenRect != null ? screenRect() : null;
            if (r == null) { if (!Cleared) SetShown(false); return; }
            Vector2 a, b;
            var cam = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            var parent = (RectTransform)rt.parent;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, r.Value.min, cam, out a);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, r.Value.max, cam, out b);
            rt.anchoredPosition = (a + b) * 0.5f;
            rt.sizeDelta = new Vector2(Mathf.Abs(b.x - a.x), Mathf.Abs(b.y - a.y));
            if (!shown) return;
            // a finger glides across the dust for the first seconds, to show the swipe
            hintTime += Time.deltaTime;
            float h = Mathf.Clamp01(1f - (hintTime - 2.4f) / 0.4f);
            float s = Mathf.Repeat(hintTime / 1.2f, 1f);
            hint.anchoredPosition = new Vector2(Mathf.Lerp(-0.32f, 0.32f, Mathf.SmoothStep(0f, 1f, s)) * rt.sizeDelta.x, Mathf.Sin(s * Mathf.PI) * 0.08f * rt.sizeDelta.y);
            hint.GetComponent<Image>().color = new Color(1f, 0.97f, 0.88f, 0.75f * h * Mathf.Sin(s * Mathf.PI));
        }

        public void OnPointerDown(PointerEventData e) => Wipe(e.position, e.pressEventCamera);
        public void OnDrag(PointerEventData e) => Wipe(e.position, e.pressEventCamera);

        /// <summary>Wipes the dust under a screen point (public for tests).</summary>
        public void Wipe(Vector2 screen, Camera eventCamera)
        {
            if (Cleared || !shown) return;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, screen, eventCamera, out var local)) return;
            Vector2 size = rt.rect.size; if (size.x < 1f || size.y < 1f) return;
            float u = local.x / size.x + 0.5f, v = local.y / size.y + 0.5f;
            int cx = Mathf.RoundToInt(u * Size), cy = Mathf.RoundToInt(v * Size), radius = Mathf.CeilToInt(Brush * Size);
            bool changed = false;
            for (int y = Mathf.Max(0, cy - radius); y < Mathf.Min(Size, cy + radius); y++)
                for (int x = Mathf.Max(0, cx - radius); x < Mathf.Min(Size, cx + radius); x++)
                {
                    float d = new Vector2(x - cx, y - cy).magnitude / radius;
                    if (d >= 1f) continue;
                    int i = y * Size + x; byte before = pixels[i].a; if (before == 0) continue;
                    byte after = (byte)(before * Mathf.Clamp01(d * d * 0.9f));
                    if (after == before) continue;
                    remaining -= before - after; pixels[i].a = after; changed = true;
                }
            if (!changed) return;
            dust.SetPixels32(pixels); dust.Apply(false, false);
            hintTime = 99f;
            if (Time.unscaledTime >= rustleAt) { rustleAt = Time.unscaledTime + 0.22f; JuiceAudio.Play(SfxFiles.Get("Sfx_PagesRustle"), 0.18f); }
            if (Time.unscaledTime >= burstAt) { burstAt = Time.unscaledTime + 0.12f; UIBurst.BurstAtScreen(canvas, screen, new Color(0.7f, 0.62f, 0.5f, 1f), 5, 260f, 0.5f, 12f); }
            if (remaining <= total * ClearAt) Clear();
        }

        public float Fraction => total > 0f ? 1f - remaining / total : 1f;

        void Clear()
        {
            Cleared = true; fadeOut = 0f; label.gameObject.SetActive(false); hint.gameObject.SetActive(false);
            JuiceAudio.Play(JuiceSfx.Chime(), 0.4f); Haptics.Pulse(Haptics.Pattern.Medium);
            UIBurst.BurstAtScreen(canvas, RectTransformUtility.WorldToScreenPoint(canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera, rt.position),
                new Color(0.72f, 0.64f, 0.52f, 1f), 30, 520f, 0.9f, 20f);
        }

        void OnDestroy() { if (dust != null) Destroy(dust); }
    }
}
