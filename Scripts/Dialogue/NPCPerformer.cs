using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Idle and talking for one quest NPC, driven by the dialogue.
///
/// The NPC stands in its idle until its line comes up, talks while the line is being revealed or its voice
/// plays, then settles back into the idle while the player chooses an answer. Every change is a short
/// crossfade, never a cut. Each line picks a different talking clip, so a long scene does not repeat one
/// gesture, and every NPC starts its idle at its own point and speed so a room does not sway in step.
///
/// Heads: whoever is listening turns their head softly towards the speaker (Humanoid look-at, needs the
/// IK pass on the controller's base layer), and the speaker looks at the one it talks to, the camera. On
/// Simoun's lines the speaker is the camera, since the player is Simoun.
///
/// Uses NPC_IdleTalk.controller (Assets/NPC Models/Animations), whose states are named after the clips:
/// Idle_Male, Idle_Female, Idle_Happy, Idle_Sad, Talk_1..Talk_5. MainQuestDialogueManager calls
/// SetSpeaker / SetSimounSpeaking / ClearSpeaker.
/// </summary>
[RequireComponent(typeof(Animator))]
[DisallowMultipleComponent]
public class NPCPerformer : MonoBehaviour
{
    [Tooltip("Idle state to stand in: Idle_Male, Idle_Female, Idle_Happy or Idle_Sad.")]
    public string idleState = "Idle_Male";

    [Tooltip("Talking states; a different one is picked for each line.")]
    public string[] talkStates = { "Talk_1", "Talk_2", "Talk_3", "Talk_4", "Talk_5" };

    [Tooltip("Seconds to blend between idle and talking.")]
    public float crossFade = 0.25f;

    [Tooltip("Keeps talking this long after the line and voice are done, so the last word is not cut off.")]
    public float talkTail = 0.35f;

    [Tooltip("Playback speed is picked once in this range, so identical clips never line up.")]
    public Vector2 speedRange = new Vector2(0.93f, 1.07f);

    [Header("Look at the speaker")]
    public bool lookAtSpeaker = true;
    [Range(0f, 1f)] public float lookWeight = 0.75f;
    [Tooltip("How far the speaker turns its head to the person it talks to (Simoun, i.e. the camera).")]
    [Range(0f, 1f)] public float speakerLookWeight = 0.6f;
    [Tooltip("Only NPCs within this many of their own heights of the speaker turn to look.")]
    public float lookRangeInHeights = 4f;
    [Tooltip("Targets further round than this (degrees from where the NPC faces) are ignored rather than twisting the neck.")]
    public float maxLookAngle = 100f;

    // ── static: who is talking ─────────────────────────────────────────────
    private static readonly List<NPCPerformer> all = new List<NPCPerformer>();
    private static NPCPerformer speaker;
    private static Func<bool> speakerBusy;
    private static Transform simounPoint;   // set while Simoun speaks: the camera
    private static Transform addressee;     // who the speaker talks to: the camera (the player is Simoun)

    public static IReadOnlyList<NPCPerformer> All => all;

    private static NPCPerformer greetee;   // Tutorial (Fix_BZ): the NPC the camera is arriving at
    private static Transform greetTarget;  // the player's eyes: the dialogue camera

    /// <summary>
    /// The player arrives at this NPC (the Tutorial's camera gliding to the next speaker): it turns its head to the
    /// player before it says its first line. Ends when an NPC speaks, or on <see cref="ClearSpeaker"/>. The main
    /// quests never call this.
    /// </summary>
    public static void Greet(NPCPerformer who, Transform player)
    {
        greetee = who;
        greetTarget = player;
    }

    /// <summary>This NPC says the current line. It talks while <paramref name="isBusy"/> is true, looking at
    /// <paramref name="talkingTo"/> (the dialogue camera: Simoun).</summary>
    public static void SetSpeaker(NPCPerformer who, Func<bool> isBusy, Transform talkingTo = null)
    {
        speaker = who;
        speakerBusy = isBusy;
        simounPoint = null;
        addressee = talkingTo;
        greetee = null;
        greetTarget = null;
        if (who != null) who.StartTalking();
    }

    /// <summary>Simoun speaks: everyone idles, and the NPCs near the camera look at it (Simoun is the player).</summary>
    public static void SetSimounSpeaking(Transform cameraPoint)
    {
        speaker = null;
        speakerBusy = null;
        simounPoint = cameraPoint;
        addressee = null;
        greetee = null;
        greetTarget = null;
    }

    /// <summary>Narration or the end of the dialogue: everyone idles and looks where their animation looks.</summary>
    public static void ClearSpeaker()
    {
        speaker = null;
        speakerBusy = null;
        simounPoint = null;
        addressee = null;
        greetee = null;
        greetTarget = null;
    }

    // ── per NPC ────────────────────────────────────────────────────────────
    private Animator animator;
    private Transform head;
    private bool talking;
    private float quietFor;
    private int lastTalk = -1;
    private string currentTalk;
    private float talkLoopsSeen;
    private float lookBlend;
    private Vector3 lookPoint;
    private bool ready;

    public Transform Head => head;
    public bool IsTalking => talking;

    private void Awake()
    {
        animator = GetComponent<Animator>();
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
        if (animator.isHuman) head = animator.GetBoneTransform(HumanBodyBones.Head);
    }

    private void OnEnable()
    {
        if (!all.Contains(this)) all.Add(this);
        ApplyShadowRule();
        Lampara.Settings.GameSettings.Changed += ApplyShadowRule;
        Lampara.Settings.GraphicsQuality.EffectiveChanged += ApplyShadowRule;   // Fix_CX: the heat guard can lower it to Low
    }

