using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Lampara.Achievements;
using Lampara.FX;
using Lampara.Settings;

namespace Lampara.Quests
{
    /// <summary>Wood/brass hunt controls and the same diamond/check art as clue inspection.</summary>
    public sealed class ARHuntHud
    {
        readonly RectTransform root, plate, bar, needle, angleNotch, progressTrack, meterTrack, meterFill;
        readonly Image ring, background, beam, sweep, shadow, flame, tiltArrow;
        readonly Marker[] markers = new Marker[3];
        readonly Image[] trail = new Image[14];
        readonly TMP_Text title, buttonLabel, detail, meterText;
        readonly Button button;
        readonly ARHuntHoldButton hold;
        readonly RectTransform sealRoot;
        readonly Button[] dials = new Button[2];
        readonly RectTransform[] pointers = new RectTransform[2];
        readonly Image[] dialChecks = new Image[2];
        readonly Texture2D texture, shadowTexture, flameTexture, arrowTexture;
        readonly Sprite sprite, shadowSprite, flameSprite, arrowSprite;
        readonly string mode;
        float width = -1f, height = -1f, safe = -1f;
        string titleKey, detailKey, meterKey;
        int meterLanguage = -1, meterValue = -1;
        static readonly string[] TraceLabels = { "1/3", "2/3", "3/3" };
        int language = -1;
        bool disposed, actionVisible, sealVisible, wickMode;
        static readonly Color Gold = new Color32(0xC9, 0xA8, 0x6A, 0xFF);
        static readonly Color LightGold = new Color32(0xE8, 0xC7, 0x66, 0xFF);
        static readonly Color Red = new Color32(0xA5, 0x48, 0x35, 0xFF);
        static readonly Color Green = new Color32(0x8C, 0xDB, 0x73, 0xFF);
        readonly AchievementArt art;

        sealed class Marker
        {
            public RectTransform root;
            public Image glow, face, check;
            public TMP_Text label;
            public RectTransform tab;
        }

        public bool ShieldHeld => hold != null && hold.Pressed && button.IsInteractable() && root.gameObject.activeInHierarchy;

