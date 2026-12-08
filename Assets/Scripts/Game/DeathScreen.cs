using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Displays the death screen in response to StateManager state changes.
/// </summary>
public class DeathScreen : MonoBehaviour
{
    [SerializeField] private Canvas deathScreenCanvas;

    [Tooltip("Child object holding the actual menu (buttons, dimmer, etc). Toggled on pause.")]
    [SerializeField] private GameObject deathScreenPanel;

    [Tooltip("The Restart action from InputSystem_Actions (keyboard + gamepad).")]
    [SerializeField] private InputActionReference restartAction;

    private void Awake()
    {
        if (deathScreenCanvas == null)
        { deathScreenCanvas = GetComponent<Canvas>(); }
        if (deathScreenCanvas == null)
        { Debug.LogError("[DeathScreen] needs a Canvas on this object, or one assigned in the inspector.", this); }

        if (deathScreenPanel == null)
        { Debug.LogError("[DeathScreen] deathScreenPanel must be assigned to a child object.", this); }

        if (restartAction == null)
        { Debug.LogError("[DeathScreen] restartAction must be assigned in the inspector.", this); }

        SetVisible(false);
    }

    private void OnEnable()
    {
        StateManager.OnStateChanged += HandleStateChanged;

        if (restartAction != null)
        { restartAction.action.Enable(); }

        if (StateManager.Instance != null)
        { HandleStateChanged(StateManager.Instance.GetCurrentState()); }
    }

    private void OnDisable()
    {
        StateManager.OnStateChanged -= HandleStateChanged;

        if (restartAction != null)
        { restartAction.action.Disable(); }
    }

    private void Update()
    {
        if (StateManager.Instance == null
            || StateManager.Instance.GetCurrentState() != GameState.death)
        { return; }

        if (restartAction != null && restartAction.action.WasPressedThisFrame())
        { OnRestartPressed(); }
    }

    private void HandleStateChanged(GameState state)
    {
        SetVisible(state == GameState.death);
    }

    private void SetVisible(bool visible)
    {
        if (deathScreenPanel != null)
        { deathScreenPanel.SetActive(visible); }
    }

  // ---------------------------------------- Restart ------------------------------------------ //

  /// <summary>
  /// Restarts the game when player presses "r"
  /// </summary>
  public void OnRestartPressed()
  {
    if (GameManager.Instance != null)
    { GameManager.Instance.RestartRun(); }
  }

}