    private void OnDisable()
    {
        all.Remove(this);
        if (speaker == this || greetee == this) ClearSpeaker();
        Lampara.Settings.GameSettings.Changed -= ApplyShadowRule;
        Lampara.Settings.GraphicsQuality.EffectiveChanged -= ApplyShadowRule;
    }

    // ── Fix_CW (phone heat): no character shadows on the Low graphics level ──
    private SkinnedMeshRenderer[] bodies;
    private UnityEngine.Rendering.ShadowCastingMode[] bodyShadows;

    /// <summary>
    /// On Low (the phones that heat up most) the character models cast no shadow, even when the player turns the
    /// Shadows option on: each character is drawn a second time for its shadow, and most are ~50k triangles.
    /// Medium and High keep each model's own setting.
    /// </summary>
    private void ApplyShadowRule()
    {
        if (bodies == null)
        {
            bodies = GetComponentsInChildren<SkinnedMeshRenderer>(true);
            bodyShadows = new UnityEngine.Rendering.ShadowCastingMode[bodies.Length];
            for (int i = 0; i < bodies.Length; i++) bodyShadows[i] = bodies[i].shadowCastingMode;
        }
        bool low = Lampara.Settings.GraphicsQuality.EffectiveLevel == 0;
        for (int i = 0; i < bodies.Length; i++)
            if (bodies[i] != null) bodies[i].shadowCastingMode = low ? UnityEngine.Rendering.ShadowCastingMode.Off : bodyShadows[i];
    }

    private void Start()
    {
        if (animator.runtimeAnimatorController == null) return;
        animator.speed = UnityEngine.Random.Range(speedRange.x, speedRange.y);
        if (HasState(idleState))
        {
            animator.Play(idleState, 0, UnityEngine.Random.value);   // each NPC at its own point in the idle
            ready = true;
        }
        else
        {
            Debug.LogWarning($"[NPCPerformer] {name}: no state '{idleState}' on {animator.runtimeAnimatorController.name}.");
        }
    }

    private void StartTalking()
    {
        if (!ready) return;
        quietFor = 0f;
        // a different clip from the last line
        int pick = UnityEngine.Random.Range(0, talkStates.Length);
        if (talkStates.Length > 1 && pick == lastTalk) pick = (pick + 1 + UnityEngine.Random.Range(0, talkStates.Length - 1)) % talkStates.Length;
        lastTalk = pick;
        currentTalk = talkStates[pick];
        if (!HasState(currentTalk)) return;
        animator.CrossFadeInFixedTime(currentTalk, crossFade, 0, UnityEngine.Random.Range(0f, 0.4f));
        talking = true;
        talkLoopsSeen = 0f;
    }

    private void StopTalking()
    {
        talking = false;
        if (ready) animator.CrossFadeInFixedTime(idleState, crossFade * 1.6f, 0, UnityEngine.Random.value);
    }

    private void Update()
    {
        if (!ready) return;

        if (talking)
        {
            bool busy = speaker == this && speakerBusy != null && speakerBusy();
            quietFor = busy ? 0f : quietFor + Time.deltaTime;
            if (speaker != this || quietFor >= talkTail)
            {
                StopTalking();
            }
            else
            {
                // a long line: when the clip comes round, move on to another gesture
                var info = animator.GetCurrentAnimatorStateInfo(0);
                if (!animator.IsInTransition(0) && info.IsName(currentTalk) && info.normalizedTime - talkLoopsSeen >= 1f)
                {
                    talkLoopsSeen = Mathf.Floor(info.normalizedTime);
                    StartTalking();
                }
            }
        }

        UpdateLook();
    }

    private void UpdateLook()
    {
        float target = 0f;
        if (lookAtSpeaker)
        {
            Vector3? point = null;
            Vector3 from = head ? head.position : transform.position;
            float range = lookRangeInHeights * Mathf.Max(0.5f, transform.lossyScale.y * 1.1f);

            float weight = lookWeight;
            if (speaker == this)
            {
                // the speaker addresses Simoun: head towards the camera
                if (addressee != null) { point = addressee.position; weight = speakerLookWeight; }
            }
            else if (speaker != null && speaker.head != null)
            {
                if ((speaker.head.position - from).sqrMagnitude <= range * range) point = speaker.head.position;
            }
            else if (simounPoint != null)
            {
                if ((simounPoint.position - from).sqrMagnitude <= range * range) point = simounPoint.position;
            }
            else if (greetee == this && greetTarget != null)
            {
                // the player has arrived: look at them (the Tutorial's greeting)
                point = greetTarget.position;
                weight = speakerLookWeight;
            }

            if (point.HasValue)
            {
                Vector3 flat = point.Value - transform.position; flat.y = 0f;
                if (flat.sqrMagnitude > 0.0001f && Vector3.Angle(transform.forward, flat) <= maxLookAngle)
                {
                    target = weight;
                    lookPoint = lookBlend > 0.01f ? Vector3.Lerp(lookPoint, point.Value, 1f - Mathf.Exp(-6f * Time.deltaTime)) : point.Value;
                }
            }
        }
        lookBlend = Mathf.MoveTowards(lookBlend, target, Time.deltaTime * 1.5f);
    }

    private void OnAnimatorIK(int layerIndex)
    {
        if (!animator.isHuman) return;
        if (lookBlend <= 0.001f) { animator.SetLookAtWeight(0f); return; }
        float w = Mathf.SmoothStep(0f, 1f, lookBlend);
        animator.SetLookAtWeight(w, 0.12f, 0.9f, 0.4f, 0.6f);
        animator.SetLookAtPosition(lookPoint);
    }

    private bool HasState(string state)
    {
        return !string.IsNullOrEmpty(state) && animator.HasState(0, Animator.StringToHash(state));
    }
}
