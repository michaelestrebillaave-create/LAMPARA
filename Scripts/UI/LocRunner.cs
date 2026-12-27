using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using Lampara.Settings;

namespace Lampara.UI
{
    /// <summary>
    /// Fix_FM: puts every text on screen in the chosen text language (<see cref="Loc"/>), whether it was written in a
    /// scene or built by code. It remembers each text's English and translates it again whenever the code changes it, so
    /// counters ("Clues: 2 / 3") and screens built later follow too; switching the language re-applies everything at once.
    /// In English it does nothing (no cost). The dialogue lines, answers and speaker names are left alone here (their own
    /// translated files come in a later step), and so is what the player types into a field.
    /// </summary>
    [DefaultExecutionOrder(32000)]   // Fix_HC: LateUpdate after every other script (texts the code sets this frame)
    public class LocRunner : MonoBehaviour
    {
        class Entry { public string source, applied; public float baseSize = -1f, appliedSize = -1f, baseMin = -1f, appliedMin = -1f; }

        static LocRunner instance;
        readonly Dictionary<TMP_Text, Entry> tracked = new Dictionary<TMP_Text, Entry>();
        readonly List<TMP_Text> dead = new List<TMP_Text>();
        readonly List<Transform> skipRoots = new List<Transform>();
        float nextScan;
        bool hooked, wasEnglish = true, reapply;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            if (instance != null) return;
            var go = new GameObject("[LocRunner]");
            go.hideFlags = HideFlags.HideInHierarchy;
            DontDestroyOnLoad(go);
            instance = go.AddComponent<LocRunner>();
            Loc.T(null);   // hooks the settings, so a later language change is heard
        }

        /// <summary>Translate what is on screen now (call right after building a panel, so it never shows English first).</summary>
        public static void Refresh()
        {
            if (instance == null || Loc.IsEnglish) return;
            instance.Scan();
            instance.ApplyChanges();
        }

