using UnityEngine;

/// <summary>
/// Handles player movement using a virtual joystick (FixedJoystick from the Joystick Pack asset).
/// Translates joystick input into world-space horizontal movement (XZ plane only — no vertical).
/// Attach to the JoystickPlayer GameObject that has a CharacterController or Rigidbody.
/// Used in: Tutorial scene and Main Quest scenes during discovery/exploration segments.
/// </summary>
public class PlayerMovement : MonoBehaviour
{
    /// <summary>
    /// Reference to the FixedJoystick UI component.
    /// Provides Horizontal and Vertical axis values (-1 to 1) from the on-screen joystick.
    /// </summary>
    public FixedJoystick joystick;

    /// <summary>
    /// Movement speed in units per second. Controls how fast the player moves in the 3D world.
    /// Default is 5f — increase for faster exploration, decrease for slower/precise movement.
    /// </summary>
    public float moveSpeed = 5f;

    /// <summary>
    /// Fix_CY: the player is first-person (Simoun has no model), so the placeholder capsule this object draws is hidden
    /// when the game runs: the dialogue camera glides away from the player to frame each speaker and the capsule stood in
    /// the shot. Only the drawing is switched off; the collider and movement are unchanged, and the Scene view still shows
    /// the capsule for placing the player.
    /// </summary>
    void Awake()
    {
        var body = GetComponent<MeshRenderer>();
        if (body != null) body.enabled = false;
    }

    /// <summary>
    /// Called every frame by Unity. Reads joystick input, calculates a normalized direction
    /// vector on the XZ plane, and translates the player in world space.
    /// Movement is frame-rate independent via Time.deltaTime.
    /// A dead zone of 0.1 magnitude prevents drift from joystick noise.
    /// </summary>
    void Update()
    {
        // Prevent NullReferenceException if joystick is removed or turned off
        if (joystick == null) return;

        // Get the input from the UI Joystick
        float horizontal = joystick.Horizontal;
        float vertical = joystick.Vertical;

        // Calculate the direction (ignoring the Y axis so we don't fly into the ceiling)
        // ClampMagnitude preserves proportional speed: gentle tilt = slow walk, full tilt = full speed
        Vector3 direction = Vector3.ClampMagnitude(new Vector3(horizontal, 0f, vertical), 1f);

        // Move the player capsule
        if (direction.magnitude >= 0.1f)
        {
            transform.Translate(direction * moveSpeed * Time.deltaTime, Space.World);
        }
    }
}
