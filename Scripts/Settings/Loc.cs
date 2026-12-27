using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;

namespace Lampara.Settings
{
    /// <summary>
    /// Fix_FM: the game's text language (Options > Gameplay > Text Language: English / Filipino / Español). Every text
    /// in the game is written in English; this class gives its translation. The tables live in
    /// Resources/Localization/ui_fil.txt and ui_es.txt, one entry per line: <c>English text TAB translation</c>
    /// (<c>#</c> starts a comment, <c>\n</c> stands for a line break). A key may hold placeholders <c>{0}</c>, <c>{1}</c>...
    /// that match any part of the text (a number, a name, a word), or <c>{d0}</c> that matches digits only (dates); the matched part is translated too when the table has
    /// it, and is put where the translation has the same placeholder. A text with no entry stays English, never blank.
    /// <see cref="Lampara.UI.LocRunner"/> applies it to every text on screen; code can also call <see cref="T"/>.
    /// The dialogue lines and answers have their own files (step 4); the scoring never reads the translations.
    /// </summary>
    public static class Loc
    {
        public const int English = 0, Filipino = 1, Spanish = 2;

        /// <summary>Raised after the text language changes (the runner re-applies every text on screen).</summary>
        public static event Action Changed;

        public static int Language => GameSettings.TextLanguage;
        public static bool IsEnglish => Language == English;

        static int loadedFor = -1, lastSeen = -1;
        static readonly Dictionary<string, string> exact = new Dictionary<string, string>(StringComparer.Ordinal);
        static readonly List<KeyValuePair<Regex, string>> patterns = new List<KeyValuePair<Regex, string>>();
        static readonly Dictionary<string, string> cache = new Dictionary<string, string>(StringComparer.Ordinal);
        static readonly HashSet<string> missing = new HashSet<string>(StringComparer.Ordinal);
        static readonly Regex Letters = new Regex(@"\p{L}", RegexOptions.Compiled);
        static readonly Regex Placeholder = new Regex(@"\{d?\d\}", RegexOptions.Compiled);

        static bool hooked;
        static void Hook()
        {
            if (hooked) return;
            hooked = true;
            lastSeen = Language;
            GameSettings.Changed += () =>
            {
                if (Language == lastSeen) return;
                lastSeen = Language;
                Changed?.Invoke();
            };
        }

        /// <summary>The text in the current language (the English text itself when there is no translation).</summary>
        public static string T(string english)
        {
            Hook();
            if (string.IsNullOrEmpty(english) || IsEnglish) return english;
            Ensure();
            if (cache.TryGetValue(english, out var hit)) return hit;
            string result = Translate(english, 0);
            // a scene text typed with a written "\n" (TMP shows it as a line break): look it up with a real one
            if (ReferenceEquals(result, english) && english.Contains("\\n"))
            {
                string withBreaks = english.Replace("\\n", "\n");
                string again = Translate(withBreaks, 0);
                if (again != withBreaks) result = again;
            }
            if (cache.Count > 6000) cache.Clear();
            cache[english] = result;
            return result;
        }

        /// <summary>True when the current language has an entry for this text (or a pattern that fits it).</summary>
        public static bool Has(string english) => !IsEnglish && !ReferenceEquals(T(english), english) && T(english) != english;

        static string Translate(string s, int depth)
        {
            if (exact.TryGetValue(s, out var t)) return t;
            // keep the outer spaces / line breaks of the original
            string trimmed = s.Trim();
            if (trimmed.Length != s.Length && trimmed.Length > 0 && exact.TryGetValue(trimmed, out t))
                return s.Substring(0, s.IndexOf(trimmed, StringComparison.Ordinal)) + t + s.Substring(s.IndexOf(trimmed, StringComparison.Ordinal) + trimmed.Length);
            if (depth < 2)
            {
                foreach (var p in patterns)
                {
                    var m = p.Key.Match(trimmed);
                    if (!m.Success) continue;
                    string outText = p.Value;
                    for (int i = 1; i < m.Groups.Count; i++)
                        outText = outText.Replace("{" + (i - 1) + "}", Translate(m.Groups[i].Value, depth + 1));
                    return trimmed.Length == s.Length ? outText : s.Replace(trimmed, outText);
                }
            }
            if (depth == 0 && Letters.IsMatch(s) && s.Length > 1)
                lock (missing) missing.Add(s);
            return s;
        }

        static void Ensure()
        {
            if (loadedFor == Language) return;
            loadedFor = Language;
            exact.Clear(); patterns.Clear(); cache.Clear(); missing.Clear();
            string file = Language == Filipino ? "Localization/ui_fil" : Language == Spanish ? "Localization/ui_es" : null;
            if (file == null) return;
            var asset = Resources.Load<TextAsset>(file);
            if (asset == null) { Debug.LogWarning("[Loc] Missing table " + file); return; }
            var pat = new List<KeyValuePair<string, string>>();
            foreach (var raw in asset.text.Split('\n'))
            {
                string line = raw.TrimEnd('\r');
                if (line.Length == 0 || line[0] == '#') continue;
                int tab = line.IndexOf('\t');
                if (tab <= 0) continue;
                string key = Unescape(line.Substring(0, tab));
                string val = Unescape(line.Substring(tab + 1));
                if (val.Length == 0) continue;
                if (Placeholder.IsMatch(key)) pat.Add(new KeyValuePair<string, string>(key, val));
                else exact[key] = val;
            }
            // longer (more specific) patterns first
            pat.Sort((a, b) => b.Key.Length.CompareTo(a.Key.Length));
            foreach (var kv in pat)
            {
                string rx = "^" + Regex.Escape(kv.Key) + "$";
                rx = Regex.Replace(rx, @"\\\{d(\d)\}", @"(\d+)");   // {d0}: digits only (dates)
                rx = Regex.Replace(rx, @"\\\{(\d)\}", "(.+?)");
                patterns.Add(new KeyValuePair<Regex, string>(new Regex(rx, RegexOptions.Singleline), kv.Value));
            }
        }

        static string Unescape(string s) => s.Replace("\\n", "\n").Replace("\\t", "\t");

        /// <summary>Texts seen on screen in this language with no translation (for the translation pass; Editor tests).</summary>
        public static string[] Missing()
        {
            lock (missing) { var a = new string[missing.Count]; missing.CopyTo(a); return a; }
        }

        /// <summary>Forgets the loaded table (after the table file was edited, in the Editor).</summary>
        public static void Reload() { loadedFor = -1; Changed?.Invoke(); }
    }
}
