using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Makes an Image ignore taps on its transparent pixels.
///
/// The ornate button and logo sprites carry a lot of transparent padding around the
/// visible art, and uGUI hit-tests the whole rectangle by default. Where two of those
/// rectangles overlap (Log-in / Create Account, the logo over the Username field) the
/// invisible padding of the upper one swallows the tap, which reads as a frozen control.
///
/// Requires Read/Write enabled on the sprite's texture import settings. If it is not,
/// or the sprite is packed into an atlas, this logs a warning and leaves the default
/// rectangle hit-test in place rather than throwing at runtime.
///
/// Used in: Auth Page.
/// </summary>
[RequireComponent(typeof(Image))]
public class UIAlphaHitTest : MonoBehaviour
{
    [Tooltip("Pixels with alpha below this value let the tap fall through to whatever is underneath.")]
    [Range(0.01f, 1f)]
    public float alphaThreshold = 0.1f;

    void Awake()
    {
        var image = GetComponent<Image>();
        if (image.sprite == null) return;

        if (!image.sprite.texture.isReadable)
        {
            Debug.LogWarning($"[UIAlphaHitTest] '{name}': texture '{image.sprite.texture.name}' is not Read/Write enabled; using rectangle hit-test.", this);
            return;
        }
        if (image.sprite.packed)
        {
            Debug.LogWarning($"[UIAlphaHitTest] '{name}': sprite is atlas-packed, alpha hit-testing is unsupported; using rectangle hit-test.", this);
            return;
        }

        image.alphaHitTestMinimumThreshold = alphaThreshold;
    }
}
