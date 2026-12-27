using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Who is speaking a dialogue line, as far as the silhouettes are concerned.</summary>
public enum DialogueSpeakerSide
{
    /// <summary>An NPC — the cinematic camera shows them, no silhouette.</summary>
    None,
    /// <summary>The player character. Silhouette slides in from the left.</summary>
    Simoun,
    /// <summary>The narrator. Lampara silhouette slides in from the right.</summary>
    Narrator
}

/// <summary>
/// Speaker silhouettes for Main Quest dialogue. The camera frames the NPC Simoun is talking TO,
/// and narration has no one on screen, so without a cue the player cannot tell who is speaking.
///   Simoun lines   → Simoun's silhouette slides in from the bottom-left corner.
///   Narrator lines → the Lampara silhouette slides in from the bottom-right corner.
///   NPC lines      → both slide out; the camera shows the NPC.
/// A silhouette stays up across consecutive lines from the same speaker.
/// Built at runtime by MainQuestDialogueManager inside the dialogue panel, above its background band
/// and below the text and choice buttons. Simoun is drawn taller than the lamp so the person and the
/// object never read as the same size. Hides itself whenever the dialogue panel is hidden.
/// </summary>
public class DialogueSpeakerSilhouettes : MonoBehaviour
{
    private const string SIMOUN_RESOURCE = "UI/Silhouettes/Silhouette_Simoun";
    private const string NARRATOR_RESOURCE = "UI/Silhouettes/Silhouette_Narrator";

    [Tooltip("Seconds for a silhouette to slide fully in or out.")]
    public float slideDuration = 0.75f;

    [Tooltip("Simoun's silhouette height as a fraction of the canvas height. He is a person, so he stands clearly taller than the lamp.")]
    [Range(0.2f, 0.9f)] public float simounHeightFraction = 0.64f;

    [Tooltip("Narrator (Lampara) silhouette height as a fraction of the canvas height.")]
    [Range(0.1f, 0.8f)] public float narratorHeightFraction = 0.384f;

    [Tooltip("Gap (canvas units) between the silhouette and the screen edge once slid in.")]
    public float edgeInset = 12f;

    [Tooltip("Opacity of a fully shown silhouette.")]
    [Range(0f, 1f)] public float shownAlpha = 1f;

    private RectTransform canvasRT;
    private RectTransform rootRT;
    private readonly Vector3[] corners = new Vector3[4];
    private GameObject watchPanel;
    private Slot simoun;
    private Slot narrator;
    private DialogueSpeakerSide current = DialogueSpeakerSide.None;

    private class Slot
    {
        public RectTransform rt;
        public CanvasGroup group;
        public bool fromLeft;
        public bool isSimoun;
        public float progress;          // 0 = hidden off-screen, 1 = fully in
        public Coroutine anim;
    }

    /// <summary>Builds the silhouettes inside the dialogue panel, anchored to the screen corners.</summary>
    public static DialogueSpeakerSilhouettes Create(GameObject dialoguePanel, Sprite simounSprite, Sprite narratorSprite)
    {
        if (dialoguePanel == null) return null;
        var canvas = dialoguePanel.GetComponentInParent<Canvas>();
        if (canvas == null) return null;
        canvas = canvas.rootCanvas;

        if (simounSprite == null) simounSprite = Resources.Load<Sprite>(SIMOUN_RESOURCE);
        if (narratorSprite == null) narratorSprite = Resources.Load<Sprite>(NARRATOR_RESOURCE);
        if (simounSprite == null && narratorSprite == null)
        {
            Debug.LogWarning("[DialogueSpeakerSilhouettes] No silhouette sprites found; silhouettes disabled.");
            return null;
        }

        // Lives inside the dialogue panel: above the panel's background band (so the band does not
        // wash the silhouette out) but below the name, line and choice buttons (so it never covers them).
        var root = new GameObject("SpeakerSilhouettes", typeof(RectTransform));
        var rootRT = (RectTransform)root.transform;
        rootRT.SetParent(dialoguePanel.transform, false);
        rootRT.anchorMin = rootRT.anchorMax = rootRT.pivot = new Vector2(0.5f, 0.5f);

        int index = dialoguePanel.transform.childCount - 1;
        for (int i = 0; i < dialoguePanel.transform.childCount; i++)
        {
            var child = dialoguePanel.transform.GetChild(i);
            if (child == root.transform) continue;
            if (child.GetComponentInChildren<TMPro.TMP_Text>(true) != null || child.GetComponentInChildren<Button>(true) != null)
            { index = i; break; }
        }
        rootRT.SetSiblingIndex(index);

        var s = root.AddComponent<DialogueSpeakerSilhouettes>();
        s.canvasRT = (RectTransform)canvas.transform;
        s.rootRT = rootRT;
        s.watchPanel = dialoguePanel;
        s.FitRootToCanvas();
        s.simoun = s.BuildSlot("Silhouette_Simoun", simounSprite, true);
        s.narrator = s.BuildSlot("Silhouette_Narrator", narratorSprite, false);
        return s;
    }

    /// <summary>Classifies a dialogue speaker name.</summary>
    public static DialogueSpeakerSide Classify(string speakerName)
    {
        if (string.IsNullOrEmpty(speakerName)) return DialogueSpeakerSide.None;
        string n = speakerName.Trim().ToLowerInvariant();
        if (n.StartsWith("narrat")) return DialogueSpeakerSide.Narrator;   // "Narration", "Narrator"
        if (n == "simoun" || n.StartsWith("simoun ") || n.StartsWith("simoun(")) return DialogueSpeakerSide.Simoun;
        return DialogueSpeakerSide.None;
    }

