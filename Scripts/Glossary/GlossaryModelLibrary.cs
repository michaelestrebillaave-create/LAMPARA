using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Lampara.Glossary
{
    /// <summary>
    /// Which 3D model stands in for each character in the book: every speaking character has its own model; a
    /// character without one falls back to its group's model, then the default.
    ///
    /// Asset: Resources/Glossary/GlossaryModels. The models themselves are NOT linked from it (Fix_AY): each sits in
    /// its own Resources/Glossary/Models/&lt;key&gt; (GlossaryModelRef). Loading this list used to load all 44 models at
    /// once and froze the game on the first Glossary open; now one model loads when its page is shown, and phones
    /// with enough memory load them all in the background during the first loading screen of the session.
    /// </summary>
    [CreateAssetMenu(menuName = "LAMPARA/Glossary Models", fileName = "GlossaryModels")]
    public class GlossaryModelLibrary : ScriptableObject
    {
        [Serializable]
        public class Entry
        {
            [Tooltip("Character id from glossary.json, e.g. quiroga.")]
            public string id;
            [Tooltip("Resources/Glossary/Models/<modelKey> (a GlossaryModelRef).")]
            public string modelKey;
            [Tooltip("Only for authoring: LAMPARA > Glossary > Split Models moves it into its own GlossaryModelRef and " +
                     "clears it. A model left here is loaded together with this list (the old freeze).")]
            public GameObject model;
            [Tooltip("Optional. Replaces every material on the model, e.g. a black silhouette for a character " +
                     "whose face the player should not see (Simoun).")]
            public Material materialOverride;
            [Tooltip("Idle the model stands in on the page: Idle_Male, Idle_Female, Idle_Happy or Idle_Sad " +
                     "(states of idleController). Empty = Idle_Male.")]
            public string idleState;
            [Tooltip("Degrees to turn the model so its face is towards the reader, for a model that was not " +
                     "exported facing +Z.")]
            public float facingYaw;

            public bool HasModel => !string.IsNullOrEmpty(modelKey) || model != null;
        }

        [Serializable]
        public class GroupFallback
        {
            [Tooltip("Group from glossary.json, e.g. Friars and Clergy.")]
            public string group;
            public string modelKey;
            public GameObject model;

            public bool HasModel => !string.IsNullOrEmpty(modelKey) || model != null;
        }

        public List<Entry> characters = new List<Entry>();
        public List<GroupFallback> groups = new List<GroupFallback>();

        [Tooltip("Used when neither the character nor its group has a model.")]
        public string defaultModelKey;
        public GameObject defaultModel;

        [Tooltip("Idle for rigged (Humanoid) character models on the page: NPC_IdleTalk.controller.")]
        public RuntimeAnimatorController idleController;

        public const string RefFolder = "Glossary/Models/";

        private static GlossaryModelLibrary loaded;
        private static bool tried;

        // loaded models stay here for the whole session (a static reference keeps Unity from unloading them)
        private static readonly Dictionary<string, GameObject> cache = new Dictionary<string, GameObject>();
        private static readonly Dictionary<GameObject, Entry> infoByModel = new Dictionary<GameObject, Entry>();
        private static readonly Dictionary<string, List<Action<GameObject>>> waiting = new Dictionary<string, List<Action<GameObject>>>();

        /// <summary>True once every model has been loaded in the background this session.</summary>
        public static bool Preloaded { get; private set; }
        private static bool preloading;

        public static GlossaryModelLibrary Instance
        {
            get
            {
                if (loaded == null && !tried)
                {
                    tried = true;
                    loaded = Resources.Load<GlossaryModelLibrary>("Glossary/GlossaryModels");
                }
                return loaded;
            }
        }

        // ── which model a character uses ──

        private static Entry EntryFor(CharacterEntry character)
        {
            var library = Instance;
            if (library == null || character == null) return null;
            foreach (var entry in library.characters)
                if (entry != null && entry.HasModel && string.Equals(entry.id, character.id, StringComparison.OrdinalIgnoreCase))
                    return entry;
            return null;
        }

        /// <summary>The key of the character's model (its own, its group's or the default), or null for none.</summary>
        private static string KeyFor(CharacterEntry character, out GameObject direct)
        {
            direct = null;
            var library = Instance;
            if (library == null || character == null) return null;
            var entry = EntryFor(character);
            if (entry != null) { direct = entry.model; return entry.modelKey; }
            // A character with a picture of its own (glossary.json "portrait") shows the picture rather than
            // its group's stand-in: the Talking Head is a head in a box, not a man in a suit.
            if (!string.IsNullOrEmpty(character.portrait)) return null;
            foreach (var group in library.groups)
                if (group != null && group.HasModel && string.Equals(group.group, character.group, StringComparison.OrdinalIgnoreCase))
                { direct = group.model; return group.modelKey; }
            direct = library.defaultModel;
            return library.defaultModelKey;
        }

        /// <summary>
        /// The stand-in model for a character, or null when the book should keep showing the picture. Loads only this
        /// model if it is not loaded yet (a short load, never all of them).
        /// </summary>
        public static GameObject ModelFor(CharacterEntry character)
        {
            string key = KeyFor(character, out var direct);
            if (direct != null) return direct;
            if (string.IsNullOrEmpty(key)) return null;
            if (cache.TryGetValue(key, out var model)) return model;
            var r = Resources.Load<GlossaryModelRef>(RefFolder + key);
            return Remember(key, r != null ? r.model : null);
        }

        /// <summary>True when the character's model can be shown at once (loaded, or no model at all).</summary>
        public static bool ModelReady(CharacterEntry character)
        {
            string key = KeyFor(character, out var direct);
            return direct != null || string.IsNullOrEmpty(key) || cache.ContainsKey(key);
        }

        /// <summary>Loads the character's model in the background and calls done with it (null if it has none).</summary>
        public static void RequestModel(CharacterEntry character, Action<GameObject> done)
        {
            string key = KeyFor(character, out var direct);
            if (direct != null || string.IsNullOrEmpty(key)) { done?.Invoke(direct); return; }
            if (cache.TryGetValue(key, out var model)) { done?.Invoke(model); return; }
            if (waiting.TryGetValue(key, out var list)) { if (done != null) list.Add(done); return; }
            waiting[key] = new List<Action<GameObject>>();
            if (done != null) waiting[key].Add(done);
            var request = Resources.LoadAsync<GlossaryModelRef>(RefFolder + key);
            request.completed += _ =>
            {
                var m = Remember(key, request.asset is GlossaryModelRef r ? r.model : null);
                if (!waiting.TryGetValue(key, out var callbacks)) return;
                waiting.Remove(key);
                foreach (var cb in callbacks) cb?.Invoke(m);
            };
        }

        private static GameObject Remember(string key, GameObject model)
        {
            cache[key] = model;
            if (model != null && Instance != null)
                foreach (var entry in Instance.characters)
                    if (entry != null && entry.modelKey == key && (!infoByModel.ContainsKey(model) || !string.IsNullOrEmpty(entry.idleState)))
                        infoByModel[model] = entry;
            return model;
        }

        /// <summary>The material to draw a character's model with instead of its own, or null to keep its own.</summary>
        public static Material MaterialFor(CharacterEntry character) => EntryFor(character)?.materialOverride;

        /// <summary>The idle a character model stands in.</summary>
        public static string IdleStateFor(GameObject model)
        {
            if (model == null) return null;
            if (infoByModel.TryGetValue(model, out var entry) && !string.IsNullOrEmpty(entry.idleState)) return entry.idleState;
            var library = Instance;
            if (library != null)
                foreach (var e in library.characters)
                    if (e != null && e.model == model && !string.IsNullOrEmpty(e.idleState)) return e.idleState;
            return "Idle_Male";
        }

        /// <summary>How far to turn this model so it faces the reader (0 for a model exported facing +Z).</summary>
        public static float FacingYawFor(GameObject model)
        {
            if (model == null) return 0f;
            if (infoByModel.TryGetValue(model, out var entry)) return entry.facingYaw;
            var library = Instance;
            if (library != null)
                foreach (var e in library.characters)
                    if (e != null && e.model == model && Mathf.Abs(e.facingYaw) > 0.01f) return e.facingYaw;
            return 0f;
        }

        /// <summary>The artifact's own 3D model, from the "model" path in glossary.json.</summary>
        public static GameObject ModelFor(ArtifactEntry artifact)
        {
            if (artifact == null || string.IsNullOrEmpty(artifact.model)) return null;
            return Resources.Load<GameObject>(artifact.model);
        }

        // ── preload during a loading screen (phones with enough memory) ──

        /// <summary>
        /// True when this loading screen should also load every glossary model: once per session, on the way into a
        /// scene with the book (Lobby, Tutorial, quests, AR), and only on phones with at least ~4 GB of memory (the
        /// same line as the Medium graphics tier). Other phones load one model per page instead.
        /// </summary>
        public static bool ShouldPreloadFor(string sceneName)
        {
            if (Preloaded || preloading) return false;
            if (SystemInfo.systemMemorySize < 3800) return false;
            switch (sceneName)
            {
                case "Splash Screen": case "Auth Page": case "Story Introduction": return false;
            }
            return Instance != null;
        }

        /// <summary>Loads every model in the background; progress goes 0..1. Safe to call once per session.</summary>
        public static IEnumerator PreloadAll(Action<float> progress = null)
        {
            if (Preloaded || preloading) yield break;
            preloading = true;
            var keys = new List<string>();
            var library = Instance;
            if (library != null)
            {
                foreach (var e in library.characters) if (e != null && !string.IsNullOrEmpty(e.modelKey) && !keys.Contains(e.modelKey)) keys.Add(e.modelKey);
                foreach (var g in library.groups) if (g != null && !string.IsNullOrEmpty(g.modelKey) && !keys.Contains(g.modelKey)) keys.Add(g.modelKey);
                if (!string.IsNullOrEmpty(library.defaultModelKey) && !keys.Contains(library.defaultModelKey)) keys.Add(library.defaultModelKey);
            }
            for (int i = 0; i < keys.Count; i++)
            {
                if (!cache.ContainsKey(keys[i]))
                {
                    var request = Resources.LoadAsync<GlossaryModelRef>(RefFolder + keys[i]);
                    while (!request.isDone) { progress?.Invoke((i + request.progress) / keys.Count); yield return null; }
                    Remember(keys[i], request.asset is GlossaryModelRef r ? r.model : null);
                }
                progress?.Invoke((i + 1f) / keys.Count);
            }
            preloading = false;
            Preloaded = true;
        }
    }
}
