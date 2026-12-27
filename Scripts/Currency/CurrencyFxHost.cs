using System.Collections;
using UnityEngine;

namespace Lampara.Currency
{
    /// <summary>
    /// Fix_GO: a hidden object that survives scene changes and runs the Reales screens' small animations
    /// (<see cref="CurrencyFx"/>), so an animation started by a screen that is being closed still finishes.
    /// </summary>
    public class CurrencyFxHost : MonoBehaviour
    {
        private static CurrencyFxHost instance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { instance = null; }

        public static Coroutine Run(IEnumerator routine)
        {
            if (routine == null) return null;
            if (instance == null)
            {
                var go = new GameObject("CurrencyFxHost");
                DontDestroyOnLoad(go);
                instance = go.AddComponent<CurrencyFxHost>();
            }
            return instance.StartCoroutine(routine);
        }
    }
}
