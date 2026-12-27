using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Lampara.UI
{
    /// <summary>
    /// Fix_FD: the screen border stays on top of everything (Mico: "consistent during the whole scene sequence"). Each
    /// scene's own border (the Image "UniversalBG") sits in the scene's canvas, so the place-card fade (ScreenFade, 850),
    /// the loading screen (999), the doors and the cutscenes covered it for a moment. This overlay canvas (order 1000, under
    /// the No Connection card) draws the same picture, size and colour as the scene's border, every frame, and hides
    /// the scene's copy so it is not drawn twice. It lives across scene loads, so the border is there during the hand-off
    /// too. Not on the Splash Screen (its intro reveals its own border) or in a scene without a UniversalBG.
    /// </summary>
    public class ScreenBorderOverlay : MonoBehaviour
    {
        public const int Order = 1000;
        private static ScreenBorderOverlay instance;
        private static readonly string[] Excluded = { "Splash Screen" };

        /// <summary>True while the overlay draws the border (cutscenes and the loading screen then skip their own copy).</summary>
        public static bool Showing => instance != null && instance.image != null && instance.image.enabled;

        private Canvas canvas;
        private CanvasScaler scaler;
        private Image image;
        private Image source;   // the scene's UniversalBG

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            if (instance != null) return;
            var go = new GameObject("ScreenBorderOverlay", typeof(RectTransform));
            DontDestroyOnLoad(go);
            go.layer = 5;
            instance = go.AddComponent<ScreenBorderOverlay>();
            instance.Build();
            SceneManager.sceneLoaded += (s, m) => { if (instance != null) instance.Adopt(s); };
            instance.Adopt(SceneManager.GetActiveScene());
        }

        private void Build()
        {
            canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = Order;
            scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            var go = new GameObject("Border", typeof(RectTransform));
            go.layer = 5;
            go.transform.SetParent(transform, false);
            image = go.AddComponent<Image>();
            image.raycastTarget = false;   // never blocks a tap
            image.enabled = false;
        }

        /// <summary>A scene has loaded: take over its border, or show none.</summary>
        private void Adopt(Scene scene)
        {
            source = null;
            if (System.Array.IndexOf(Excluded, scene.name) < 0)
                foreach (var root in scene.GetRootGameObjects())
                {
                    foreach (var img in root.GetComponentsInChildren<Image>(true))
                        if (img.name == "UniversalBG" && img.sprite != null) { source = img; break; }
                    if (source != null) break;
                }
            if (source == null) { image.enabled = false; return; }

            // the same frame as the scene draws it: its canvas scaling and its RectTransform
            var srcScaler = source.canvas != null ? source.canvas.rootCanvas.GetComponent<CanvasScaler>() : null;
            if (srcScaler != null)
            {
                scaler.uiScaleMode = srcScaler.uiScaleMode;
                scaler.referenceResolution = srcScaler.referenceResolution;
                scaler.screenMatchMode = srcScaler.screenMatchMode;
                scaler.matchWidthOrHeight = srcScaler.matchWidthOrHeight;
                scaler.scaleFactor = srcScaler.scaleFactor;
            }
            var s = source.rectTransform; var d = image.rectTransform;
            d.anchorMin = s.anchorMin; d.anchorMax = s.anchorMax; d.pivot = s.pivot;
            d.anchoredPosition = s.anchoredPosition; d.sizeDelta = s.sizeDelta;
            d.localScale = s.localScale; d.localRotation = s.localRotation;
            image.type = source.type; image.preserveAspect = source.preserveAspect;
            image.pixelsPerUnitMultiplier = source.pixelsPerUnitMultiplier;
            image.material = source.material != source.defaultMaterial ? source.material : null;
            Mirror();
        }

        private void Mirror()
        {
            if (source == null) return;
            image.sprite = source.sprite;
            // the scene's border may be faded in or out by its scene (e.g. a reveal): follow it, whatever its own state
            bool wanted = source.gameObject.activeInHierarchy;
            image.color = source.color;
            image.enabled = wanted;
            if (source.enabled) source.enabled = false;   // drawn here now, on top of everything
        }

        private void LateUpdate()
        {
            if (source != null) Mirror();
            else if (image.enabled && SceneManager.GetActiveScene().isLoaded && !SceneLoading()) image.enabled = false;
        }

        // while a scene loads the old border stays (the source is destroyed with its scene: keep the last picture)
        private static bool SceneLoading()
        {
            var loader = FindFirstObjectByType<LevelLoader>();
            return loader != null && loader.IsLoading;
        }
    }
}
