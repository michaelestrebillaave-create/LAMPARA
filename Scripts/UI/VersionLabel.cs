using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Lampara.UI
{
    /// <summary>
    /// A faint "Ver 1.5" in the bottom-left corner, the way other mobile games show their build (Fix_CF). Shown on the
    /// login screen and the Lobby (not the Splash since Fix_CV), always on the left and tucked into the corner, right beside the gold
    /// frame's corner ornament (Fix_CL; it sat on the right, then 230 units in); not during quests or cutscenes. The
    /// number is the app's version name, which every Android build raises on its own (Editor/BuildVersionBump.cs).
    /// Created at start-up; nothing to set up in a scene.
    /// </summary>
    public class VersionLabel : MonoBehaviour
    {
        private static VersionLabel instance;
        private RectTransform holder;
        private TextMeshProUGUI label;

        // Reference canvas is 1920 x 1080. The new thin border (Fix_CQ) has a vine in each corner: its bottom-left stem sweeps
        // into the bottom bar about 175 units from the left edge, so the text starts just past it, above the bar (Fix_CL:
        // 230 for the old frame, then 132, which touched the new vine).
        private const float CornerInset = 152f, BottomInset = 28f, FontSize = 30f, Alpha = 0.55f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            if (instance != null) return;
            var go = new GameObject("[VersionLabel]");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<VersionLabel>();
        }

        private void Awake()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 840;   // above the scenes' UI, below doors (849) and notice cards
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            holder = new GameObject("SafeArea", typeof(RectTransform)).GetComponent<RectTransform>();
            holder.SetParent(transform, false);

            var textGo = new GameObject("Version", typeof(RectTransform));
            textGo.transform.SetParent(holder, false);
            label = textGo.AddComponent<TextMeshProUGUI>();
            label.text = "Ver " + Application.version + (DemoMode.Active ? " · Demo" : OfflineMode.Active ? " · Offline" : "");
            var art = Lampara.Achievements.AchievementArt.Instance;   // the game's shared Luminari (Fix_CG)
            if (art != null && art.font != null) label.font = art.font;
            label.fontSize = FontSize;
            label.color = new Color(1f, 0.96f, 0.86f, Alpha);
            label.raycastTarget = false;                       // never blocks a tap
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Overflow;

            Apply(SceneManager.GetActiveScene().name);
        }

        private void OnEnable() => SceneManager.sceneLoaded += OnSceneLoaded;
        private void OnDisable() => SceneManager.sceneLoaded -= OnSceneLoaded;
        private void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Apply(scene.name);

        /// <summary>Whether this scene shows the version (always in the bottom-left corner since Fix_CL).</summary>
        private static bool Wanted(string scene)
        {
            // not on the Splash (Mico, Fix_CV): the intro shows only the credits, the lamp and the logo
            switch (scene)
            {
                case "Auth Page":
                case "LobbyScene": return true;
                default: return false;
            }
        }

        private void Apply(string scene)
        {
            bool show = Wanted(scene);
            label.gameObject.SetActive(show);
            if (!show) return;

            // stay inside the phone's safe area (notch, rounded corners, gesture bar)
            Rect safe = Screen.safeArea;
            holder.anchorMin = new Vector2(safe.xMin / Screen.width, safe.yMin / Screen.height);
            holder.anchorMax = new Vector2(safe.xMax / Screen.width, safe.yMax / Screen.height);
            holder.offsetMin = holder.offsetMax = Vector2.zero;

            var rt = label.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 0f);
            rt.pivot = new Vector2(0f, 0f);
            rt.sizeDelta = new Vector2(420f, 44f);
            rt.anchoredPosition = new Vector2(CornerInset, BottomInset);
            label.alignment = TextAlignmentOptions.BottomLeft;
            label.text = "Ver " + Application.version + (DemoMode.Active ? " · Demo" : OfflineMode.Active ? " · Offline" : "");
        }
    }
}
