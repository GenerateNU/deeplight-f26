using System;
using UnityEngine;

/// <summary>Which quality level the player picked. Maps to Project Settings &gt; Quality levels.</summary>
public enum QualityPreset
{
    Low,
    Medium,
    High
}

/// <summary>How the game window is presented.</summary>
public enum WindowMode
{
    Windowed,
    Fullscreen,
    BorderlessWindowed
}

/// <summary>
/// Colorblind correction modes. These are named for the condition they correct for, not the
/// condition they simulate - Deuteranope mode is the mode a deuteranope turns on.
/// </summary>
public enum ColorblindMode
{
    Off,
    Protanope,
    Deuteranope,
    Tritanope
}

/// <summary>
/// Plain serialisable bag of every player-facing setting. Public fields only, because
/// JsonUtility cannot serialise properties (same reason MetaProgression has its SaveData mirror).
///
/// Adding a setting: add the field, give it the default you want, bump SchemaVersion if the
/// meaning of an existing field changes, and add a line to Clamp() if it has a valid range.
/// </summary>
[Serializable]
public class GameSettings
{
    /// <summary>Bumped when a field's meaning changes, so Load() can migrate or discard.</summary>
    /// <remarks>
    /// Version 2: the three volume fields were replaced by a single <see cref="volume"/>. A
    /// version 1 file loses its volume setting and falls back to the default, which is fine.
    /// </remarks>
    public const int SchemaVersion = 2;

    /// <summary>
    /// Frame cap options in the order they appear on the slider. -1 means unlimited.
    /// The slider stores an index into this array, not the fps value, so the spacing stays even.
    /// </summary>
    public static readonly int[] FrameCapOptions = { 30, 60, 75, 100, 120, 144, 165, 200, 240, 360, -1 };

    public int version = SchemaVersion;

    // ----------------------------------- Controls ----------------------------------- //

    /// <summary>
    /// Mouse look multiplier applied to the raw mouse delta. Unitless - it is whatever
    /// ThirdPersonController's old lookSensitivity was, so 5 reproduces the current feel.
    /// </summary>
    public float mouseSensitivity = 5f;

    /// <summary>
    /// Controller look speed in degrees per second at full stick deflection. Separate from the
    /// mouse value because stick input is a position (needs delta time) and mouse input is a
    /// delta (must not be scaled by delta time).
    /// </summary>
    public float controllerSensitivity = 200f;

    /// <summary>False: one shot per click. True: holds down to fire at the player's attack rate.</summary>
    public bool holdToShoot = false;

    // ----------------------------------- Graphics ----------------------------------- //

    public QualityPreset qualityPreset = QualityPreset.High;

    public ColorblindMode colorblindMode = ColorblindMode.Off;

    /// <summary>0-10 integer strength, as shown on the slider. 0 is identical to Off.</summary>
    public int colorblindStrength = 10;

    public WindowMode windowMode = WindowMode.Fullscreen;

    /// <summary>Screen gain. 1 is untouched, 0.5 is half as bright, 1.5 is 50% brighter.</summary>
    public float brightness = 1f;

    /// <summary>Index into <see cref="FrameCapOptions"/>.</summary>
    public int frameCapIndex = 10;

    public bool vSync = true;

    // ------------------------------------ Audio ------------------------------------- //

    /// <summary>
    /// One overall volume. The balance between music and SFX is the sound designer's job and
    /// lives in the AudioMixer; this only scales the whole output.
    /// </summary>
    public float volume = 0.8f;

    /// <summary>Whether audio keeps playing while the game is not the focused window.</summary>
    public bool backgroundAudio = false;

    // --------------------------------- Quality of life ------------------------------ //

    public bool showFramerate = false;

    // ------------------------------------ Ranges ------------------------------------ //

    public const float MinMouseSensitivity = 0.5f;
    public const float MaxMouseSensitivity = 20f;
    public const float MinControllerSensitivity = 50f;
    public const float MaxControllerSensitivity = 500f;
    public const float MinBrightness = 0.5f;
    public const float MaxBrightness = 1.5f;

    /// <summary>
    /// Forces every value back into a legal range. Called after loading, because a hand-edited
    /// or half-written settings file should not be able to put the game in a broken state.
    /// </summary>
    public void Clamp()
    {
        mouseSensitivity = Mathf.Clamp(mouseSensitivity, MinMouseSensitivity, MaxMouseSensitivity);
        controllerSensitivity = Mathf.Clamp(controllerSensitivity, MinControllerSensitivity, MaxControllerSensitivity);
        brightness = Mathf.Clamp(brightness, MinBrightness, MaxBrightness);

        colorblindStrength = Mathf.Clamp(colorblindStrength, 0, 10);
        frameCapIndex = Mathf.Clamp(frameCapIndex, 0, FrameCapOptions.Length - 1);

        volume = Mathf.Clamp01(volume);

        // Guards against a file written by a future build with extra enum values.
        if (!Enum.IsDefined(typeof(QualityPreset), qualityPreset))
            qualityPreset = QualityPreset.High;
        if (!Enum.IsDefined(typeof(ColorblindMode), colorblindMode))
            colorblindMode = ColorblindMode.Off;
        if (!Enum.IsDefined(typeof(WindowMode), windowMode))
            windowMode = WindowMode.Fullscreen;
    }

    /// <summary>Deep copy. Used to keep "what is on screen" and "what is on disk" apart.</summary>
    public GameSettings Clone()
    {
        return (GameSettings)MemberwiseClone();
    }

    /// <summary>The frame cap in fps, or -1 for unlimited.</summary>
    public int FrameCap => FrameCapOptions[Mathf.Clamp(frameCapIndex, 0, FrameCapOptions.Length - 1)];

    /// <summary>Colorblind strength as a 0-1 value for the shader.</summary>
    public float ColorblindStrength01 => colorblindMode == ColorblindMode.Off ? 0f : colorblindStrength / 10f;
}