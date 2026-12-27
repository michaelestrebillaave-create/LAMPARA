using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Lampara.FX;

namespace Lampara.Lobby
{
    /// <summary>
    /// Fix_EM: a little life for the Lobby's desk keepsakes once the menu has finished its entrance. The brass oil lamp of the Start button has a
    /// small candle-like flame that flickers softly, and the Achievements ribbon sways a fraction of a degree, as if it hung in a draught.
    /// Everything is quiet on purpose (no sparkles); it runs on unscaled time, ignores taps and is built at run time from the scene's own buttons.
    /// </summary>
    public class LobbyKeepsakeLife : MonoBehaviour
    {
        private const string LobbySceneName = "LobbyScene";
        private static LobbyKeepsakeLife instance;

        /// <summary>Where the flame sits on the Start lamp, as a fraction of the button (measured from the picture).</summary>
        private static readonly Vector2 FlameAt = new Vector2(0.5f, 0.78f);

        private RectTransform flame, flame2, ribbon;
        private Image flameImage, flame2Image;
        private float seed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            if (instance != null) return;
            var go = new GameObject("LobbyKeepsakeLife");
            DontDestroyOnLoad(go);
            go.hideFlags = HideFlags.HideInHierarchy;
            instance = go.AddComponent<LobbyKeepsakeLife>();
            if (SceneManager.GetActiveScene().name == LobbySceneName) instance.StartCoroutine(instance.Setup());
        }

        private void OnEnable() => SceneManager.sceneLoaded += OnSceneLoaded;
        private void OnDisable() => SceneManager.sceneLoaded -= OnSceneLoaded;

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            flame = flame2 = ribbon = null;
            if (scene.name == LobbySceneName) StartCoroutine(Setup());
        }

        private System.Collections.IEnumerator Setup()
        {
            seed = Random.value * 50f;
            float waited = 0f;
            while (waited < 20f && !LobbyMenuAnimator.EntranceFinished) { waited += Time.unscaledDeltaTime; yield return null; }
            yield return new WaitForSecondsRealtime(0.3f);
            if (SceneManager.GetActiveScene().name != LobbySceneName) yield break;

            var start = GameObject.Find("Button_PlayGame");
            if (start != null && UsesKeepsake(start, "Lobby_Start")) BuildFlame((RectTransform)start.transform);
            var ach = GameObject.Find("Button_Acheivements");
            if (ach != null && UsesKeepsake(ach, "Lobby_Achievements")) ribbon = (RectTransform)ach.transform;
        }

        // Object-specific idle effects only belong to the original desk keepsake sprites.
        // The Concept C plates keep the shared entrance and press animations without a flame or ribbon sway.
        private static bool UsesKeepsake(GameObject button, string spritePrefix)
        {
            var image = button.GetComponent<Image>();
            return image != null && image.sprite != null && image.sprite.name.StartsWith(spritePrefix, System.StringComparison.Ordinal);
        }

        private void BuildFlame(RectTransform button)
        {
            // an outer warm halo and a smaller bright core, both soft dots
            flame = NewDot("Keepsake_FlameHalo", button, 150f, out flameImage);
            flame2 = NewDot("Keepsake_FlameCore", button, 54f, out flame2Image);
        }

        private RectTransform NewDot(string name, RectTransform parent, float size, out Image image)
        {
            var old = parent.Find(name);
            if (old != null) Destroy(old.gameObject);
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.layer = parent.gameObject.layer;
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = FlameAt;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(size, size);
            rt.anchoredPosition = Vector2.zero;
            image = go.GetComponent<Image>();
            image.sprite = FXSprites.SoftDot;
            image.color = new Color(1f, 0.7f, 0.3f, 0f);
            image.raycastTarget = false;
            return rt;
        }

        private void Update()
        {
            float t = Time.unscaledTime + seed;
            if (flame != null && flameImage != null)
            {
                // a candle: a slow breath with a quick, uneven flicker on top
                float slow = 0.5f + 0.5f * Mathf.Sin(t * 1.7f);
                float quick = Mathf.PerlinNoise(t * 7f, 0.3f);
                float k = Mathf.Clamp01(0.35f * slow + 0.65f * quick);
                flameImage.color = new Color(1f, 0.66f, 0.28f, 0.10f + 0.20f * k);
                flame.localScale = Vector3.one * (0.9f + 0.2f * k);
                flame2Image.color = new Color(1f, 0.88f, 0.55f, 0.18f + 0.30f * k);
                flame2.localScale = new Vector3(0.85f + 0.1f * quick, 0.95f + 0.25f * k, 1f);
            }
            if (ribbon != null)
                ribbon.localRotation = Quaternion.Euler(0f, 0f, 0.7f * Mathf.Sin(t * 0.9f) + 0.25f * Mathf.Sin(t * 2.3f + 1f));
        }
    }
}
