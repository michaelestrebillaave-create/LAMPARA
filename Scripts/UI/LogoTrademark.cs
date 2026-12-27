using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Lampara.Achievements;

namespace Lampara.UI
{
    /// <summary>
    /// Fix_GV: a small gold ™ beside the last "A" of every LAMPARA logo picture (Splash, Auth Page, Lobby). LAMPARA is the game's
    /// mark: ™ only, never ® until the name is registered. Added at run time, so the logo art and the scenes stay as they are;
    /// it follows the logo's size, scale, fades and position by being its child. Copies named "Shadow" and the Splash's FX_ copies
    /// are left alone.
    /// </summary>
    public class LogoTrademark : MonoBehaviour
    {
        // the gold LAMPARA logo (Game UI/Logo); its lettering ends at x 1647 of 1672 and the last A's apex is at y 228 of 941
        public const string LogoSpriteName = "ChatGPT Image May 23, 2026, 04_29_35 PM (1) 1";
        private static readonly Vector2 MarkCentre01 = new Vector2(0.970f, 0.712f);   // in the sprite, from the bottom left
        private const float MarkHeight01 = 0.105f;                                     // font size, as a share of the drawn logo height

        private Image logo;
        private RectTransform markRt;
        private TMP_Text mark;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            SceneManager.sceneLoaded += (s, m) => Attach();
            Attach();
        }

        /// <summary>Puts the mark on every logo picture in the loaded scenes (once per picture).</summary>
        public static int Attach()
        {
            int added = 0;
            foreach (var img in FindObjectsByType<Image>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (img.sprite == null || img.sprite.name != LogoSpriteName) continue;
                string n = img.gameObject.name;
                if (n.Contains("Shadow") || n.StartsWith("FX_")) continue;
                if (img.GetComponent<Mask>() != null) continue;   // the Lobby's ShineMask copy of the logo (only shapes the shine)
                if (img.GetComponent<LogoTrademark>() != null) continue;
                img.gameObject.AddComponent<LogoTrademark>();
                added++;
            }
            return added;
        }

        private void Awake()
        {
            logo = GetComponent<Image>();
            var go = new GameObject("Trademark", typeof(RectTransform));
            go.layer = gameObject.layer;
            go.AddComponent<LocSkip>();
            markRt = (RectTransform)go.transform;
            markRt.SetParent(transform, false);
            markRt.anchorMin = markRt.anchorMax = new Vector2(0.5f, 0.5f);
            markRt.pivot = new Vector2(0.5f, 0.5f);
            var t = go.AddComponent<TextMeshProUGUI>();
            var art = AchievementArt.Instance;
            if (art != null && art.font != null) t.font = art.font;
            t.text = "™";
            t.alignment = TextAlignmentOptions.Center;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Overflow;
            t.raycastTarget = false;
            LamparaUI.GoldHeading(t);   // the splash tagline's beveled gold, like the logo's lettering
            mark = t;
            Place();
        }

        private void LateUpdate() => Place();

        /// <summary>Where the sprite is drawn inside the image's rect (Preserve Aspect shrinks one side).</summary>
        private void Place()
        {
            if (logo == null || markRt == null) return;
            bool on = logo.enabled && logo.sprite != null && logo.sprite.name == LogoSpriteName;
            if (mark.enabled != on) mark.enabled = on;
            if (!on) return;
            Rect r = logo.rectTransform.rect;
            Vector2 size = r.size;
            if (logo.preserveAspect && logo.sprite.rect.height > 0f)
            {
                float aspect = logo.sprite.rect.width / logo.sprite.rect.height;
                if (size.x / Mathf.Max(0.01f, size.y) > aspect) size.x = size.y * aspect; else size.y = size.x / aspect;
            }
            Vector2 drawnMin = r.center - size * 0.5f;
            Vector2 p = drawnMin + Vector2.Scale(size, MarkCentre01);
            markRt.anchoredPosition = p - r.center;   // the mark is anchored at the centre of the logo's rect
            markRt.sizeDelta = new Vector2(size.y * 0.3f, size.y * 0.2f);
            mark.fontSize = Mathf.Max(1f, size.y * MarkHeight01);
            Color c = logo.color;
            mark.alpha = c.a;
        }
    }
}
