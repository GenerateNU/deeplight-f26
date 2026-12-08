# Settings system — integration notes

## New files

| File | What it is |
|---|---|
| `GameSettings.cs` | The data: every setting, its default, its valid range |
| `SettingsManager.cs` | The service: load/save, applies settings to Unity, raises `OnSettingsChanged` |
| `SettingsMenu.cs` | The screen: wires controls to the manager, owns the three confirm flows |
| `SliderFieldBinding.cs` | A slider + number field kept in sync both ways |
| `OptionButtonGroup.cs` | A row of buttons acting as a radio group (quality, window mode, colorblind) |
| `ConfirmPopup.cs` | One reusable yes/no dialog, with hold-to-confirm for destructive actions |
| `FramerateCounter.cs` | The Show Framerate readout |
| `ScreenFilter.cs` | Brightness + colorblind correction, driving a fullscreen material |
| `ScreenFilter.shader` | The fullscreen pass itself (URP) |
| `SettingsMenuOpener.cs` | Relay so in-scene buttons can reach the persistent settings screen |

Settings are **not** a `GameState`. Nothing in here calls `SetState`, so `GameState` and
`IsTransitionAllowed` are untouched — the settings screen is a panel like the pause menu.

## Scene setup

1. On the bootstrap object (the one with `GameManager`, `StateManager`, `MetaProgression`), add
   `SettingsManager` and `ScreenFilter`.
2. Under the existing persistent canvas — the one `PauseMenu` lives on — add the settings panel,
   a `ConfirmPopup`, and the framerate text. One settings panel serves the main menu and the
   pause menu both.

   Follow the shape `PauseMenu` already uses: put `SettingsMenu` and `ConfirmPopup` on objects
   that stay active, with their `panel` fields pointing at the child holding the visuals. A
   component on an object that gets deactivated during someone else's `Awake` never runs its own
   `Awake`. Keep the `ConfirmPopup` a sibling of the settings panel rather than a child of it, so
   it isn't hidden along with it.
3. In the MainMenu scene, put `SettingsMenuOpener` on the Settings button and hook its OnClick
   to `OnSettingsPressed`. Do the same for the pause menu's Settings button.
4. On `SettingsManager`, set the three quality level indices to match the order of your levels in
   **Project Settings → Quality**. They default to 0/1/2.

### Audio mixer

There is one player-facing volume slider. On the mixer's **Master** group, right-click the Volume
field → *Expose 'Volume' to script*, and rename the exposed parameter to `MasterVolume`. Assign
the mixer to `SettingsManager`.

The mixer is optional — without one, the slider falls back to `AudioListener.volume`.

Keep your Music and SFX groups in the mixer and set their levels there. The balance between them
is a mix decision, and the player's slider scales the whole output rather than touching it. The
tradeoff of a single slider is that players can't mute music while keeping SFX; if you add that
later it's a new field in `GameSettings`, a setter on `SettingsManager`, and one more exposed
mixer parameter.

Volume is converted to decibels (`SettingsManager.LinearToDecibels`). A linear 0–1 slider wired
straight to a mixer feels dead from 100% down to about 40%, because loudness is logarithmic.

### Screen filter (URP)

1. Create a material from `ScreenFilter.shader`.
2. On your Universal Renderer asset: **Add Renderer Feature → Full Screen Pass Renderer Feature**,
   assign that material, injection point **After Rendering Post Processing**.
3. Assign the same material to `ScreenFilter`.

At strength 0 and brightness 1 the pass is a no-op, so it is safe to leave on.

Overlay canvases render after post-processing, so **UI is not affected** by brightness or the
colorblind filter. If the UI needs correcting too, switch the canvas to Screen Space - Camera.

On the Built-In pipeline instead: `ScreenFilter` also sets `_ColorblindMatrix`,
`_ColorblindStrength` and `_ScreenBrightness` as global shader properties, so an `OnRenderImage`
blit or a Shader Graph can read the same values with no changes to the C#.

---

## Edits to your existing scripts

### `MetaProgression.cs` — add a reset

The Reset Meta Progression button needs this. Add inside the class:

