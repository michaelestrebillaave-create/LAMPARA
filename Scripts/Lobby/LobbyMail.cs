using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Lampara.Achievements;
using Lampara.Glossary;
using Lampara.Settings;

namespace Lampara.Lobby
{
    /// <summary>
    /// The Lobby's mail (Fix_EY): an envelope in a brass ring in the top-right corner, the partner of the Book of
    /// Knowledge icon in the top-left. A tap opens a letter with the patch notes of every version up to this one,
    /// newest first (the same parchment card as "What's New", scrolling). A red seal with a number shows how many
    /// versions have notes this player has not read yet; reading them here or on the What's New card clears it.
    /// PlayerPrefs "Lampara_MailRead" = the newest version read (per phone, like the What's New card). A phone that
    /// never opened the mail counts only the current version as unread. Built at run time; the scene is not changed.
    /// </summary>
    public class LobbyMail : MonoBehaviour
    {
        public const string ReadKey = "Lampara_MailRead";
        private const string LobbySceneName = "LobbyScene";
        private const float Size = 105.6f;                      // 20% under the first 132 (Mico); the Book icon is 150
        // Fix_FF: each corner badge keeps a 37-unit gap between its outer tick ring and the frame it sits against: the Book
        // at (191, -191) against the border; the mail against the top border and, on the right, the leaderboard's closed post
        private static readonly Vector2 Corner = new Vector2(-179f, -147f);
        private const int MaxVersionsInLetter = 12;

        private static LobbyMail driver;
        private static readonly Color Gold = new Color(1f, 0.84f, 0.48f);

        /// <summary>True while the letter is open.</summary>
        public static bool IsOpen { get; private set; }

        private CanvasGroup group;
        private Image icon, seal, sealRim, disk, ring, ticks;
        private TextMeshProUGUI count;
        private RectTransform rect;
        private float shown = -1f, popT = -1f, t;
        private int unread = -1;
        private LeaderboardScroll board;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { driver = null; IsOpen = false; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            if (driver != null) return;
            var go = new GameObject("LobbyMailDriver");
            DontDestroyOnLoad(go);
            go.hideFlags = HideFlags.HideInHierarchy;
            driver = go.AddComponent<LobbyMail>();
            SceneManager.sceneLoaded += (s, m) => { if (s.name == LobbySceneName) driver.StartCoroutine(Attach()); };
            if (SceneManager.GetActiveScene().name == LobbySceneName) driver.StartCoroutine(Attach());
        }

        // ------------------------------------------------------------------ the notes

        /// <summary>Patch notes of every version up to the installed one, newest first.</summary>
        public static List<PatchNotes.Entry> Letters()
        {
            string current = AppVersion.Clean(PatchNotes.InstalledVersion);
            var list = new List<PatchNotes.Entry>();
            foreach (var e in PatchNotes.Parse(PatchNotes.AllText()))
                if (e.points.Count > 0 && AppVersion.TryParse(e.version, out _) && !AppVersion.IsNewer(e.version, current)) list.Add(e);
            list.Sort((a, b) => AppVersion.IsNewer(a.version, b.version) ? -1 : AppVersion.IsNewer(b.version, a.version) ? 1 : 0);
            if (list.Count > MaxVersionsInLetter) list.RemoveRange(MaxVersionsInLetter, list.Count - MaxVersionsInLetter);
            return list;
        }

        /// <summary>How many versions with notes this phone has not read.</summary>
        public static int UnreadCount()
        {
            var letters = Letters();
            if (letters.Count == 0) return 0;
            if (!PlayerPrefs.HasKey(ReadKey))
                return letters[0].version == AppVersion.Clean(PatchNotes.InstalledVersion) ? 1 : 0;
            string read = PlayerPrefs.GetString(ReadKey, "");
            int n = 0;
            foreach (var e in letters) if (AppVersion.IsNewer(e.version, read)) n++;
            return n;
        }

