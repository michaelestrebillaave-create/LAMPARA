using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Lampara.Achievements;
using Lampara.Glossary;
using Lampara.Settings;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Lampara.Auth
{
    /// <summary>
    /// Brings the Auth Page to life in the same style as the Lobby. Put it on the Auth Page Canvas. It replaces
    /// the old Animator clips on LoginPanel and RegistrationPanel (they are switched off here so they don't fight).
    ///
    /// - Entrance: the login card rises and settles, the LAMPARA logo drops onto it with a gold shine, then the
    ///   title, fields and buttons appear one after another. A tap skips it.
    /// - Idle: the card floats gently (holding still while a field is being typed in), a gold glint crosses the
    ///   logo or a button now and then, Log In glows softly, and the focused field grows slightly with an amber glow.
    /// - Login ↔ Registration: the card sinks away and the board unrolls like the Quest Map with its fields
    ///   appearing in order; Cancel folds the board up and brings the card back.
    /// - Feedback: "Signing in…" while logging in, a shake and a fading-in message on errors, a warm flash with
    ///   the card lifting away on success, and a glowing pop with a chime for "account created".
    ///
    /// AuthManager calls the public methods; everything else runs by itself. Unscaled time with a capped step.
    ///
    /// Bookcase style (Fix_EI, when the login card shows the Fix_DZ bookcase): the case does not float or rise. Its two cabinet
    /// doors swing open (if their art is set), the shelf lamp flickers on and its light spreads over the shelves, dust drifts in
    /// the lamp light, and each field's brass tag swings in on its pin. Create Account / Cancel turn the bookcase round like a
    /// secret door to the other bookcase. An error rattles the case and its tags; on sign-in the doors close again.
    /// </summary>
    public class AuthScreenAnimator : MonoBehaviour
    {
        public static AuthScreenAnimator Instance { get; private set; }

        [Header("Parts (found by name when empty)")]
        public RectTransform loginCard;
        public RectTransform registrationPanel;
        public RectTransform registrationBoard;
        public RectTransform approvedPopup;
        public TextMeshProUGUI loginErrorText;
        public TextMeshProUGUI registerErrorText;
        public Button loginButton;

        [Header("Logo")]
        [Tooltip("Leave empty to animate the card's own logo (a child of the card named \"Logo…\"). Set it to add a new logo image instead.")]
        public Sprite logoSprite;
        public Vector2 logoSize = new Vector2(460f, 147f);
        public Vector2 logoPosition = new Vector2(0f, 300f);

        [Header("Art")]
        [Tooltip("Soft 9-sliced glow. Uses the Achievements glow when empty.")]
        public Sprite glowSprite;

        [Header("Feel")]
        public float cardFloatPixels = 6f;
        public float floatSeconds = 4f;
        public Vector2 glintEverySeconds = new Vector2(3.5f, 6f);

        [Header("Bookcase (Fix_EI)")]
        [Tooltip("The lamp's flame on the login bookcase picture, 0-1 from its bottom-left.")]
        public Vector2 cardFlame01 = new Vector2(0.786f, 0.813f);
        [Tooltip("The lamp's flame on the registration bookcase picture, 0-1 from its bottom-left.")]
        public Vector2 boardFlame01 = new Vector2(0.915f, 0.796f);
        [Tooltip("The login bookcase's inner opening that the two doors fill, 0-1 of the picture: x min, y min, x max, y max.")]
        public Vector4 doorOpening01 = new Vector4(0.0621f, 0.1068f, 0.9346f, 0.9272f);
        [Tooltip("The fleur-de-lis on the top rail that hangs into the opening, copied over the closed doors: x min, y min, x max, y max.")]
        public Vector4 crest01 = new Vector4(0.439f, 0.8956f, 0.562f, 0.9539f);

        private static readonly Color Gold = new Color(1f, 0.8f, 0.35f);
        // on the gold parchment a pale glow disappears, so highlights there use a deeper amber
        private static readonly Color Amber = new Color(1f, 0.55f, 0.08f);
        private const float ENTRANCE_SECONDS = 1.5f;
        private const float CARD_DROP = 1100f;

        private enum View { Login, ToRegistration, Registration, ToLogin }
        private View view = View.Login;

        private float time, idle;
        private float loginClock = -0.1f;   // time since the card started rising (negative = waiting)
        private float boardClock;           // time since the board started unrolling or folding
        private float sinkClock;            // time since the card started sinking
        private int heldFrames;
        private bool entranceDone;

        private float glintTimer, glintTime = -1f;
        private int glintIndex = -1;
        private float floatWeight = 1f;
        private float shakeTime = -1f;
        private RectTransform shakeTarget;
        private float successTime = -1f;
        private float popupTime = -1f;
        private bool signingIn;
        private string loginLabel;
        private bool riseSoundPlayed;

        private Vector2 cardPos, boardPos;
        private CanvasGroup cardGroup, boardGroup;
        private RectTransform logo, logoShine;
        private Image flash, loginGlow, popupGlow;
        private readonly List<Item> cardItems = new List<Item>();
        private readonly List<Item> boardItems = new List<Item>();
        private readonly List<RectTransform> glints = new List<RectTransform>();
        private readonly List<Focus> focusGlows = new List<Focus>();
        private string lastLoginError, lastRegisterError;
        private float loginErrorAge = 99f, registerErrorAge = 99f;
        private AudioSource audioSource;
        private AudioClip rustle, chime;

        private class Item { public RectTransform rt; public CanvasGroup group; public Vector2 basePos; public bool isError, isLogo; }
        private class Focus { public TMP_InputField field; public RectTransform fieldRect; public Image glow; public float value; }

        // ── bookcase style (Fix_EI) ──
        private const float DOOR_START = 0.35f, DOOR_LEN = 0.8f, DOOR_CLOSE = 0.45f;
        private const float TURN_OUT = 0.32f, TURN_IN = 0.42f;   // the revolving bookcase: away, then the other side round
        private const float DARK = 0.45f;                        // the bookcase before its lamp is lit
        private const int MOTES = 9;

        private bool bookcase, returning, igniteSoundPlayed, doorShutSoundPlayed;
        private Image cardBackdrop, boardBackdrop;
        private RectTransform doorLeft, doorRight;
        private GlossaryCoverPerspective doorLeftDepth, doorRightDepth;
        private Image doorLeftImage, doorRightImage, crestOverlay;
        private Lamp cardLamp, boardLamp;
        private readonly List<Swing> swings = new List<Swing>();
        private static Sprite radialSprite;

        private class Lamp
        {
            public RectTransform root; public Image flame, pool; public Image[] motes; public float[] seeds;
            public float age = -1f; public Vector2 moteMin, moteMax;
        }
        private class Swing
        {
            public RectTransform tag, label; public TMP_InputField field; public CanvasGroup owner; public RectTransform panel;
            public float age = 99f, amp; public bool shown, wasFocused;
        }

        private float EntranceSeconds => !bookcase ? ENTRANCE_SECONDS : doorLeft != null ? 2.4f : 1.7f;
        private float IgniteAt => doorLeft != null ? 1.05f : 0.25f;
        /// <summary>How much later than the old entrance the card's items appear (the doors and the lamp come first).</summary>
        private float ItemShift => !bookcase ? 0f : returning ? -0.15f : (doorLeft != null ? 1.2f : 0.45f) - 0.35f;

        // ─────────────────────────────────────────────────────────── setup

        private void Awake()
        {
            Instance = this;
            FindParts();
            DisableAnimator(loginCard);
            DisableAnimator(registrationPanel);

            if (loginCard != null)
            {
                cardPos = loginCard.anchoredPosition;
                cardGroup = GetOrAdd<CanvasGroup>(loginCard.gameObject);
                if (logoSprite != null) BuildLogo();
                else FindCardLogo();
                foreach (Transform child in loginCard)
                {
                    if (child != logo && IsBackdrop(child)) continue;   // the card's own board moves with the card
                    AddItem(cardItems, (RectTransform)child, loginErrorText);
                }
                cardItems.Sort((a, b) => b.basePos.y.CompareTo(a.basePos.y));   // top to bottom
            }
            if (registrationBoard != null)
            {
                boardPos = registrationBoard.anchoredPosition;
                boardGroup = GetOrAdd<CanvasGroup>(registrationBoard.gameObject);
                foreach (Transform child in registrationBoard) AddItem(boardItems, (RectTransform)child, registerErrorText);
                boardItems.Sort((a, b) => b.basePos.y.CompareTo(a.basePos.y));
            }

            BuildGlows();
            BuildBookcase();   // after the items are collected, so the lamp and the doors are not animated as items
            if (loginButton != null)
            {
                var label = loginButton.GetComponentInChildren<TMP_Text>(true);
                if (label != null) loginLabel = label.text;
            }
            if (loginErrorText != null) lastLoginError = loginErrorText.text;
            if (registerErrorText != null) lastRegisterError = registerErrorText.text;
            glintTimer = Random.Range(glintEverySeconds.x, glintEverySeconds.y);
            Apply();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void FindParts()
        {
            if (loginCard == null) loginCard = FindRect("LoginPanel");
            if (registrationPanel == null) registrationPanel = FindRect("RegistrationPanel");
            if (registrationBoard == null && registrationPanel != null) registrationBoard = registrationPanel.Find("Board") as RectTransform;
            if (approvedPopup == null && registrationPanel != null) approvedPopup = registrationPanel.Find("ApprovedNotificationPopup/BackgroundBox") as RectTransform;
            if (loginErrorText == null) loginErrorText = FindComponent<TextMeshProUGUI>("LoginErrorText");
            if (registerErrorText == null) registerErrorText = FindComponent<TextMeshProUGUI>("RegisterErrorText");
            if (loginButton == null) loginButton = FindComponent<Button>("Login Button");
            if (glowSprite == null && AchievementArt.Instance != null) glowSprite = AchievementArt.Instance.glow;
        }

        private RectTransform FindRect(string objectName)
        {
            foreach (var t in GetComponentsInChildren<RectTransform>(true))
                if (t.name == objectName) return t;
            return null;
        }

        private T FindComponent<T>(string objectName) where T : Component
        {
            var rt = FindRect(objectName);
            return rt != null ? rt.GetComponent<T>() : null;
        }

        private static void DisableAnimator(RectTransform target)
        {
            if (target != null && target.TryGetComponent<Animator>(out var animator)) animator.enabled = false;
        }

        /// <summary>A plain decorative image (the card's board), as opposed to text, fields and buttons.</summary>
        private static bool IsBackdrop(Transform child)
        {
            return child.TryGetComponent<Image>(out _)
                && !child.TryGetComponent<Selectable>(out _)
                && !child.TryGetComponent<TMP_InputField>(out _)
                && child.GetComponentInChildren<Selectable>(true) == null
                && child.GetComponentInChildren<TMP_Text>(true) == null;
        }

        private void AddItem(List<Item> list, RectTransform rt, TMP_Text errorText)
        {
            list.Add(new Item
            {
                rt = rt,
                group = GetOrAdd<CanvasGroup>(rt.gameObject),
                basePos = rt.anchoredPosition,
                isError = errorText != null && rt == errorText.rectTransform,
                isLogo = rt == logo
            });
        }

        private void BuildLogo()
        {
            var img = NewImage("AuthLogo", loginCard, logoSprite, Color.white);
            img.preserveAspect = true;
            logo = img.rectTransform;
            logo.anchorMin = logo.anchorMax = new Vector2(0.5f, 0.5f);
            logo.sizeDelta = logoSize;
            logo.anchoredPosition = logoPosition;
            logo.SetAsLastSibling();
            logoShine = BuildShine(img);
            if (logoShine != null) glints.Add(logoShine);
        }

        private void FindCardLogo()
        {
            foreach (Transform child in loginCard)
            {
                if (!child.name.StartsWith("Logo") || !child.TryGetComponent<Image>(out var img)) continue;
                logo = (RectTransform)child;
                logoShine = BuildShine(img);
                if (logoShine != null) glints.Add(logoShine);
                return;
            }
        }

        private void BuildGlows()
        {
            var root = (RectTransform)transform;

            if (glowSprite != null)
            {
                if (loginButton != null) loginGlow = NewGlowBehind((RectTransform)loginButton.transform, new Vector2(64f, 34f));   // Fix_CB: was (90, 80): its top edge sat on the Forgot password? link
                foreach (var field in GetComponentsInChildren<TMP_InputField>(true))
                {
                    var rt = (RectTransform)field.transform;
                    focusGlows.Add(new Focus { field = field, fieldRect = rt, glow = NewGlowBehind(rt, new Vector2(70f, 64f)) });
                }
                if (approvedPopup != null) popupGlow = NewGlowBehind(approvedPopup, new Vector2(150f, 150f));
            }

            // glints on the buttons of the card and the board, clipped to each button's own shape
            var buttons = new List<Button>();
            if (loginCard != null) buttons.AddRange(loginCard.GetComponentsInChildren<Button>(true));
            if (registrationBoard != null) buttons.AddRange(registrationBoard.GetComponentsInChildren<Button>(true));
            foreach (var button in buttons)
            {
                if (!button.TryGetComponent<Image>(out var image) || image.sprite == null) continue;
                if (image.rectTransform.rect.width < 150f) continue;   // small icons like the show-password eye
                var shine = BuildShine(image);
                if (shine != null) glints.Add(shine);
            }

            flash = NewImage("SuccessFlash", root, null, new Color(1f, 0.82f, 0.45f, 0f));
            Stretch(flash.rectTransform);
            flash.rectTransform.SetAsLastSibling();
        }

        // ─────────────────────────────────────────────────────────── bookcase style (Fix_EI)

        private void BuildBookcase()
        {
            var art = AchievementArt.Instance;
            if (loginCard != null)
                foreach (Transform child in loginCard)
                    if (IsBackdrop(child) && child.TryGetComponent<Image>(out var img)) { cardBackdrop = img; break; }
            if (registrationBoard != null) boardBackdrop = registrationBoard.GetComponent<Image>();
            bookcase = art != null && art.LoginBookcase && cardBackdrop != null && cardBackdrop.sprite == art.laLoginCase;
            if (!bookcase) return;

            int afterBackdrop = cardBackdrop.transform.GetSiblingIndex() + 1;
            cardLamp = BuildLamp(loginCard, cardBackdrop.rectTransform, cardFlame01, afterBackdrop, new Vector2(-160f, -150f), new Vector2(50f, 70f));
            if (boardBackdrop != null && boardBackdrop.sprite == art.laRegCase)
                boardLamp = BuildLamp(registrationBoard, registrationBoard, boardFlame01, 0, new Vector2(-180f, -150f), new Vector2(40f, 60f));
            if (art.laDoorLeft != null && art.laDoorRight != null) BuildDoors(art, afterBackdrop + 1);

            foreach (var panel in new[] { loginCard, registrationBoard })
            {
                if (panel == null) continue;
                foreach (var field in panel.GetComponentsInChildren<TMP_InputField>(true))
                {
                    var tag = field.transform.Find("Tag") as RectTransform;
                    if (tag == null) continue;
                    swings.Add(new Swing
                    {
                        tag = tag, label = field.transform.Find("Label") as RectTransform, field = field,
                        owner = field.GetComponent<CanvasGroup>(), panel = panel
                    });
                }
            }
        }

        /// <summary>A point given 0-1 of a picture's rect, in the parent's anchored space (anchors at its centre).</summary>
        private static Vector2 PointOn(RectTransform parent, RectTransform picture, Vector2 at01)
        {
            Vector2 local = picture.rect.min + Vector2.Scale(at01, picture.rect.size);
            if (picture != parent) local = parent.InverseTransformPoint(picture.TransformPoint(local));
            return local - parent.rect.center;
        }

        private Lamp BuildLamp(RectTransform parent, RectTransform picture, Vector2 flame01, int siblingIndex, Vector2 moteMin, Vector2 moteMax)
        {
            var root = new GameObject("BookcaseLamp", typeof(RectTransform)) { layer = 5 }.GetComponent<RectTransform>();
            root.SetParent(parent, false);
            root.anchorMin = root.anchorMax = new Vector2(0.5f, 0.5f);
            root.sizeDelta = Vector2.zero;
            root.anchoredPosition = PointOn(parent, picture, flame01);
            root.SetSiblingIndex(Mathf.Min(siblingIndex, parent.childCount - 1));

            var lamp = new Lamp { root = root, moteMin = moteMin, moteMax = moteMax, motes = new Image[MOTES], seeds = new float[MOTES] };
            lamp.pool = NewImage("LampLight", root, Radial, new Color(1f, 0.7f, 0.32f, 0f));
            lamp.pool.rectTransform.sizeDelta = new Vector2(640f, 560f);
            lamp.pool.rectTransform.anchoredPosition = new Vector2(-70f, -90f);
            for (int i = 0; i < MOTES; i++)
            {
                lamp.seeds[i] = (i * 0.618034f + 0.137f) % 1f;
                var m = NewImage("Dust", root, Radial, new Color(1f, 0.86f, 0.6f, 0f));
                float size = Mathf.Lerp(5f, 10f, (lamp.seeds[i] * 7.3f) % 1f);
                m.rectTransform.sizeDelta = new Vector2(size, size);
                lamp.motes[i] = m;
            }
            lamp.flame = NewImage("LampFlame", root, Radial, new Color(1f, 0.82f, 0.45f, 0f));
            lamp.flame.rectTransform.sizeDelta = new Vector2(120f, 150f);
            return lamp;
        }

        private void BuildDoors(AchievementArt art, int siblingIndex)
        {
            var case_ = cardBackdrop.rectTransform;
            Vector2 min = PointOn(loginCard, case_, new Vector2(doorOpening01.x, doorOpening01.y));
            Vector2 max = PointOn(loginCard, case_, new Vector2(doorOpening01.z, doorOpening01.w));
            float w = (max.x - min.x) * 0.5f, h = max.y - min.y, cy = (min.y + max.y) * 0.5f;

            doorLeftImage = NewImage("BookcaseDoorLeft", loginCard, art.laDoorLeft, Color.white);
            doorRightImage = NewImage("BookcaseDoorRight", loginCard, art.laDoorRight, Color.white);
            doorLeft = doorLeftImage.rectTransform;
            doorRight = doorRightImage.rectTransform;
            foreach (var (rt, left) in new[] { (doorLeft, true), (doorRight, false) })
            {
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.pivot = new Vector2(left ? 0f : 1f, 0.5f);   // each door turns on its hinge (the outer edge)
                rt.sizeDelta = new Vector2(w, h);
                rt.anchoredPosition = new Vector2(left ? min.x : max.x, cy);
                rt.SetSiblingIndex(Mathf.Min(siblingIndex++, loginCard.childCount - 1));
                var depth = rt.gameObject.AddComponent<GlossaryCoverPerspective>();
                depth.hingeOnLeft = left;
                depth.maxStretch = 0.1f;
                depth.columns = 10;
                if (left) doorLeftDepth = depth; else doorRightDepth = depth;
            }

            // the top rail's fleur-de-lis hangs into the opening: a copy of that bit of the case stays in front of the doors
            var tex = art.laLoginCase.texture;
            var tr = art.laLoginCase.textureRect;
            var r = new Rect(tr.x + crest01.x * tr.width, tr.y + crest01.y * tr.height, (crest01.z - crest01.x) * tr.width, (crest01.w - crest01.y) * tr.height);
            crestOverlay = NewImage("BookcaseCrest", loginCard, Sprite.Create(tex, r, new Vector2(0.5f, 0.5f), art.laLoginCase.pixelsPerUnit), Color.white);
            Vector2 cMin = PointOn(loginCard, case_, new Vector2(crest01.x, crest01.y));
            Vector2 cMax = PointOn(loginCard, case_, new Vector2(crest01.z, crest01.w));
            crestOverlay.rectTransform.anchorMin = crestOverlay.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            crestOverlay.rectTransform.sizeDelta = cMax - cMin;
            crestOverlay.rectTransform.anchoredPosition = (cMin + cMax) * 0.5f;
            crestOverlay.rectTransform.SetSiblingIndex(Mathf.Min(siblingIndex, loginCard.childCount - 1));
        }

        /// <summary>A soft round light, made once in code.</summary>
        private static Sprite Radial
        {
            get
            {
                if (radialSprite != null) return radialSprite;
                const int n = 64;
                var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "BookcaseRadial" };
                var px = new Color32[n * n];
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                        float d = Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy));
                        float a = 1f - d * d * (3f - 2f * d);   // smoothstep falloff
                        px[y * n + x] = new Color32(255, 255, 255, (byte)(255f * a * a));
                    }
                tex.SetPixels32(px);
                tex.Apply(false, true);
                radialSprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
                return radialSprite;
            }
        }

        private static Color Shade(float s) => new Color(s, s, s, 1f);

        /// <summary>The doors: 0 = shut, 1 = wide open (and gone).</summary>
        private float DoorOpen()
        {
            if (successTime >= 0f) return 1f - EaseInOut(Mathf.Clamp01(successTime / DOOR_CLOSE));
            if (returning) return 1f;
            return EaseInOut(Mathf.Clamp01((loginClock - DOOR_START) / DOOR_LEN));
        }

        private void ApplyDoors(float caseShade)
        {
            if (doorLeft == null) return;
            float open = DoorOpen();
            bool visible = open < 0.999f;
            if (doorLeft.gameObject.activeSelf != visible)
            {
                doorLeft.gameObject.SetActive(visible);
                doorRight.gameObject.SetActive(visible);
                crestOverlay.gameObject.SetActive(visible);
            }
            if (!visible) return;
            float angle = open * 86f * Mathf.Deg2Rad;
            float sx = Mathf.Max(0.001f, Mathf.Cos(angle));
            float fade = 1f - Mathf.Clamp01((open - 0.85f) / 0.15f);
            var c = Shade(caseShade * Mathf.Lerp(1f, 0.6f, open));
            c.a = fade;
            doorLeft.localScale = doorRight.localScale = new Vector3(sx, 1f, 1f);
            doorLeftImage.color = doorRightImage.color = c;
            doorLeftDepth.SetLift(Mathf.Sin(angle));
            doorRightDepth.SetLift(Mathf.Sin(angle));
            crestOverlay.color = Shade(caseShade);
        }

        private void ApplyLamp(Lamp lamp)
        {
            if (lamp == null || !lamp.root.gameObject.activeInHierarchy) return;
            float a = lamp.age;
            float flame, pool;
            if (a < 0f) flame = pool = 0f;
            else
            {
                // it catches: a spark, a dip, then it burns, with a soft flicker from then on
                float steady = 0.62f + 0.12f * (Mathf.PerlinNoise(time * 2.3f, 0.3f) - 0.5f) * 2f + 0.06f * (Mathf.PerlinNoise(time * 7.1f, 4.1f) - 0.5f) * 2f;
                flame = a < 0.06f ? 0.65f : a < 0.12f ? 0.15f : a < 0.22f ? 0.95f : Mathf.Lerp(0.95f, steady, Mathf.Clamp01((a - 0.22f) / 0.3f));
                pool = 0.14f * EaseOut(Mathf.Clamp01((a - 0.1f) / 0.6f)) * (0.85f + 0.3f * (Mathf.PerlinNoise(time * 1.7f, 8.2f) - 0.5f));
            }
            lamp.flame.color = Clear(lamp.flame.color, flame);
            float fs = 1f + 0.06f * (Mathf.PerlinNoise(time * 3.1f, 2.2f) - 0.5f) * 2f;
            lamp.flame.rectTransform.localScale = new Vector3(fs, fs, 1f);
            lamp.pool.color = Clear(lamp.pool.color, pool);

            float lit = a < 0f ? 0f : Mathf.Clamp01((a - 0.3f) / 0.8f);
            for (int i = 0; i < MOTES; i++)
            {
                float seed = lamp.seeds[i];
                float life = 4.5f + seed * 3f;
                float u = Mathf.Repeat((time + seed * 17f) / life, 1f);
                float x = Mathf.Lerp(lamp.moteMin.x, lamp.moteMax.x, (seed * 3.7f) % 1f) + 14f * Mathf.Sin(time * 0.6f + seed * 6.2f);
                float y = Mathf.Lerp(lamp.moteMin.y, lamp.moteMax.y, u);   // warm air: the dust rises slowly through the light
                lamp.motes[i].rectTransform.anchoredPosition = new Vector2(x, y);
                lamp.motes[i].color = Clear(lamp.motes[i].color, Mathf.Sin(u * Mathf.PI) * 0.4f * lit * (0.6f + 0.4f * ((seed * 5.1f) % 1f)));
            }
        }

        private void UpdateBookcase(float dt)
        {
            bool cardLit = view == View.Login || view == View.ToRegistration;
            cardLit &= returning || entranceDone || loginClock >= IgniteAt;
            if (cardLamp != null) cardLamp.age = cardLit ? Mathf.Max(cardLamp.age, 0f) + dt : -1f;
            if (cardLit && !returning && !igniteSoundPlayed && cardLamp != null && cardLamp.age >= 0f && !entranceDone)
            {
                igniteSoundPlayed = true;
                Lampara.FX.JuiceAudio.Play(Lampara.FX.JuiceSfx.Whoosh(), 0.16f, 1.7f);
            }
            bool boardLit = (view == View.Registration && boardClock >= 0.18f) || view == View.ToLogin;
            if (boardLamp != null) boardLamp.age = boardLit ? Mathf.Max(boardLamp.age, 0f) + dt : -1f;

            if (doorLeft != null && successTime >= DOOR_CLOSE && !doorShutSoundPlayed)
            {
                doorShutSoundPlayed = true;
                Lampara.FX.JuiceAudio.Play(Lampara.FX.JuiceSfx.Thud(), 0.3f, 1.25f);
            }

            foreach (var s in swings)
            {
                if (s.owner == null) continue;
                bool showing = s.panel.gameObject.activeInHierarchy && s.owner.alpha > 0.05f;
                if (showing && !s.shown) { s.shown = true; s.age = 0f; s.amp = 20f; }   // swings in on its pin as the field appears
                else if (!showing && s.owner.alpha < 0.01f) s.shown = false;          // hidden again: it swings in the next time too
                bool focused = s.field != null && s.field.isFocused;
                if (focused && !s.wasFocused && s.age > 0.4f) { s.age = 0f; s.amp = 6f; }
                s.wasFocused = focused;
                s.age += dt;
                float angle = s.age > 1.4f ? 0f : s.amp * Mathf.Exp(-5.5f * s.age) * Mathf.Cos(15f * s.age);
                var rot = Quaternion.Euler(0f, 0f, angle);
                s.tag.localRotation = rot;
                if (s.label != null) s.label.localRotation = rot;
            }
        }

        /// <summary>An error: the case rattles and its brass tags swing.</summary>
        private void RattleTags(RectTransform panel)
        {
            foreach (var s in swings)
                if (s.panel == panel && s.shown) { s.age = 0f; s.amp = 10f; }
        }

        private float Rattle(RectTransform target)
        {
            if (shakeTime < 0f || shakeTarget != target) return 0f;
            return Mathf.Sin(shakeTime * 48f) * 1.3f * (1f - shakeTime / 0.45f);
        }

        private static float EaseInOut(float x) => x < 0.5f ? 4f * x * x * x : 1f - Mathf.Pow(-2f * x + 2f, 3f) * 0.5f;

        private Image NewGlowBehind(RectTransform target, Vector2 extra)
        {
            var glow = NewImage(target.name + "Glow", target.parent, glowSprite, Clear(Gold));
            glow.type = Image.Type.Sliced;
            glow.pixelsPerUnitMultiplier = 1.8f;
            var g = glow.rectTransform;
            g.anchorMin = target.anchorMin;
            g.anchorMax = target.anchorMax;
            g.pivot = target.pivot;
            g.sizeDelta = target.sizeDelta + extra;
            g.anchoredPosition = target.anchoredPosition;
            g.localScale = target.localScale;
            g.SetSiblingIndex(target.GetSiblingIndex());
            return glow;
        }

        /// <summary>A soft slanted light bar, clipped to the target image's own shape.</summary>
        private RectTransform BuildShine(Image target)
        {
            if (glowSprite == null) return null;
            var mask = NewImage("ShineMask", target.rectTransform, target.sprite, Color.white);
            mask.type = target.type;
            mask.preserveAspect = target.preserveAspect;
            mask.pixelsPerUnitMultiplier = target.pixelsPerUnitMultiplier;
            Stretch(mask.rectTransform);
            mask.gameObject.AddComponent<Mask>().showMaskGraphic = false;

            var bar = NewImage("Shine", mask.rectTransform, glowSprite, Clear(new Color(1f, 0.93f, 0.72f)));
            bar.type = Image.Type.Sliced;
            bar.pixelsPerUnitMultiplier = 3f;
            var r = bar.rectTransform;
            var size = target.rectTransform.rect.size;
            r.anchorMin = new Vector2(0f, 0.5f);
            r.anchorMax = new Vector2(0f, 0.5f);
            r.sizeDelta = new Vector2(Mathf.Clamp(size.x * 0.2f, 40f, 140f), size.y * 1.8f);
            r.localRotation = Quaternion.Euler(0f, 0f, -20f);
            r.gameObject.SetActive(false);
            return r;
        }

        private static void SetShine(RectTransform shine, float p)
        {
            if (shine == null) return;
            bool on = p > 0f && p < 1f;
            if (shine.gameObject.activeSelf != on) shine.gameObject.SetActive(on);
            if (!on) return;
            float w = ((RectTransform)shine.parent).rect.width;
            shine.anchoredPosition = new Vector2(Mathf.Lerp(-w * 0.15f, w * 1.15f, p), 0f);
            var img = shine.GetComponent<Image>();
            img.color = Clear(img.color, 0.7f * Mathf.Sin(p * Mathf.PI));
        }

        // ─────────────────────────────────────────────────────────── called by AuthManager

        /// <summary>The card sinks away, then the registration board unrolls.</summary>
        public void ShowRegistration()
        {
            if (view != View.Login || successTime >= 0f) return;
            FinishEntrance();
            view = View.ToRegistration;
            sinkClock = 0f;
            if (cardGroup != null) cardGroup.interactable = cardGroup.blocksRaycasts = false;
            Play(Rustle, 0.8f);
        }

        /// <summary>The board folds up, then the login card rises again.</summary>
        public void ShowLogin()
        {
            if (view != View.Registration) return;
            view = View.ToLogin;
            boardClock = 0f;
            if (boardGroup != null) boardGroup.interactable = boardGroup.blocksRaycasts = false;
            Play(Rustle, 0.8f);
        }

        public void OnLoginStarted()
        {
            signingIn = true;
            SetLoginLabel("Signing in…");
        }

        public void OnLoginFinished()
        {
            signingIn = false;
            if (successTime < 0f) SetLoginLabel(loginLabel);
        }

        public void OnLoginError() => Shake(loginCard);
        public void OnRegisterError() => Shake(registrationBoard);

        /// <summary>Warm flash, chime, and the card lifts away. Returns the seconds to wait before loading on.</summary>
        public float OnLoginSucceeded()
        {
            FinishEntrance();
            successTime = 0f;
            signingIn = false;
            SetLoginLabel("Welcome!");
            if (cardGroup != null) cardGroup.interactable = cardGroup.blocksRaycasts = false;
            Play(Chime, 0.8f);
            return bookcase && doorLeft != null ? 0.85f : 0.6f;   // Fix_EI: the doors close first
        }

        public void OnRegisterApproved()
        {
            popupTime = 0f;
            Play(Chime, 0.8f);
        }

        private void Shake(RectTransform target)
        {
            if (target == null || !target.gameObject.activeInHierarchy) return;
            shakeTarget = target;
            shakeTime = 0f;
            Haptics.Pulse(Haptics.Pattern.Failure);
            if (bookcase) RattleTags(target);
        }

        private void SetLoginLabel(string text)
        {
            if (loginButton == null || text == null) return;
            var label = loginButton.GetComponentInChildren<TMP_Text>(true);
            if (label != null) label.text = text;
        }

        private void FinishEntrance()
        {
            if (entranceDone) return;
            entranceDone = true;
            time = Mathf.Max(time, EntranceSeconds);
            loginClock = Mathf.Max(loginClock, EntranceSeconds);
            riseSoundPlayed = true;
        }

        // ─────────────────────────────────────────────────────────── update

        private void Update()
        {
            // the first frames report a huge delta: hold them so the entrance is actually seen
            if (heldFrames++ < 2) { Apply(); return; }
            float dt = Mathf.Min(Time.unscaledDeltaTime, 1f / 15f);

            time += dt;
            if (!entranceDone && (time >= EntranceSeconds || TapPressed())) FinishEntrance();
            if (entranceDone) idle += dt;
            // the rustle: as the card rises, or (bookcase) as its doors start to open
            float riseAt = bookcase && doorLeft != null ? DOOR_START : 0f;
            if (!riseSoundPlayed && loginClock > riseAt) { riseSoundPlayed = true; Play(Rustle, 0.45f); }

            switch (view)
            {
                case View.Login: loginClock += dt; break;
                case View.ToRegistration: sinkClock += dt; break;
                default: boardClock += dt; break;
            }

            bool typing = false;
            foreach (var f in focusGlows)
            {
                bool focused = f.field != null && f.field.gameObject.activeInHierarchy && f.field.isFocused;
                typing |= focused;
                f.value = Mathf.MoveTowards(f.value, focused ? 1f : 0f, dt / 0.18f);
            }
            floatWeight = Mathf.MoveTowards(floatWeight, typing ? 0f : 1f, dt / 0.4f);

            if (entranceDone && glints.Count > 0)
            {
                glintTimer -= dt;
                if (glintTimer <= 0f && glintTime < 0f)
                {
                    glintIndex = Random.Range(0, glints.Count);
                    glintTime = 0f;
                    glintTimer = Random.Range(glintEverySeconds.x, glintEverySeconds.y);
                }
                if (glintTime >= 0f && (glintTime += dt) > 0.9f) glintTime = -1f;
            }
            if (shakeTime >= 0f && (shakeTime += dt) > 0.45f) shakeTime = -1f;
            if (successTime >= 0f) successTime += dt;
            if (popupTime >= 0f) popupTime += dt;

            // error messages fade in whenever their text changes
            loginErrorAge = ErrorAge(loginErrorText, ref lastLoginError, loginErrorAge, dt);
            registerErrorAge = ErrorAge(registerErrorText, ref lastRegisterError, registerErrorAge, dt);

            if (bookcase) UpdateBookcase(dt);
            Apply();
        }

        private static float ErrorAge(TMP_Text text, ref string last, float age, float dt)
        {
            if (text == null) return 99f;
            if (text.text != last) { last = text.text; return 0f; }
            return Mathf.Min(age + dt, 99f);
        }

        private void Apply()
        {
            ApplyLogin();
            ApplyRegistration();

            if (bookcase) { ApplyLamp(cardLamp); ApplyLamp(boardLamp); }

            // the logo shines as it lands, then joins the random glints
            float shift = ItemShift;
            bool logoLanding = !entranceDone || loginClock < 1.6f + shift;
            for (int i = 0; i < glints.Count; i++)
            {
                if (glints[i] == logoShine && logoLanding) continue;
                SetShine(glints[i], i == glintIndex && glintTime >= 0f ? glintTime / 0.9f : 0f);
            }
            if (logoShine != null && logoLanding) SetShine(logoShine, (loginClock - 0.75f - shift) / 0.8f);

            foreach (var f in focusGlows)
            {
                f.glow.rectTransform.anchoredPosition = f.fieldRect.anchoredPosition;
                f.glow.color = Clear(Amber, 0.9f * f.value * VisibleAlpha(f.fieldRect, f.glow.rectTransform.parent));
                float grow = 1f + 0.025f * EaseOut(f.value);
                f.fieldRect.localScale = new Vector3(grow, grow, 1f);
                f.glow.rectTransform.localScale = f.fieldRect.localScale;
            }

            if (loginGlow != null)
            {
                loginGlow.rectTransform.anchoredPosition = ((RectTransform)loginButton.transform).anchoredPosition;
                float appear = Mathf.Clamp01((loginClock - 1.1f - shift) / 0.4f);
                float pulse = 0.5f + 0.5f * Mathf.Sin(idle * 2.2f);
                // on sign-in with the doors (Fix_EI) the glow goes with the words, so it never sits on the closed doors
                float leave = bookcase && doorLeft != null && successTime >= 0f ? 1f - Mathf.Clamp01(successTime / 0.25f) : 1f;
                loginGlow.color = Clear(Amber, appear * leave * (0.20f + 0.18f * pulse) * (signingIn ? 0.35f : 1f));   // Fix_CB: softer (was 0.35 + 0.35 * pulse)
            }

            if (flash != null)
            {
                float a = successTime < 0f ? 0f : Mathf.Sin(Mathf.Clamp01(successTime / 0.55f) * Mathf.PI) * 0.3f;
                flash.color = Clear(flash.color, a);
            }

            if (approvedPopup != null && popupTime >= 0f)
            {
                float p = Mathf.Clamp01(popupTime / 0.45f);
                float s = Mathf.LerpUnclamped(0.6f, 1f, EaseOutBack(p, 1.8f));
                approvedPopup.localScale = new Vector3(s, s, 1f);
                if (popupGlow != null)
                {
                    float flare = Mathf.Clamp01(popupTime / 0.25f) * Mathf.Lerp(0.9f, 0.35f, Mathf.Clamp01((popupTime - 0.25f) / 0.8f));
                    popupGlow.rectTransform.localScale = approvedPopup.localScale;
                    popupGlow.color = Clear(Gold, flare * (0.85f + 0.15f * Mathf.Sin(popupTime * 2.5f)));
                }
            }
        }

        private void ApplyLogin()
        {
            // while Registration is showing the card is switched off; leave it exactly as it sank away, otherwise it
            // is posed fully in place and shows for one frame when it is switched back on
            if (loginCard == null || view == View.Registration || view == View.ToLogin) return;
            float offsetY, alpha;
            // a bookcase does not float (Fix_EI)
            float bob = bookcase ? 0f : Mathf.Sin(idle * Mathf.PI * 2f / floatSeconds) * cardFloatPixels * floatWeight;
            float scaleX = 1f, scaleY = 1f, shade = 1f;
            float shift = ItemShift;

            if (view == View.ToRegistration)
            {
                float p = Mathf.Clamp01(sinkClock / (bookcase ? TURN_OUT : 0.35f));
                if (bookcase)
                {
                    // the bookcase turns round like a secret door: slow to start, then quickly edge-on
                    float turn = p * p;
                    scaleX = Mathf.Max(0.001f, Mathf.Cos(turn * Mathf.PI * 0.5f));
                    scaleY = 1f - 0.03f * Mathf.Sin(turn * Mathf.PI * 0.5f);
                    shade = Mathf.Lerp(1f, 0.5f, turn);
                    offsetY = 0f;
                    alpha = 1f;
                }
                else
                {
                    offsetY = -CARD_DROP * p * p + bob;
                    alpha = 1f - p;
                }
                if (p >= 1f)
                {
                    loginCard.gameObject.SetActive(false);
                    if (registrationPanel != null) registrationPanel.gameObject.SetActive(true);
                    view = View.Registration;
                    boardClock = 0f;
                    if (bookcase) Lampara.FX.JuiceAudio.Play(Lampara.FX.JuiceSfx.Thud(), 0.22f, 1.5f);   // the secret door clicks round
                }
            }
            else
            {
                float p;
                if (bookcase && returning)
                {
                    // the login side comes round again
                    p = Mathf.Clamp01(loginClock / TURN_IN);
                    float e = EaseOut(p);
                    scaleX = Mathf.Max(0.001f, Mathf.Sin(e * Mathf.PI * 0.5f));
                    scaleY = 0.97f + 0.03f * e;
                    shade = Mathf.Lerp(0.5f, 1f, e);
                    offsetY = 0f;
                    alpha = 1f;
                }
                else if (bookcase)
                {
                    // first load: the bookcase is there in the dark (doors shut); the doors open, the lamp is lit and its
                    // light spreads over the shelves
                    p = Mathf.Clamp01(loginClock / 0.5f);
                    scaleX = scaleY = Mathf.Lerp(0.985f, 1f, EaseOut(p));
                    alpha = Mathf.Clamp01(loginClock / 0.3f);
                    shade = Mathf.Lerp(DARK, 1f, EaseOut(Mathf.Clamp01((loginClock - IgniteAt - 0.05f) / 0.6f)));
                    offsetY = 0f;
                }
                else
                {
                    // rising: on first load, and again after coming back from Registration
                    p = Mathf.Clamp01(loginClock / 0.55f);
                    offsetY = Mathf.LerpUnclamped(-CARD_DROP, 0f, EaseOutBack(p, 1.1f)) + bob;
                    alpha = Mathf.Clamp01(p * 3f);
                }
                for (int i = 0; i < cardItems.Count; i++)
                {
                    var item = cardItems[i];
                    float q = Mathf.Clamp01((loginClock - 0.35f - shift - i * 0.08f) / 0.35f);
                    // the logo drops onto the card with a little bounce; everything else rises into place
                    item.rt.anchoredPosition = item.isLogo
                        ? item.basePos + new Vector2(0f, 80f * (1f - EaseOutBack(q, 1.6f)))
                        : item.basePos + new Vector2(0f, -24f * (1f - EaseOut(q)));
                    item.group.alpha = item.isError ? q * Mathf.Clamp01(loginErrorAge / 0.3f) : q;
                    // on sign-in the words go first, then the doors close over the empty shelves
                    if (bookcase && doorLeft != null && successTime >= 0f) item.group.alpha *= 1f - Mathf.Clamp01(successTime / 0.25f);
                }
                bool ready = bookcase ? (returning ? p > 0.7f : loginClock > 0.55f + shift) : p > 0.6f;
                if (view == View.Login && successTime < 0f) cardGroup.interactable = cardGroup.blocksRaycasts = ready;
            }

            if (successTime >= 0f)
            {
                if (bookcase && doorLeft != null)
                    alpha *= 1f - Mathf.Clamp01((successTime - DOOR_CLOSE - 0.05f) / 0.3f);   // after the doors shut, it fades
                else
                {
                    float p = Mathf.Clamp01(successTime / 0.55f);
                    offsetY += 80f * EaseOut(p);
                    alpha *= 1f - p * p;
                }
            }

            loginCard.anchoredPosition = cardPos + new Vector2(ShakeX(loginCard) * (bookcase ? 0.35f : 1f), offsetY);
            cardGroup.alpha = alpha;
            if (bookcase)
            {
                loginCard.localScale = new Vector3(scaleX, scaleY, 1f);
                loginCard.localRotation = Quaternion.Euler(0f, 0f, Rattle(loginCard));
                if (cardBackdrop != null) cardBackdrop.color = Shade(shade);
                ApplyDoors(shade);
            }
        }

        private void ApplyRegistration()
        {
            if (registrationBoard == null || registrationPanel == null) return;

            if (view == View.Registration)
            {
                float p = Mathf.Clamp01(boardClock / (bookcase ? TURN_IN : 0.5f));
                float fit = BoardFit();
                if (bookcase)
                {
                    // the other side of the revolving bookcase comes round (Fix_EI)
                    float e = EaseOut(p);
                    registrationBoard.localScale = new Vector3(Mathf.Max(0.001f, Mathf.Sin(e * Mathf.PI * 0.5f)) * fit, (0.97f + 0.03f * e) * fit, 1f);
                    boardGroup.alpha = 1f;
                    if (boardBackdrop != null) boardBackdrop.color = Shade(Mathf.Lerp(0.5f, 1f, e));
                }
                else
                {
                    registrationBoard.localScale = new Vector3(Mathf.Lerp(0.88f, 1f, EaseOut(p)) * fit, Mathf.LerpUnclamped(0.04f, 1f, EaseOutBack(p, 1.15f)) * fit, 1f);
                    boardGroup.alpha = Mathf.Clamp01(p * 4f);
                }
                boardGroup.interactable = boardGroup.blocksRaycasts = p > (bookcase ? 0.7f : 0.6f);
                float start = bookcase ? 0.2f : 0.3f;
                for (int i = 0; i < boardItems.Count; i++)
                {
                    var item = boardItems[i];
                    float q = Mathf.Clamp01((boardClock - start - i * (bookcase ? 0.03f : 0.04f)) / 0.3f);
                    item.rt.anchoredPosition = item.basePos + new Vector2(0f, -18f * (1f - EaseOut(q)));
                    item.group.alpha = item.isError ? q * Mathf.Clamp01(registerErrorAge / 0.3f) : q;
                }
            }
            else if (view == View.ToLogin)
            {
                float p = Mathf.Clamp01(boardClock / (bookcase ? TURN_OUT : 0.28f));
                float fit = BoardFit();
                if (bookcase)
                {
                    float turn = p * p;
                    registrationBoard.localScale = new Vector3(Mathf.Max(0.001f, Mathf.Cos(turn * Mathf.PI * 0.5f)) * fit, (1f - 0.03f * Mathf.Sin(turn * Mathf.PI * 0.5f)) * fit, 1f);
                    boardGroup.alpha = 1f;
                    if (boardBackdrop != null) boardBackdrop.color = Shade(Mathf.Lerp(1f, 0.5f, turn));
                }
                else
                {
                    registrationBoard.localScale = new Vector3(Mathf.Lerp(1f, 0.92f, p * p) * fit, Mathf.Lerp(1f, 0.05f, p * p) * fit, 1f);
                    boardGroup.alpha = 1f - Mathf.Clamp01((p - 0.3f) / 0.7f);
                }
                if (p >= 1f)
                {
                    registrationPanel.gameObject.SetActive(false);
                    registrationBoard.localScale = Vector3.one;
                    registrationBoard.localRotation = Quaternion.identity;
                    view = View.Login;
                    if (bookcase)
                    {
                        returning = true;   // from now on the login side turns round instead of the first entrance
                        loginClock = 0f;
                        Lampara.FX.JuiceAudio.Play(Lampara.FX.JuiceSfx.Thud(), 0.22f, 1.5f);
                    }
                    else loginClock = -0.05f;
                    ApplyLogin();   // pose the card at the start of its rise before it becomes visible this frame
                    if (loginCard != null) loginCard.gameObject.SetActive(true);
                }
            }

            if (registrationPanel.gameObject.activeSelf)
            {
                registrationBoard.anchoredPosition = boardPos + new Vector2(ShakeX(registrationBoard) * (bookcase ? 0.35f : 1f), 0f);
                if (bookcase) registrationBoard.localRotation = Quaternion.Euler(0f, 0f, Rattle(registrationBoard));
            }
        }

        /// <summary>
        /// The registration board is laid out for 16:9 and wider; on narrower screens (4:3) it is scaled down so
        /// its frame is not cut off at the sides.
        /// </summary>
        private float BoardFit()
        {
            var screen = ((RectTransform)transform).rect;
            var board = registrationBoard.rect;
            if (board.width <= 0f || board.height <= 0f) return 1f;
            return Mathf.Min(1f, (screen.width - 80f) / board.width, (screen.height - 30f) / board.height);
        }

        /// <summary>The field's own fade (its staggered appearance), not counting what its glow already shares.</summary>
        private static float VisibleAlpha(Transform target, Transform sharedParent)
        {
            float alpha = 1f;
            for (var t = target; t != null && t != sharedParent; t = t.parent)
                if (t.TryGetComponent<CanvasGroup>(out var group)) alpha *= group.alpha;
            return alpha;
        }

        private float ShakeX(RectTransform target)
        {
            if (shakeTime < 0f || shakeTarget != target) return 0f;
            return Mathf.Sin(shakeTime * 55f) * 16f * (1f - shakeTime / 0.45f);
        }

        // ─────────────────────────────────────────────────────────── helpers

        private AudioClip Rustle => rustle != null ? rustle : rustle = GlossarySfx.Rustle(0.3f);
        private AudioClip Chime => chime != null ? chime : chime = AchievementSfx.Chime();

        private void Play(AudioClip clip, float volume)
        {
            if (clip == null) return;
            if (audioSource == null)
            {
                audioSource = gameObject.AddComponent<AudioSource>();
                audioSource.playOnAwake = false;
                audioSource.ignoreListenerPause = true;
                GameAudio.Route(audioSource, AudioCategory.Sfx);
            }
            audioSource.PlayOneShot(clip, volume);
        }

        private static bool TapPressed()
        {
#if ENABLE_INPUT_SYSTEM
            return Pointer.current != null && Pointer.current.press.wasPressedThisFrame;
#else
            return Input.GetMouseButtonDown(0);
#endif
        }

        private static Image NewImage(string objectName, Transform parent, Sprite sprite, Color color)
        {
            var go = new GameObject(objectName, typeof(RectTransform)) { layer = 5 };
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        private static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        private static Color Clear(Color c, float alpha = 0f) { c.a = alpha; return c; }

        private static T GetOrAdd<T>(GameObject go) where T : Component
        {
            return go.TryGetComponent<T>(out var existing) ? existing : go.AddComponent<T>();
        }

        private static float EaseOut(float x) => 1f - (1f - x) * (1f - x) * (1f - x);

        private static float EaseOutBack(float x, float c1)
        {
            float c3 = c1 + 1f, y = x - 1f;
            return 1f + c3 * y * y * y + c1 * y * y;
        }
    }
}
