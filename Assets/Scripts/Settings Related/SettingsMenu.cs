using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The settings screen. One instance serves both the main menu and the mid-run pause menu, so
/// it lives on the persistent canvas under GameManager rather than in either scene - that way
/// the two entry points cannot drift apart.
///
/// Changes apply live (so brightness and volume preview as the player drags) but are only
/// written to disk by the Save button. Closing with unsaved changes prompts, and discarding
/// reverts everything to what was last saved.
/// </summary>
public class SettingsMenu : MonoBehaviour
{
    public static SettingsMenu Instance { get; private set; }

    [Header("Panel")]
    [Tooltip("The object toggled on and off. Defaults to this object.")]
    [SerializeField] private GameObject panel;
    [SerializeField] private ConfirmPopup confirmPopup;

    [Header("Controls")]
    [SerializeField] private SliderFieldBinding mouseSensitivity;
    [SerializeField] private SliderFieldBinding controllerSensitivity;
    [Tooltip("On means hold to shoot, off means click to shoot. Label it as the statement, " +
             "not as a mode toggle: \"Hold to fire\".")]
    [SerializeField] private Toggle holdToShootToggle;

    [Header("Graphics")]
    [Tooltip("Buttons in order: Low, Medium, High.")]
    [SerializeField] private OptionButtonGroup qualityGroup;
    [Tooltip("Buttons in order: Off, Protanope, Deuteranope, Tritanope.")]
    [SerializeField] private OptionButtonGroup colorblindGroup;
    [SerializeField] private SliderFieldBinding colorblindStrength;
    [Tooltip("Buttons in order: Windowed, Fullscreen, Borderless Windowed.")]
    [SerializeField] private OptionButtonGroup windowModeGroup;
    [SerializeField] private SliderFieldBinding brightness;
    [SerializeField] private SliderFieldBinding frameCap;
    [SerializeField] private TMP_Text frameCapLabel;
    [SerializeField] private Toggle vSyncToggle;

    [Header("Audio")]
    [SerializeField] private SliderFieldBinding volume;
    [SerializeField] private Toggle backgroundAudioToggle;

    [Header("Quality of life")]
    [SerializeField] private Toggle showFramerateToggle;
    [SerializeField] private Button resetMetaButton;
    [Tooltip("Shown instead of the reset button's normal state when a run is in progress.")]
    [SerializeField] private TMP_Text resetMetaHint;

    [Header("Top and bottom bar")]
    [SerializeField] private Button saveButton;
    [SerializeField] private Button resetToDefaultsButton;
    [SerializeField] private Button closeButton;
    [Tooltip("Optional. Shown while there are unsaved changes.")]
    [SerializeField] private GameObject unsavedIndicator;

    [Header("Behaviour")]
    [Tooltip("A confirmation on Save adds a click to a harmless action. Off is recommended: " +
             "the unsaved indicator already tells the player what state they are in.")]
    [SerializeField] private bool confirmOnSave = true;

    [SerializeField] private MetaProgression metaProgression;

    /// <summary>True while the settings screen is showing.</summary>
    public bool IsOpen => panel != null && panel.activeSelf;

