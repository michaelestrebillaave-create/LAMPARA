using System.Collections;
using UnityEngine;

namespace Lampara.FX
{
    /// <summary>
    /// Runs the short effect coroutines (panel pop-ins, glows, count-ups) for static helpers. Lives across scenes;
    /// every effect uses unscaled time, so they also play while the game is paused.
    /// </summary>
    public class FXRunner : MonoBehaviour
    {
        private static FXRunner instance;

        public static Coroutine Run(IEnumerator routine)
        {
            if (instance == null)
            {
                var go = new GameObject("FXRunner");
                DontDestroyOnLoad(go);
                instance = go.AddComponent<FXRunner>();
            }
            return instance.StartCoroutine(routine);
        }

        public static void Stop(Coroutine c)
        {
            if (instance != null && c != null) instance.StopCoroutine(c);
        }

        /// <summary>Unscaled frame time, capped so the first frame after a load or a hitch does not skip an effect.</summary>
        public static float Dt => Mathf.Min(Time.unscaledDeltaTime, 1f / 30f);
    }
}
