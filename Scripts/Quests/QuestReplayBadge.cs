using UnityEngine;
using UnityEngine.UI;
using Lampara.Achievements;
using static Lampara.Achievements.AchievementUI;

namespace Lampara.Quests
{
    /// <summary>
    /// A small "Replay · Progress not saved" tag under the quest HUD while a finished Main Quest is being
    /// replayed, so the player always knows this run is not kept. Shown by SubQuestSequenceManager; it lives in
    /// the quest scene and removes itself when the replay ends.
    /// </summary>
    public class QuestReplayBadge : MonoBehaviour
    {
        // Below every quest canvas (Cutscene 0, Dialogue/HUD 10): visible while exploring and in dialogue,
        // covered by cutscenes, the pause menu and the completion and Game Over panels.
        private const int SortingOrder = -1;
        private static QuestReplayBadge current;

        private CanvasGroup group;
        private float time;

        public static void Show()
        {
            if (current != null || AchievementArt.Instance == null) return;
            var go = new GameObject("QuestReplayBadge", typeof(RectTransform));
            go.layer = 5;
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = SortingOrder;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 1f;
            current = go.AddComponent<QuestReplayBadge>();
            current.Build();
        }

        private void Build()
        {
            var art = AchievementArt.Instance;
            var tag = NewRect("Tag", transform);
            tag.anchorMin = tag.anchorMax = new Vector2(0.5f, 1f);
            tag.sizeDelta = new Vector2(470f, 62f);
            tag.anchoredPosition = new Vector2(0f, -226f);   // centred just under the HUD row (pause button and suspicion bar)
            group = tag.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;

            var pill = NewSliced("Pill", tag, art.pill, Color.white, 1f);
            Stretch(pill.rectTransform);
            var text = NewText("Label", tag, "Replay  ·  Progress not saved", 30f, art.parchmentText, light: true);
            Stretch(text.rectTransform, new Vector4(30f, 4f, 30f, 6f));
            Fit(text, 24f, 30f, wrap: false);
            group.alpha = 0f;
        }

        private void Update()
        {
            if (!QuestReplay.IsActive) { Destroy(gameObject); return; }
            time += Mathf.Min(Time.unscaledDeltaTime, 1f / 15f);
            group.alpha = Mathf.Clamp01((time - 0.5f) / 0.4f) * 0.92f;
        }

        private void OnDestroy()
        {
            if (current == this) current = null;
        }
    }
}
