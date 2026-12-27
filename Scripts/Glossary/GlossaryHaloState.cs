using System.Collections.Generic;
using UnityEngine;

namespace Lampara.Glossary
{
    /// <summary>
    /// Whether the book holds anything the player has not looked at yet: an unlocked character or artifact that is
    /// not in the book's "known" list (GlossaryBook, per account), or a book that has never been opened.
    /// The book icon's halo burns brighter while this is true.
    /// </summary>
    public static class GlossaryHaloState
    {
        private const string SEEN_KEY = "Glossary_KnownUnlocked";   // the same list GlossaryBook keeps
        private static readonly HashSet<string> known = new HashSet<string>();

        public static bool HasUnseenEntries()
        {
            string key = AuthManager.playerId > 0 ? SEEN_KEY + "_" + AuthManager.playerId : SEEN_KEY;
            if (!PlayerPrefs.HasKey(key)) return true;   // never opened: invite the player in
            var db = GlossaryData.Database;
            if (db == null) return false;
            known.Clear();
            foreach (var id in PlayerPrefs.GetString(key, "").Split('|'))
                if (!string.IsNullOrEmpty(id)) known.Add(id);
            foreach (var c in db.characters)
                if (c != null && !known.Contains("c:" + c.id) && GlossaryUnlocks.IsCharacterUnlocked(c)) return true;
            foreach (var a in db.artifacts)
                if (a != null && !known.Contains("a:" + a.id) && GlossaryUnlocks.IsArtifactUnlocked(a)) return true;
            return false;
        }
    }
}
