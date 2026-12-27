namespace Lampara.FX
{
    /// <summary>
    /// Which music plays in each sub-quest. Until tracks are made for every place, each sub-quest uses the closest
    /// mood among the four tracks the game has (all in Resources/Audio/BGM):
    ///   SteamerTabo  - bright, flowing: journeys, the sea, lively gatherings
    ///   GrandMansion - bright, elegant: salons, the palace, the theatre, the wedding
    ///   ForestGrave  - dark, heavy: night, death, danger, the bomb
    ///   Tutorial     - dark, rustic: the countryside, the streets
    /// A new track only needs its name here (e.g. "BGM_MQ4_Palace").
    /// </summary>
    public static class QuestMusic
    {
        private const string Steamer = "BGM_MQ1_SteamerTabo", Mansion = "BGM_MQ1_GrandMansion",
                             Grave = "BGM_MQ1_ForestGrave", Rustic = "BGM_Tutorial";

        private static readonly string[][] Table =
        {
            new[] { Steamer, Steamer, Mansion, Grave },   // MQ1: the steamer (x2), Capitan Basilio's house, the grave
            new[] { Rustic, Mansion, Steamer, Mansion },  // MQ2: Tiani, Los Baños villa, the physics class, Quiroga's party
            new[] { Grave, Rustic, Mansion, Grave },      // MQ3: the sphinx tent, Intramuros at night, the theatre, Maria Clara's death
            new[] { Steamer, Mansion, Grave, Mansion },   // MQ4: the pansitería banquet, Padre Fernandez's study, the wake, the palace
            new[] { Grave, Mansion },                     // MQ5: the bomb workshop, the wedding feast
            new[] { Grave },                              // MQ6: the manhunt
            new[] { Steamer },                            // MQ7: Padre Florentino's house by the sea
        };

        // Fix_GI: the Tutorial's four stages: the plaza, Quiroga's busy market stall, the Alférez at the town gate, Padre Camorra by the fountain
        private static readonly string[] TutorialTable = { Rustic, Steamer, Grave, Rustic };

        /// <summary>Fix_GI: the Resources path of the music for a Tutorial stage (0-3).</summary>
        public static string ForTutorial(int stage)
        {
            int i = UnityEngine.Mathf.Clamp(stage, 0, TutorialTable.Length - 1);
            return "Audio/BGM/" + TutorialTable[i];
        }

        /// <summary>The Resources path of the music for a sub-quest, or null for silence.</summary>
        public static string For(int mainQuest, int subQuest)
        {
            if (mainQuest < 1 || mainQuest > Table.Length) mainQuest = 1;
            var row = Table[mainQuest - 1];
            int i = UnityEngine.Mathf.Clamp(subQuest, 1, row.Length) - 1;
            return string.IsNullOrEmpty(row[i]) ? null : "Audio/BGM/" + row[i];
        }
    }
}
