using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Displays the death screen in response to StateManager state changes.
/// </summary>
public class DeathScreen : MonoBehaviour
{
    [SerializeField] private Canvas deathScreenCanvas;
    [SerializeField] private GameObject deathScreenPanel;

    [Tooltip("CanvasGroup on the panel, used to fade it in. Leave empty for no fade.")]
    [SerializeField] private CanvasGroup deathScreenGroup;

    [Tooltip("Seconds the panel takes to fade in. Uses unscaled time because the game is frozen on death.")]
    [SerializeField] private float fadeInDuration = 0.2f;

    [Tooltip("The Restart action from InputSystem_Actions (keyboard + gamepad).")]
    [SerializeField] private InputActionReference restartAction;

    private Coroutine fadeRoutine;
    private bool fadeFinished;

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

        StopFade();

        if (restartAction != null)
        { restartAction.action.Disable(); }
    }

    private void Update()
    {
        if (StateManager.Instance == null
            || StateManager.Instance.GetCurrentState() != GameState.death)
        { return; }

        // Ignore restart until the panel has fully faded in, so a mashed key can't skip it.
        if (!fadeFinished)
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
        StopFade();

        if (deathScreenPanel != null)
        { deathScreenPanel.SetActive(visible); }

        if (deathScreenGroup != null)
        { deathScreenGroup.alpha = 0f; }

        if (!visible)
        { return; }

        if (deathScreenGroup == null || fadeInDuration <= 0f)
        {
            if (deathScreenGroup != null)
            { deathScreenGroup.alpha = 1f; }
            fadeFinished = true;
            return;
        }

        fadeRoutine = StartCoroutine(FadeIn());
    }

    private void StopFade()
    {
        if (fadeRoutine != null)
        {
            StopCoroutine(fadeRoutine);
            fadeRoutine = null;
        }
        fadeFinished = false;
    }

    /// <summary>
    /// Fades the panel from transparent to opaque. Unscaled time, since timeScale is 0 on death.
    /// </summary>
    private IEnumerator FadeIn()
    {
        float elapsed = 0f;
        while (elapsed < fadeInDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            deathScreenGroup.alpha = Mathf.Clamp01(elapsed / fadeInDuration);
            yield return null;
        }

        deathScreenGroup.alpha = 1f;
        fadeRoutine = null;
        fadeFinished = true;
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

    public void OnMainMenuPressed()
    {
        if (GameManager.Instance != null)
        { GameManager.Instance.ReturnToMainMenu(); }
    }

}
