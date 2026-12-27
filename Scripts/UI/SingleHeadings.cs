using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Lampara.UI
{
    /// <summary>
    /// Fix_FM: the scenes' two-line headings (a Spanish title over a small English one, Fix_AT) become one heading in the
    /// text language: the title is set to its English (LocRunner translates it) and the small "HeaderSub" line beside it is
    /// hidden. Done at run time on every scene load, so no scene file changes (code-built panels do the same in their own code).
    /// </summary>
    public static class SingleHeadings
    {
        static readonly Dictionary<string, string> Titles = new Dictionary<string, string>
        {
            { "Mapa de Misiones", "Quest Map" },
            { "Crear Cuenta", "Create Account" },
        };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            SceneManager.sceneLoaded += (s, m) => Apply();
            Apply();
        }

        public static void Apply()
        {
            foreach (var t in Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                string text = t.text;
                if (string.IsNullOrEmpty(text)) continue;
                if (Titles.TryGetValue(text.Trim(), out var english))
                {
                    t.text = english;
                    HideSub(t);
                }
                else if (text.StartsWith("Iniciar Sesi"))   // "Iniciar Sesión · Sign In" on the sign-in card
                    t.text = "Sign In";
            }
        }

        static void HideSub(TMP_Text title)
        {
            var parent = title.transform.parent;
            if (parent == null) return;
            for (int i = 0; i < parent.childCount; i++)
            {
                var c = parent.GetChild(i);
                if (c != title.transform && c.name == "HeaderSub") c.gameObject.SetActive(false);
            }
        }
    }
}
