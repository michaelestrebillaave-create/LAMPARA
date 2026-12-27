using UnityEngine;

/// <summary>
/// Continuously rotates a UI element around its Z-axis to create a loading spinner effect.
/// Attach this to any UI Image (e.g., a circular arrow icon) to indicate loading states.
/// Used in: Auth Page (login/register loading), Dialogue fetching, Leaderboard loading.
/// </summary>
public class LoadingSpinner : MonoBehaviour
{
    /// <summary>
    /// Speed of rotation in degrees per second.
    /// Negative values spin clockwise (default), positive values spin counter-clockwise.
    /// </summary>
    [Header("Rotation Settings")]
    [Tooltip("How fast the circle spins. Negative numbers spin clockwise.")]
    public float rotationSpeed = -200f;

    /// <summary>
    /// Called every frame by Unity. Applies continuous Z-axis rotation to the transform
    /// based on rotationSpeed and delta time for frame-rate-independent spinning.
    /// </summary>
    void Update()
    {
        // This line forces the UI object to rotate continuously around its Z-axis
        transform.Rotate(0f, 0f, rotationSpeed * Time.deltaTime);
    }
}