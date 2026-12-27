using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using Lampara.Glossary;

namespace Lampara.EditorTools
{
    public static class GlossaryValidator
    {
        [MenuItem("LAMPARA/Validate Glossary")]
        public static void ValidateGlossary()
        {
            GlossaryData.ClearCache();
            bool loaded = GlossaryData.Load();
            if (!loaded || GlossaryData.Database == null)
            {
                Debug.LogError("[GlossaryValidator] ❌ FAILED: Could not load Glossary database from Resources/Glossary/glossary.json!");
                return;
            }

            GlossaryDatabase db = GlossaryData.Database;
            int totalChars = db.characters.Count;
            int totalArtifacts = db.artifacts.Count;

            Debug.Log($"[GlossaryValidator] ========================================");
            Debug.Log($"[GlossaryValidator] 📖 VALIDATING GLOSSARY ('El Libro del Saber')");
            Debug.Log($"[GlossaryValidator] Characters found: {totalChars}");
            Debug.Log($"[GlossaryValidator] Artifacts found:  {totalArtifacts}");

            HashSet<string> charIds = new HashSet<string>();
            int charIssues = 0;
            foreach (var c in db.characters)
            {
                if (charIds.Contains(c.id))
                {
                    Debug.LogError($"[GlossaryValidator] Duplicate Character ID found: '{c.id}' ({c.displayName})");
                    charIssues++;
                }
                charIds.Add(c.id);

                if (string.IsNullOrEmpty(c.displayName))
                {
                    Debug.LogError($"[GlossaryValidator] Character '{c.id}' has empty displayName!");
                    charIssues++;
                }
                if (string.IsNullOrEmpty(c.role))
                {
                    Debug.LogWarning($"[GlossaryValidator] Character '{c.id}' has empty role!");
                }
                if (string.IsNullOrEmpty(c.shortIntro))
                {
                    Debug.LogWarning($"[GlossaryValidator] Character '{c.id}' has empty shortIntro!");
                }

                if (!string.IsNullOrEmpty(c.firstAppearance) && !Regex.IsMatch(c.firstAppearance, @"^(MQ\d+_SQ\d+|Tutorial)$", RegexOptions.IgnoreCase))
                {
                    Debug.LogWarning($"[GlossaryValidator] Character '{c.id}' has non-standard firstAppearance: '{c.firstAppearance}'");
                }
            }

            HashSet<string> artIds = new HashSet<string>();
            int artIssues = 0;
            foreach (var a in db.artifacts)
            {
                if (artIds.Contains(a.id))
                {
                    Debug.LogError($"[GlossaryValidator] Duplicate Artifact ID found: '{a.id}' ({a.displayName})");
                    artIssues++;
                }
                artIds.Add(a.id);

                if (string.IsNullOrEmpty(a.displayName))
                {
                    Debug.LogError($"[GlossaryValidator] Artifact '{a.id}' has empty displayName!");
                    artIssues++;
                }
                if (string.IsNullOrEmpty(a.description))
                {
                    Debug.LogError($"[GlossaryValidator] Artifact '{a.id}' has empty description!");
                    artIssues++;
                }

                if (!string.IsNullOrEmpty(a.firstAppearance) && !Regex.IsMatch(a.firstAppearance, @"^(MQ\d+_SQ\d+|Tutorial)$", RegexOptions.IgnoreCase))
                {
                    Debug.LogWarning($"[GlossaryValidator] Artifact '{a.id}' has non-standard firstAppearance: '{a.firstAppearance}'");
                }
            }

            if (charIssues == 0 && artIssues == 0)
            {
                Debug.Log($"[GlossaryValidator] ✅ SUCCESS: All {totalChars} Characters and {totalArtifacts} Artifacts validated with 0 errors!");
            }
            else
            {
                Debug.LogError($"[GlossaryValidator] ⚠️ Validation finished with {charIssues} character issue(s) and {artIssues} artifact issue(s).");
            }
            Debug.Log($"[GlossaryValidator] ========================================");
        }
    }
}
