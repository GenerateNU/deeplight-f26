using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Reusable yes/no dialog. One instance serves every confirmation on the settings screen
/// (reset meta progression, reset to defaults, save, discard unsaved changes).
///
/// Destructive confirmations use hold-to-confirm rather than a plain click, so wiping meta
/// progression cannot happen by reflex on a button the player expected to be Cancel.
///
/// Put this on an object that stays active, with <see cref="panel"/> pointing at the child that
/// holds the visuals - the same shape as PauseMenu's canvas/pausePanel split.
/// </summary>
public class ConfirmPopup : MonoBehaviour
{
    [Tooltip("The object toggled on and off. Defaults to this object.")]
    [SerializeField] private GameObject panel;
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text messageText;
    [SerializeField] private Button confirmButton;
    [SerializeField] private Button cancelButton;
    [SerializeField] private TMP_Text confirmLabel;

    [Header("Hold to confirm")]
    [Tooltip("Fill image shown while the player holds the confirm button. Optional.")]
    [SerializeField] private Image holdProgress;
    [SerializeField] private float holdDuration = 1.0f;

    private Action onConfirm;
    private bool requiresHold;
    private bool isHolding;
    private float holdElapsed;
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
        { confirmButton.onClick.AddListener(HandleConfirmClicked); }

        panel.SetActive(false);
    }

    private void Update()
    {
        if (!isInitialised || !IsOpen || !requiresHold)
            return;

        // Unscaled, because the dialog can be open while the game is paused at timeScale 0.
        if (isHolding)
        {
            holdElapsed += Time.unscaledDeltaTime;

            if (holdProgress != null)
            { holdProgress.fillAmount = Mathf.Clamp01(holdElapsed / holdDuration); }

            if (holdElapsed >= holdDuration)
            { Confirm(); }
        }
        else if (holdElapsed > 0f)
        {
            holdElapsed = 0f;
            if (holdProgress != null)
            { holdProgress.fillAmount = 0f; }
        }
    }

    /// <summary>
    /// Shows the dialog.
    /// </summary>
    /// <param name="title">Heading, e.g. "Reset progress?".</param>
    /// <param name="message">Body text saying exactly what will happen.</param>
    /// <param name="confirmed">Called if the player confirms. Not called on cancel.</param>
    /// <param name="holdToConfirm">
    /// True for destructive actions: the player must hold the confirm button rather than click it.
    /// </param>
    public void Show(string title, string message, Action confirmed, bool holdToConfirm = false)
    {
        Initialise();

        onConfirm = confirmed;
        requiresHold = holdToConfirm;
        isHolding = false;
        holdElapsed = 0f;

        if (titleText != null)
        { titleText.text = title; }
        if (messageText != null)
        { messageText.text = message; }
        if (confirmLabel != null)
        { confirmLabel.text = holdToConfirm ? "Hold to confirm" : "Confirm"; }
        if (holdProgress != null)
        {
            holdProgress.gameObject.SetActive(holdToConfirm);
            holdProgress.fillAmount = 0f;
        }

        panel.SetActive(true);

        if (cancelButton != null)
        { cancelButton.Select(); } // so a controller starts on Cancel, not Confirm
    }

    /// <summary>Hides the dialog without running the confirm action.</summary>
    public void Close()
    {
        onConfirm = null;
        isHolding = false;
        holdElapsed = 0f;

        if (panel != null)
        { panel.SetActive(false); }
    }

    /// <summary>Hook to the confirm button's PointerDown event, for hold-to-confirm.</summary>
    public void OnConfirmPressed() => isHolding = true;

    /// <summary>Hook to the confirm button's PointerUp event, for hold-to-confirm.</summary>
    public void OnConfirmReleased() => isHolding = false;

    private void HandleConfirmClicked()
    {
        // A plain click only counts when the action is not destructive. Destructive ones are
        // driven by OnConfirmPressed / OnConfirmReleased instead.
        if (!requiresHold)
        { Confirm(); }
    }

    private void Confirm()
    {
        Action action = onConfirm;
        Close();
        action?.Invoke();
    }
}
