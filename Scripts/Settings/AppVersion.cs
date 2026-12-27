using System;

namespace Lampara.Settings
{
    /// <summary>
    /// Compares app versions the way the releases are numbered (Fix_CM): "1.5", "v1.6", "1.10", and the older "1.0.5".
    /// Numbers are compared one by one, so 1.10 is newer than 1.9 and "1.0.0" is older than "1.5". Used by the
    /// update notice on the Auth Page and by the patch notes in the Lobby. Anything that is not a version number
    /// (empty text, "beta") never counts as newer or older.
    /// </summary>
    public static class AppVersion
    {
        /// <summary>Reads up to four dot-separated whole numbers ("1.5", "v1.6.2"); missing parts are 0.</summary>
        public static bool TryParse(string text, out int[] parts)
        {
            parts = null;
            if (string.IsNullOrWhiteSpace(text)) return false;
            string[] pieces = text.Trim().TrimStart('v', 'V').Split('.');
            if (pieces.Length == 0 || pieces.Length > 4) return false;
            var result = new int[4];
            for (int i = 0; i < pieces.Length; i++)
            {
                if (pieces[i].Length == 0 || pieces[i].Length > 6) return false;
                foreach (char c in pieces[i]) if (c < '0' || c > '9') return false;
                result[i] = int.Parse(pieces[i], System.Globalization.CultureInfo.InvariantCulture);
            }
            parts = result;
            return true;
        }

        /// <summary>True when both are versions and <paramref name="candidate"/> is higher than <paramref name="than"/>.</summary>
        public static bool IsNewer(string candidate, string than)
        {
            if (!TryParse(candidate, out int[] a) || !TryParse(than, out int[] b)) return false;
            for (int i = 0; i < 4; i++)
            {
                if (a[i] != b[i]) return a[i] > b[i];
            }
            return false;
        }

        /// <summary>The version without a leading "v" and spaces ("v1.6 " -> "1.6"), for showing to the player.</summary>
        public static string Clean(string text) => string.IsNullOrWhiteSpace(text) ? "" : text.Trim().TrimStart('v', 'V');
    }
}
