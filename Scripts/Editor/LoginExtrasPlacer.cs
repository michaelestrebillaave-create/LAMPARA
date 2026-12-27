using Lampara.Auth;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Fix_CT: puts the login card's runtime extras into the open Auth Page scene, so they can be seen and edited in the
/// Inspector: the "Remember me" and "Show password" tick rows and the "Forgot password?" link, as children of the
/// password field (they ride along with it). Fix_CV: also the sign-up form's two feedback lines under Username
/// ("UsernameStatus") and Confirm Password ("PasswordMatch"), as children of the registration Board; they are saved
/// switched off with a sample text (the game shows them when there is something to say). The game uses whatever is
/// placed there (position, size, text, look) and only wires up their behaviour; anything not placed is still built at
/// runtime as before. Items already in the scene are left alone, so running it again changes nothing.
/// </summary>
public static class LoginExtrasPlacer
{
    [MenuItem("LAMPARA/Auth/Place Login Extras in Scene")]
    public static void Place()
    {
        var auth = Object.FindAnyObjectByType<AuthManager>(FindObjectsInactive.Include);
        if (auth == null || auth.passwordFlieldLI == null)
        {
            EditorUtility.DisplayDialog("Place Login Extras", "Open the Auth Page scene first (no AuthManager with a password field found).", "OK");
            return;
        }
        string done = PlaceUnder((RectTransform)auth.passwordFlieldLI.transform);
        var board = FindBoard();
        if (board != null) done += PlaceRegistrationLines(board);
        Debug.Log("[LoginExtrasPlacer] " + done);
    }

    /// <summary>Returns what it did. Same names and sizes as the runtime builders (RememberMe / ForgotPassword).</summary>
    public static string PlaceUnder(RectTransform field)
    {
        string done = "";
        done += Row(field, "RememberMe", "Remember me", 240f, false);
        done += Row(field, "ShowPassword", "Show password", 270f, true);
        if (field.Find("ForgotPassword") == null)
        {
            var link = ForgotPassword.BuildLinkObject(field);
            Undo.RegisterCreatedObjectUndo(link.gameObject, "Place Login Extras");
            done += "ForgotPassword placed; ";
        }
        else done += "ForgotPassword already there; ";
        EditorSceneManager.MarkSceneDirty(field.gameObject.scene);
        return done;
    }

    /// <summary>Fix_CV: the sign-up feedback lines (RegistrationFormExtras), same names and places as the runtime ones.</summary>
    public static string PlaceRegistrationLines(RectTransform board)
    {
        return Line(board, "Username", "UsernameStatus", "Username is free")
             + Line(board, "Password Verify", "PasswordMatch", "Passwords match");
    }

    private static RectTransform FindBoard()
    {
        foreach (var rt in Object.FindObjectsByType<RectTransform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (rt.name == "Board" && rt.parent != null && rt.parent.name == "RegistrationPanel") return rt;
        return null;
    }

    private static string Line(RectTransform board, string fieldName, string name, string sample)
    {
        if (board.Find(name) != null) return name + " already there; ";
        var field = board.Find(fieldName) as RectTransform;
        if (field == null) return name + " NOT built (no " + fieldName + "); ";
        var root = RegistrationFormExtras.BuildStatusLineObject(board, field, name);
        if (root == null) return name + " NOT built (no AchievementArt); ";
        var label = root.Find("Label").GetComponent<TextMeshProUGUI>();
        label.text = sample;   // only a preview: the game writes the real text
        Undo.RegisterCreatedObjectUndo(root.gameObject, "Place Login Extras");
        EditorSceneManager.MarkSceneDirty(board.gameObject.scene);
        return name + " placed (off); ";
    }

    private static string Row(RectTransform field, string name, string text, float width, bool right)
    {
        if (field.Find(name) != null) return name + " already there; ";
        var toggle = RememberMe.BuildTickRowUnder(field, name, text, width, right);
        if (toggle == null) return name + " NOT built (no AchievementArt); ";
        toggle.SetIsOnWithoutNotify(false);   // the game sets the real state when the page opens
        Undo.RegisterCreatedObjectUndo(toggle.gameObject, "Place Login Extras");
        return name + " placed; ";
    }
}
