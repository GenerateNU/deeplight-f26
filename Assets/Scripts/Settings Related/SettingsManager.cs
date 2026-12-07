using System;
using System.IO;
using UnityEngine;
using UnityEngine.Audio;

/// <summary>
/// Owns the player's settings and pushes them into Unity. Lives on the persistent bootstrap
/// object alongside GameManager, StateManager and MetaProgression, so it is alive before the
/// main menu scene loads and survives every scene change.
///
/// Settings are deliberately NOT a GameState. Nothing here changes what state the game is in;
/// the settings screen is a panel like the pause menu, not a scene or a state.
///
/// Two copies are kept: the working copy (what the player is currently looking at, applied
/// live so brightness and volume preview immediately) and the saved copy (what is on disk).
/// Save() promotes working to saved, RevertUnsaved() throws the working copy away. That is
/// what makes an explicit Save button meaningful.
/// </summary>
public class SettingsManager : MonoBehaviour
{
    public static SettingsManager Instance { get; private set; }

    /// <summary>
    /// Raised whenever any setting changes, and once on boot. Anything that needs to react to
    /// settings (the player controller, the shoot script, the framerate counter) should
    /// subscribe here rather than polling.
    /// </summary>
    public static event Action<GameSettings> OnSettingsChanged;

    [Header("Audio")]
    [Tooltip("Mixer holding the exposed master volume parameter. Optional - without it the " +
             "volume setting falls back to AudioListener.volume.")]
    [SerializeField] private AudioMixer audioMixer;
    [SerializeField] private string masterVolumeParam = "MasterVolume";

    [Header("Quality levels")]
    [Tooltip("Index of each preset in Project Settings > Quality, counting from the top of the Levels list.")]
    [SerializeField] private int lowQualityLevel = 0;
    [SerializeField] private int mediumQualityLevel = 1;
    [SerializeField] private int highQualityLevel = 2;

    [Header("Window")]
    [Tooltip("Resolution used when the player picks Windowed. Fullscreen modes use the desktop resolution.")]
    [SerializeField] private Vector2Int windowedResolution = new Vector2Int(1600, 900);

    [Header("Screen filter")]
    [Tooltip("Applies brightness and colorblind correction. Optional - without it those two " +
             "settings are stored and broadcast but nothing renders them.")]
    [SerializeField] private ScreenFilter screenFilter;

    private GameSettings working;
    private GameSettings savedCopy;
    private bool isFocused = true;
    private bool warnedAboutMixerParams;

    private const string FileName = "settings.json";
    private string SavePath => Path.Combine(Application.persistentDataPath, FileName);

    /// <summary>The settings currently in effect. Treat as read-only; use the Set* methods to change them.</summary>
    public GameSettings Current => working;

