using UnityEngine;

/// <summary>
/// Relay for Settings buttons that live in a scene (the main menu's, the pause menu's).
///
/// The settings screen is on the persistent bootstrap object, and Unity will not let a button
/// in a scene reference an object in another scene, so the button calls this instead and this
/// finds the live instance at runtime.
///
/// Put it on the button, hook the button's OnClick to OnSettingsPressed.
/// </summary>
public class SettingsMenuOpener : MonoBehaviour
{
    /// <summary>Hook to the Settings button's OnClick.</summary>
    public void OnSettingsPressed()
    {
        if (SettingsMenu.Instance == null)
        {
            Debug.LogError("[SettingsMenuOpener] No SettingsMenu instance. It belongs on the " +
                           "persistent canvas under GameManager, alongside the pause menu.", this);
            return;
        }

        SettingsMenu.Instance.Open();
    }

    /// <summary>Hook to a Close button if one lives in a scene rather than on the settings panel.</summary>
    public void OnSettingsClosePressed()
    {
        if (SettingsMenu.Instance != null)
        { SettingsMenu.Instance.RequestClose(); }
    }
}
