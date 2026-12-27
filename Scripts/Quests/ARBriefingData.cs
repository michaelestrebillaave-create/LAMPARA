using System;
using UnityEngine;
using Lampara.Glossary;

namespace Lampara.Quests
{
    /// <summary>
    /// What the AR briefing card says for each sub-quest: the objective line from Resources/Quests/ar_briefings.json
    /// and the artifact's name from the glossary (artifact No. n belongs to sub-quest n, counted across the game).
    /// </summary>
    public static class ARBriefingData
    {
        [Serializable] private class Entry { public string quest; public string objective; }
        [Serializable] private class File { public Entry[] briefings; }

        private static File loaded;

        // sub-quests before each main quest (MQ1 has 4, MQ2 4, MQ3 4, MQ4 4, MQ5 2, MQ6 1, MQ7 1)
        private static readonly int[] Offset = { 0, 4, 8, 12, 16, 18, 19 };

        public static string Objective(int mainQuest, int subQuest)
        {
            if (loaded == null)
            {
                var asset = Resources.Load<TextAsset>("Quests/ar_briefings");
                loaded = asset != null ? JsonUtility.FromJson<File>(asset.text) : new File();
            }
            string key = $"MQ{mainQuest}_SQ{subQuest}";
            if (loaded.briefings != null)
                foreach (var e in loaded.briefings)
                    if (e != null && e.quest == key && !string.IsNullOrEmpty(e.objective)) return e.objective;
            return "Something from the story is hidden around you. Find it.";
        }

        /// <summary>Artifact number across the whole game (1-20), or 0 when unknown.</summary>
        public static int ArtifactNumber(int mainQuest, int subQuest)
        {
            if (mainQuest < 1 || mainQuest > Offset.Length || subQuest < 1) return 0;
            return Offset[mainQuest - 1] + subQuest;
        }

        public static string ArtifactName(int mainQuest, int subQuest)
        {
            int number = ArtifactNumber(mainQuest, subQuest);
            var db = GlossaryData.Database;
            if (db != null && db.artifacts != null)
                foreach (var a in db.artifacts)
                    if (a != null && a.number == number) return a.displayName;
            return "The Artifact";
        }
    }
}
