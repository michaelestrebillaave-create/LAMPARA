using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Lampara.Achievements;

namespace Lampara.UI
{
    /// <summary>
    /// Fix_GH: a small brass plaque beside the Book button during guest play ("Guest Mode · Progress Not Saved"), so a guest always knows
    /// nothing is kept. Shown in the Tutorial and the AR scene while <see cref="Lampara.Auth.GuestMode.Active"/>; hidden for accounts.
    /// Built in code and auto-installed; under the dialogue canvas, the pause menu and the notice cards.
    /// </summary>
    public class GuestTag : MonoBehaviour
    {
        private static GuestTag instance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { instance = null; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            if (instance != null) return;
            var go = new GameObject("GuestTag");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<GuestTag>();
        }

        private GameObject root;
        private CanvasGroup group;

        private static bool Wanted()
        {
            if (!Lampara.Auth.GuestMode.Active) return false;
            string n = SceneManager.GetActiveScene().name;
            return n == "Tutorial" || n == "SampleScene_TRIAL";
        }

        private void Update()
        {
            bool want = Wanted();
            if (want && root == null) Build();
            if (root == null) return;
            if (root.activeSelf != want) root.SetActive(want);
            if (!want) return;
            // steps aside under a loading screen or a door, like the rest of the HUD
            bool covered = FindFirstObjectByType<Lampara.Quests.BriefingDoorTransition>() != null
                           || Lampara.Quests.LineBeats.HudHidden;   // Fix_GI: and while a mini 3D scene plays, like the meter and the Book
            group.alpha = Mathf.MoveTowards(group.alpha, covered ? 0f : 1f, Time.unscaledDeltaTime * 4f);
        }

        private void Build()
        {
            var art = AchievementArt.Instance;
            if (art == null) return;
            root = new GameObject("GuestTagCanvas", typeof(RectTransform));
            root.layer = 5;
            root.transform.SetParent(transform, false);
            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 8;   // under the dialogue canvas (10), the pause menu and the cards
            var scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 1f;
            group = root.AddComponent<CanvasGroup>();
            group.interactable = group.blocksRaycasts = false;
            group.alpha = 0f;

            var plate = AchievementUI.NewImage("Plate", root.transform, art.arPlaque, art.arPlaque != null ? Color.white : new Color(0.12f, 0.08f, 0.05f, 0.85f));
            plate.raycastTarget = false;
            if (art.arPlaque != null) { plate.type = Image.Type.Sliced; plate.pixelsPerUnitMultiplier = 2f; }
            var rt = plate.rectTransform;
            // beside the Book button (top-left corner, centre 171 units in): the top centre holds the pause button
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 0.5f);
            rt.sizeDelta = new Vector2(580f, 72f);
            rt.anchoredPosition = new Vector2(290f, -171f);

            var label = AchievementUI.NewText("Label", rt, "Guest Mode · Progress Not Saved", 30f, new Color(0.95f, 0.89f, 0.76f), light: true);
            label.alignment = TextAlignmentOptions.Center;
            label.raycastTarget = false;
            AchievementUI.Stretch(label.rectTransform, new Vector4(64f, 6f, 64f, 6f));   // clear of the plaque's end diamonds
            AchievementUI.Fit(label, 22f, 30f, wrap: false);
        }
    }
}
