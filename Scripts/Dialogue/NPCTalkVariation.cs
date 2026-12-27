using UnityEngine;

/// <summary>
/// Gives each talking NPC its own performance, so a room full of them does not move in
/// lockstep off a single shared clip.
///
/// Three things are varied per NPC:
///   - which gesture variant plays (TalkStyle on NPC_Talking_Variants)
///   - playback speed, jittered slightly around 1
///   - starting phase, so two NPCs on the same clip are never in sync
///
/// Optionally the variant is re-rolled every few seconds, which keeps a single NPC from
/// looking repetitive during a long conversation.
///
/// Attach to any NPC whose Animator uses NPC_Talking_Variants.controller.
/// </summary>
[RequireComponent(typeof(Animator))]
public class NPCTalkVariation : MonoBehaviour
{
    /// <summary>Animator int parameter that selects the gesture variant.</summary>
    public const string StyleParameter = "TalkStyle";

    [Header("=== Variant Selection ===")]
    [Tooltip("TalkStyle values this NPC is allowed to use. Leave empty to allow all of them.\n" +
             "0 Micro  1 Steady  2 Nod  3 Close  4 Settle  5 Mid  6 Peak  7 Active  8 Emphatic\n" +
             "9-17 the same nine mirrored    18 Talking (original full take)\n" +
             "Calmest first: a friar might use 0-4, an agitated student 5-8.")]
    public int[] allowedStyles = new int[0];

    [Tooltip("How many TalkStyle values the assigned controller defines. Only used when " +
             "allowedStyles is empty. NPC_Talking_Variants currently defines 19 (0-18).")]
    public int variantCount = 19;

    [Tooltip("Re-roll the variant periodically so a long conversation does not loop one gesture.")]
    public bool cycleVariants = true;

    [Tooltip("Seconds between variant changes. Randomised between these two values.")]
    public Vector2 cycleInterval = new Vector2(4f, 9f);

    [Header("=== Per-NPC Jitter ===")]
    [Tooltip("Playback speed range. Small values only — past roughly 0.85-1.15 the mocap " +
             "starts to read as slow motion or fidgeting.")]
    public Vector2 speedRange = new Vector2(0.92f, 1.08f);

    [Tooltip("Start each NPC at a random point in its clip so identical clips never line up.")]
    public bool randomiseStartPhase = true;

    [Header("=== Determinism ===")]
    [Tooltip("Derive the variation from the GameObject name instead of true randomness, so a " +
             "given NPC performs the same way every run. Useful for reproducible screenshots.")]
    public bool deterministicPerName = false;

    private Animator animator;
    private float nextCycleTime;
    private int currentStyle = -1;

    /// <summary>
    /// False when the assigned controller is a single-clip one from Talking Controllers/
    /// rather than NPC_Talking_Variants. Speed and phase jitter still apply — two NPCs on the
    /// same single-clip controller would otherwise animate in perfect sync — only the
    /// variant switching is skipped.
    /// </summary>
    private bool hasStyleParam;

    private void Awake()
    {
        animator = GetComponent<Animator>();
        if (animator == null) animator = GetComponentInChildren<Animator>();
    }

    private void OnEnable()
    {
        if (animator == null) return;

        hasStyleParam = HasStyleParameter();

        var rng = deterministicPerName
            ? new System.Random(name.GetHashCode())
            : new System.Random(Random.Range(int.MinValue, int.MaxValue));

        animator.speed = Mathf.Lerp(speedRange.x, speedRange.y, (float)rng.NextDouble());
        float phase = randomiseStartPhase ? (float)rng.NextDouble() : 0f;

        if (hasStyleParam)
        {
            ApplyStyle(PickStyle(rng), phase);
            ScheduleNextCycle();
        }
        else
        {
            // Single-clip controller: nothing to select, but still break the sync.
            SetPhase(phase);
        }
    }

    private void Update()
    {
        if (!hasStyleParam || !cycleVariants || animator == null) return;
        if (Time.time < nextCycleTime) return;

        // Keep the phase on a re-roll: the Animator cross-fades between states, and starting
        // the new variant at 0 would fight that blend.
        ApplyStyle(PickStyle(null), -1f);
        ScheduleNextCycle();
    }

    /// <summary>Selects a variant, avoiding an immediate repeat of the current one.</summary>
    private int PickStyle(System.Random rng)
    {
        int[] pool;
        if (allowedStyles != null && allowedStyles.Length > 0)
        {
            pool = allowedStyles;
        }
        else
        {
            pool = new int[Mathf.Max(1, variantCount)];
            for (int i = 0; i < pool.Length; i++) pool[i] = i;
        }

        if (pool.Length == 1) return pool[0];

        for (int attempt = 0; attempt < 8; attempt++)
        {
            int pick = rng != null
                ? pool[rng.Next(pool.Length)]
                : pool[Random.Range(0, pool.Length)];
            if (pick != currentStyle) return pick;
        }
        return pool[0];
    }

    /// <summary>
    /// Sets the variant. A non-negative <paramref name="phase"/> also jumps the clip to that
    /// normalised position, used once on enable to desynchronise NPCs.
    /// </summary>
    private void ApplyStyle(int style, float phase)
    {
        currentStyle = style;
        animator.SetInteger(StyleParameter, style);

        if (phase >= 0f)
        {
            // Force the AnyState transition to resolve now, then offset into the clip.
            animator.Update(0f);
            SetPhase(phase);
        }
    }

    /// <summary>Jumps the current state to a normalised position in its clip.</summary>
    private void SetPhase(float phase)
    {
        var state = animator.GetCurrentAnimatorStateInfo(0);
        animator.Play(state.fullPathHash, 0, phase);
    }

    private void ScheduleNextCycle()
    {
        float min = Mathf.Min(cycleInterval.x, cycleInterval.y);
        float max = Mathf.Max(cycleInterval.x, cycleInterval.y);
        nextCycleTime = Time.time + Random.Range(min, max);
    }

    private bool HasStyleParameter()
    {
        foreach (var p in animator.parameters)
        {
            if (p.type == AnimatorControllerParameterType.Int && p.name == StyleParameter)
                return true;
        }
        return false;
    }
}
