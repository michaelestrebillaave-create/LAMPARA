using UnityEngine;
using System.Collections;

/// <summary>
/// Controls smooth cinematic camera framing, transition glides between speakers,
/// and animation-synced dynamic motion during dialogue sequences.
/// Attach to the Main Camera or PlayerCamera.
/// </summary>
public class CinematicDialogueCamera : MonoBehaviour
{
    public static CinematicDialogueCamera Instance { get; private set; }

    [Header("Transition Settings")]
    [Tooltip("Default duration for camera glide transitions in seconds")]
    public float transitionDuration = 0.8f;

    [Tooltip("Cinematic easing curve for transitions")]
    public AnimationCurve transitionCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    [Header("Conversational Framing Offsets")]
    [Tooltip("Baseline distance in front of a standard 1.65m character. Automatically scales with character height.")]
    public float framingDistance = 1.15f;

    [Tooltip("Side offset (meters) for a dynamic 3/4 angle")]
    public float framingSideOffset = 0.14f;

    [Tooltip("Height added above NPC eye level for camera position")]
    public float cameraHeightAboveEyes = 0.06f;

    [Tooltip("Target look point relative to eye level (negative = looks at chin/neck, raising the head on screen)")]
    public float lookAtHeightOffset = -0.05f;

    [Header("Dynamic Motion / Animation Tracking")]
    [Tooltip("Subtle breathing sway amplitude during speech")]
    public float breathingAmplitude = 0.02f;

    [Tooltip("Frequency of subtle breathing sway")]
    public float breathingFrequency = 1.2f;

    [Tooltip("Weight for tracking character upper body / head motion (0 = fixed, 1 = direct follow)")]
    public float boneTrackingWeight = 0.25f;

    // Internal State
    private Transform defaultParent;
    private Vector3 defaultLocalPos;
    private Quaternion defaultLocalRot;

    private bool isInCinematicMode = false;
    private Transform currentTarget;
    private Transform currentLookTarget;
    private Transform currentBoneTarget;
    private Vector3 currentFramingOffset;

    private Coroutine transitionCoroutine;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        else if (Instance != this)
        {
            Destroy(this);
            return;
        }

