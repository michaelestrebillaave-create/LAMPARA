using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;
using Lampara.Achievements;
using Lampara.Settings;

namespace Lampara.Lobby
{
    /// <summary>
    /// "What's New" in the Lobby after the game has been updated (Fix_CN). The notes are part of the game:
    /// Resources/Settings/patchnotes.txt, one block per version:
    ///     [1.6] 2026-10-06
    ///     One line per point.
    ///     Another point.
    /// (lines starting with # are comments; the date after the version is when it was published, optional, and is shown
    /// beside the version: "Version 1.6 — 6 Oct 2026"). LAMPARA > Build and Publish writes the block for the version it
    /// builds from its "What's new" box, dated that day, so the text is typed once and also goes into the GitHub release.
    ///
    /// This phone remembers the last version whose notes it showed (PlayerPrefs "Lampara_PatchNotesSeen"). On a visit to
    /// the Lobby, if the game is newer, a parchment card lists the notes of every version since (newest first, at most
    /// three) and a tap on Continue marks them seen. No notes for the new version = no card. A fresh install shows
    /// nothing (it starts at the current version); a phone that had the game before this feature starts at 1.4, the last
    /// published build without it, so its first update shows the notes of 1.5 and later. The card waits for a door, the
    /// loading screen, the privacy notice or another card to finish. Never shown in the Editor unless a test asks.
    /// </summary>
    public class PatchNotes : MonoBehaviour
    {
        private const string SeenKey = "Lampara_PatchNotesSeen";
        private const string LobbySceneName = "LobbyScene";
        private const string AssumedOldVersion = "1.4";
        private const int MaxVersionsShown = 3;
        private const float SettleSeconds = 1.0f, GiveUpSeconds = 45f;

        private static PatchNotes instance;

#if UNITY_EDITOR
        /// <summary>Editor tests only: lets the card run in the Editor.</summary>
        public static bool ForceInEditor;
        /// <summary>Editor tests only: pretends this is the installed version.</summary>
        public static string TestVersion;
        /// <summary>Editor tests only: the notes text used instead of patchnotes.txt.</summary>
        public static string TestNotes;
#endif

        /// <summary>One block of patchnotes.txt.</summary>
        public class Entry
        {
            public string version;
            /// <summary>When this version was published (from "[1.6] 2026-10-06"); empty when the file gives none.</summary>
            public string date = "";
            public readonly List<string> points = new List<string>();

            /// <summary>"Version 1.6 — 6 Oct 2026", or "Version 1.6" without a date.</summary>
            public string Heading => "Version " + version + (ShownDate(date) is string d && d.Length > 0 ? " — " + d : "");
        }

        /// <summary>"2026-10-06" -> "6 Oct 2026" (the achievements' date style); anything else is shown as written.</summary>
        public static string ShownDate(string iso)
        {
            if (string.IsNullOrEmpty(iso)) return "";
            return DateTime.TryParseExact(iso, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture,
                                          System.Globalization.DateTimeStyles.None, out var d)
                ? d.ToString("d MMM yyyy", System.Globalization.CultureInfo.InvariantCulture)
                : iso;
        }

        /// <summary>A version heading line "[1.6]" or "[1.6] 2026-10-06": its version and date (date empty when none).</summary>
        public static bool TryParseHeading(string line, out string version, out string date)
        {
            version = date = "";
            if (string.IsNullOrEmpty(line) || line[0] != '[') return false;
            int close = line.IndexOf(']');
            if (close < 2) return false;
            version = AppVersion.Clean(line.Substring(1, close - 1));
            date = line.Substring(close + 1).Trim();
            return true;
        }

        private static bool Active
        {
            get
            {
#if UNITY_EDITOR
                return ForceInEditor;
#else
                return true;
#endif
            }
        }

        private static string CurrentVersion
        {
            get
            {
#if UNITY_EDITOR
                if (!string.IsNullOrEmpty(TestVersion)) return TestVersion;
#endif
                return Application.version;
            }
        }

        /// <summary>The installed version (a test version in the Editor when a test sets one). Used by the Lobby mail.</summary>
        public static string InstalledVersion => CurrentVersion;
        /// <summary>The whole patchnotes.txt (or a test's text). Used by the Lobby mail.</summary>
        public static string AllText() => NotesText();

        private static string NotesText()
        {
#if UNITY_EDITOR
            if (TestNotes != null) return TestNotes;
#endif
            var asset = Resources.Load<TextAsset>("Settings/patchnotes");
            return asset != null ? asset.text : "";
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            if (!Active || instance != null) return;
            Seed();
            var go = new GameObject("PatchNotes");
            DontDestroyOnLoad(go);
            go.hideFlags = HideFlags.HideInHierarchy;
            instance = go.AddComponent<PatchNotes>();
            if (SceneManager.GetActiveScene().name == LobbySceneName) instance.StartCoroutine(instance.Run());
        }

        private void OnEnable() => SceneManager.sceneLoaded += OnSceneLoaded;
        private void OnDisable() => SceneManager.sceneLoaded -= OnSceneLoaded;

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (Active && scene.name == LobbySceneName) StartCoroutine(Run());
        }

        /// <summary>First launch of a build that has this feature: where this phone's "seen" version starts.</summary>
        public static void Seed()
        {
            if (!Active || PlayerPrefs.HasKey(SeenKey)) return;
            // privacy accepted = the game was already used on this phone (the card shows on the very first launch)
            string start = PrivacyNotice.Accepted ? AssumedOldVersion : AppVersion.Clean(CurrentVersion);
            PlayerPrefs.SetString(SeenKey, start);
            PlayerPrefs.Save();
        }