        public ARHuntHud(RectTransform parent, TMP_FontAsset font, string kind, bool wick, Action examine, Action<int> turn)
        {
            mode = kind; wickMode = wick; art = AchievementArt.Instance;
            root = NewRect("ARHuntHUD", parent); root.anchorMin = Vector2.zero; root.anchorMax = Vector2.one;
            root.offsetMin = root.offsetMax = Vector2.zero;
            texture = MakeTexture(128, 128, "AR_HuntRing_Runtime", (x, y) => {
                float r = new Vector2(x * 2f - 1f, y * 2f - 1f).magnitude;
                return Mathf.Clamp01((r - 0.91f) / 0.025f) * Mathf.Clamp01((0.985f - r) / 0.025f);
            });
            sprite = MakeSprite(texture);
            shadowTexture = MakeTexture(96, 192, "AR_PatrolShadow_Runtime", (x, y) => {
                float head = 1f - new Vector2((x - 0.5f) / 0.115f, (y - 0.79f) / 0.09f).magnitude;
                float torso = y < 0.72f && y > 0.02f ? Mathf.Min(0.72f - y, (0.12f + (0.72f - y) * 0.42f) - Mathf.Abs(x - 0.5f)) : -1f;
                return Mathf.Clamp01(Mathf.Max(head * 0.12f, torso) * 26f);
            });
            shadowSprite = MakeSprite(shadowTexture);
            flameTexture = MakeTexture(64, 96, "AR_WickFlame_Runtime", (x, y) => {
                float half = Mathf.Sin(Mathf.Pow(y, 0.7f) * Mathf.PI) * 0.35f;
                float bend = Mathf.Sin(y * Mathf.PI) * y * 0.12f;
                return Mathf.Clamp01((half - Mathf.Abs(x - 0.5f - bend)) * 45f) * Mathf.Clamp01(y * 20f);
            });
            flameSprite = MakeSprite(flameTexture);
            // Fix_GJ: a big curved arrow round the top of the ring shows which way to tilt (the 34 px needle was hard to see)
            arrowTexture = MakeTexture(256, 256, "AR_TiltArrow_Runtime", (x, y) => {
                float dx = x * 2f - 1f, dy = y * 2f - 1f, r = Mathf.Sqrt(dx * dx + dy * dy), a = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg;
                float band = Mathf.Clamp01((0.055f - Mathf.Abs(r - 0.86f)) / 0.012f) * Mathf.Clamp01((a - 48f) / 4f) * Mathf.Clamp01((124f - a) / 3f);
                float head = a >= 118f && a <= 146f ? Mathf.Clamp01(((146f - a) / 28f * 0.15f - Mathf.Abs(r - 0.86f)) / 0.012f) : 0f;
                return Mathf.Max(band, head);
            });
            arrowSprite = MakeSprite(arrowTexture);
            sweep = Image("PatrolLanternSweep", root, FXSprites.SoftDot, Color.clear);
            shadow = Image("PassingGuardShadow", root, shadowSprite, Color.clear);
            beam = Image("AimGlow", root, FXSprites.SoftDot, new Color(1f, 0.68f, 0.22f, 0.065f));
            background = Image("AimRing", root, sprite, new Color(1f, 0.9f, 0.65f, 0.42f));
            ring = Image("HoldRing", root, sprite, LightGold);
            ring.type = UnityEngine.UI.Image.Type.Filled; ring.fillMethod = UnityEngine.UI.Image.FillMethod.Radial360;
            ring.fillOrigin = (int)UnityEngine.UI.Image.Origin360.Top; ring.fillClockwise = true; ring.fillAmount = 0f;
            tiltArrow = Image("TiltArrow", root, arrowSprite, LightGold); tiltArrow.gameObject.SetActive(false);
            needle = Image("AngleNeedle", root, FXSprites.Arrow, LightGold).rectTransform;
            needle.sizeDelta = new Vector2(62f, 62f); needle.gameObject.SetActive(false);
            angleNotch = Image("AngleTargetNotch", root, art != null ? art.arMarker : sprite, Color.white).rectTransform;
            angleNotch.sizeDelta = Vector2.one * 52f; angleNotch.gameObject.SetActive(false);
            for (int i = 0; i < trail.Length; i++) { trail[i] = Image("TraceThread" + i, root, FXSprites.SoftDot, Gold); trail[i].rectTransform.sizeDelta = Vector2.one * 9f; trail[i].gameObject.SetActive(false); }
            for (int i = 0; i < markers.Length; i++) markers[i] = BuildMarker(i, font);

            var plateImage = Image("HuntPlaque", root, null, Color.white); plate = plateImage.rectTransform;
            plate.anchorMin = plate.anchorMax = new Vector2(0.5f, 0f); plate.pivot = new Vector2(0.5f, 0f);
            Lampara.UI.ArHudSkin.Plaque(plateImage, 160f);
            title = Text("HuntLabel", plate, font, 34f);
            title.rectTransform.anchorMin = title.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            title.rectTransform.pivot = new Vector2(0.5f, 1f); title.rectTransform.anchoredPosition = new Vector2(0f, -10f);
            detail = Text("HuntDetail", plate, font, 27f);
            detail.rectTransform.anchorMin = detail.rectTransform.anchorMax = new Vector2(0.5f, 0f);
            detail.rectTransform.anchoredPosition = new Vector2(0f, 63f);
            progressTrack = Image("ProgressTrack", plate, null, new Color(0.9f, 0.78f, 0.52f, 0.16f)).rectTransform;
            progressTrack.anchorMin = new Vector2(0.1f, 0f); progressTrack.anchorMax = new Vector2(0.9f, 0f); progressTrack.sizeDelta = new Vector2(0f, 7f);
            bar = Image("ProgressFill", progressTrack, null, LightGold).rectTransform;
            bar.anchorMin = Vector2.zero; bar.anchorMax = Vector2.zero; bar.offsetMin = bar.offsetMax = Vector2.zero;
            meterTrack = Image("ResourceTrack", plate, null, new Color(0.12f, 0.065f, 0.03f, 0.95f)).rectTransform;
            meterTrack.anchorMin = new Vector2(0.12f, 0f); meterTrack.anchorMax = new Vector2(0.88f, 0f); meterTrack.sizeDelta = new Vector2(0f, 9f);
            meterFill = Image("ResourceFill", meterTrack, null, Gold).rectTransform;
            meterFill.anchorMin = Vector2.zero; meterFill.anchorMax = Vector2.zero; meterFill.offsetMin = meterFill.offsetMax = Vector2.zero;
            meterText = Text("ResourceLabel", plate, font, 24f);
            meterText.rectTransform.anchorMin = meterText.rectTransform.anchorMax = new Vector2(0.5f, 0f);
            meterTrack.gameObject.SetActive(mode == "timed"); meterText.gameObject.SetActive(mode == "timed");
            flame = Image("WickFlame", plate, flameSprite, LightGold); flame.gameObject.SetActive(wickMode);
            flame.rectTransform.anchorMin = flame.rectTransform.anchorMax = new Vector2(0.5f, 0f);
            progressTrack.gameObject.SetActive(!wickMode);
            var buttonImage = Image(wickMode ? "ShieldFlame" : "ExamineTrace", plate, null, Color.white);
            var br = buttonImage.rectTransform; br.anchorMin = br.anchorMax = new Vector2(0.5f, 0f); br.anchoredPosition = new Vector2(0f, 70f);
            button = buttonImage.gameObject.AddComponent<Button>(); button.targetGraphic = buttonImage;
            button.onClick.AddListener(() => { if (!wickMode) examine?.Invoke(); });
            if (wickMode) hold = buttonImage.gameObject.AddComponent<ARHuntHoldButton>();
            buttonLabel = Text("Label", br, font, 30f); buttonLabel.rectTransform.anchorMin = Vector2.zero; buttonLabel.rectTransform.anchorMax = Vector2.one;
            buttonLabel.rectTransform.offsetMin = new Vector2(12f, 2f); buttonLabel.rectTransform.offsetMax = new Vector2(-12f, -2f);
            Lampara.UI.ButtonPlate.Style(buttonImage, buttonLabel, primary: true); buttonImage.raycastTarget = true;
            actionVisible = mode == "traces" || wickMode; button.gameObject.SetActive(actionVisible);
            sealRoot = NewRect("SealPuzzle", plate); sealRoot.anchorMin = sealRoot.anchorMax = new Vector2(0.5f, 0f);
            for (int i = 0; i < 2; i++)
            {
                int index = i;
                var face = Image("SealDial" + i, sealRoot, FXSprites.SoftDot, new Color(0.15f, 0.08f, 0.035f, 0.98f));
                face.rectTransform.sizeDelta = Vector2.one * 174f; face.rectTransform.anchoredPosition = new Vector2(i == 0 ? -130f : 130f, 130f);
                face.raycastTarget = true; dials[i] = face.gameObject.AddComponent<Button>(); dials[i].targetGraphic = face;
                dials[i].onClick.AddListener(() => turn?.Invoke(index));
                var rim = Image("BrassRim", face.transform, sprite, Gold); rim.rectTransform.sizeDelta = Vector2.one * 170f;
                var ornament = Image("Engraving", face.transform, art != null ? art.diamond : FXSprites.SoftDot, Gold); ornament.rectTransform.sizeDelta = Vector2.one * 52f;
                pointers[i] = NewRect("PointerPivot", face.transform);
                var pointer = Image("BrassPointer", pointers[i], FXSprites.Arrow, LightGold);
                pointer.rectTransform.sizeDelta = new Vector2(36f, 24f); pointer.rectTransform.anchoredPosition = new Vector2(0f, 53f); pointer.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                var notch = Image("TargetNotch", face.transform, art != null ? art.arMarker : FXSprites.SoftDot, Color.white);
                notch.rectTransform.sizeDelta = Vector2.one * 26f; notch.rectTransform.anchoredPosition = new Vector2(0f, 96f);
                dialChecks[i] = Image("MatchedSeal", face.transform, art != null ? art.arMarkerDone : sprite, Color.white);
                dialChecks[i].rectTransform.sizeDelta = Vector2.one * 65f;
            }
            sealRoot.gameObject.SetActive(false);
        }