```csharp
/// <summary>Raised after progress is wiped, so any UI showing totals can refresh.</summary>
public static event Action OnProgressReset;

/// <summary>
/// Zeroes every stat and overwrites the save file. Used by the settings screen's
/// Reset Meta Progression button.
/// </summary>
public void ResetAll()
{
    totalRunsPlayed = 0;
    totalRunsWon = 0;
    totalRunsLost = 0;
    totalEnemiesKilled = 0;
    isDirty = false;

    Save();
    OnProgressReset?.Invoke();
}
```

If you add the event, clear it in a `ResetStatics` block like the one in `StateManager`.

### `ThirdPersonController.cs` — sensitivity

Replace the `[Header("Sensitivity")]` field with two, and add the `PlayerInput` reference:

```csharp
[Header("Sensitivity")]
[Tooltip("Multiplier on raw mouse delta. Overwritten by the player's setting at runtime.")]
[SerializeField] private float mouseSensitivity = 5f;
[Tooltip("Controller look speed in degrees per second at full stick deflection.")]
[SerializeField] private float controllerSensitivity = 200f;
[SerializeField] private UnityEngine.InputSystem.PlayerInput playerInput;
```

Add the subscription:

```csharp
private void OnEnable()
{
    SettingsManager.OnSettingsChanged += ApplySettings;

    if (SettingsManager.Instance != null)
    { ApplySettings(SettingsManager.Instance.Current); }
}

private void OnDisable()
{
    SettingsManager.OnSettingsChanged -= ApplySettings;
}

private void ApplySettings(GameSettings settings)
{
    mouseSensitivity = settings.mouseSensitivity;
    controllerSensitivity = settings.controllerSensitivity;
}
```

And replace the body of `Look()`:

```csharp
private void Look()
{
    if (look.sqrMagnitude >= lookThreshold)
    {
        // Mouse delta is already an accumulated movement, so it must NOT be scaled by delta
        // time. Stick input is a position held over time, so it must be. Your old Look() used
        // neither, which made gamepad look speed depend on framerate.
        bool usingGamepad = playerInput != null && playerInput.currentControlScheme == "Gamepad";

        float yawDelta;
        float pitchDelta;

        if (usingGamepad)
        {
            yawDelta = look.x * controllerSensitivity * Time.deltaTime;
            pitchDelta = look.y * controllerSensitivity * Time.deltaTime;
        }
        else
        {
            yawDelta = look.x * mouseSensitivity;
            pitchDelta = look.y * mouseSensitivity;
        }

        yaw += yawDelta;
        pitch -= pitchDelta;
    }

    yaw = ClampAngle(yaw, float.MinValue, float.MaxValue);
    pitch = ClampAngle(pitch, bottomClampAngle, topClampAngle);

    cameraTarget.transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
}
```

The mouse path keeps your current maths exactly, and `mouseSensitivity` defaults to 5, so the
feel you have now is unchanged. `"Gamepad"` must match the control scheme name in your
`.inputactions` asset — it does today.

### `PlayerShootProjectile.cs` — hold to shoot

Add fields:

```csharp
[Header("Fire mode")]
[Tooltip("Overwritten by the player's setting at runtime.")]
[SerializeField] private bool holdToShoot = false;
[Tooltip("Used when no StatHandler is found. Seconds between shots.")]
[SerializeField] private float fallbackFireInterval = 0.25f;
[Tooltip("Also rate-limit single clicks. Off reproduces the current click-spam behaviour.")]
[SerializeField] private bool enforceFireRateOnClick = true;
[SerializeField] private StatHandler statHandler;

private bool attackHeld;
private float nextShotTime;
```

Replace `OnAttack` and add an `Update`:

