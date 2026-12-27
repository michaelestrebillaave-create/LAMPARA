using UnityEngine;
using UnityEngine.UI;

namespace Lampara.Glossary
{
    /// <summary>
    /// The round book icon that opens "El Libro del Saber" (Lobby and Main Quest scenes).
    ///
    /// In quests it follows the Pause button: available whenever the Pause button is, dialogue included,
    /// and hidden while any panel in "Hide While Active" is showing (loading, cutscenes, codex,
    /// completion, game over), so the book never opens over a scene transition or an end screen.
    /// </summary>
    [RequireComponent(typeof(Button))]
    public class GlossaryHudButton : MonoBehaviour
    {
        [Tooltip("Pause the game while the book is open (on in quests, off in the Lobby).")]
        public bool pauseGame = true;
        public GlossaryTab openTab = GlossaryTab.Characters;

        [Tooltip("Optional: the icon is only visible while this object is active (e.g. the Pause button).")]
        public GameObject followVisibilityOf;
        [Tooltip("The icon hides while any of these are active.")]
        public GameObject[] hideWhileActive = new GameObject[0];

        private CanvasGroup group;
        private Button button;
        private float shown = -1f;

        private void Awake()
        {
            button = GetComponent<Button>();
            button.onClick.AddListener(OpenBook);
            group = GetComponent<CanvasGroup>();
            if (group == null) group = gameObject.AddComponent<CanvasGroup>();
            GlossaryHudHalo.Attach(this);   // the astrolabe ring and lamp glow that make the book easy to spot
            PlaceInCorner();
        }

        /// <summary>Fix_FI: the gap between the frame and the corner badges, from the Lobby (Fix_FF): the ring's outer edge 74
        /// units from both screen edges. The ring is about 0.78 x the button's size in radius, so a 150 button sits at
        /// (191, -191) and a 124 one at (171, -171), the same corner look in every scene.</summary>
        public const float CornerGap = 74f, RingRadius = 0.7807f;
        private void PlaceInCorner()
        {
            var rt = transform as RectTransform;
            if (rt == null || rt.anchorMin != new Vector2(0f, 1f) || rt.anchorMax != new Vector2(0f, 1f)) return;
            float d = Mathf.Round(CornerGap + RingRadius * rt.sizeDelta.x);
            rt.anchoredPosition = new Vector2(d, -d);
        }

        private System.Collections.IEnumerator Start()
        {
            // Build the book shortly after the scene has settled, so the first tap animates without a stall.
            yield return new WaitForSecondsRealtime(0.6f);
            GlossaryService.Prewarm();
        }

        public void OpenBook()
        {
            if (!ShouldShow()) return;
            GlossaryService.Open(openTab, pauseGame);
        }

        private bool ShouldShow()
        {
            if (GlossaryService.IsOpen || Lampara.Achievements.AchievementsPanel.IsOpen || Lampara.Settings.SettingsPanel.IsOpen) return false;
            if (followVisibilityOf != null && !followVisibilityOf.activeInHierarchy) return false;
            if (Lampara.Quests.LineBeats.HudHidden) return false;   // Fix_FU: away while a mini cutscene plays
            foreach (var go in hideWhileActive)
                if (go != null && go.activeInHierarchy) return false;
            return true;
        }

        private void LateUpdate()
        {
            float target = ShouldShow() ? 1f : 0f;
            // quick fade in/out; unscaled so it still behaves while the game is paused
            shown = shown < 0f ? target : Mathf.MoveTowards(shown, target, Mathf.Min(Time.unscaledDeltaTime, 1f / 15f) * 6f);
            group.alpha = shown;
            group.interactable = group.blocksRaycasts = shown > 0.95f;
        }
    }
}
