using TMPro;
using UnityEngine;

/// <summary>
/// The Show Framerate readout. Lives on the persistent canvas so it survives scene loads, and
/// turns itself on and off in response to the setting rather than being poked by the menu.
/// </summary>
public class FramerateCounter : MonoBehaviour
{
    [SerializeField] private TMP_Text label;
    [Tooltip("How often the number on screen updates. Updating every frame makes it unreadable.")]
    [SerializeField] private float refreshInterval = 0.25f;
    [Tooltip("Weight of the newest sample. Lower is smoother, higher reacts faster.")]
    [SerializeField, Range(0.01f, 1f)] private float smoothing = 0.1f;

    private float averageDeltaTime;
    private float timeUntilRefresh;
    private bool showing;

    private void Awake()
    {
        if (label == null)
        { label = GetComponent<TMP_Text>(); }

        averageDeltaTime = Time.unscaledDeltaTime;
        SetVisible(false);
    }

    private void OnEnable()
    {
        SettingsManager.OnSettingsChanged += HandleSettingsChanged;

        if (SettingsManager.Instance != null)
        { HandleSettingsChanged(SettingsManager.Instance.Current); }
    }

    private void OnDisable()
    {
        SettingsManager.OnSettingsChanged -= HandleSettingsChanged;
    }

    private void Update()
    {
        // The component stays enabled even when hidden, so it keeps receiving settings changes.
        if (!showing)
            return;

        // Unscaled throughout, so the reading stays correct while paused at timeScale 0.
        averageDeltaTime = Mathf.Lerp(averageDeltaTime, Time.unscaledDeltaTime, smoothing);

        timeUntilRefresh -= Time.unscaledDeltaTime;
        if (timeUntilRefresh > 0f)
            return;

        timeUntilRefresh = refreshInterval;

        if (label != null && averageDeltaTime > 0f)
        { label.text = Mathf.RoundToInt(1f / averageDeltaTime) + " fps"; }
    }

    private void HandleSettingsChanged(GameSettings settings)
    {
        SetVisible(settings.showFramerate);
    }

    private void SetVisible(bool visible)
    {
        showing = visible;

        if (label != null)
        { label.enabled = visible; }

        if (visible)
        {
            // Reset the average so a long stretch of being hidden does not show a stale number.
            averageDeltaTime = Time.unscaledDeltaTime;
            timeUntilRefresh = 0f;
        }
    }
}
