using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Lampara.UI
{
    /// <summary>
    /// Fix_ED: bigger TAP areas on the sign-in page, without moving or resizing anything you can see (the page's look is Mico's own tuning).
    /// Its fields were 29 dp tall on a phone, the Remember me / Show password rows 16 dp, the Forgot password link 18 dp and the eye icons 14 dp;
    /// each now has an invisible tap area of a comfortable size (<see cref="HitAreaMin"/>), limited so that it does not reach into its neighbour.
    /// It runs a few times as the page loads, because some rows are built a moment after the scene starts.
    /// </summary>
    public class AuthHitAreas : MonoBehaviour
    {
        private const string AuthScene = "Auth Page";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            SceneManager.sceneLoaded -= OnLoaded;
            SceneManager.sceneLoaded += OnLoaded;
            if (SceneManager.GetActiveScene().name == AuthScene) Spawn();
        }

        private static void OnLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name == AuthScene) Spawn();
        }

        private static void Spawn()
        {
            if (FindFirstObjectByType<AuthHitAreas>() != null) return;
            new GameObject("AuthHitAreas").AddComponent<AuthHitAreas>();
        }

        private IEnumerator Start()
        {
            foreach (float wait in new[] { 0.1f, 0.7f, 2f, 5f })
            {
                yield return new WaitForSecondsRealtime(wait);
                Apply();
            }
            Destroy(gameObject);   // the padding stays on the graphics (HitAreaMin keeps it right when the scale changes)
        }

        /// <summary>The Graphic a Selectable is tapped through (the same rule the UI audit uses).</summary>
        private static Graphic TapGraphic(Selectable s)
        {
            var own = s.GetComponent<Graphic>();
            if (own != null && own.raycastTarget) return own;
            return s.targetGraphic != null && s.targetGraphic.raycastTarget ? s.targetGraphic : null;
        }

        private void Apply()
        {
            foreach (var f in FindObjectsByType<TMP_InputField>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var g = TapGraphic(f);
                if (g != null) HitAreaMin.On(g, 0f, 105f, 14f, left: false, right: false);   // 40 dp tall
            }
            foreach (var t in FindObjectsByType<Toggle>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var g = TapGraphic(t);
                if (g != null) HitAreaMin.On(g, 0f, 105f, 24f, left: false, right: false);   // the tick rows
            }
            foreach (var b in FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var g = TapGraphic(b);
                if (g == null) continue;
                switch (b.name)
                {
                    case "ForgotPassword":
                        HitAreaMin.On(g, 0f, 105f, 24f, left: false, right: false);
                        break;
                    case "TapToPick":   // the invisible button over the birthdate field
                        HitAreaMin.On(g, 0f, 105f, 14f, left: false, right: false);
                        break;
                    case "ShowPasswordButton":
                    case "ShowPasswordVerifyButton":
                        HitAreaMin.On(g, 100f, 100f, 26f);   // the little eye inside a field
                        break;
                }
            }
        }
    }
}