        /// <summary>Marks every version up to <paramref name="version"/> as read (the mail and the What's New card).</summary>
        public static void MarkRead(string version)
        {
            version = AppVersion.Clean(version);
            string read = PlayerPrefs.GetString(ReadKey, "");
            if (PlayerPrefs.HasKey(ReadKey) && AppVersion.TryParse(read, out _) && !AppVersion.IsNewer(version, read)) return;
            PlayerPrefs.SetString(ReadKey, version);
            PlayerPrefs.Save();
        }

        // ------------------------------------------------------------------ the button

        private static IEnumerator Attach()
        {
            GameObject book = null;
            for (float w = 0f; w < 6f && book == null; w += 0.1f)
            {
                book = GameObject.Find("GlossaryButton");
                if (book == null) yield return new WaitForSecondsRealtime(0.1f);
            }
            if (book == null || book.transform.parent == null) { Debug.LogWarning("[LobbyMail] No GlossaryButton in the Lobby: no mail."); yield break; }
            var parent = book.transform.parent;
            var old = parent.Find("MailButton");
            if (old != null) yield break;
            var go = new GameObject("MailButton", typeof(RectTransform));
            go.layer = book.layer;
            go.transform.SetParent(parent, false);
            go.transform.SetSiblingIndex(book.transform.GetSiblingIndex() + 1);
            go.AddComponent<LobbyMail>().Build();
        }

        private Image Layer(string name, Sprite sprite, Color color, float scale)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = gameObject.layer;
            go.transform.SetParent(transform, false);
            var img = go.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = false;
            img.preserveAspect = true;
            var r = img.rectTransform;
            r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
            r.sizeDelta = Vector2.one * Size * scale;
            return img;
        }

        private void Build()
        {
            rect = (RectTransform)transform;
            rect.anchorMin = rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Corner;
            rect.sizeDelta = Vector2.one * Size;
            group = gameObject.AddComponent<CanvasGroup>();

            disk = Layer("Disk", HaloSprites.Disk, new Color(0.10f, 0.06f, 0.03f, 0.62f), 1.42f);
            ring = Layer("Ring", HaloSprites.Ring, Color.white, 1.38f);
            ticks = Layer("Ticks", HaloSprites.Ticks, new Color(1f, 1f, 1f, 0.85f), 1.54f);

            var normal = Resources.Load<Sprite>("UI/Mail/Mail_Icon");
            var pressed = Resources.Load<Sprite>("UI/Mail/Mail_Icon_Pressed");
            icon = Layer("Icon", normal, Color.white, 0.92f);
            icon.raycastTarget = true;
            if (normal == null) icon.color = new Color(0.95f, 0.88f, 0.7f, 1f);   // art missing: a plain card, still tappable
            var button = icon.gameObject.AddComponent<Button>();
            if (pressed != null)
            {
                button.transition = Selectable.Transition.SpriteSwap;
                button.spriteState = new SpriteState { pressedSprite = pressed, highlightedSprite = normal, selectedSprite = normal };
            }
            else button.transition = Selectable.Transition.None;
            button.onClick.AddListener(Open);

            // the red seal: how many letters are unread
            sealRim = Layer("SealRim", HaloSprites.Dot, Gold, 0.40f);
            seal = Layer("Seal", HaloSprites.Dot, new Color(0.62f, 0.10f, 0.08f, 1f), 0.33f);
            sealRim.rectTransform.anchoredPosition = seal.rectTransform.anchoredPosition = new Vector2(0.40f, 0.40f) * Size;
            var countGo = new GameObject("Count", typeof(RectTransform));
            countGo.layer = gameObject.layer;
            countGo.transform.SetParent(seal.transform, false);
            count = countGo.AddComponent<TextMeshProUGUI>();
            if (AchievementArt.Instance != null && AchievementArt.Instance.font != null) count.font = AchievementArt.Instance.font;
            count.fontSize = 24f;
            count.alignment = TextAlignmentOptions.Center;
            count.color = new Color(1f, 0.93f, 0.78f);
            count.raycastTarget = false;
            var cr = count.rectTransform;
            cr.anchorMin = Vector2.zero; cr.anchorMax = Vector2.one; cr.offsetMin = cr.offsetMax = Vector2.zero;
            Refresh();
        }