        void OnEnable()
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
            Loc.Changed += OnLanguageChanged;
            Canvas.willRenderCanvases += ApplyChanges;
            hooked = true;
        }

        void OnDisable()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            Loc.Changed -= OnLanguageChanged;
            if (hooked) Canvas.willRenderCanvases -= ApplyChanges;
            hooked = false;
        }

        void OnSceneLoaded(Scene s, LoadSceneMode m) { FindSkipRoots(); nextScan = 0f; }

        void OnLanguageChanged() { reapply = true; nextScan = 0f; }

        void Update()
        {
            bool english = Loc.IsEnglish;
            if (english && wasEnglish && !reapply) return;
            if (Time.unscaledTime >= nextScan)
            {
                nextScan = Time.unscaledTime + 0.1f;
                if (!english) Scan();
            }
            if (reapply) Reapply();
            wasEnglish = english;
        }

        /// <summary>Fix_HC: a text changed this frame is translated before Unity builds its letters (the willRenderCanvases
        /// hook below runs after that build, so a number that changes every frame showed its English while it changed).</summary>
        void LateUpdate() => ApplyChanges();

        void FindSkipRoots()
        {
            // only the story itself: the line, the speaker's name and the answers (their own translated files come in
            // step 4). Everything else on the dialogue panel (cards, tips, the meter) is translated like any other text.
            skipRoots.Clear();
            foreach (var d in FindObjectsByType<MainQuestDialogueManager>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                AddSkip(d.npcNameText, d.npcDialogueText, d.optionAText, d.optionBText, d.optionCText,
                        d.optionAButton, d.optionBButton, d.optionCButton);
            foreach (var d in FindObjectsByType<DialogueManager>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                AddSkip(d.npcText, d.optionAText, d.optionBText, d.optionCText, d.optionAButton, d.optionBButton, d.optionCButton);
        }

        void AddSkip(params Component[] parts)
        {
            foreach (var c in parts)
                if (c != null && !skipRoots.Contains(c.transform)) skipRoots.Add(c.transform);
        }

        bool Skip(TMP_Text t)
        {
            var field = t.GetComponentInParent<TMP_InputField>(true);
            if (field != null && field.textComponent == t) return true;   // what the player types
            if (t.GetComponentInParent<LocSkip>(true) != null) return true;
            foreach (var r in skipRoots)
                if (r != null && t.transform.IsChildOf(r)) return true;
            // built at run time by the Tutorial (its third answer, the speaker's name line)
            if (t.name == "NpcNameText") return true;
            for (var p = t.transform; p != null; p = p.parent)
                if (p.name == "OptionCButton") return true;
            return false;
        }

        void Scan()
        {
            bool refreshedSkips = false;
            foreach (var t in FindObjectsByType<TMP_Text>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (tracked.ContainsKey(t)) continue;
                if (!refreshedSkips) { FindSkipRoots(); refreshedSkips = true; }   // a new text: the answer buttons may be new too
                if (Skip(t)) { tracked[t] = null; continue; }
                var e = new Entry { source = t.text };
                tracked[t] = e;
                Set(t, e, Loc.T(e.source));
            }
        }

        /// <summary>Every frame before the UI draws: a text the code changed since we last set it is re-translated.</summary>
        void ApplyChanges()
        {
            if (Loc.IsEnglish || tracked.Count == 0) return;
            dead.Clear();
            foreach (var kv in tracked)
            {
                var t = kv.Key;
                if (t == null) { dead.Add(t); continue; }
                var e = kv.Value;
                if (e == null || !t.isActiveAndEnabled) continue;
                string cur = t.text;
                if (ReferenceEquals(cur, e.applied) || cur == e.applied) continue;
                e.source = cur;
                Set(t, e, Loc.T(cur));
            }
            foreach (var t in dead) tracked.Remove(t);
        }

        void Reapply()
        {
            reapply = false;
            dead.Clear();
            foreach (var kv in tracked)
            {
                var t = kv.Key;
                if (t == null) { dead.Add(t); continue; }
                var e = kv.Value;
                if (e == null) continue;
                // the code may have changed the text since we last looked: that is the new English
                if (!ReferenceEquals(t.text, e.applied) && t.text != e.applied) e.source = t.text;
                Set(t, e, Loc.IsEnglish ? e.source : Loc.T(e.source));
                if (Loc.IsEnglish) RestoreSize(t, e);
            }
            foreach (var t in dead) tracked.Remove(t);
            if (Loc.IsEnglish) tracked.Clear();   // nothing to follow in English; texts are back to their English
        }

        static void Set(TMP_Text t, Entry e, string value)
        {
            if (value != t.text) t.text = value;
            e.applied = t.text;
            if (Loc.IsEnglish) return;
            if (value != e.source) Fit(t, e);   // only a translated text can be longer than its box was made for
            else RestoreSize(t, e);
        }

        /// <summary>
        /// A translation is often longer than the English the box was made for: a text with a fixed size that no longer
        /// fits its box is made smaller (down to 60%) instead of spilling out. Auto-sized texts already do this themselves.
        /// The size the text had is remembered and put back for English or when a shorter text comes.
        /// </summary>
        static void Fit(TMP_Text t, Entry e)
        {
            if (t.enableAutoSizing)
            {
                // auto-sized: it shrinks by itself, but only to its smallest size; past that it is cut ("Karun...")
                if (e.baseMin < 0f || !Mathf.Approximately(t.fontSizeMin, e.appliedMin)) e.baseMin = t.fontSizeMin;
                t.fontSizeMin = e.baseMin;
                t.ForceMeshUpdate();
                if (t.isTextTruncated || SpillsOut(t)) { t.fontSizeMin = e.baseMin * 0.75f; t.ForceMeshUpdate(); }
                e.appliedMin = t.fontSizeMin;
                return;
            }
            // the code changed the size itself since we last set it: that is the new size to work from
            if (e.baseSize < 0f || !Mathf.Approximately(t.fontSize, e.appliedSize)) e.baseSize = t.fontSize;
            var r = t.rectTransform.rect;
            var m = t.margin;
            float w = r.width - m.x - m.z, h = r.height - m.y - m.w;
            float size = e.baseSize;
            if (w > 1f && h > 1f && !string.IsNullOrEmpty(t.text))
            {
                bool wraps = t.textWrappingMode != TextWrappingModes.NoWrap && t.textWrappingMode != TextWrappingModes.PreserveWhitespaceNoWrap;
                t.fontSize = size;
                for (int i = 0; i < 8; i++)
                {
                    Vector2 pref = wraps ? t.GetPreferredValues(t.text, w, Mathf.Infinity) : t.GetPreferredValues(t.text, Mathf.Infinity, Mathf.Infinity);
                    float over = wraps ? pref.y / h : pref.x / w;
                    if (over <= 1.02f) break;
                    float next = wraps ? size * Mathf.Max(0.9f, 1f / Mathf.Sqrt(over)) : size / over;
                    size = Mathf.Max(e.baseSize * 0.6f, next);
                    t.fontSize = size;
                    if (size <= e.baseSize * 0.6f + 0.01f) break;
                }
            }
            t.fontSize = size;
            e.appliedSize = t.fontSize;
        }

        /// <summary>The drawn words reach past the text's box (an overflowing text: more lines than the box holds).</summary>
        static bool SpillsOut(TMP_Text t)
        {
            var r = t.rectTransform.rect;
            var b = t.textBounds.size;
            return b.y > r.height * 1.05f + 1f || b.x > r.width * 1.05f + 1f;
        }

        static void RestoreSize(TMP_Text t, Entry e)
        {
            if (e.baseSize > 0f && Mathf.Approximately(t.fontSize, e.appliedSize)) t.fontSize = e.baseSize;
            if (e.baseMin > 0f && Mathf.Approximately(t.fontSizeMin, e.appliedMin)) t.fontSizeMin = e.baseMin;
        }
    }
}
