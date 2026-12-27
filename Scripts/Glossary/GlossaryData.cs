using System;
using System.Collections.Generic;
using UnityEngine;

namespace Lampara.Glossary
{
    [Serializable]
    public class CharacterEntry
    {
        public string id;
        public string displayName;
        public List<string> aliases = new List<string>();
        public string group;
        public string role;
        public string firstAppearance;
        public string unlockAt;
        [TextArea(2, 6)] public string shortIntro;
        [TextArea(3, 10)] public string backstory;
        [TextArea(1, 4)] public string gameNote;
        [TextArea(1, 4)] public string devNote;
        /// <summary>Sentences of the backstory kept hidden until a quest is reached (spoiler guard).</summary>
        public List<HiddenText> hiddenUntil = new List<HiddenText>();
        public string portrait;
    }

    [Serializable]
    public class HiddenText
    {
        public string text;
        public string unlockAt;
    }

    [Serializable]
    public class ArtifactEntry
    {
        public string id;
        public int number;
        public string displayName;
        public string firstAppearance;
        [TextArea(2, 8)] public string description;
        public string mastery;
        public List<string> clues = new List<string>();
        [TextArea(1, 4)] public string devNote;
        public string model;
        public string icon;
    }

    [Serializable]
    public class GlossaryDatabase
    {
        public List<CharacterEntry> characters = new List<CharacterEntry>();
        public List<ArtifactEntry> artifacts = new List<ArtifactEntry>();
    }

    /// <summary>
    /// Static loader and cache for the LAMPARA Glossary ("El Libro del Saber").
    /// Loads from Resources/Glossary/glossary.json.
    /// </summary>
    public static class GlossaryData
    {
        private static GlossaryDatabase cachedDatabase;

        public static GlossaryDatabase Database
        {
            get
            {
                if (cachedDatabase == null)
                {
                    Load();
                }
                return cachedDatabase;
            }
        }

        public static bool Load()
        {
            try
            {
                TextAsset jsonAsset = Resources.Load<TextAsset>("Glossary/glossary");
                if (jsonAsset == null)
                {
                    Debug.LogError("[GlossaryData] Failed to load Resources/Glossary/glossary.json!");
                    return false;
                }

                cachedDatabase = JsonUtility.FromJson<GlossaryDatabase>(jsonAsset.text);
                if (cachedDatabase == null)
                {
                    Debug.LogError("[GlossaryData] Failed to deserialize glossary JSON!");
                    return false;
                }

                Debug.Log($"[GlossaryData] Successfully loaded Glossary: {cachedDatabase.characters.Count} characters, {cachedDatabase.artifacts.Count} artifacts.");
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[GlossaryData] Exception loading glossary data: {ex.Message}\n{ex.StackTrace}");
                return false;
            }
        }

        private static Sprite defaultMaleCameo;
        private static Sprite defaultFemaleCameo;
        private static Sprite simounSilhouette;

        private static readonly HashSet<string> FemaleCharacterIds = new HashSet<string>
        {
            "maria_clara", "juli", "dona_victorina", "paulita_gomez", "sister_penchang_hermana_penchang",
            "capitana_tika", "pepay", "dona_geronima"
        };

        public static Sprite LoadCharacterPortrait(CharacterEntry c)
        {
            if (c == null) return null;

            if (!string.IsNullOrEmpty(c.portrait))
            {
                Sprite sp = LoadSpriteOrTexture(c.portrait);
                if (sp != null) return sp;
            }

            if (c.id == "simoun")
            {
                if (simounSilhouette == null) simounSilhouette = LoadSpriteOrTexture("UI/Silhouettes/Silhouette_Simoun");
                if (simounSilhouette != null) return simounSilhouette;
            }

            bool isFemale = FemaleCharacterIds.Contains(c.id);
            if (isFemale)
            {
                if (defaultFemaleCameo == null) defaultFemaleCameo = LoadSpriteOrTexture("Glossary/Cameo_DefaultFemale");
                return defaultFemaleCameo;
            }
            if (defaultMaleCameo == null) defaultMaleCameo = LoadSpriteOrTexture("Glossary/Cameo_DefaultMale");
            return defaultMaleCameo;
        }

        /// <summary>
        /// The picture for a character's card in the Book's left-hand list (Fix_BU): a head-and-shoulders render of its
        /// 3D model (Resources/Glossary/Portraits/Card_{id}.png, made by LAMPARA > Glossary > Render Character Portraits),
        /// else the same portrait as before. The right-hand page keeps using <see cref="LoadCharacterPortrait"/>.
        /// </summary>
        public static Sprite LoadCardPortrait(CharacterEntry c)
        {
            if (c == null) return null;
            Sprite sp = Resources.Load<Sprite>("Glossary/Portraits/Card_" + c.id);
            return sp != null ? sp : LoadCharacterPortrait(c);
        }

        /// <summary>Loads a Resources image whether it's imported as a Sprite or as a plain texture.</summary>
        private static Sprite LoadSpriteOrTexture(string path)
        {
            Sprite sp = Resources.Load<Sprite>(path);
            if (sp != null) return sp;
            Texture2D tex = Resources.Load<Texture2D>(path);
            return tex != null ? Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f) : null;
        }

        public static Sprite LoadArtifactIcon(ArtifactEntry a)
        {
            if (a == null) return null;

            if (string.IsNullOrEmpty(a.icon)) return null;
            if (artifactIcons.TryGetValue(a.icon, out Sprite cached)) return cached;

            // Showcase images may be imported as plain textures, so fall back to wrapping the texture.
            Sprite sp = Resources.Load<Sprite>(a.icon);
            if (sp == null)
            {
                Texture2D tex = Resources.Load<Texture2D>(a.icon);
                if (tex != null)
                    sp = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
            }
            artifactIcons[a.icon] = sp;   // cache misses too, so a missing image isn't looked up every frame
            return sp;
        }

        private static readonly Dictionary<string, Sprite> artifactIcons = new Dictionary<string, Sprite>();

        public static void ClearCache()
        {
            cachedDatabase = null;
            defaultMaleCameo = null;
            defaultFemaleCameo = null;
            simounSilhouette = null;
            artifactIcons.Clear();
        }
    }
}