        Marker BuildMarker(int index, TMP_FontAsset font)
        {
            var m = new Marker { root = NewRect("HuntMarker" + index, root) };
            m.root.sizeDelta = Vector2.one * 104f;
            m.glow = Image("Glow", m.root, art != null && art.glow != null ? art.glow : FXSprites.SoftDot, new Color(1f, 0.82f, 0.4f, 0.45f)); m.glow.rectTransform.sizeDelta = Vector2.one * 130f;
            m.face = Image("Diamond", m.root, art != null && art.arMarker != null ? art.arMarker : sprite, Color.white); m.face.rectTransform.sizeDelta = Vector2.one * 80f;
            m.check = Image("CheckSeal", m.root, art != null && art.arMarkerDone != null ? art.arMarkerDone : sprite, Color.white); m.check.rectTransform.sizeDelta = Vector2.one * 80f;
            m.label = Text("MarkerLabel", m.root, font, 26f); m.label.rectTransform.sizeDelta = new Vector2(160f, 38f); m.label.rectTransform.anchoredPosition = new Vector2(0f, -66f);
            var tab = Image("MarkerTab", m.root, null, Color.white);
            tab.rectTransform.sizeDelta = new Vector2(176f, 42f); tab.rectTransform.anchoredPosition = new Vector2(0f, -66f);
            Lampara.UI.ArHudSkin.Plaque(tab, 42f); tab.transform.SetSiblingIndex(m.label.transform.GetSiblingIndex()); m.tab = tab.rectTransform;
            m.root.gameObject.SetActive(false); return m;
        }

