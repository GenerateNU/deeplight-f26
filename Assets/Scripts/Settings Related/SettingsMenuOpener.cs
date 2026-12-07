using UnityEngine;

/// <summary>
/// Relay for Settings buttons that live in a scene (the main menu's, the pause menu's).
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
