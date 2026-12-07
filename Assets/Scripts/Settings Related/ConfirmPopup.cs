using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Reusable yes/no dialog. One instance serves every confirmation on the settings screen
/// (reset meta progression, reset to defaults, save, discard unsaved changes).
///
/// Cancel is selected when the dialog opens, so a controller or keyboard player who hits Submit
/// out of reflex cancels rather than confirming.
/// </summary>
public class ConfirmPopup : MonoBehaviour
{
    [Tooltip("The object toggled on and off. Defaults to this object.")]
    [SerializeField] private GameObject panel;
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text messageText;
    [SerializeField] private Button confirmButton;
    [SerializeField] private Button cancelButton;
    [Tooltip("Label on the confirm button. Optional - callers can override the text per dialog.")]
    [SerializeField] private TMP_Text confirmLabel;

    private Action onConfirm;
    private bool isInitialised;

    /// <summary>True while the dialog is on screen.</summary>
    public bool IsOpen => panel != null && panel.activeSelf;

    private void Awake()
    {
        Initialise();
    }

    /// <summary>
    /// Wires up the buttons. Called from Awake, and again from Show in case this object's Awake
    /// has not run yet - which happens when a parent panel is deactivated during its own Awake.
    /// </summary>
    private void Initialise()
    {
        if (isInitialised)
            return;
        isInitialised = true;

        if (panel == null)
        { panel = gameObject; }

        if (cancelButton != null)
        { cancelButton.onClick.AddListener(Close); }

        if (confirmButton != null)
        { confirmButton.onClick.AddListener(Confirm); }

        panel.SetActive(false);
    }

    /// <summary>
    /// Shows the dialog.
    /// </summary>
    /// <param name="title">Heading, e.g. "Erase all progress?".</param>
    /// <param name="message">Body text saying exactly what will happen.</param>
    /// <param name="confirmed">Called if the player confirms. Not called on cancel.</param>
    /// <param name="confirmButtonLabel">
    /// Optional text for the confirm button, e.g. "Erase". Leave null to keep whatever the
    /// button says in the inspector.
    /// </param>
    public void Show(string title, string message, Action confirmed, string confirmButtonLabel = null)
    {
        Initialise();

        onConfirm = confirmed;

        if (titleText != null)
        { titleText.text = title; }

        if (messageText != null)
        { messageText.text = message; }

        if (confirmLabel != null && !string.IsNullOrEmpty(confirmButtonLabel))
        { confirmLabel.text = confirmButtonLabel; }

        panel.SetActive(true);

        // Selected rather than the confirm button, so Submit out of habit cancels.
        if (cancelButton != null)
        { cancelButton.Select(); }
    }

    /// <summary>Hides the dialog without running the confirm action.</summary>
    public void Close()
    {
        onConfirm = null;

        if (panel != null)
        { panel.SetActive(false); }
    }

    /// <summary>
    /// Runs the confirm action. The dialog closes first, so the action is free to open another
    /// one without it being closed again underneath it.
    /// </summary>
    private void Confirm()
    {
        Action action = onConfirm;
        Close();
        action?.Invoke();
    }
}