    /// <summary>Shows the silhouette for this speaker and slides the other one out.</summary>
    public void Show(DialogueSpeakerSide side)
    {
        if (side == current) return;
        current = side;
        Animate(simoun, side == DialogueSpeakerSide.Simoun);
        Animate(narrator, side == DialogueSpeakerSide.Narrator);
    }

    /// <summary>Slides both silhouettes out.</summary>
    public void HideAll() => Show(DialogueSpeakerSide.None);

    /// <summary>Removes both silhouettes immediately (dialogue ended or panel closed).</summary>
    public void HideInstant()
    {
        current = DialogueSpeakerSide.None;
        foreach (var slot in new[] { simoun, narrator })
        {
            if (slot == null) continue;
            if (slot.anim != null) { StopCoroutine(slot.anim); slot.anim = null; }
            slot.progress = 0f;
            Apply(slot);
        }
    }

    private Slot BuildSlot(string name, Sprite sprite, bool fromLeft)
    {
        if (sprite == null) return null;

        var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
        var rt = (RectTransform)go.transform;
        rt.SetParent(transform, false);
        rt.anchorMin = rt.anchorMax = new Vector2(fromLeft ? 0f : 1f, 0f);
        rt.pivot = new Vector2(fromLeft ? 0f : 1f, 0f);

        var img = go.GetComponent<Image>();
        img.sprite = sprite;
        img.preserveAspect = true;
        img.raycastTarget = false;

        var group = go.GetComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        group.interactable = false;

        var slot = new Slot { rt = rt, group = group, fromLeft = fromLeft, isSimoun = fromLeft };
        Apply(slot);
        return slot;
    }

    private void Animate(Slot slot, bool show)
    {
        if (slot == null) return;
        if (slot.anim != null) StopCoroutine(slot.anim);
        if (!isActiveAndEnabled) { slot.progress = show ? 1f : 0f; Apply(slot); return; }
        slot.anim = StartCoroutine(SlideRoutine(slot, show ? 1f : 0f));
    }

    private IEnumerator SlideRoutine(Slot slot, float target)
    {
        float start = slot.progress;
        float distance = Mathf.Abs(target - start);
        float duration = Mathf.Max(0.01f, slideDuration * distance);
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            // Ease-out when entering (slow settle), ease-in when leaving.
            float eased = target > start ? 1f - Mathf.Pow(1f - t, 3f) : t * t;
            slot.progress = Mathf.Lerp(start, target, eased);
            Apply(slot);
            yield return null;
        }

        slot.progress = target;
        Apply(slot);
        slot.anim = null;
    }

    private void Apply(Slot slot)
    {
        if (slot == null || canvasRT == null) return;

        var img = slot.rt.GetComponent<Image>();
        float fraction = slot.isSimoun ? simounHeightFraction : narratorHeightFraction;
        float h = (rootRT != null ? rootRT.rect.height : canvasRT.rect.height) * fraction;
        float aspect = img.sprite != null ? img.sprite.rect.width / img.sprite.rect.height : 0.6f;
        float w = h * aspect;
        slot.rt.sizeDelta = new Vector2(w, h);

        float hiddenX = -(w + edgeInset);          // fully off-screen past its edge
        float shownX = edgeInset;
        float x = Mathf.Lerp(hiddenX, shownX, slot.progress);
        slot.rt.anchoredPosition = new Vector2(slot.fromLeft ? x : -x, 0f);

        slot.group.alpha = shownAlpha * Mathf.Clamp01(slot.progress * 1.6f);
        slot.rt.gameObject.SetActive(slot.progress > 0.001f);
    }

    /// <summary>
    /// The root sits inside the dialogue panel, whose rect is not the whole screen. Stretch it over
    /// the canvas so the silhouettes can anchor to the real screen corners.
    /// </summary>
    private void FitRootToCanvas()
    {
        if (rootRT == null || canvasRT == null || rootRT.parent == null) return;
        var parent = (RectTransform)rootRT.parent;
        canvasRT.GetWorldCorners(corners);
        Vector3 min = parent.InverseTransformPoint(corners[0]);
        Vector3 max = parent.InverseTransformPoint(corners[2]);
        rootRT.localPosition = (min + max) * 0.5f;
        rootRT.sizeDelta = new Vector2(max.x - min.x, max.y - min.y);
    }

    private void LateUpdate()
    {
        // Keep layout right if the screen resizes (and after the canvas scaler settles on the first frame).
        FitRootToCanvas();
        if (simoun != null && simoun.progress > 0f) Apply(simoun);
        if (narrator != null && narrator.progress > 0f) Apply(narrator);
    }

    private void OnDisable()
    {
        // The dialogue panel was hidden: don't leave a silhouette waiting for the next conversation.
        // Only reset state here — Unity forbids toggling children while the parent is deactivating.
        current = DialogueSpeakerSide.None;
        foreach (var slot in new[] { simoun, narrator })
        {
            if (slot == null) continue;
            slot.anim = null;           // coroutines are stopped automatically on disable
            slot.progress = 0f;
        }
    }

    private void OnEnable()
    {
        if (simoun != null) Apply(simoun);
        if (narrator != null) Apply(narrator);
    }
}
