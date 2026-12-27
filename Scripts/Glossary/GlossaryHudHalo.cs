using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Lampara.Glossary
{
    /// <summary>
    /// The brass astrolabe around the book icon (GlossaryHudButton), so the book is easy to find during play:
    /// a lamp glow that breathes and flickers behind the book, a gold ring, an outer ring of compass ticks and an
    /// inner ring of arcs turning slowly against each other, a gleam that runs round the ring, and embers rising.
    /// While the book holds entries the player has not seen yet (or has never been opened) it burns brighter,
    /// beats faster and shows a wax seal. A tap sends a ripple out.
    ///
    /// Sits just behind the book in the same parent and follows its position, size and fade. Built from code;
    /// GlossaryHudButton adds it.
    /// </summary>
    public class GlossaryHudHalo : MonoBehaviour
    {
        private static readonly Color Gold = new Color(1f, 0.84f, 0.48f);
        private static readonly Color Amber = new Color(1f, 0.62f, 0.22f);

        private RectTransform book, rect;
        private CanvasGroup bookGroup, group;
        private Image disk, glow, ring, ticks, arcs, gleam, ripple, seal, sealRim, bookmark;
        private float bookmarkT = -1f;   // Fix_EM: a ribbon bookmark drops onto the book when something new appears in it
        private bool prevNew;
        private bool bookmarkShown;   // Fix_HD: the ribbon has dropped in for something new and stays until it is read
        private readonly List<Image> embers = new List<Image>();
        private readonly Dictionary<RectTransform, float> sizes = new Dictionary<RectTransform, float>();   // layer size x book height
        private readonly List<Vector4> emberState = new List<Vector4>();   // x angle, y life, z speed, w size
        private float t, nextGleam = 2f, gleamT = -1f, rippleT = -1f, nextNewCheck, emberClock;
        private bool hasNew;
        private float newBlend;

        // ── entrance: the book, spine first, turns to face the player and lands with its clasp; the astrolabe
        //    assembles round it. Plays the first time the book is shown (quests), or when the Lobby asks. ──
        private const float TURN = 0.45f, LAND = 0.42f, END = 1.05f;
        private static readonly Dictionary<RectTransform, float> pendingDelay = new Dictionary<RectTransform, float>();
        private static readonly Dictionary<RectTransform, GlossaryHudHalo> byBook = new Dictionary<RectTransform, GlossaryHudHalo>();
        private float entranceDelay = 0.15f, entranceT = float.NegativeInfinity;
        private bool entranceStarted, entranceDone, rustled, clasped, gleamed;
        private readonly List<Image> dust = new List<Image>();
        private readonly List<Vector3> dustState = new List<Vector3>();   // x angle, y speed, z size
        private float dustT = -1f;

        /// <summary>Plays the book's entrance <paramref name="delay"/> seconds after it is first shown (the Lobby
        /// lines it up after the menu buttons). Safe to call before the halo exists.</summary>
        public static void PlayEntrance(RectTransform book, float delay)
        {
            if (book == null) return;
            if (byBook.TryGetValue(book, out var halo) && halo != null) { if (!halo.entranceStarted) halo.entranceDelay = delay; }
            else pendingDelay[book] = delay;
        }

        /// <summary>Jumps the entrance to its end (the Lobby's tap-to-skip).</summary>
        public static void FinishEntrance(RectTransform book)
        {
            if (book != null && byBook.TryGetValue(book, out var halo) && halo != null && !halo.entranceDone) halo.EndEntrance();
        }

        private void EndEntrance()
        {
            entranceDone = entranceStarted = true;
            entranceT = END;
            if (book != null) book.localRotation = Quaternion.identity;
            foreach (var d in dust) d.color = new Color(0.9f, 0.8f, 0.6f, 0f);
        }

        private void OnDestroy()
        {
            if (book != null && byBook.TryGetValue(book, out var h) && h == this) byBook.Remove(book);
        }

        public static GlossaryHudHalo Attach(GlossaryHudButton button)
        {
            var bookRect = button.transform as RectTransform;
            if (bookRect == null || bookRect.parent == null) return null;
            var go = new GameObject("BookHalo", typeof(RectTransform));
            go.layer = button.gameObject.layer;
            go.transform.SetParent(bookRect.parent, false);
            go.transform.SetSiblingIndex(bookRect.GetSiblingIndex());   // drawn just behind the book
            var halo = go.AddComponent<GlossaryHudHalo>();
            halo.book = bookRect;
            halo.bookGroup = button.GetComponent<CanvasGroup>();
            byBook[bookRect] = halo;
            if (pendingDelay.TryGetValue(bookRect, out var d)) { halo.entranceDelay = d; pendingDelay.Remove(bookRect); }
            bookRect.localRotation = Quaternion.Euler(0f, 90f, 0f);   // edge-on (unseen) until its entrance
            halo.Build();
            button.GetComponent<Button>().onClick.AddListener(halo.Ripple);
            return halo;
        }

        private void Build()
        {
            rect = (RectTransform)transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            group = gameObject.AddComponent<CanvasGroup>();
            group.interactable = group.blocksRaycasts = false;

            disk = Layer("Disk", HaloSprites.Disk, new Color(0.10f, 0.06f, 0.03f, 0.62f), 1.55f);
            glow = Layer("Glow", Lampara.FX.FXSprites.SoftDot, Amber, 2.0f);
            arcs = Layer("Arcs", HaloSprites.Arcs, new Color(1f, 0.9f, 0.65f, 0.75f), 1.36f);
            ring = Layer("Ring", HaloSprites.Ring, Color.white, 1.5f);
            ticks = Layer("Ticks", HaloSprites.Ticks, Color.white, 1.68f);
            gleam = Layer("Gleam", HaloSprites.Comet, new Color(1f, 0.97f, 0.85f, 0f), 1.5f);
            ripple = Layer("Ripple", HaloSprites.Thin, new Color(1f, 0.9f, 0.6f, 0f), 1.5f);
            for (int i = 0; i < 7; i++)
            {
                var e = Layer("Ember", Lampara.FX.FXSprites.SoftDot, new Color(1f, 0.7f, 0.3f, 0f), 0.1f);
                embers.Add(e);
                emberState.Add(new Vector4(0f, -1f, 0f, 0f));
            }
            // wax seal: new entries to read
            // the ribbon is a child of the book itself, so it hangs in front of the cover (the halo layers sit behind it)
            var bmGo = new GameObject("Bookmark", typeof(RectTransform), typeof(Image));
            bmGo.layer = gameObject.layer;
            bmGo.transform.SetParent(book, false);
            bookmark = bmGo.GetComponent<Image>();
            bookmark.sprite = BookmarkSprite();
            bookmark.color = new Color(1f, 1f, 1f, 0f);
            bookmark.raycastTarget = false;
            var bmr = bookmark.rectTransform;
            bmr.anchorMin = bmr.anchorMax = new Vector2(0.5f, 0.5f);
            bmr.pivot = new Vector2(0.5f, 1f);
            sealRim = Layer("SealRim", HaloSprites.Dot, Gold, 0.30f);
            seal = Layer("Seal", HaloSprites.Dot, new Color(0.62f, 0.10f, 0.08f, 1f), 0.24f);
            // dust knocked up when the book lands
            for (int i = 0; i < 9; i++)
            {
                var d = Layer("Dust", Lampara.FX.FXSprites.SoftDot, new Color(0.9f, 0.8f, 0.6f, 0f), 0.1f);
                sizes.Remove(d.rectTransform);   // sized per frame, like the embers
                dust.Add(d);
                dustState.Add(new Vector3(Mathf.Lerp(200f, 340f, i / 8f) * Mathf.Deg2Rad + Random.Range(-0.15f, 0.15f), Random.Range(0.45f, 0.75f), Random.Range(0.06f, 0.11f)));
            }
            CheckNew();
        }

        private Image Layer(string name, Sprite sprite, Color color, float size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = gameObject.layer;
            go.transform.SetParent(transform, false);
            var img = go.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = false;
            var r = img.rectTransform;
            r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
            r.pivot = new Vector2(0.5f, 0.5f);
            r.sizeDelta = Vector2.zero;
            sizes[r] = size;
            return img;
        }

        private void Ripple()
        {
            rippleT = 0f;
            gleamT = 0f;   // and a gleam runs round
        }

        private void CheckNew()
        {
            nextNewCheck = Time.unscaledTime + 3f;
            hasNew = GlossaryHaloState.HasUnseenEntries();
        }

        private void LateUpdate()
        {
            if (book == null) { Destroy(gameObject); return; }
            float dt = Mathf.Min(Time.unscaledDeltaTime, 1f / 20f);
            t += dt;

            // follow the book: place, size, press scale and fade
            rect.position = book.TransformPoint(book.rect.center);
            float h = Mathf.Max(book.rect.width, book.rect.height);
            rect.sizeDelta = new Vector2(h, h);
            rect.localScale = book.localScale;
            float alpha = (bookGroup != null ? bookGroup.alpha : 1f) * (book.gameObject.activeInHierarchy ? 1f : 0f);

            // entrance: counts from the first time the book is shown
            float reveal = 1f, bloom = 0f;
            if (!entranceDone)
            {
                if (!entranceStarted) { if (alpha > 0.01f) { entranceStarted = true; entranceT = -entranceDelay; } }
                else entranceT += Mathf.Min(Time.unscaledDeltaTime, 1f / 15f);   // same step as LobbyMenuAnimator, so it stays in time with the menu
                float u = entranceStarted ? entranceT : -1f;
                // the book turns from its spine to face the player, a small roll settling as it lands
                float tp = Mathf.Clamp01(u / TURN);
                float yaw = u < 0f ? 90f : Mathf.LerpUnclamped(90f, 0f, Lampara.Achievements.AchievementUI.EaseOutBack(tp));
                float roll = u < 0f ? -9f : Mathf.Lerp(-9f, 0f, Lampara.Achievements.AchievementUI.EaseOut(tp));
                book.localRotation = Quaternion.Euler(0f, yaw, roll);
                if (u >= 0f && !rustled) { rustled = true; var c = GlossarySfx.Rustle(0.3f); if (c != null) Lampara.FX.JuiceAudio.Play(c, 0.35f); }
                if (u >= LAND && !clasped)
                {
                    clasped = true;
                    var c = GlossarySfx.Clasp(); if (c != null) Lampara.FX.JuiceAudio.Play(c, 0.55f);
                    rippleT = 0f;
                    dustT = 0f;
                }
                if (u >= 0.72f && !gleamed) { gleamed = true; gleamT = 0f; }
                reveal = Mathf.Clamp01((u - 0.1f) / 0.45f);
                bloom = Mathf.Clamp01(1f - Mathf.Abs(u - 0.6f) / 0.35f);
                if (u >= END) EndEntrance();
            }
            group.alpha = alpha * (entranceDone ? 1f : Mathf.SmoothStep(0f, 1f, reveal));
            if (alpha <= 0.001f) return;
            if (Time.unscaledTime >= nextNewCheck) CheckNew();
            newBlend = Mathf.MoveTowards(newBlend, hasNew ? 1f : 0f, dt * 1.5f);
            if (entranceDone) { if (hasNew && !prevNew) StartBookmark(); if (!hasNew) bookmarkShown = false; prevNew = hasNew; }
            UpdateBookmark(h, dt);

            foreach (var kv in sizes)
                if (kv.Key != null && embers.IndexOf(kv.Key.GetComponent<Image>()) < 0) kv.Key.sizeDelta = new Vector2(h, h) * kv.Value;

            // lamp glow: slow breath, a candle's flicker on top, brighter and quicker with something new to read
            float period = Mathf.Lerp(3.4f, 1.6f, newBlend);
            float breath = 0.5f + 0.5f * Mathf.Sin(t * Mathf.PI * 2f / period);
            float flicker = (Mathf.PerlinNoise(t * 3.1f, 0.37f) - 0.5f) * 0.18f;
            float g = Mathf.Lerp(0.28f, 0.52f, breath) + flicker + newBlend * 0.22f;
            glow.color = new Color(Amber.r, Amber.g, Amber.b, Mathf.Clamp01(g + bloom * 0.45f));
            glow.rectTransform.localScale = Vector3.one * (Mathf.Lerp(0.92f, 1.06f, breath) + newBlend * 0.08f + bloom * 0.25f);

            // rings turning against each other; the ring itself swells a touch with the breath.
            // In the entrance the ring grows into place and the two rings spin in and settle.
            float assemble = Lampara.Achievements.AchievementUI.EaseOut(reveal);
            ticks.rectTransform.localEulerAngles = new Vector3(0f, 0f, -t * 7f - (1f - assemble) * 160f);
            arcs.rectTransform.localEulerAngles = new Vector3(0f, 0f, t * 13f + (1f - assemble) * 220f);
            float grow = Mathf.LerpUnclamped(0.6f, 1f, Lampara.Achievements.AchievementUI.EaseOutBack(reveal));
            ring.rectTransform.localScale = Vector3.one * grow * (1f + 0.018f * breath + 0.02f * newBlend * breath);
            ticks.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.8f, 1f, assemble);

            // dust knocked up when the book lands
            if (dustT >= 0f)
            {
                dustT += dt;
                float d = dustT / 0.6f;
                for (int i = 0; i < dust.Count; i++)
                {
                    var s = dustState[i];
                    Vector2 dir = new Vector2(Mathf.Cos(s.x), Mathf.Sin(s.x) * 0.45f);   // flattened: dust spreads along the ground
                    float travel = (1f - (1f - d) * (1f - d)) * s.y * h;
                    dust[i].rectTransform.anchoredPosition = new Vector2(0f, -0.42f * h) + dir * travel + new Vector2(0f, d * 0.08f * h);
                    dust[i].rectTransform.sizeDelta = new Vector2(h, h) * s.z * (1f + d * 0.8f);
                    dust[i].color = new Color(0.92f, 0.82f, 0.62f, Mathf.Clamp01(1f - d) * 0.75f);
                }
                if (d >= 1f) { dustT = -1f; foreach (var x in dust) x.color = new Color(0.9f, 0.8f, 0.6f, 0f); }
            }

            // gleam running round the ring
            if (gleamT < 0f && t >= nextGleam) gleamT = 0f;
            if (gleamT >= 0f)
            {
                gleamT += dt;
                const float dur = 1.15f;
                float p = gleamT / dur;
                gleam.rectTransform.localEulerAngles = new Vector3(0f, 0f, 90f - p * 360f);
                gleam.color = new Color(1f, 0.97f, 0.85f, Mathf.Sin(Mathf.Clamp01(p) * Mathf.PI) * 0.95f);
                if (p >= 1f)
                {
                    gleamT = -1f;
                    gleam.color = new Color(1f, 0.97f, 0.85f, 0f);
                    nextGleam = t + Mathf.Lerp(Random.Range(4.5f, 6.5f), Random.Range(2.2f, 3f), newBlend);
                }
            }

            // ripple from a tap
            if (rippleT >= 0f)
            {
                rippleT += dt;
                float p = rippleT / 0.55f;
                ripple.rectTransform.localScale = Vector3.one * Mathf.Lerp(1f, 1.7f, 1f - (1f - p) * (1f - p));
                ripple.color = new Color(1f, 0.9f, 0.6f, (1f - p) * 0.9f);
                if (p >= 1f) { rippleT = -1f; ripple.color = new Color(1f, 0.9f, 0.6f, 0f); }
            }

            // embers drifting up from the ring
            emberClock -= dt;
            if (emberClock <= 0f && entranceDone)
            {
                emberClock = Mathf.Lerp(0.9f, 0.45f, newBlend) * Random.Range(0.7f, 1.3f);
                for (int i = 0; i < emberState.Count; i++)
                    if (emberState[i].y < 0f) { emberState[i] = new Vector4(Random.Range(0f, Mathf.PI * 2f), 0f, Random.Range(0.35f, 0.6f), Random.Range(0.05f, 0.09f)); break; }
            }
            for (int i = 0; i < emberState.Count; i++)
            {
                var s = emberState[i];
                var e = embers[i];
                if (s.y < 0f) { e.color = new Color(1f, 0.7f, 0.3f, 0f); continue; }
                s.y += dt / 1.8f;
                emberState[i] = s;
                if (s.y >= 1f) { emberState[i] = new Vector4(0f, -1f, 0f, 0f); e.color = new Color(1f, 0.7f, 0.3f, 0f); continue; }
                float r = 0.72f * h;
                Vector2 start = new Vector2(Mathf.Cos(s.x), Mathf.Sin(s.x)) * r;
                Vector2 pos = start + new Vector2(Mathf.Sin(t * 2f + s.x * 3f) * 0.05f * h, s.y * s.z * h);
                e.rectTransform.anchoredPosition = pos;
                e.rectTransform.sizeDelta = new Vector2(h, h) * s.w;
                e.color = new Color(1f, Mathf.Lerp(0.75f, 0.5f, s.y), 0.3f, Mathf.Sin(s.y * Mathf.PI) * 0.85f);
            }

            // the wax seal for new entries, top right, with a small bob
            float sealA = newBlend;
            Vector2 sealPos = new Vector2(0.5f, 0.5f) * h + new Vector2(0f, Mathf.Sin(t * 3.2f) * 0.02f * h);
            seal.rectTransform.anchoredPosition = sealRim.rectTransform.anchoredPosition = sealPos;
            float pop = 1f + 0.08f * Mathf.Max(0f, Mathf.Sin(t * Mathf.PI * 2f / period));
            seal.rectTransform.localScale = sealRim.rectTransform.localScale = Vector3.one * pop;
            seal.color = new Color(0.62f, 0.10f, 0.08f, sealA);
            sealRim.color = new Color(Gold.r, Gold.g, Gold.b, sealA);
        }

        // ── Fix_EM: the bookmark ──

        private static Sprite bookmarkSprite;

        /// <summary>A crimson ribbon with a gold edge and a V notch at the foot (built once).</summary>
        private static Sprite BookmarkSprite()
        {
            if (bookmarkSprite != null) return bookmarkSprite;
            const int W = 40, H = 120;
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "FX_Bookmark" };
            var px = new Color32[W * H];
            var red = new Color(0.66f, 0.11f, 0.09f); var dark = new Color(0.42f, 0.05f, 0.05f);
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float u = (x + 0.5f) / W, v = (y + 0.5f) / H;   // v = 0 at the foot
                    float notch = 0.16f * (1f - Mathf.Abs(u - 0.5f) * 2f);   // the V cut into the foot
                    float a = v < notch ? 0f : 1f;
                    float edge = Mathf.Min(u, 1f - u);
                    Color c = Color.Lerp(dark, red, Mathf.Clamp01(0.45f + edge * 2.2f));
                    if (edge < 0.07f || (v < notch + 0.05f && v >= notch)) c = Color.Lerp(c, Gold, 0.85f);   // a thin gold edge
                    px[y * W + x] = new Color(c.r, c.g, c.b, a);
                }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return bookmarkSprite = Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(0.5f, 0.5f), 100f);
        }

        private void StartBookmark()
        {
            bookmarkT = 0f;
            bookmarkShown = true;
            var page = Lampara.FX.SfxFiles.Get("Sfx_PageTurn_2");
            if (page != null) Lampara.FX.JuiceAudio.Play(page, 0.35f, 1.15f);
        }

        /// <summary>Fix_HD: when something new appears in the Book (after the book's own intro) the ribbon drops from above onto
        /// the cover, just inside its top edge (a small bounce), swings on its top edge and stays there; once the new entries
        /// are read it fades away. (Fix_HC had it on the cover all the time.)</summary>
        private void UpdateBookmark(float h, float dt)
        {
            if (bookmark == null) return;
            var rt = bookmark.rectTransform;
            const float Drop = 0.4f, Settle = 1.9f;
            float back = 1f;
            if (bookmarkT >= 0f)
            {
                bookmarkT += dt;
                float u = Mathf.Clamp01(bookmarkT / Drop);
                back = 1f + 1.9f * Mathf.Pow(u - 1f, 3f) + 0.9f * Mathf.Pow(u - 1f, 2f);   // ease-out-back
            }
            // Fix_EO: it hangs from the COVER's top edge, not from the top of the picture's box. The picture of the book
            // (GlossaryBookIcon.png, 512 x 512) has its cover from 12% to 86% across and from 4.1% down; measured from the file.
            float bw = book.rect.width, bh = book.rect.height;
            float sw = bw, sh = bh;
            var bookImage = book.GetComponent<Image>();
            if (bookImage != null && bookImage.sprite != null && bookImage.preserveAspect)
            {
                var sr = bookImage.sprite.rect;
                float fit = Mathf.Min(bw / sr.width, bh / sr.height);
                sw = sr.width * fit; sh = sr.height * fit;
            }
            float coverTop = 0.5f * sh - 0.041f * sh;
            float rest = coverTop - 0.03f * sh;   // Fix_HC lowered it onto the cover (-0.06); Fix_HD: a little higher again
            rt.sizeDelta = new Vector2(0.12f * sw, 0.40f * sh);
            rt.anchoredPosition = new Vector2(-0.14f * sw, Mathf.LerpUnclamped(rest + 0.7f * sh, rest, back));
            float s = bookmarkT >= 0f ? Mathf.Max(0f, bookmarkT - Drop * 0.7f) : 99f;
            rt.localRotation = Quaternion.Euler(0f, 0f, 14f * Mathf.Exp(-3.2f * s) * Mathf.Sin(9f * s));
            // in with its drop, then held while there is something new to read; a quick fade once it has been read
            float alpha = bookmarkT >= 0f ? Mathf.Clamp01(bookmarkT / 0.1f)
                                          : Mathf.MoveTowards(bookmark.color.a, bookmarkShown ? 1f : 0f, dt * 4f);
            if (bookmark.color.a != alpha) bookmark.color = new Color(1f, 1f, 1f, alpha);
            if (bookmarkT >= Settle) bookmarkT = -1f;
        }
    }
}