        static Texture2D MakeTexture(int w, int h, string name, Func<float, float, float> alpha)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = name, wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[w * h];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) pixels[y * w + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(alpha((x + 0.5f) / w, (y + 0.5f) / h)) * 255f));
            tex.SetPixels32(pixels); tex.Apply(false, false); return tex;
        }
        static Sprite MakeSprite(Texture2D tex)
        {
            var result = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), Vector2.one * 0.5f, 100f, 0, SpriteMeshType.FullRect);
            tex.Apply(false, true); return result;
        }
        static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform)); go.layer = 5; var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false); rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f); return rt;
        }
        static Image Image(string name, Transform parent, Sprite art, Color color)
        {
            var img = NewRect(name, parent).gameObject.AddComponent<Image>(); img.sprite = art; img.color = color; img.raycastTarget = false; return img;
        }
        static TMP_Text Text(string name, Transform parent, TMP_FontAsset font, float size)
        {
            var text = NewRect(name, parent).gameObject.AddComponent<TextMeshProUGUI>(); text.font = font != null ? font : TMP_Settings.defaultFontAsset;
            text.fontSize = size; text.enableAutoSizing = true; text.fontSizeMin = 22f; text.fontSizeMax = size;
            text.color = Lampara.UI.ArHudSkin.Cream; text.alignment = TextAlignmentOptions.Center; text.raycastTarget = false; return text;
        }
        public void SetVisible(bool visible)
        {
            if (!visible) hold?.Release();
            if (root != null && root.gameObject.activeSelf != visible) root.gameObject.SetActive(visible);
        }
        public void SetExamineVisible(bool visible)
        {
            bool next = (mode == "traces" && visible) || wickMode;
            if (actionVisible == next) return; actionVisible = next; button.gameObject.SetActive(next); width = -1f;
        }
        public void Layout(float radius)
        {
            var parent = (RectTransform)root.parent; float w = parent.rect.width, h = parent.rect.height;
            float inset = Screen.height > 0 ? Screen.safeArea.yMin / Screen.height * h : 0f;
            if (Mathf.Approximately(w, width) && Mathf.Approximately(h, height) && Mathf.Approximately(inset, safe)) return;
            width = w; height = h; safe = inset;
            float diameter = Mathf.Max(60f, h * radius * 2f);
            ring.rectTransform.sizeDelta = background.rectTransform.sizeDelta = Vector2.one * diameter; beam.rectTransform.sizeDelta = Vector2.one * diameter * 1.2f;
            float pw = Mathf.Max(160f, Mathf.Min(740f, w - 110f));
            float ph = sealVisible ? 320f : wickMode ? 240f : mode == "traces" && actionVisible ? 240f : mode == "timed" ? 184f : 160f;
            float scale = sealVisible ? Mathf.Clamp((h * (0.5f - radius) - inset - 24f) / ph, 0.72f, 1f) : 1f;
            plate.localScale = Vector3.one * scale; plate.sizeDelta = new Vector2(pw, ph);
            float bottom = Mathf.Max(12f + inset, Mathf.Min(44f + inset, h * (0.5f - radius) - ph * scale - 12f));
            plate.anchoredPosition = new Vector2(0f, bottom);
            Lampara.UI.ArHudSkin.Plaque(plate.GetComponent<Image>(), ph);
            title.rectTransform.sizeDelta = new Vector2(pw - (wickMode ? 100f : 52f), wickMode ? 36f : 64f); detail.rectTransform.sizeDelta = new Vector2(pw - 65f, 38f);
            detail.gameObject.SetActive(!sealVisible && mode != "traces" && mode != "timed");
            progressTrack.anchoredPosition = new Vector2(0f, actionVisible ? 143f : 22f);
            button.GetComponent<RectTransform>().sizeDelta = new Vector2(pw * 0.82f, 120f);
            meterTrack.anchoredPosition = new Vector2(0f, wickMode ? 181f : 99f);
            meterText.rectTransform.anchoredPosition = new Vector2(0f, wickMode ? 156f : 70f); meterText.rectTransform.sizeDelta = new Vector2(pw - 100f, 34f);
            flame.rectTransform.sizeDelta = new Vector2(35f, 55f); flame.rectTransform.anchoredPosition = new Vector2(-pw * 0.5f + 28f, 168f);
            float spacing = Mathf.Min(130f, pw * 0.24f); for (int i = 0; i < 2; i++) dials[i].GetComponent<RectTransform>().anchoredPosition = new Vector2(i == 0 ? -spacing : spacing, 130f);
            sweep.rectTransform.sizeDelta = new Vector2(w * 0.45f, h * 1.6f); sweep.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -22f);
            shadow.rectTransform.sizeDelta = new Vector2(h * 0.36f, h * 0.78f);
        }
        public void Label(string key, float fraction, bool actionable, string hint = null)
        {
            if (language != Loc.Language || titleKey != key || detailKey != hint)
            {
                language = Loc.Language; titleKey = key; detailKey = hint;
                title.text = Loc.T(key); detail.text = hint == null ? "" : Loc.T(hint);
                buttonLabel.text = Loc.T(wickMode ? "Hold to Shield Flame" : "Examine Trace");
            }
            ring.fillAmount = Mathf.Clamp01(fraction); bar.anchorMax = new Vector2(Mathf.Clamp01(fraction), 1f); button.interactable = actionable;
        }
        public void Meter(string key, float fraction, bool danger)
        {
            meterFill.anchorMax = new Vector2(Mathf.Clamp01(fraction), 1f); meterFill.GetComponent<Image>().color = danger ? Red : LightGold;
            int value = Mathf.RoundToInt(Mathf.Clamp01(fraction) * 100f);
            if (meterKey != key || meterLanguage != Loc.Language || meterValue != value) { meterKey = key; meterLanguage = Loc.Language; meterValue = value; meterText.SetText(Loc.T(key), value); }
        }
        public void Tilt(float target, float current, bool aligned = false, bool guide = true)
        {
            needle.gameObject.SetActive(true); angleNotch.gameObject.SetActive(true);
            float desired = target * Mathf.Deg2Rad, actual = current * Mathf.Deg2Rad, radius = background.rectTransform.sizeDelta.x * 0.5f;
            angleNotch.anchoredPosition = new Vector2(-Mathf.Sin(desired), Mathf.Cos(desired)) * radius;
            needle.anchoredPosition = new Vector2(-Mathf.Sin(actual), Mathf.Cos(actual)) * radius;
            needle.localRotation = Quaternion.Euler(0f, 0f, current + 90f);
            needle.GetComponent<Image>().color = aligned ? Green : LightGold;
            ring.color = aligned ? Green : LightGold;
            // the arrow points the way to tilt: counterclockwise (left) when the target angle is still ahead
            float difference = Mathf.DeltaAngle(current, target);
            bool show = guide && !aligned && Mathf.Abs(difference) > 1f;
            tiltArrow.gameObject.SetActive(show); if (!show) return;
            float left = difference > 0f ? 1f : -1f, pulse = Mathf.Sin(Time.unscaledTime * 5f);
            tiltArrow.rectTransform.sizeDelta = Vector2.one * radius * 2.9f;
            tiltArrow.rectTransform.localScale = new Vector3(left, 1f, 1f);
            tiltArrow.rectTransform.localRotation = Quaternion.Euler(0f, 0f, left * (8f + pulse * 7f));
            tiltArrow.color = new Color(LightGold.r, LightGold.g, LightGold.b, 0.75f + pulse * 0.2f);
        }
        public void Mark(int index, Vector3 point, Camera camera, string label, bool current, bool complete, bool ember = false, string suffix = null)
        {
            var marker = markers[index]; Vector3 vp = camera.WorldToViewportPoint(point);
            bool visible = vp.z > 0.2f && vp.z < 6f && vp.x > 0.025f && vp.x < 0.975f && vp.y > 0.025f && vp.y < 0.975f;
            marker.root.gameObject.SetActive(visible); if (!visible) return;
            marker.root.anchoredPosition = new Vector2((vp.x - 0.5f) * width, (vp.y - 0.5f) * height);
            float pulse = current ? 1f + Mathf.Sin(Time.unscaledTime * 3.5f) * 0.045f : 0.75f;
            marker.root.localScale = Vector3.one * pulse;
            marker.glow.color = new Color(1f, 0.82f, 0.4f, current ? 0.46f : 0.12f);
            marker.face.gameObject.SetActive(!complete); marker.check.gameObject.SetActive(complete);
            marker.face.sprite = ember ? flameSprite : art != null && art.arMarker != null ? art.arMarker : sprite;
            marker.face.color = ember ? LightGold : current ? Color.white : new Color(1f, 1f, 1f, 0.55f);
            marker.label.text = suffix == null ? Loc.T(label) : Loc.T(label) + suffix;
            marker.label.color = current ? Lampara.UI.ArHudSkin.Cream : Lampara.UI.ArHudSkin.SoftCream;
            // Fix_GJ: a longer label (Move Closer · 1.8 m) gets a wider tab
            float tabWidth = suffix == null ? 176f : 350f;
            if (!Mathf.Approximately(marker.tab.sizeDelta.x, tabWidth))
            { marker.tab.sizeDelta = new Vector2(tabWidth, 42f); marker.label.rectTransform.sizeDelta = new Vector2(tabWidth - 16f, 38f); }
        }
        public void HideMarker(int index) => markers[index].root.gameObject.SetActive(false);
        public void Trace(int index, Vector3 point, Camera camera, bool current) => Mark(index, point, camera, TraceLabels[index], current, !current);
        public void Trail(Vector3 a, Vector3 b, Camera camera, int segment, bool visible)
        {
            Vector3 av = camera.WorldToViewportPoint(a), bv = camera.WorldToViewportPoint(b);
            visible &= av.z > 0.2f && bv.z > 0.2f && av.x > 0f && av.x < 1f && bv.x > 0f && bv.x < 1f && av.y > 0f && av.y < 1f && bv.y > 0f && bv.y < 1f;
            for (int i = 0; i < 7; i++)
            {
                var dot = trail[segment * 7 + i]; dot.gameObject.SetActive(visible); if (!visible) continue;
                var p = Vector3.Lerp(av, bv, (i + 1f) / 8f); dot.rectTransform.anchoredPosition = new Vector2((p.x - 0.5f) * width, (p.y - 0.5f) * height);
                dot.color = new Color(Gold.r, Gold.g, Gold.b, 0.3f);
            }
        }
        public void Seal(bool visible, ARHuntGames.Seal state, bool interactable)
        {
            if (sealVisible != visible) { sealVisible = visible; sealRoot.gameObject.SetActive(visible); width = -1f; }
            if (!visible) return;
            for (int i = 0; i < 2; i++)
            {
                int step = i == 0 ? state.Left : state.Right;
                pointers[i].localRotation = Quaternion.Euler(0f, 0f, -step * 45f);
                dialChecks[i].gameObject.SetActive(step == 0); dials[i].interactable = interactable && step != 0 && !state.Solved;
            }
        }
        public void Patrol(ARHuntGames.Patrol state, bool guardVisible = false)
        {
            bool passing = state.Phase == ARHuntGames.PatrolPhase.Passing;
            float x = Mathf.Lerp(-width * 0.7f, width * 0.7f, state.PassFraction);
            sweep.rectTransform.anchoredPosition = new Vector2(x, 0f); shadow.rectTransform.anchoredPosition = new Vector2(x - width * 0.07f, -height * 0.12f);
            sweep.color = new Color(1f, 0.72f, 0.29f, passing ? 0.14f : 0f);
            shadow.color = new Color(0.08f, 0.045f, 0.025f, passing && !guardVisible ? 0.22f : 0f);
        }
        public void Flame(ARHuntGames.Wick state)
        {
            float flicker = 1f + Mathf.Sin(Time.unscaledTime * (state.Gust && !state.Shielded ? 18f : 5f)) * 0.06f;
            flame.rectTransform.localScale = new Vector3(1f, Mathf.Lerp(0.35f, 1f, state.Fuel) * flicker, 1f);
            flame.color = state.Shielded ? Gold : LightGold;
            beam.color = new Color(1f, 0.66f, 0.18f, Mathf.Lerp(0.015f, 0.09f, state.Fuel));
        }
        public void Dispose()
        {
            if (disposed) return; disposed = true; hold?.Release(); if (root != null) UnityEngine.Object.Destroy(root.gameObject);
            foreach (var item in new UnityEngine.Object[] { sprite, texture, shadowSprite, shadowTexture, flameSprite, flameTexture, arrowSprite, arrowTexture }) if (item != null) UnityEngine.Object.Destroy(item);
        }
    }
}

