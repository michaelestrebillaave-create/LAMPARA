using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Lampara.Achievements;

namespace Lampara.UI
{
    /// <summary>
    /// Fix_DX: the AR screens in concept A "Brass Plaques" (Codex T-018 / T-019, picked by Mico), same family as the in-quest HUD
    /// (<see cref="QuestHudSkin"/>). Applied at run time to the objects the AR scene already has, so no scene file changes:
    /// the hunt's instruction line on a dark wood plaque (<see cref="ArInstructionPlate"/>), the search arrow as a brass plate
    /// (ARSearchGuide), clue mode's header on a plaque with the clue counter on a small tab, brass diamond markers and the gold check
    /// seal (ArtifactInspectionController), a lock on the locked Record button, and the clue card and the Codex card on the tan notice
    /// card. Without the art (<see cref="AchievementArt.ArHud"/>) nothing is touched.
    /// </summary>
    public static class ArHudSkin
    {
        private static AchievementArt Art => AchievementArt.Instance;
        public static bool Active => Art != null && Art.ArHud;

        public static readonly Color Cream = new Color32(0xF3, 0xE8, 0xCF, 0xFF);
        public static readonly Color SoftCream = new Color32(0xD9, 0xC9, 0xA6, 0xFF);

        /// <summary>The plaque art on an Image at the given height (units): it is 9-sliced sideways, so the ends scale with the height.</summary>
        public static void Plaque(Image img, float height)
        {
            if (!Active || img == null) return;
            img.sprite = Art.arPlaque;
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = Art.arPlaque.rect.height / Mathf.Max(20f, height);
            img.color = Color.white;
            img.preserveAspect = false;
            img.raycastTarget = false;
        }

        // ── the hunt: the instruction line on a plaque ──

        /// <summary>The scene's status line (top centre) sits on a dark wood plaque that is as wide as the words.</summary>
        public static void Instruction(TMP_Text text)
        {
            if (!Active || text == null) return;
            var parent = text.transform.parent;
            if (parent == null || parent.Find("InstructionPlaque") != null) return;

            var go = new GameObject("InstructionPlaque", typeof(RectTransform), typeof(Image));
            go.layer = text.gameObject.layer;
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            var tr = text.rectTransform;
            rt.anchorMin = tr.anchorMin; rt.anchorMax = tr.anchorMax; rt.pivot = tr.pivot;
            rt.SetSiblingIndex(text.transform.GetSiblingIndex());   // behind the words

            // the words: cream, wrapped, may shrink; the plaque follows them
            tr.anchoredPosition = new Vector2(tr.anchoredPosition.x, 392f);
            tr.sizeDelta = new Vector2(1180f, 150f);
            text.color = Cream;
            text.alignment = TextAlignmentOptions.Center;
            text.enableAutoSizing = true;
            text.fontSizeMax = 50f;
            text.fontSizeMin = 26f;
            text.textWrappingMode = TextWrappingModes.Normal;
            text.overflowMode = TextOverflowModes.Overflow;

            var follow = go.AddComponent<ArInstructionPlate>();
            follow.text = text;
        }

        // ── the two cards: the tan notice card ──

        /// <summary>The clue card and the Codex card: the tan notice card instead of the old parchment board.</summary>
        public static void Card(GameObject panel, float shiftY = 0f)
        {
            if (!Active || panel == null || Art.uiCard == null) return;
            var img = panel.GetComponent<Image>();
            if (img == null) return;
            img.sprite = Art.uiCard;
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = 1.2f;
            img.color = Color.white;
            img.preserveAspect = false;
            var rt = (RectTransform)panel.transform;
            if (shiftY != 0f) rt.anchoredPosition += new Vector2(0f, shiftY);
            // the Codex card's Continue hung half over the old board's bottom edge: bring it inside the card
            var close = panel.transform.Find("CloseCodexButton") as RectTransform;
            if (close != null) close.anchoredPosition += new Vector2(0f, 110f);
        }

        // ── clue mode: the header on a plaque, the counter on a tab ──

        /// <summary>Title + hint on one plaque, the clue counter on a small tab under it. Once.</summary>
        public static void Header(Transform inspectionPanel)
        {
            if (!Active || inspectionPanel == null) return;
            var bar = inspectionPanel.Find("HeaderBar");
            if (bar == null || bar.Find("HeaderPlaque") != null) return;
            var title = bar.Find("ArtifactTitleText") as RectTransform;
            var hint = bar.Find("HintText") as RectTransform;
            var count = bar.Find("ClueProgressText") as RectTransform;
            if (title == null || hint == null) return;

            // the plaque spans from just above the title to just under the hint (the texts share the title's anchors; their pivots decide
            // where their edges are)
            float top = Top(title) + 10f;
            float bottom = Bottom(hint) - 12f;
            var plaque = NewPlaque("HeaderPlaque", bar, title);
            plaque.rectTransform.sizeDelta = new Vector2(1240f, top - bottom);
            plaque.rectTransform.anchoredPosition = new Vector2(0f, (top + bottom) * 0.5f);
            Plaque(plaque, top - bottom);
            plaque.transform.SetAsFirstSibling();

            title.GetComponent<TMP_Text>().color = Cream;
            hint.GetComponent<TMP_Text>().color = SoftCream;

            if (count != null)
            {
                float y = bottom - 26f;   // the tab hangs from the plaque's lower edge (its centre)
                count.anchoredPosition = new Vector2(count.anchoredPosition.x, y - (0.5f - count.pivot.y) * count.rect.height);   // the words' centre = the tab's
                var tab = NewPlaque("CounterTab", bar, title);
                tab.rectTransform.sizeDelta = new Vector2(580f, 64f);
                tab.rectTransform.anchoredPosition = new Vector2(0f, y);
                Plaque(tab, 64f);
                tab.transform.SetSiblingIndex(1);   // above the header plaque, under the words
            }
        }

        private static float Top(RectTransform r) => r.anchoredPosition.y + (1f - r.pivot.y) * r.rect.height;
        private static float Bottom(RectTransform r) => r.anchoredPosition.y - r.pivot.y * r.rect.height;

        private static Image NewPlaque(string name, Transform parent, RectTransform likeAnchors)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.layer = parent.gameObject.layer;
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = likeAnchors.anchorMin; rt.anchorMax = likeAnchors.anchorMax; rt.pivot = new Vector2(0.5f, 0.5f);   // centred, so its position is its centre
            return go.GetComponent<Image>();
        }

        // ── the Record button: a lock while it is locked ──

        /// <summary>A small padlock at the left of the grey "Clues: n / m" plate; gone when the button opens.</summary>
        public static void RecordLock(Button button, bool locked)
        {
            if (!Active || button == null || Art.arLock == null) return;
            var rt = (RectTransform)button.transform;
            var existing = rt.Find("Lock");
            if (existing == null)
            {
                if (!locked) return;
                var go = new GameObject("Lock", typeof(RectTransform), typeof(Image));
                go.layer = button.gameObject.layer;
                existing = go.transform;
                var lrt = (RectTransform)existing;
                lrt.SetParent(rt, false);
                lrt.anchorMin = lrt.anchorMax = lrt.pivot = new Vector2(0.5f, 0.5f);
                lrt.sizeDelta = new Vector2(40f, 54f);
                lrt.anchoredPosition = new Vector2(-138f, 2f);
                var img = go.GetComponent<Image>();
                img.sprite = Art.arLock;
                img.preserveAspect = true;
                img.raycastTarget = false;
            }
            existing.gameObject.SetActive(locked);
        }
    }
}
