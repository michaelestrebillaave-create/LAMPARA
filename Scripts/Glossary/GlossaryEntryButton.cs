using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lampara.Glossary
{
    /// <summary>
    /// One entry card in the book's list (a character or an artifact). Built by GlossaryBook.
    /// Shows locked ("???", dark picture, padlock), selected (gold glow) and new ("Nuevo") states,
    /// shakes when a locked card is tapped, and gently pulses its glow and new badge.
    /// </summary>
    public class GlossaryEntryButton : MonoBehaviour
    {
        public CharacterEntry CharacterData { get; private set; }
        public ArtifactEntry ArtifactData { get; private set; }
        public bool IsCharacter => CharacterData != null;
        public string Key => IsCharacter ? "c:" + CharacterData.id : "a:" + ArtifactData.id;
        public bool Unlocked { get; private set; }

        public bool IsNew
        {
            get => isNew;
            set { isNew = value; if (newBadge != null) newBadge.gameObject.SetActive(value); }
        }

        private GlossaryBook book;
        private string label, subLabel;
        private RectTransform body;
        private Image card, glow, lockIcon, newBadge;
        private RawImage picture;
        private TMP_Text question, nameText, subText;
        private bool isNew, isSelected;
        private float shakeTime = -1f;
        private Sprite plateNormal, plateSelected, plateLocked;   // Fix_DV: one picture per state instead of a tint
        private Color plateName, plateSub;
        private bool plates;

        // A newly unlocked card turns over the first time it is shown (once per session), one after another
        private static readonly System.Collections.Generic.HashSet<string> flipped = new System.Collections.Generic.HashSet<string>();
        private static float nextFlipSlot;
        private float flipTime = -1f, flipDelay;
        private bool sparkled;

        public void Init(GlossaryBook owner, CharacterEntry c, ArtifactEntry a, string name, string sub,
                         RectTransform bodyRect, Image cardImage, Image glowImage, RawImage pictureImage,
                         TMP_Text questionMark, TMP_Text nameLabel, TMP_Text subLabelText, Image lockImage, Image newImage)
        {
            book = owner;
            CharacterData = c;
            ArtifactData = a;
            label = name;
            subLabel = sub;
            body = bodyRect;
            card = cardImage;
            glow = glowImage;
            picture = pictureImage;
            question = questionMark;
            nameText = nameLabel;
            subText = subLabelText;
            lockIcon = lockImage;
            newBadge = newImage;
            SetSelected(false);
            SetState(false, false);
        }

        /// <summary>Brass nameplates (Fix_DV): the card swaps pictures by state, and its two lines are light on the dark wood.</summary>
        public void UsePlates(Sprite normal, Sprite selected, Sprite locked, Color nameColor, Color subColor)
        {
            plateNormal = normal; plateSelected = selected; plateLocked = locked;
            plateName = nameColor; plateSub = subColor;
            plates = true;
            SetState(Unlocked, isNew);
            SetSelected(isSelected);
        }

        public void SetState(bool unlocked, bool isNewEntry)
        {
            Unlocked = unlocked;
            nameText.text = unlocked ? label : "???";
            subText.text = unlocked ? subLabel : "Not yet discovered";
            nameText.alpha = unlocked ? 1f : 0.75f;
            subText.alpha = unlocked ? 1f : 0.7f;
            card.color = unlocked ? (isSelected ? Color.white : NormalTint) : new Color(0.78f, 0.72f, 0.64f, 1f);
            if (plates)
            {
                card.sprite = !unlocked ? plateLocked : (isSelected ? plateSelected : plateNormal);
                card.color = Color.white;
                nameText.color = plateName; subText.color = plateSub;
                nameText.alpha = unlocked ? 1f : 0.8f;
                subText.alpha = unlocked ? 1f : 0.75f;
            }
            if (picture != null) picture.color = unlocked ? Color.white : new Color(0.08f, 0.05f, 0.03f, 1f);
            question.gameObject.SetActive(!unlocked);
            lockIcon.gameObject.SetActive(!unlocked);
            IsNew = isNewEntry;
        }

        public void SetSelected(bool selected)
        {
            isSelected = selected;
            glow.gameObject.SetActive(selected);
            if (Unlocked) card.color = selected ? Color.white : NormalTint;   // the selected card is the brightest
            if (plates && Unlocked) { card.sprite = selected ? plateSelected : plateNormal; card.color = Color.white; }
        }

        private static readonly Color NormalTint = new Color(0.93f, 0.90f, 0.85f, 1f);

        /// <summary>A short "can't open this yet" shake.</summary>
        public void Shake() => shakeTime = 0f;

        private void Update()
        {
            float t = Time.unscaledTime;
            UpdateFlip(t);
            if (isSelected) glow.color = new Color(glow.color.r, glow.color.g, glow.color.b, 0.75f + 0.25f * Mathf.Sin(t * 3f));
            if (isNew && newBadge != null) newBadge.rectTransform.localScale = Vector3.one * (1f + 0.06f * Mathf.Sin(t * 5f));

            if (shakeTime >= 0f)
            {
                shakeTime += Mathf.Min(Time.unscaledDeltaTime, 1f / 15f);
                const float len = 0.3f;
                float p = shakeTime / len;
                if (p >= 1f)
                {
                    shakeTime = -1f;
                    body.anchoredPosition = Vector2.zero;
                    lockIcon.rectTransform.localScale = Vector3.one;
                }
                else
                {
                    body.anchoredPosition = new Vector2(Mathf.Sin(p * Mathf.PI * 6f) * 9f * (1f - p), 0f);
                    lockIcon.rectTransform.localScale = Vector3.one * (1f + 0.25f * Mathf.Sin(p * Mathf.PI));
                }
            }
        }

        private void UpdateFlip(float now)
        {
            if (flipTime < 0f)
            {
                if (!isNew || !Unlocked || body == null || !flipped.Add(Key)) return;
                // queue behind any card already turning
                nextFlipSlot = Mathf.Max(nextFlipSlot, now);
                flipDelay = nextFlipSlot - now;
                nextFlipSlot += 0.12f;
                flipTime = 0f;
                sparkled = false;
                body.localScale = new Vector3(0f, 1f, 1f);
            }
            flipTime += Mathf.Min(Time.unscaledDeltaTime, 1f / 30f);
            float p = Mathf.Clamp01((flipTime - flipDelay) / 0.45f);
            // edge-on, then face up with a small overshoot
            float x = p < 0.5f ? 0f : Lampara.FX.UIJuice.EaseOutBack((p - 0.5f) * 2f, 1.4f);
            body.localScale = new Vector3(x, 1f, 1f);
            if (p >= 0.5f && !sparkled)
            {
                sparkled = true;
                if (newBadge != null) Lampara.FX.UIBurst.Burst(newBadge.rectTransform, Lampara.FX.UIBurst.Gold, 10, 260f, 0.6f, 14f);
            }
            if (p >= 1f)
            {
                body.localScale = Vector3.one;
                flipTime = -2f;   // done for this card
            }
        }

        private void OnDisable()
        {
            if (body != null) body.localScale = Vector3.one;
            if (flipTime >= 0f) flipTime = -2f;
            if (body != null) body.anchoredPosition = Vector2.zero;
            shakeTime = -1f;
        }
    }
}
