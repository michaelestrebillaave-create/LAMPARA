using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;
using Lampara.Settings;

namespace Lampara.Quests
{
    /// <summary>
    /// Fix_GX: one fun fact per sub-quest, from the novel only (Resources/Quests/fun_facts.json; source, checks and the approved
    /// draft in LAMPARA_Docs/FunFacts_Quiz). When the dialogue line named in the table appears, a small card shows the fact
    /// (<see cref="Lampara.UI.FunFactCard"/>), never before the game itself has revealed it. Each fact a player has seen is kept
    /// on this phone, per account, and listed in the Book (the Fun Facts plate opens <see cref="ShowBookPage"/>). Titles and texts
    /// are English here, translated through the Loc tables (make_tables.py, block "Fix_GX"). The Tutorial has none.
    /// </summary>
    public static class FunFacts
    {
        [Serializable]
        public class Fact
        {
            public string scene;
            public int mainQuest, subQuest, line, chapter;
            public string title, text;
            public string Key => mainQuest + "-" + subQuest;
        }

        [Serializable] private class Table { public List<Fact> facts = new List<Fact>(); }

        private static Table table;
        private static readonly string[] Roman = { "", "I", "II", "III", "IV", "V", "VI", "VII" };

        public static IReadOnlyList<Fact> All
        {
            get
            {
                if (table == null)
                {
                    var asset = Resources.Load<TextAsset>("Quests/fun_facts");
                    try { table = asset != null ? JsonUtility.FromJson<Table>(asset.text) : null; }
                    catch (Exception e) { Debug.LogWarning("[FunFacts] Could not read fun_facts.json: " + e.Message); }
                    if (table == null || table.facts == null) table = new Table();
                }
                return table.facts;
            }
        }

        private static string SeenKey => "Lampara_FunFactsSeen_" + AuthManager.playerId;

        private static HashSet<string> SeenSet()
        {
            var s = PlayerPrefs.GetString(SeenKey, "");
            return new HashSet<string>(s.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries));
        }

        /// <summary>Seen on this phone by this account (the offline demo sees them all, like the rest of its Book).</summary>
        public static bool Seen(Fact f) => DemoMode.Active || SeenSet().Contains(f.Key);

        public static void MarkSeen(Fact f)
        {
            var set = SeenSet();
            if (!set.Add(f.Key)) return;
            PlayerPrefs.SetString(SeenKey, string.Join(",", set.OrderBy(k => k)));
            PlayerPrefs.Save();
        }

        /// <summary>Called by the dialogue for every line it shows (1-based like the dialogue files): the fact of that line, if any.</summary>
        public static void OnLine(int subQuest, int line)
        {
            string scene = SceneManager.GetActiveScene().name;
            var f = All.FirstOrDefault(x => x.subQuest == subQuest && x.line == line && string.Equals(x.scene, scene, StringComparison.Ordinal));
            if (f == null) return;
            MarkSeen(f);
            Lampara.UI.FunFactCard.Show(Loc.T(f.title), Loc.T(f.text));
        }

        /// <summary>"Fun Facts" in the Book: every fact this account has found, by main quest, on the scrolling card.</summary>
        public static void ShowBookPage()
        {
            var seen = All.Where(Seen).ToList();
            var sb = new StringBuilder();
            sb.Append(string.Format(Loc.T("{0} of {1} found."), seen.Count, All.Count));
            if (seen.Count < All.Count) sb.Append(" ").Append(Loc.T("More appear as the story goes on."));
            foreach (var group in seen.GroupBy(f => f.mainQuest).OrderBy(g => g.Key))
            {
                sb.Append("\n\n<b>").Append(Loc.T("Main Quest") + " " + (group.Key < Roman.Length ? Roman[group.Key] : group.Key.ToString())).Append("</b>");
                foreach (var f in group.OrderBy(f => f.subQuest))
                    sb.Append("\n\n<b>").Append(Loc.T(f.title)).Append(":</b> ").Append(Loc.T(f.text));
            }
            Lampara.Lobby.PatchNotesCard.Show(Loc.T("The Book of Knowledge"), Loc.T("Fun Facts"), sb.ToString(), Loc.T("Close"), null);
        }

        public static int SeenCount => All.Count(Seen);
    }
}