    /// <summary>True when the working copy differs from what is on disk.</summary>
    public bool HasUnsavedChanges { get; private set; }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }
        Instance = this;

        if (screenFilter == null)
        { screenFilter = GetComponentInChildren<ScreenFilter>(true); }

        Load();
        ApplyAll(applyQualityLevel: true);
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    // ------------------------------------- Setters ---------------------------------------- //
    // One per setting. Each applies only its own slice of state, so dragging a volume slider
    // never triggers a quality level switch (which re-uploads textures and hitches).

    public void SetMouseSensitivity(float value)
    {
        working.mouseSensitivity = Mathf.Clamp(value, GameSettings.MinMouseSensitivity, GameSettings.MaxMouseSensitivity);
        MarkChanged();
    }

    public void SetControllerSensitivity(float value)
    {
        working.controllerSensitivity = Mathf.Clamp(value, GameSettings.MinControllerSensitivity, GameSettings.MaxControllerSensitivity);
        MarkChanged();
    }

    public void SetHoldToShoot(bool hold)
    {
        working.holdToShoot = hold;
        MarkChanged();
    }

    public void SetQualityPreset(QualityPreset preset)
    {
        if (working.qualityPreset == preset)
            return;
        working.qualityPreset = preset;
        ApplyQualityLevel();
        MarkChanged();
    }

    public void SetColorblindMode(ColorblindMode mode)
    {
        working.colorblindMode = mode;
        ApplyScreenFilter();
        MarkChanged();
    }

    public void SetColorblindStrength(int strength)
    {
        working.colorblindStrength = Mathf.Clamp(strength, 0, 10);
        ApplyScreenFilter();
        MarkChanged();
    }

    public void SetWindowMode(WindowMode mode)
    {
        working.windowMode = mode;
        ApplyWindowMode();
        MarkChanged();
    }

    public void SetBrightness(float value)
    {
        working.brightness = Mathf.Clamp(value, GameSettings.MinBrightness, GameSettings.MaxBrightness);
        ApplyScreenFilter();
        MarkChanged();
    }

    public void SetFrameCapIndex(int index)
    {
        working.frameCapIndex = Mathf.Clamp(index, 0, GameSettings.FrameCapOptions.Length - 1);
        ApplyFrameRate();
        MarkChanged();
    }

    public void SetVSync(bool enabled)
    {
        working.vSync = enabled;
        ApplyFrameRate();
        MarkChanged();
    }

    public void SetVolume(float value)
    {
        working.volume = Mathf.Clamp01(value);
        ApplyAudio();
        MarkChanged();
    }

    public void SetBackgroundAudio(bool enabled)
    {
        working.backgroundAudio = enabled;
        ApplyAudio();
        MarkChanged();
    }

    public void SetShowFramerate(bool show)
    {
        working.showFramerate = show;
        MarkChanged();
    }

    private void MarkChanged()
    {
        HasUnsavedChanges = true;
        OnSettingsChanged?.Invoke(working);
    }

    // -------------------------------- Save / load / revert -------------------------------- //

    /// <summary>Writes the working copy to disk and clears the unsaved flag.</summary>
    public void Save()
    {
        working.version = GameSettings.SchemaVersion;

        try
        {
            File.WriteAllText(SavePath, JsonUtility.ToJson(working, true));
            savedCopy = working.Clone();
            HasUnsavedChanges = false;
        }
        catch (Exception e)
        {
            Debug.LogError($"[SettingsManager] Could not save to {SavePath}: {e.Message}", this);
        }
    }

    /// <summary>
    /// Throws away unsaved changes and re-applies whatever was last written to disk.
    /// Call this when the player closes the settings screen without saving.
    /// </summary>
    public void RevertUnsaved()
    {
        if (!HasUnsavedChanges)
            return;

        working = savedCopy.Clone();
        ApplyAll(applyQualityLevel: true);
        HasUnsavedChanges = false;
    }

    /// <summary>
    /// Resets every setting to its default and saves immediately. Saving straight away is
    /// deliberate: the player has already confirmed a destructive action, so leaving it in an
    /// unsaved state that a later Discard could silently undo would be confusing.
    /// </summary>
    public void ResetToDefaults()
    {
        working = new GameSettings();
        ApplyAll(applyQualityLevel: true);
        Save();
    }

    /// <summary>
    /// Reads settings from disk. A missing or corrupt file just leaves the defaults in place,
    /// which is the correct state for a first launch anyway.
    /// </summary>
    private void Load()
    {
        working = new GameSettings();

        if (File.Exists(SavePath))
        {
            try
            {
                GameSettings loaded = JsonUtility.FromJson<GameSettings>(File.ReadAllText(SavePath));

                // A file from an older schema is read on a best-effort basis: unknown fields are
                // ignored by JsonUtility and missing ones keep their defaults.
                if (loaded != null)
                { working = loaded; }
            }
            catch (Exception e)
            {
                Debug.LogError($"[SettingsManager] Could not load from {SavePath}: {e.Message}", this);
            }
        }

        working.Clamp();
        savedCopy = working.Clone();
        HasUnsavedChanges = false;
    }

    // ----------------------------------- Applying ----------------------------------------- //

    /// <summary>
    /// Pushes every setting into Unity. applyQualityLevel is separate because switching quality
    /// level re-uploads textures and causes a visible hitch, so it is only done when needed.
    /// </summary>
    public void ApplyAll(bool applyQualityLevel)
    {
        if (applyQualityLevel)
        { ApplyQualityLevel(); }

        ApplyWindowMode();
        ApplyFrameRate();
        ApplyAudio();
        ApplyScreenFilter();
        OnSettingsChanged?.Invoke(working);
    }

    private void ApplyQualityLevel()
    {
        int level = working.qualityPreset switch
        {
            QualityPreset.Low => lowQualityLevel,
            QualityPreset.Medium => mediumQualityLevel,
            _ => highQualityLevel
        };

        level = Mathf.Clamp(level, 0, QualitySettings.names.Length - 1);

        // applyExpensiveChanges: true so the level's texture mipmap limit actually takes effect.
        // This re-uploads loaded textures synchronously, which is why quality is menu-only.
        QualitySettings.SetQualityLevel(level, true);

        // VSync count and anti-aliasing are stored PER QUALITY LEVEL, so the line above just
        // overwrote the player's choices. Re-apply them.
        ApplyFrameRate();
    }

    private void ApplyWindowMode()
    {
        FullScreenMode mode = working.windowMode switch
        {
            WindowMode.Windowed => FullScreenMode.Windowed,
            WindowMode.BorderlessWindowed => FullScreenMode.FullScreenWindow,
            _ => FullScreenMode.ExclusiveFullScreen
        };

        if (working.windowMode == WindowMode.Windowed)
        {
            Screen.SetResolution(windowedResolution.x, windowedResolution.y, mode);
        }
        else
        {
            // Fullscreen modes follow the desktop resolution. Render scale on the URP asset is
            // the knob for performance, not a lower output resolution.
            Resolution native = Screen.currentResolution;
            Screen.SetResolution(native.width, native.height, mode);
        }
    }

    private void ApplyFrameRate()
    {
        QualitySettings.vSyncCount = working.vSync ? 1 : 0;

        // targetFrameRate is ignored while vSync is on, so clear it rather than leaving a
        // stale cap that would reappear the moment vSync is switched off.
        Application.targetFrameRate = working.vSync ? -1 : working.FrameCap;
    }

    private void ApplyAudio()
    {
        // When background audio is off, losing focus mutes rather than pauses: AudioListener.pause
        // belongs to StateManager, and fighting it here would break pause/unpause.
        bool audible = isFocused || working.backgroundAudio;
        float level = audible ? working.volume : 0f;

        if (audioMixer != null)
        {
            SetMixerVolume(masterVolumeParam, level);
        }
        else
        {
            // Fallback so the slider still does something in a project with no mixer.
            AudioListener.volume = level;
        }

        // Without this the player halts entirely on focus loss and no audio plays regardless
        // of the setting. Note this also means the game keeps simulating while tabbed out.
        Application.runInBackground = working.backgroundAudio;
    }

    private void SetMixerVolume(string parameter, float linear)
    {
        if (string.IsNullOrEmpty(parameter))
            return;

        // Warn once rather than every frame the slider is being dragged.
        if (!audioMixer.SetFloat(parameter, LinearToDecibels(linear)) && !warnedAboutMixerParams)
        {
            warnedAboutMixerParams = true;
            Debug.LogWarning($"[SettingsManager] Mixer has no exposed parameter '{parameter}'. " +
                             "Right-click the volume field on the mixer group and choose " +
                             "'Expose ... to script', then rename it to match.", this);
        }
    }

    /// <summary>
    /// Converts a 0-1 slider value to decibels. A linear slider wired straight to a mixer feels
    /// dead from 100% down to about 40%, because loudness is logarithmic; this is the fix.
    /// </summary>
    public static float LinearToDecibels(float linear)
    {
        return linear <= 0.0001f ? -80f : Mathf.Log10(Mathf.Clamp01(linear)) * 20f;
    }

    private void ApplyScreenFilter()
    {
        if (screenFilter != null)
        { screenFilter.Apply(working.brightness, working.colorblindMode, working.ColorblindStrength01); }
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        isFocused = hasFocus;
        ApplyAudio();
    }

#if UNITY_EDITOR
    // Same reason as StateManager: with domain reload disabled, statics survive between play
    // sessions and stale subscribers pile up.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
        OnSettingsChanged = null;
    }
#endif
}