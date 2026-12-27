using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Toggles password visibility in a TMP_InputField between masked (asterisks) and plain text.
/// Attach to the eye/toggle button next to a password field on the Auth Page.
/// Swaps between show/hide icons and forces the input field to refresh its visual state.
/// Used in: Auth Page (Login and Register forms).
/// </summary>
public class PasswordToggle : MonoBehaviour
{
    /// <summary>The password input field whose content type will be toggled.</summary>
    [Header("The Target Field")]
    public TMP_InputField passwordField;

    /// <summary>Reference to the Image component on this toggle button (displays the icon).</summary>
    [Header("UI Graphics")]
    public Image buttonImage;

    /// <summary>Sprite shown when the password IS visible (e.g., "Eye Open" icon).</summary>
    public Sprite showPasswordIcon;

    /// <summary>Sprite shown when the password IS hidden (e.g., "Eye Closed" or "Eye with Slash" icon).</summary>
    public Sprite hidePasswordIcon;

    /// <summary>Tracks the current visibility state. True = password text is visible, false = masked.</summary>
    private bool isPasswordVisible = false;

    /// <summary>
    /// Called by the toggle button's OnClick event. Flips the password visibility state,
    /// switches the input field between Standard (plain text) and Password (asterisks) content types,
    /// swaps the button icon accordingly, and forces TMP to refresh the visual display.
    /// The ForceLabelUpdate() call is critical — without it, TMP won't redraw the field contents.
    /// </summary>
    public void ToggleVisibility()
    {
        // 1. Flip the state
        isPasswordVisible = !isPasswordVisible;

        // 2. Change the Input Field setting and swap the icon
        if (isPasswordVisible)
        {
            passwordField.contentType = TMP_InputField.ContentType.Standard;
            if (buttonImage != null && showPasswordIcon != null)
                buttonImage.sprite = showPasswordIcon;
        }
        else
        {
            passwordField.contentType = TMP_InputField.ContentType.Password;
            if (buttonImage != null && hidePasswordIcon != null)
                buttonImage.sprite = hidePasswordIcon;
        }

        // 3. THIS IS THE MAGIC LINE! 
        // TextMeshPro won't visually update the asterisks to text unless you force it to refresh.
        passwordField.ForceLabelUpdate();
    }
}