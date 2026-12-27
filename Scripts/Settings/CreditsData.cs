using System.Collections.Generic;
using UnityEngine;

namespace Lampara.Settings
{
    /// <summary>
    /// Reads Resources/Settings/credits.txt into sections, so the Splash screen shows the same names as
    /// Options > Credits. Lines starting with # are ignored; a line in CAPITALS starts a section; for people,
    /// the name is the part before " · " (the role follows it).
    /// </summary>
    public static class CreditsData
    {
        /// <summary>Section heading (in capitals) → its lines, in file order. resource: credits (default) or
        /// "Settings/acknowledgements".</summary>
        public static Dictionary<string, List<string>> Load(string resource = "Settings/credits")
        {
            var sections = new Dictionary<string, List<string>>();
            var asset = Resources.Load<TextAsset>(resource);
            if (asset == null) return sections;
            List<string> current = null;
            bool first = true;
            foreach (var raw in asset.text.Replace("\r", "").Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#")) continue;
                if (first) { first = false; continue; }                   // the game title
                if (IsHeading(line)) { current = new List<string>(); sections[line] = current; continue; }
                current?.Add(line);
            }
            return sections;
        }

        /// <summary>The names in a section (text before " · "), or an empty list.</summary>
        public static List<string> Names(Dictionary<string, List<string>> sections, string heading)
        {
            var names = new List<string>();
            if (!sections.TryGetValue(heading, out var lines)) return names;
            foreach (var l in lines)
            {
                int dot = l.IndexOf(" · ", System.StringComparison.Ordinal);
                names.Add((dot > 0 ? l.Substring(0, dot) : l).Trim());
            }
            return names;
        }

        /// <summary>The lines of a section as written, or an empty list.</summary>
        public static List<string> Lines(Dictionary<string, List<string>> sections, string heading)
            => sections.TryGetValue(heading, out var lines) ? new List<string>(lines) : new List<string>();

        public static bool IsHeading(string line)
            => line.ToUpperInvariant() == line && line.IndexOfAny("ABCDEFGHIJKLMNOPQRSTUVWXYZ".ToCharArray()) >= 0;
    }
}
