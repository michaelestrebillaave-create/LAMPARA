using UnityEngine;

/// <summary>
/// Procedural art and placeholder audio for the "Light the Lamp" splash intro.
/// Everything is generated at runtime, so the splash works before any real assets are imported:
///   textures — soft glow, ember dot, shockwave ring, light-sweep band, vignette, diamond ornament, tapered rule
///   audio    — ember crackle, ignition whoosh, deep impact, reveal chime, fire ambience
/// Replace any sound by dropping a real clip into the matching slot on SplashIntroController.
/// </summary>
public static class SplashFX
{
    // ─────────────────────────────────────────────── textures

    /// <summary>Radial glow: bright centre fading to transparent. Higher power = tighter core.</summary>
    public static Sprite Glow(int size, float power)
    {
        var tex = NewTexture(size, size);
        var px = new Color32[size * size];
        float r = size * 0.5f;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Mathf.Clamp01(Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r)) / r);
                float a = Mathf.Pow(1f - d, power);
                px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
        return ToSprite(tex, px);
    }

    /// <summary>Thin soft ring (shockwave).</summary>
    public static Sprite Ring(int size, float radius01, float thickness01)
    {
        var tex = NewTexture(size, size);
        var px = new Color32[size * size];
        float r = size * 0.5f;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r)) / r;
                float a = Mathf.Clamp01(1f - Mathf.Abs(d - radius01) / thickness01);
                a = a * a * (3f - 2f * a);
                px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
        return ToSprite(tex, px);
    }

    /// <summary>Vertical light band, bright in the middle, for sweeping across the logo.</summary>
    public static Sprite SweepBand(int width, int height)
    {
        var tex = NewTexture(width, height);
        var px = new Color32[width * height];
        for (int x = 0; x < width; x++)
        {
            float u = Mathf.Abs((x + 0.5f) / width * 2f - 1f);
            float a = Mathf.Pow(1f - u, 2.2f);
            for (int y = 0; y < height; y++)
                px[y * width + x] = new Color32(255, 255, 255, (byte)(a * 255));
        }
        return ToSprite(tex, px);
    }

    /// <summary>Dark edges, clear centre — pulls the eye to the logo.</summary>
    public static Sprite Vignette(int w, int h)
    {
        var tex = NewTexture(w, h);
        var px = new Color32[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float u = (x + 0.5f) / w * 2f - 1f, v = (y + 0.5f) / h * 2f - 1f;
                float d = Mathf.Sqrt(u * u * 0.9f + v * v * 1.25f);
                float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 1.35f, d));
                px[y * w + x] = new Color32(0, 0, 0, (byte)(a * 255));
            }
        return ToSprite(tex, px);
    }

    /// <summary>Small four-point diamond ornament.</summary>
    public static Sprite Diamond(int size)
    {
        var tex = NewTexture(size, size);
        var px = new Color32[size * size];
        float r = size * 0.5f;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = (Mathf.Abs(x + 0.5f - r) + Mathf.Abs(y + 0.5f - r)) / r; // L1 distance → diamond
                float a = Mathf.Clamp01((1f - d) * 6f);
                px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
        return ToSprite(tex, px);
    }

    /// <summary>Horizontal rule at full thickness on the left, tapering to a point and fading out on the right.</summary>
    public static Sprite TaperedRule(int width, int height)
    {
        var tex = NewTexture(width, height);
        var px = new Color32[width * height];
        float mid = height * 0.5f;
        for (int x = 0; x < width; x++)
        {
            float u = (x + 0.5f) / width;
            float half = Mathf.Lerp(height * 0.5f - 1f, 0.3f, Mathf.Pow(u, 0.8f));   // half thickness, in pixels
            float fade = 1f - u * u;
            for (int y = 0; y < height; y++)
            {
                float a = Mathf.Clamp01(half - Mathf.Abs(y + 0.5f - mid) + 0.5f) * fade;
                px[y * width + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
        }
        return ToSprite(tex, px);
    }

    /// <summary>Solid 4×4 white, for flat lines and overlays.</summary>
    public static Sprite White()
    {
        var tex = NewTexture(4, 4);
        var px = new Color32[16];
        for (int i = 0; i < 16; i++) px[i] = new Color32(255, 255, 255, 255);
        return ToSprite(tex, px);
    }

    /// <summary>
    /// Mask of only the bright lettering of a logo sprite: its dark outline and drop shadow are dropped, so an
    /// effect masked by it (the light sweep) stays on the letters. The sprite's texture does not need Read/Write:
    /// it is copied back from the GPU. The bright/dark split is picked from the logo itself (Otsu threshold),
    /// so a replacement logo works too. Returns null when the sprite can't be processed; letterBounds01 is the
    /// lettering's bounding box as a fraction of the sprite rect.
    /// </summary>
    public static Sprite LetteringMask(Sprite source, out Rect letterBounds01)
    {
        letterBounds01 = new Rect(0f, 0f, 1f, 1f);
        if (source == null || source.packed) return null;

        Rect r = source.rect;
        int w = Mathf.RoundToInt(r.width), h = Mathf.RoundToInt(r.height);
        var tex = source.texture;
        var rt = RenderTexture.GetTemporary(tex.width, tex.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        var previous = RenderTexture.active;
        Graphics.Blit(tex, rt);
        RenderTexture.active = rt;
        var read = new Texture2D(w, h, TextureFormat.RGBA32, false);
        read.ReadPixels(new Rect(r.x, r.y, w, h), 0, 0, false);
        RenderTexture.active = previous;
        RenderTexture.ReleaseTemporary(rt);
        var px = read.GetPixels32();
        Object.Destroy(read);

        // luma histogram of the opaque pixels, then the Otsu split between dark outline and bright letters
        var luma = new byte[px.Length];
        var hist = new int[256];
        int opaque = 0;
        for (int i = 0; i < px.Length; i++)
        {
            luma[i] = (byte)((px[i].r * 77 + px[i].g * 150 + px[i].b * 29) >> 8);
            if (px[i].a > 128) { hist[luma[i]]++; opaque++; }
        }
        if (opaque == 0) return null;
        int threshold = OtsuThreshold(hist, opaque);

        var alpha = new byte[px.Length];
        int minX = w, minY = h, maxX = -1, maxY = -1;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int i = y * w + x;
                if (px[i].a <= 128 || luma[i] <= threshold) continue;
                alpha[i] = 255;
                if (x < minX) minX = x;
                if (x > maxX) maxX = x;
                if (y < minY) minY = y;
                if (y > maxY) maxY = y;
            }
        if (maxX < 0) return null;

        var mask = new Texture2D(w, h, TextureFormat.Alpha8, false);
        mask.wrapMode = TextureWrapMode.Clamp;
        mask.filterMode = FilterMode.Point;   // exact letter edges: bilinear would let the mask creep into the outline
        mask.LoadRawTextureData(alpha);
        mask.Apply(false, true);
        letterBounds01 = Rect.MinMaxRect((float)minX / w, (float)minY / h, (maxX + 1f) / w, (maxY + 1f) / h);
        return Sprite.Create(mask, new Rect(0, 0, w, h), new Vector2(source.pivot.x / r.width, source.pivot.y / r.height),
                             source.pixelsPerUnit, 0, SpriteMeshType.FullRect);
    }

    private static int OtsuThreshold(int[] hist, int total)
    {
        float sum = 0f;
        for (int i = 0; i < 256; i++) sum += i * hist[i];
        float sumBack = 0f, best = -1f;
        int weightBack = 0, threshold = 128;
        for (int i = 0; i < 256; i++)
        {
            weightBack += hist[i];
            if (weightBack == 0) continue;
            int weightFore = total - weightBack;
            if (weightFore == 0) break;
            sumBack += i * hist[i];
            float meanBack = sumBack / weightBack;
            float meanFore = (sum - sumBack) / weightFore;
            float between = (float)weightBack * weightFore * (meanBack - meanFore) * (meanBack - meanFore);
            if (between > best) { best = between; threshold = i; }
        }
        return threshold;
    }

    private static Texture2D NewTexture(int w, int h)
    {
        var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
        t.wrapMode = TextureWrapMode.Clamp;
        t.filterMode = FilterMode.Bilinear;
        return t;
    }

    private static Sprite ToSprite(Texture2D tex, Color32[] px)
    {
        tex.SetPixels32(px);
        tex.Apply(false, true);
        return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
    }

    // ─────────────────────────────────────────────── placeholder audio

    private const int RATE = 44100;
    private static uint seed = 1234567u;
    private static float Noise() { seed ^= seed << 13; seed ^= seed >> 17; seed ^= seed << 5; return (seed / 4294967295f) * 2f - 1f; }

    /// <summary>Sparse fire pops over a faint low rumble. Loops cleanly.</summary>
    public static AudioClip Crackle(float seconds = 2f, float density = 18f, string name = "Placeholder_Crackle")
    {
        // Fix_EK: the real loops (the ember crackle, and the longer fire bed the splash asks for as "Placeholder_Ambience")
        { var file = Lampara.FX.SfxFiles.Get(name == "Placeholder_Ambience" ? "Sfx_SplashFireAmbience_LOOP" : "Sfx_SplashEmberCrackle_LOOP"); if (file != null) return file; }
        int n = (int)(seconds * RATE);
        var d = new float[n];
        float lp = 0f;
        for (int i = 0; i < n; i++) { lp += 0.02f * (Noise() - lp); d[i] = lp * 0.25f; }   // rumble bed
        int pops = Mathf.RoundToInt(seconds * density);
        for (int p = 0; p < pops; p++)
        {
            int start = (int)((Noise() * 0.5f + 0.5f) * (n - 2000));
            float amp = 0.25f + 0.55f * (Noise() * 0.5f + 0.5f);
            int len = 120 + (int)((Noise() * 0.5f + 0.5f) * 700);
            float hp = 0f, prev = 0f;
            for (int k = 0; k < len && start + k < n; k++)
            {
                float s = Noise();
                hp = 0.7f * (hp + s - prev); prev = s;                                     // crisp high-passed click
                d[start + k] += hp * amp * Mathf.Exp(-k / (len * 0.18f));
            }
        }
        return MakeClip(name, Normalize(d, 0.55f));
    }

    /// <summary>Rising, opening swoosh as the flame catches.</summary>
    public static AudioClip Whoosh(float seconds = 0.75f)
    {
        { var file = Lampara.FX.SfxFiles.Get("Sfx_SplashIgnite"); if (file != null) return file; }   // Fix_EK
        int n = (int)(seconds * RATE);
        var d = new float[n];
        float lp = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / n;
            float cutoff = Mathf.Lerp(0.01f, 0.35f, t * t);                                 // filter opens up
            lp += cutoff * (Noise() - lp);
            float env = Mathf.Sin(Mathf.PI * Mathf.Pow(t, 0.7f));
            d[i] = lp * env;
        }
        return MakeClip("Placeholder_Ignite", Normalize(d, 0.7f));
    }

    /// <summary>Deep cinematic hit: pitch-dropping sub thump, a burst of air, and a soft tail.</summary>
    public static AudioClip Impact(float seconds = 2.2f)
    {
        { var file = Lampara.FX.SfxFiles.Get("Sfx_SplashImpact"); if (file != null) return file; }   // Fix_EK
        int n = (int)(seconds * RATE);
        var d = new float[n];
        double phase = 0;
        float lp = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / RATE;
            float freq = 36f + 70f * Mathf.Exp(-t * 9f);
            phase += 2.0 * System.Math.PI * freq / RATE;
            float thump = (float)System.Math.Sin(phase) * Mathf.Exp(-t * 2.4f);
            lp += 0.08f * (Noise() - lp);
            float air = lp * Mathf.Exp(-t * 14f) * 1.4f;
            float tail = lp * Mathf.Exp(-t * 1.6f) * 0.12f;
            d[i] = Mathf.Clamp((float)System.Math.Tanh((thump * 1.3f + air + tail) * 1.6f), -1f, 1f);
        }
        return MakeClip("Placeholder_Impact", Normalize(d, 0.95f));
    }

    /// <summary>Warm arpeggiated chime with a shimmering echo — the "reveal" sting.</summary>
    public static AudioClip Chime(float seconds = 2.6f)
    {
        { var file = Lampara.FX.SfxFiles.Get("Sfx_SplashRevealChime"); if (file != null) return file; }   // Fix_EK
        int n = (int)(seconds * RATE);
        var d = new float[n];
        float[] notes = { 146.83f, 220.00f, 293.66f, 349.23f, 440.00f, 587.33f };          // D minor colour
        for (int k = 0; k < notes.Length; k++)
        {
            int start = (int)((0.05f + k * 0.07f) * RATE);
            float amp = 0.22f - k * 0.02f;
            for (int i = start; i < n; i++)
            {
                float t = (float)(i - start) / RATE;
                float env = Mathf.Min(1f, t * 60f) * Mathf.Exp(-t * 1.7f);
                float f = notes[k];
                float s = Mathf.Sin(2f * Mathf.PI * f * t) + 0.35f * Mathf.Sin(2f * Mathf.PI * f * 2.01f * t) + 0.12f * Mathf.Sin(2f * Mathf.PI * f * 3.02f * t);
                d[i] += s * env * amp * (1f + 0.05f * Mathf.Sin(2f * Mathf.PI * 5f * t));
            }
        }
        // cheap reverb: a few feedback echoes
        int[] taps = { (int)(0.113f * RATE), (int)(0.197f * RATE), (int)(0.271f * RATE) };
        for (int i = 0; i < n; i++)
            foreach (int tap in taps)
                if (i - tap >= 0) d[i] += d[i - tap] * 0.28f;
        return MakeClip("Placeholder_Chime", Normalize(d, 0.6f));
    }

    private static float[] Normalize(float[] d, float peak)
    {
        float max = 0.0001f;
        foreach (var v in d) max = Mathf.Max(max, Mathf.Abs(v));
        float g = peak / max;
        for (int i = 0; i < d.Length; i++) d[i] *= g;
        // tiny fades so clips never click
        int f = Mathf.Min(256, d.Length / 4);
        for (int i = 0; i < f; i++) { float w = (float)i / f; d[i] *= w; d[d.Length - 1 - i] *= w; }
        return d;
    }

    private static AudioClip MakeClip(string name, float[] data)
    {
        var clip = AudioClip.Create(name, data.Length, 1, RATE, false);
        clip.SetData(data, 0);
        return clip;
    }
}