```csharp
private void OnAttack(InputValue inputValue)
{
    attackHeld = inputValue.isPressed;

    if (inputValue.isPressed && !holdToShoot)
    { TryShoot(ignoreCooldown: !enforceFireRateOnClick); }
}

private void Update()
{
    if (holdToShoot && attackHeld)
    { TryShoot(ignoreCooldown: false); }
}

private void TryShoot(bool ignoreCooldown)
{
    if (!ignoreCooldown && Time.time < nextShotTime)
        return;

    nextShotTime = Time.time + FireInterval;
    Shoot();
}

/// <summary>Seconds between shots, from the player's AttackRate stat (shots per second).</summary>
private float FireInterval
{
    get
    {
        if (statHandler == null)
            return fallbackFireInterval;

        float rate = statHandler.GetStat(Stat.AttackRate);
        return rate <= 0.01f ? fallbackFireInterval : 1f / rate;
    }
}
```

Then the same `OnEnable`/`OnDisable`/`ApplySettings` pattern as the controller, setting
`holdToShoot = settings.holdToShoot`.

Note this is the first thing that actually reads `Stat.AttackRate` — it was declared and never
used. `baseValue` of 1 means one shot per second, which is probably slower than you want; set the
base value on the player's `StatHandler` to your intended rate before testing.

### `GameManager.cs` — route Escape

Escape currently always toggles pause, so with the settings screen open mid-run it would unpause
the game behind the panel. In `Update`:

```csharp
if (Input.GetKeyDown(KeyCode.Escape))
{
    // Escape backs out of the settings screen before it touches pause.
    if (SettingsMenu.Instance != null && SettingsMenu.Instance.IsOpen)
    { SettingsMenu.Instance.RequestClose(); }
    else
    { TogglePause(); }
}
```

### `StateManager.cs` — unlock the cursor on pause (pre-existing bug)

`ThirdPersonController.Start` sets `Cursor.lockState = Locked` and `Cursor.visible = false`, and
nothing ever undoes it. The pause menu — and now the settings screen — is therefore unclickable
with the mouse in a build. In `PauseState()`:

```csharp
Cursor.lockState = CursorLockMode.None;
Cursor.visible = true;
```

and in `InPlayState()` and `TutorialState()`:

```csharp
Cursor.lockState = CursorLockMode.Locked;
Cursor.visible = false;
```

`MainMenuState()` should match `PauseState()`.

---

## Things worth knowing

**SFX volume won't affect the shoot sound.** `PlayerShootProjectile` uses
`AudioSource.PlayClipAtPoint`, which spawns a temporary AudioSource with no mixer group, so it
bypasses the SFX bus entirely. Replace it with a small pooled AudioSource whose Output is set to
your SFX group — otherwise that slider will look broken.

**Legacy input is still in use.** `GameManager.Update` uses `Input.GetKeyDown`, and
`ThirdPersonController.GetDirection` uses `Input.GetAxisRaw`, while everything else goes through
the Input System. That only works while **Active Input Handling** is set to *Both*; it breaks
silently if anyone sets it to *Input System Package (New)*. Worth moving both to the Input System
before this bites someone.

**Rebinding is still missing.** It's the most-requested controls option and the Input System does
the hard part (`PerformInteractiveRebinding`, then persist the overrides JSON). The settings file
has a version field so adding a bindings blob later is a non-breaking change.

**No revert timer on window mode.** If a player picks a fullscreen mode their monitor can't
display, they have to delete `settings.json` from `Application.persistentDataPath`. The usual fix
is to apply the mode, then show a 15-second "keep these settings?" countdown that reverts on
timeout. Worth adding before you ship to anyone outside the team.

**Background Audio drives `Application.runInBackground`.** Toggling it on means the game keeps
simulating while tabbed out, not just playing audio. If you'd rather it only affect audio, delete
that line in `ApplyAudio()` — but then the toggle does nothing unless Run In Background is already
enabled in Player Settings, because an unfocused player halts and its audio stops regardless.

**Save model.** Changes apply live and `Save()` writes to disk. Closing with unsaved changes
prompts, and discarding calls `RevertUnsaved()`. Reset to Defaults saves immediately — the player
already confirmed it, and leaving it unsaved would let a later Discard silently undo it.

**The Save confirmation.** `confirmOnSave` is on because you asked for it, but a confirm on a
harmless action is friction, and the unsaved-changes indicator already communicates the state.
Uncheck it on the component if you come round to that.