        defaultParent = transform.parent;
        defaultLocalPos = transform.localPosition;
        defaultLocalRot = transform.localRotation;
    }

    private float currentEyeHeight = 2.50f;

    /// <summary>
    /// Smoothly frames the target NPC from an optimal conversational angle focused on their face/head.
    /// </summary>
    public void FrameNPC(Transform npcTransform, Vector3 customOffset, Transform lookAtOverride = null, Transform boneToTrack = null)
    {
        FrameNPC(npcTransform, customOffset, lookAtOverride, boneToTrack, transitionDuration);
    }

    /// <summary>True while the camera is still gliding toward its current framing.</summary>
    public bool IsTransitioning => transitionCoroutine != null || cutInProgress;

    /// <summary>True once the camera frames a speaker (Fix_CW: the room the scene opened on may then be switched off).</summary>
    public bool IsFramingSpeaker => isInCinematicMode && currentTarget != null;
    private bool cutInProgress => cutsRunning > 0;

    // ── cuts between places ──
    [Header("Cuts between places")]
    [Tooltip("A shot farther than this (metres), or behind a wall or deck, is reached with a fade to black and a cut instead of a glide. 0 = always glide.")]
    public float cutDistance = 6f;
    [Tooltip("Only colliders at least this big (metres, on their longest side) count as a wall or deck between two shots; props and furniture don't.")]
    public float wallMinSize = 3f;

    private string pendingPlace;
    private int cutsRunning;      // fades asked for and not yet faded back in
    private bool cutBeforeBlack;  // until the camera has moved: holds LateUpdate still so it doesn't glide through walls
    private Vector3 cutPos;
    private Quaternion cutRot;
    private bool cutReturnsToPlayer;

    /// <summary>Fix_ET: raised while the screen is black during a cut, after the camera has moved (PlaceRooms
    /// switches the room left behind off here).</summary>
    public static event System.Action CutAtBlack;

    /// <summary>The next shot is in a new place in the story: fade to black and show its name.</summary>
    public void RequestPlaceCut(string place) { pendingPlace = place; }

    /// <summary>Fix_ET: a fixed establishing shot (a place with no speaker on screen): fade, cut to
    /// <paramref name="view"/>'s position and rotation, and hold still there until the next speaker is framed.</summary>
    public void CutToView(Transform view, string place)
    {
        if (view == null) return;
        isInCinematicMode = true;
        currentTarget = null;
        currentLookTarget = null;
        currentBoneTarget = null;
        if (transitionCoroutine != null) StopCoroutine(transitionCoroutine);
        transitionCoroutine = null;
        CutTo(view.position, view.rotation, place, false);
    }
    // Fix_FC: a held establishing shot behind the sub-quest title card and the completion panel
    private Coroutine holdDrift;

    /// <summary>Fix_FC: puts the camera on a fixed shot (no fade; the caller does this under a card or a fade) and lets it
    /// drift <paramref name="drift"/> metres forward over <paramref name="seconds"/>. The drift stops by itself as soon
    /// as anything else moves the camera (a speaker framed, a cut, the return to the player).</summary>
    public void HoldView(Vector3 pos, Quaternion rot, float drift, float seconds)
    {
        isInCinematicMode = true;
        currentTarget = null;
        currentLookTarget = null;
        currentBoneTarget = null;
        if (transitionCoroutine != null) StopCoroutine(transitionCoroutine);
        transitionCoroutine = null;
        if (holdDrift != null) StopCoroutine(holdDrift);
        transform.SetPositionAndRotation(pos, rot);
        holdDrift = isActiveAndEnabled ? StartCoroutine(Drift(pos, rot, drift, seconds)) : null;
    }

    private IEnumerator Drift(Vector3 from, Quaternion rot, float drift, float seconds)
    {
        Vector3 to = from + rot * Vector3.forward * drift;
        float t = 0f;
        while (t < seconds)
        {
            // something else has the camera: stop quietly
            if (currentTarget != null || transitionCoroutine != null || cutInProgress || !isInCinematicMode
                || (transform.position - Vector3.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t / seconds))).sqrMagnitude > 0.0004f) break;
            t += Time.unscaledDeltaTime;
            transform.position = Vector3.Lerp(from, to, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / seconds)));
            yield return null;
        }
        holdDrift = null;
    }

    public bool HasPendingPlace => !string.IsNullOrEmpty(pendingPlace);
    public string TakePendingPlace() { var p = pendingPlace; pendingPlace = null; return p; }

    /// <summary>True when the next shot is far away or a wall or deck stands between here and there.</summary>
    private bool NeedsCut(Vector3 target)
    {
        if (cutDistance <= 0f) return false;
        Vector3 from = transform.position;
        Vector3 d = target - from;
        float len = d.magnitude;
        if (len > cutDistance) return true;
        if (len < 0.5f) return false;
        int mask = ~LayerMask.GetMask("Ignore Raycast", "UI");
        foreach (var hit in Physics.RaycastAll(from, d / len, len, mask, QueryTriggerInteraction.Ignore))
        {
            if (hit.collider.GetComponentInParent<Animator>() != null) continue;   // a character, not a wall
            Vector3 size = hit.collider.bounds.size;
            if (Mathf.Max(size.x, Mathf.Max(size.y, size.z)) >= wallMinSize) return true;
        }
        return false;
    }

    /// <summary>
    /// Fade to black, put the camera on the new shot while the screen is black, fade back in. A newer request
    /// before the screen is black just changes where the camera will land.
    /// </summary>
    private void CutTo(Vector3 pos, Quaternion rot, string place, bool returnToPlayer)
    {
        cutPos = pos;
        cutRot = rot;
        cutReturnsToPlayer = returnToPlayer;
        if (cutInProgress && cutBeforeBlack) return;   // the fade under way will land on the new shot
        cutsRunning++;
        cutBeforeBlack = true;
        Lampara.UI.ScreenFade.Play(place,
            () =>
            {
                if (cutReturnsToPlayer && defaultParent != null)
                {
                    transform.localPosition = defaultLocalPos;
                    transform.localRotation = defaultLocalRot;
                }
                else
                {
                    transform.SetPositionAndRotation(cutPos, cutRot);
                }
                cutBeforeBlack = false;
                CutAtBlack?.Invoke();
            },
            () => { cutsRunning = Mathf.Max(0, cutsRunning - 1); });
    }

    /// <summary>Frames the NPC over <paramref name="duration"/> seconds.</summary>
    public void FrameNPC(Transform npcTransform, Vector3 customOffset, Transform lookAtOverride, Transform boneToTrack, float duration)
    {
        if (npcTransform == null) return;

        isInCinematicMode = true;
        currentTarget = npcTransform;
        currentLookTarget = lookAtOverride != null ? lookAtOverride : npcTransform;
        
        // Resolve Head / Neck Bone
        if (boneToTrack != null)
        {
            currentBoneTarget = boneToTrack;
        }
        else
        {
            currentBoneTarget = FindHeadBone(npcTransform);
        }

        if (currentBoneTarget != null)
        {
            currentEyeHeight = currentBoneTarget.position.y - npcTransform.position.y;
        }
        else
        {
            var renderer = npcTransform.GetComponentInChildren<Renderer>(true);
            if (renderer != null)
            {
                currentEyeHeight = (renderer.bounds.max.y - 0.15f) - npcTransform.position.y;
            }
            else
            {
                currentEyeHeight = 1.95f;
            }
        }

        // Universal Facing Failsafe: Always calculate framing relative to NPC's true facing direction
        Vector3 horizontalFwd = GetHorizontalFacing(npcTransform);
        Vector3 horizontalRight = Vector3.Cross(Vector3.up, horizontalFwd).normalized;

        // Scale factor relative to standard character height (1.65m baseline)
        float scaleFactor = Mathf.Clamp(currentEyeHeight / 1.65f, 0.4f, 2.5f);

        float dist = framingDistance * scaleFactor;
        float side = framingSideOffset * scaleFactor;
        float heightOffset = cameraHeightAboveEyes * scaleFactor;
        float lookOffset = lookAtHeightOffset * scaleFactor;

        // If customOffset is supplied, treat (x: sideOffset, y: heightAboveEyes, z: distance) relative to NPC's facing direction
        if (customOffset != Vector3.zero)
        {
            if (Mathf.Abs(customOffset.z) > 0.01f) dist = customOffset.z * scaleFactor;
            if (Mathf.Abs(customOffset.x) > 0.01f) side = customOffset.x * scaleFactor;
            if (Mathf.Abs(customOffset.y) > 0.01f)
            {
                // Safeguard: If customOffset.y >= 1.0f, the author specified absolute height from ground
                // rather than delta above eye level. Treat it as absolute height to avoid double-counting eye height.
                if (customOffset.y >= 1.0f)
                    heightOffset = customOffset.y - currentEyeHeight;
                else
                    heightOffset = customOffset.y * scaleFactor;
            }
        }

        currentFramingOffset = horizontalFwd * dist + horizontalRight * side + Vector3.up * (currentEyeHeight + heightOffset);

        Vector3 targetWorldPos = npcTransform.position + currentFramingOffset;
        Vector3 targetLookPos = currentBoneTarget != null ? (currentBoneTarget.position + Vector3.up * lookOffset) : (currentLookTarget.position + Vector3.up * (currentEyeHeight + lookOffset));

        // Obstruction / Wall Clipping Failsafe
        Vector3 eyeWorldPos = currentBoneTarget != null ? currentBoneTarget.position : (npcTransform.position + Vector3.up * currentEyeHeight);
        Vector3 toCam = targetWorldPos - eyeWorldPos;
        float desiredDist = toCam.magnitude;
        if (desiredDist > 0.1f)
        {
            int layerMask = ~LayerMask.GetMask("Ignore Raycast", "UI");
            if (Physics.SphereCast(eyeWorldPos, 0.15f, toCam.normalized, out RaycastHit hit, desiredDist, layerMask, QueryTriggerInteraction.Ignore))
            {
                if (hit.transform != npcTransform && !hit.transform.IsChildOf(npcTransform))
                {
                    targetWorldPos = eyeWorldPos + toCam.normalized * Mathf.Max(0.6f, hit.distance - 0.2f);
                }
            }
        }

        Quaternion targetWorldRot = Quaternion.LookRotation((targetLookPos - targetWorldPos).normalized, Vector3.up);

        if (transitionCoroutine != null) StopCoroutine(transitionCoroutine);
        transitionCoroutine = null;

        // A new place in the story, or a shot across a wall, a deck or the room: fade and cut, don't glide.
        if (HasPendingPlace || cutInProgress || NeedsCut(targetWorldPos))
        {
            CutTo(targetWorldPos, targetWorldRot, TakePendingPlace(), false);
            return;
        }

        // Already framed (same speaker again): no glide, so dialogue waiting on the camera starts at once.
        // The tolerance covers the breathing sway and bone tracking LateUpdate adds while holding a shot;
        // LateUpdate keeps easing toward the exact framing from here.
        if (Vector3.Distance(transform.position, targetWorldPos) < 0.08f && Quaternion.Angle(transform.rotation, targetWorldRot) < 3f)
            return;

        transitionCoroutine = StartCoroutine(SmoothTransition(targetWorldPos, targetWorldRot, duration > 0f ? duration : transitionDuration));
    }

    private Transform FindHeadBone(Transform root)
    {
        if (root == null) return null;
        var bone = FindHeadBoneUnder(root);
        if (bone != null) return bone;

        // The scene's reference can be a model's mesh object instead of its root (the Tutorial's Friar: the
        // "FriarModel" mesh under the "FriarModel" character). Its bones are siblings, not children, so nothing was
        // found and the framing fell back to the mesh top, which put the camera above the face (Fix_BQ). Use the
        // parent only when it is a humanoid character itself, never a group of NPCs.
        var parent = root.parent;
        var animator = parent != null ? parent.GetComponent<Animator>() : null;
        if (animator != null && animator.avatar != null && animator.avatar.isHuman)
        {
            var head = animator.GetBoneTransform(HumanBodyBones.Head);
            return head != null ? head : FindHeadBoneUnder(parent);
        }
        return null;
    }

    private Transform FindHeadBoneUnder(Transform root)
    {

        var allChildren = root.GetComponentsInChildren<Transform>(true);
        foreach (var t in allChildren)
        {
            string ln = t.name.ToLower();
            if (ln.EndsWith(":head") || ln == "head" || ln.Contains("head"))
                return t;
        }
        foreach (var t in allChildren)
        {
            string ln = t.name.ToLower();
            if (ln.EndsWith(":neck") || ln == "neck" || ln.Contains("neck"))
                return t;
        }
        foreach (var t in allChildren)
        {
            string ln = t.name.ToLower();
            if (ln.EndsWith(":spine2") || ln.EndsWith(":spine1") || ln == "spine")
                return t;
        }
        return null;
    }

    private Vector3 GetHorizontalFacing(Transform t)
    {
        // 0. A Humanoid NPC: its body faces the root's +Z (every NPC model is exported that way). The head bone is
        //    no guide: its axes differ between rigs (Mixamo, AccuRIG) and the head turns - towards the last
        //    speaker (NPCPerformer look-at) or with the idle - which put the camera at the NPC's side.
        var rig = t.GetComponent<Animator>();
        if (rig != null && rig.isHuman)
        {
            Vector3 body = t.forward;
            body.y = 0f;
            if (body.sqrMagnitude > 0.1f) return body.normalized;
        }

        // 1. Try Bone / Head orientation first
        if (currentBoneTarget != null)
        {
            Vector3 headFwd = currentBoneTarget.forward;
            headFwd.y = 0f;
            if (headFwd.sqrMagnitude > 0.05f) return headFwd.normalized;

            Vector3 headUp = currentBoneTarget.up;
            headUp.y = 0f;
            if (headUp.sqrMagnitude > 0.05f) return headUp.normalized;
        }

        // 2. Check root forward
        Vector3 fwd = t.forward;
        fwd.y = 0f;
        if (fwd.sqrMagnitude < 0.1f)
        {
            // If forward is pointing vertical (e.g. Blender FBX with 270 X rot), the front facing direction is -t.up
            fwd = -t.up;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.1f)
            {
                fwd = t.up;
                fwd.y = 0f;
            }
        }
        if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
        return fwd.normalized;
    }

    /// <summary>
    /// Smoothly glides between two different speakers.
    /// </summary>
    public void GlideToSpeaker(Transform newSpeaker, Vector3 framingOffset, Transform boneToTrack = null, float duration = -1f)
    {
        // The duration used to be computed and then ignored, so every glide ran at transitionDuration.
        float dur = duration > 0 ? duration : transitionDuration;
        FrameNPC(newSpeaker, framingOffset, newSpeaker, boneToTrack, dur);
    }

    /// <summary>
    /// Returns the camera to its original player-following position when dialogue concludes.
    /// </summary>
    public void ReturnToPlayer(float duration = -1f)
    {
        float dur = duration > 0 ? duration : transitionDuration;
        isInCinematicMode = false;
        currentTarget = null;
        currentLookTarget = null;
        currentBoneTarget = null;

        Vector3 targetWorldPos = defaultParent != null ? defaultParent.TransformPoint(defaultLocalPos) : defaultLocalPos;
        Quaternion targetWorldRot = defaultParent != null ? (defaultParent.rotation * defaultLocalRot) : defaultLocalRot;

        if (transitionCoroutine != null) StopCoroutine(transitionCoroutine);
        transitionCoroutine = null;
        if (cutInProgress || NeedsCut(targetWorldPos))
        {
            CutTo(targetWorldPos, targetWorldRot, null, true);
            return;
        }
        transitionCoroutine = StartCoroutine(SmoothReturn(targetWorldPos, targetWorldRot, dur));
    }

    private IEnumerator SmoothTransition(Vector3 targetPos, Quaternion targetRot, float duration)
    {
        Vector3 startPos = transform.position;
        Quaternion startRot = transform.rotation;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float curveT = transitionCurve.Evaluate(t);

            transform.position = Vector3.Lerp(startPos, targetPos, curveT);
            transform.rotation = Quaternion.Slerp(startRot, targetRot, curveT);
            yield return null;
        }

        transform.position = targetPos;
        transform.rotation = targetRot;
        transitionCoroutine = null;
    }

    private IEnumerator SmoothReturn(Vector3 targetWorldPos, Quaternion targetWorldRot, float duration)
    {
        Vector3 startPos = transform.position;
        Quaternion startRot = transform.rotation;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float curveT = transitionCurve.Evaluate(t);

            if (defaultParent != null)
            {
                targetWorldPos = defaultParent.TransformPoint(defaultLocalPos);
                targetWorldRot = defaultParent.rotation * defaultLocalRot;
            }

            transform.position = Vector3.Lerp(startPos, targetWorldPos, curveT);
            transform.rotation = Quaternion.Slerp(startRot, targetWorldRot, curveT);
            yield return null;
        }

        transform.localPosition = defaultLocalPos;
        transform.localRotation = defaultLocalRot;
        transitionCoroutine = null;
    }

    private void LateUpdate()
    {
        // Apply subtle dynamic tracking & breathing while in cinematic mode
        if (isInCinematicMode && transitionCoroutine == null && !cutBeforeBlack && currentTarget != null)
        {
            // 1. Base framing position
            Vector3 basePos = currentTarget.position + currentFramingOffset;

            // 2. Subtle breathing motion (sinusoidal sway)
            float breathX = Mathf.Sin(Time.time * breathingFrequency) * breathingAmplitude;
            float breathY = Mathf.Cos(Time.time * breathingFrequency * 0.8f) * (breathingAmplitude * 0.5f);
            Vector3 sway = transform.right * breathX + transform.up * breathY;

            // 3. Dynamic bone tracking (synced with talking gesture movement)
            Vector3 boneOffset = Vector3.zero;
            if (currentBoneTarget != null)
            {
                Vector3 boneDelta = currentBoneTarget.position - (currentTarget.position + Vector3.up * currentEyeHeight);
                boneOffset = boneDelta * boneTrackingWeight;
            }

            transform.position = Vector3.Lerp(transform.position, basePos + sway + boneOffset, Time.deltaTime * 5f);

            // Look at head/face with subtle tracking
            Vector3 lookTargetPos = currentBoneTarget != null ? (currentBoneTarget.position + Vector3.up * lookAtHeightOffset) : ((currentLookTarget != null ? currentLookTarget.position : currentTarget.position) + Vector3.up * (currentEyeHeight + lookAtHeightOffset));

            Quaternion targetRot = Quaternion.LookRotation((lookTargetPos - transform.position).normalized, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, Time.deltaTime * 6f);
        }
    }
}