        // ------------------------------------------------------------------ the notes file

        /// <summary>Reads the [version] blocks of patchnotes.txt. A leading "- " or bullet on a point is dropped.</summary>
        public static List<Entry> Parse(string text)
        {
            var list = new List<Entry>();
            if (string.IsNullOrEmpty(text)) return list;
            Entry current = null;
            foreach (string raw in text.Replace("\r", "").Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line[0] == '#') continue;
                if (TryParseHeading(line, out string ver, out string date))
                {
                    current = new Entry { version = ver, date = date };
                    list.Add(current);
                    continue;
                }
                if (current == null || line == "-" || line == "•") continue;   // before any heading, or a bullet with nothing after it
                if (line.StartsWith("- ") || line.StartsWith("• ")) line = line.Substring(2).Trim();
                if (line.Length > 0) current.points.Add(line);
            }
            return list;
        }

        /// <summary>Entries newer than <paramref name="seen"/> and not newer than <paramref name="current"/>, newest first.</summary>
        public static List<Entry> Select(List<Entry> all, string seen, string current)
        {
            var picked = new List<Entry>();
            foreach (var e in all)
            {
                if (e.points.Count == 0 || !AppVersion.TryParse(e.version, out _)) continue;
                if (AppVersion.IsNewer(e.version, seen) && !AppVersion.IsNewer(e.version, current)) picked.Add(e);
            }
            picked.Sort((a, b) => AppVersion.IsNewer(a.version, b.version) ? -1 : AppVersion.IsNewer(b.version, a.version) ? 1 : 0);
            if (picked.Count > MaxVersionsShown) picked.RemoveRange(MaxVersionsShown, picked.Count - MaxVersionsShown);
            return picked;
        }

        /// <summary>The card text: bullets, with a red "Version x" line above each block when there is more than one.</summary>
        public static string BuildBody(List<Entry> entries, bool alwaysHeadings = false)
        {
            var sb = new StringBuilder();
            foreach (var e in entries)
            {
                if (sb.Length > 0) sb.Append('\n');
                if (entries.Count > 1 || alwaysHeadings) sb.Append("<size=36><color=#5C1F10>").Append(Plain(e.Heading)).Append("</color></size>\n");
                foreach (string p in e.points)
                    sb.Append("<indent=3%>•</indent><indent=7%>").Append(Plain(p)).Append("</indent>\n");
            }
            return sb.ToString().TrimEnd('\n');
        }

        // the notes are plain text: nothing in them may be read as rich-text tags
        private static string Plain(string s) => (s ?? "").Replace("<", "").Replace(">", "");

        // ------------------------------------------------------------------ showing

        private IEnumerator Run()
        {
            if (DemoMode.Active) yield break;
            if (!Active) yield break;
            Seed();
            string current = AppVersion.Clean(CurrentVersion);
            string seen = PlayerPrefs.GetString(SeenKey, current);
            if (!AppVersion.IsNewer(current, seen)) yield break;   // nothing new (or a downgrade: keep what was seen)

            var entries = Select(Parse(NotesText()), seen, current);
            if (entries.Count == 0) { MarkSeen(current); yield break; }   // a new version without notes: no card

            // wait until the Lobby is really in front: no door, no loading screen, no other card
            float waited = 0f, calm = 0f;
            while (waited < GiveUpSeconds)
            {
                waited += Time.unscaledDeltaTime;
                if (SceneManager.GetActiveScene().name != LobbySceneName) yield break;   // left meanwhile: next visit
                bool busy = FindFirstObjectByType<Lampara.Quests.BriefingDoorTransition>() != null
                            || IsLoading() || PrivacyNotice.IsOpen || FindFirstObjectByType<ARNoticeCard>() != null
                            || FindFirstObjectByType<PatchNotesCard>() != null;
                calm = busy ? 0f : calm + Time.unscaledDeltaTime;
                if (calm >= SettleSeconds) break;
                yield return null;
            }
            if (waited >= GiveUpSeconds) yield break;
            if (AchievementArt.Instance == null) yield break;

            bool closed = false;
            // the newest block is this version: its date goes beside it ("Version 2.0 — 16 Oct 2026")
            string title = entries.Count > 0 && entries[0].version == AppVersion.Clean(current) ? entries[0].Heading : "Version " + current;
            PatchNotesCard.Show(title, "What's New", BuildBody(entries), "Continue", () => closed = true);
            while (!closed) yield return null;
            MarkSeen(current);
        }

        private static bool IsLoading()
        {
            var loader = FindFirstObjectByType<LevelLoader>();
            return loader != null && loader.IsLoading;
        }

        /// <summary>The Lobby mail showed the notes up to <paramref name="version"/>: no What's New card for them later.</summary>
        public static void MarkShown(string version)
        {
            if (!Active) return;
            Seed();
            if (AppVersion.IsNewer(AppVersion.Clean(version), PlayerPrefs.GetString(SeenKey, ""))) MarkSeen(AppVersion.Clean(version));
        }

        private static void MarkSeen(string version)
        {
            LobbyMail.MarkRead(version);   // read on the card = read in the mail (Fix_EY)
            PlayerPrefs.SetString(SeenKey, version);
            PlayerPrefs.Save();
            Debug.Log("[PatchNotes] Notes for " + version + " shown (or none to show); marked as seen.");
        }
    }
}