    private SettingsManager Settings => SettingsManager.Instance;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }
        Instance = this;

        if (panel == null)
        { panel = gameObject; }

        if (metaProgression == null)
        { metaProgression = GetComponentInParent<MetaProgression>(); }

        if (saveButton != null)
        { saveButton.onClick.AddListener(OnSavePressed); }
        if (resetToDefaultsButton != null)
        { resetToDefaultsButton.onClick.AddListener(OnResetToDefaultsPressed); }
        if (resetMetaButton != null)
        { resetMetaButton.onClick.AddListener(OnResetMetaPressed); }
        if (closeButton != null)
        { closeButton.onClick.AddListener(RequestClose); }

        BuildBindings();
        panel.SetActive(false);
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    private void OnEnable()
    {
        SettingsManager.OnSettingsChanged += HandleSettingsChanged;
    }

    private void OnDisable()
    {
        SettingsManager.OnSettingsChanged -= HandleSettingsChanged;
    }

    // ------------------------------------- Open / close ----------------------------------- //

    /// <summary>Shows the settings screen and refreshes every control from the current settings.</summary>
    public void Open()
    {
        if (Settings == null)
        {
            Debug.LogError("[SettingsMenu] No SettingsManager in the scene - it belongs on the " +
                           "bootstrap object next to GameManager.", this);
            return;
        }

        RefreshAll();
        GateRunOnlyControls();
        panel.SetActive(true);
    }

    /// <summary>
    /// Closes the screen, prompting first if there are unsaved changes. This is what the close
    /// button and the Escape key both call.
    /// </summary>
    public void RequestClose()
    {
        if (confirmPopup != null && confirmPopup.IsOpen)
        {
            confirmPopup.Close();
            return;
        }

        if (Settings != null && Settings.HasUnsavedChanges && confirmPopup != null)
        {
            confirmPopup.Show(
                "Discard changes?",
                "You have unsaved settings. Closing now puts everything back the way it was.",
                () =>
                {
                    Settings.RevertUnsaved();
                    Close();
                },
                confirmButtonLabel: "Discard");
            return;
        }

        Close();
    }

    /// <summary>Closes without prompting. Reverts anything unsaved.</summary>
    public void Close()
    {
        if (Settings != null)
        { Settings.RevertUnsaved(); }

        panel.SetActive(false);
    }

    // -------------------------------------- Bindings -------------------------------------- //

    /// <summary>
    /// Wires every control to its setter once, at Awake.
    /// </summary>
    private void BuildBindings()
    {
        GameSettings s = Settings != null ? Settings.Current : new GameSettings();

        mouseSensitivity.Init(GameSettings.MinMouseSensitivity, GameSettings.MaxMouseSensitivity,
            s.mouseSensitivity, false, v => Settings?.SetMouseSensitivity(v));

        controllerSensitivity.Init(GameSettings.MinControllerSensitivity, GameSettings.MaxControllerSensitivity,
            s.controllerSensitivity, true, v => Settings?.SetControllerSensitivity(v));

        colorblindStrength.Init(0, 10, s.colorblindStrength, true,
            v => Settings?.SetColorblindStrength(Mathf.RoundToInt(v)));

        // Shown as a percentage in the UI (40-250), stored as a multiplier (0.4-2.5).
        brightness.Init(GameSettings.MinBrightness * 100f, GameSettings.MaxBrightness * 100f,
            s.brightness * 100f, true, v => Settings?.SetBrightness(v / 100f));

        // The frame cap slider holds an index, not an fps value, so the options stay evenly
        // spaced and "Unlimited" sits at one end. The field is read-only.
        frameCap.Init(0, GameSettings.FrameCapOptions.Length - 1, s.frameCapIndex, true, v =>
        {
            int index = Mathf.RoundToInt(v);
            Settings?.SetFrameCapIndex(index);
            WriteFrameCapLabel(index);
        });
        frameCap.SetFieldInteractable(false);

        // Shown as 0-100 in the UI, stored as 0-1.
        volume.Init(0f, 100f, s.volume * 100f, true, v => Settings?.SetVolume(v / 100f));

        BindToggle(holdToShootToggle, s.holdToShoot, v => Settings?.SetHoldToShoot(v));
        BindToggle(vSyncToggle, s.vSync, v => Settings?.SetVSync(v));
        BindToggle(backgroundAudioToggle, s.backgroundAudio, v => Settings?.SetBackgroundAudio(v));
        BindToggle(showFramerateToggle, s.showFramerate, v => Settings?.SetShowFramerate(v));

        if (qualityGroup != null)
        { qualityGroup.Init((int)s.qualityPreset, i => Settings?.SetQualityPreset((QualityPreset)i)); }

        if (colorblindGroup != null)
        { colorblindGroup.Init((int)s.colorblindMode, i => Settings?.SetColorblindMode((ColorblindMode)i)); }

        if (windowModeGroup != null)
        { windowModeGroup.Init((int)s.windowMode, i => Settings?.SetWindowMode((WindowMode)i)); }

        WriteFrameCapLabel(s.frameCapIndex);
    }

    private void BindToggle(Toggle toggle, bool value, System.Action<bool> changed)
    {
        if (toggle == null)
            return;

        toggle.onValueChanged.RemoveAllListeners();
        toggle.SetIsOnWithoutNotify(value);
        toggle.onValueChanged.AddListener(v => changed(v));
    }

    /// <summary>
    /// Pushes the current settings back into every control without firing their callbacks.
    /// Called when the screen opens and after a reset, so the UI never shows a stale value.
    /// </summary>
    private void RefreshAll()
    {
        GameSettings s = Settings.Current;

        mouseSensitivity.SetValue(s.mouseSensitivity);
        controllerSensitivity.SetValue(s.controllerSensitivity);
        colorblindStrength.SetValue(s.colorblindStrength);
        brightness.SetValue(s.brightness * 100f);
        frameCap.SetValue(s.frameCapIndex);
        volume.SetValue(s.volume * 100f);

        if (holdToShootToggle != null)
        { holdToShootToggle.SetIsOnWithoutNotify(s.holdToShoot); }
        if (vSyncToggle != null)
        { vSyncToggle.SetIsOnWithoutNotify(s.vSync); }
        if (backgroundAudioToggle != null)
        { backgroundAudioToggle.SetIsOnWithoutNotify(s.backgroundAudio); }
        if (showFramerateToggle != null)
        { showFramerateToggle.SetIsOnWithoutNotify(s.showFramerate); }

        if (qualityGroup != null)
        { qualityGroup.SetSelected((int)s.qualityPreset); }
        if (colorblindGroup != null)
        { colorblindGroup.SetSelected((int)s.colorblindMode); }
        if (windowModeGroup != null)
        { windowModeGroup.SetSelected((int)s.windowMode); }

        WriteFrameCapLabel(s.frameCapIndex);
        UpdateUnsavedIndicator();
    }

    private void HandleSettingsChanged(GameSettings s)
    {
        UpdateUnsavedIndicator();
    }

    private void UpdateUnsavedIndicator()
    {
        if (unsavedIndicator != null)
        { unsavedIndicator.SetActive(Settings != null && Settings.HasUnsavedChanges); }
    }

    private void WriteFrameCapLabel(int index)
    {
        int fps = GameSettings.FrameCapOptions[Mathf.Clamp(index, 0, GameSettings.FrameCapOptions.Length - 1)];
        string text = fps < 0 ? "Unlimited" : fps + " fps";

        frameCap.SetFieldLabel(text);

        if (frameCapLabel != null)
        { frameCapLabel.text = text; }
    }

    /// <summary>
    /// Disables anything that must not be touched mid-run. Wiping meta progression while a run
    /// is in flight would leave the run counting toward totals that no longer exist.
    /// </summary>
    private void GateRunOnlyControls()
    {
        bool inMainMenu = StateManager.Instance == null
                          || StateManager.Instance.GetCurrentState() == GameState.mainMenu;

        if (resetMetaButton != null)
        { resetMetaButton.interactable = inMainMenu; }

        if (resetMetaHint != null)
        { resetMetaHint.gameObject.SetActive(!inMainMenu); }
    }

    // --------------------------------------- Buttons -------------------------------------- //

    private void OnSavePressed()
    {
        if (!confirmOnSave || confirmPopup == null)
        {
            Settings?.Save();
            UpdateUnsavedIndicator();
            return;
        }

        confirmPopup.Show(
            "Save settings?",
            "Your current settings will be kept for next time.",
            () =>
            {
                Settings?.Save();
                UpdateUnsavedIndicator();
            },
            confirmButtonLabel: "Save");
    }

    private void OnResetToDefaultsPressed()
    {
        if (confirmPopup == null)
        {
            Settings?.ResetToDefaults();
            RefreshAll();
            return;
        }

        confirmPopup.Show(
            "Reset all settings?",
            "Every setting goes back to its default, including controls and audio. " +
            "This does not touch your progress.",
            () =>
            {
                Settings?.ResetToDefaults();
                RefreshAll();
            },
            confirmButtonLabel: "Reset");
    }

    private void OnResetMetaPressed()
    {
        if (metaProgression == null)
        {
            Debug.LogError("[SettingsMenu] No MetaProgression found - assign it, or make sure this " +
                           "menu is a child of the object MetaProgression sits on.", this);
            return;
        }

        if (confirmPopup == null)
        {
            metaProgression.ResetAll();
            return;
        }

        confirmPopup.Show(
            "Erase all progress?",
            "Your run history and totals will be permanently deleted. This cannot be undone.",
            () => metaProgression.ResetAll(),
            confirmButtonLabel: "Erase");
    }

#if UNITY_EDITOR
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
    }
#endif
}