        private void Refresh()
        {
            unread = UnreadCount();
            bool on = unread > 0;
            seal.gameObject.SetActive(on);
            sealRim.gameObject.SetActive(on);
            count.text = unread > 9 ? "9+" : unread.ToString();
        }

        private static bool Busy()
        {
            return IsOpen || LobbyMenuAnimator.Covered || GlossaryService.IsOpen || AchievementsPanel.IsOpen || SettingsPanel.IsOpen
                   || PrivacyNotice.IsOpen || FindFirstObjectByType<ARNoticeCard>() != null || FindFirstObjectByType<PatchNotesCard>() != null
                   || FindFirstObjectByType<Lampara.Quests.BriefingDoorTransition>() != null;
        }

        private void Open()
        {
            if (Busy() || LobbyGuide.IsOpen) return;
            var letters = Letters();
            string current = AppVersion.Clean(PatchNotes.InstalledVersion);
            string body = letters.Count > 0 ? PatchNotes.BuildBody(letters, alwaysHeadings: true)
                                            : "No letters yet. News of each update will arrive here.";
            IsOpen = true;
            Haptics.Pulse(Haptics.Pattern.Light);
            PatchNotesCard.Show("Letters · Version " + current, "Patch Notes", body, "Close", () => IsOpen = false);
            if (letters.Count > 0) MarkRead(letters[0].version);
            PatchNotes.MarkShown(current);   // read here: the What's New card has nothing left to say
            popT = 0f;
            Refresh();
        }

        private void Update()
        {
            if (rect == null) return;   // the driver
            t += Time.unscaledDeltaTime;
            // hidden while a panel covers the Lobby (like the menu); always there for the Lobby guide
            float target = !LobbyGuide.IsOpen && (LobbyMenuAnimator.Covered || GlossaryService.IsOpen || AchievementsPanel.IsOpen || SettingsPanel.IsOpen) ? 0f : 1f;
            // the leaderboard board slides over this corner: the mail fades out while it is out, back once it has gone (Fix_FB)
            if (board == null && Time.frameCount % 30 == 0) board = FindFirstObjectByType<LeaderboardScroll>();
            if (board != null && (board.IsOpen || board.OpenAmount > 0.05f)) target = 0f;
            shown = shown < 0f ? target : Mathf.MoveTowards(shown, target, Mathf.Min(Time.unscaledDeltaTime, 1f / 15f) * 6f);
            group.alpha = shown;
            group.interactable = group.blocksRaycasts = shown > 0.95f;

            if (Time.frameCount % 30 == 0 && !IsOpen) Refresh();   // the What's New card can read the letters too

            // a slow turn of the ticks; the seal bobs while there is something to read
            ticks.rectTransform.localEulerAngles = new Vector3(0f, 0f, -t * 6f);
            if (seal.gameObject.activeSelf)
            {
                float s = 1f + 0.06f * Mathf.Sin(t * 3.2f);
                seal.rectTransform.localScale = sealRim.rectTransform.localScale = Vector3.one * s;
            }
            // a small press-and-settle after opening
            if (popT >= 0f)
            {
                popT += Time.unscaledDeltaTime;
                float p = Mathf.Clamp01(popT / 0.35f);
                float k = 1f + 0.08f * Mathf.Sin(p * Mathf.PI);
                icon.rectTransform.localScale = Vector3.one * k;
                if (p >= 1f) { popT = -1f; icon.rectTransform.localScale = Vector3.one; }
            }
        }
    }
}
