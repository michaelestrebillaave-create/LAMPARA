using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lampara.Achievements
{
    /// <summary>A medal with an engraved icon, shared by cards, the detail page and notifications.</summary>
    public class MedalView
    {
        public RectTransform Root;
        public Image Medal, IconHighlight, Icon;

        public void Set(AchievementDefinition def, bool unlocked)
        {
            var art = AchievementArt.Instance;
            var tier = def != null ? def.Tier : AchievementTier.Bronze;
            bool secret = def == null || (def.hidden && !unlocked);
            Medal.sprite = art.Medal(tier, unlocked);
            var sprite = AchievementDatabase.Icon(secret ? "question" : def.icon);
            Icon.sprite = IconHighlight.sprite = sprite;
            // raised relief like a struck medal: a bright icon over a dark drop shadow
            Icon.color = AchievementArt.ReliefColor(tier, unlocked);
            IconHighlight.color = AchievementArt.ReliefShadow(unlocked);
        }
    }

    /// <summary>Small UI factory used by the Achievements screen and its notifications.</summary>
    public static class AchievementUI
    {
        public static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent != null ? parent.gameObject.layer : 5;
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            return rt;
        }

        public static Image NewImage(string name, Transform parent, Sprite sprite, Color color)
        {
            var img = NewRect(name, parent).gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        public static Image NewSliced(string name, Transform parent, Sprite sprite, Color color, float pixelsPerUnit)
        {
            var img = NewImage(name, parent, sprite, color);
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = pixelsPerUnit;
            return img;
        }

        public static TextMeshProUGUI NewText(string name, Transform parent, string text, float size, Color color, bool light)
        {
            var art = AchievementArt.Instance;
            var t = NewRect(name, parent).gameObject.AddComponent<TextMeshProUGUI>();
            t.font = art.font;
            var mat = light ? art.lightMaterial : art.inkMaterial;
            if (mat != null) t.fontSharedMaterial = mat;
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = TextAlignmentOptions.Center;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Overflow;
            t.raycastTarget = false;
            return t;
        }

        public static void Fit(TMP_Text t, float min, float max, bool wrap)
        {
            t.enableAutoSizing = true;
            t.fontSizeMin = min;
            t.fontSizeMax = max;
            t.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Ellipsis;
        }

        /// <summary>Fills the parent, inset by (left, top, right, bottom).</summary>
        public static void Stretch(RectTransform rt, Vector4 inset = default)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(inset.x, inset.w);
            rt.offsetMax = new Vector2(-inset.z, -inset.y);
        }

        /// <summary>Places a rect by its top-left corner and size, measured from the parent's top-left.</summary>
        public static void TopLeft(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(w, h);
            rt.anchoredPosition = new Vector2(x + w * 0.5f, -(y + h * 0.5f));
        }

        public static MedalView NewMedal(string name, Transform parent, float size)
        {
            var art = AchievementArt.Instance;
            var view = new MedalView();
            view.Root = NewRect(name, parent);
            view.Root.sizeDelta = new Vector2(size, size);
            view.Medal = NewImage("Medal", view.Root, art.medalBronze, Color.white);
            view.Medal.preserveAspect = true;
            Stretch(view.Medal.rectTransform);
            float icon = size * 0.42f, offset = Mathf.Max(2f, size * 0.022f);
            // relief: a dark shadow below-right of the bright icon, lit from the top-left like the medal
            view.IconHighlight = NewImage("IconHighlight", view.Root, null, Color.white);
            view.IconHighlight.preserveAspect = true;
            view.IconHighlight.rectTransform.sizeDelta = new Vector2(icon, icon);
            view.IconHighlight.rectTransform.anchoredPosition = new Vector2(offset, -offset);
            view.Icon = NewImage("Icon", view.Root, null, Color.white);
            view.Icon.preserveAspect = true;
            view.Icon.rectTransform.sizeDelta = new Vector2(icon, icon);
            return view;
        }

        public static AudioSource NewAudio(GameObject owner)
        {
            var source = owner.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.ignoreListenerPause = true;   // notifications still sound while the game audio is paused
            source.spatialBlend = 0f;
            return source;
        }

        public static float EaseOut(float x) => 1f - (1f - x) * (1f - x) * (1f - x);
        public static float EaseInOut(float x) => x * x * (3f - 2f * x);
        public static float EaseOutBack(float x) { const float c1 = 1.5f, c3 = c1 + 1f; float y = x - 1f; return 1f + c3 * y * y * y + c1 * y * y; }
    }
}
