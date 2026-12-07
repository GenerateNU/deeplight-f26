using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// A slider paired with a number input field, kept in sync in both directions. Assign both in
/// the inspector, then call Init once from the settings menu.
///
/// Not a MonoBehaviour - it is a serialisable field inside SettingsMenu, so one inspector entry
/// covers both controls.
/// </summary>
[Serializable]
public class SliderFieldBinding
{
    [SerializeField] private Slider slider;
    [Tooltip("Optional. Without it the slider works on its own.")]
    [SerializeField] private TMP_InputField field;
    [Tooltip("Decimal places shown in the input field. Use 0 for integer settings.")]
    [SerializeField] private int decimals = 1;
    [Tooltip("Optional suffix shown in the field, e.g. \"%\" or \" fps\".")]
    [SerializeField] private string suffix = "";

    private Action<float> onChanged;
    private float min;
    private float max;

    /// <summary>Set while pushing a value in, so the UI callbacks do not loop back round.</summary>
    private bool suppressCallbacks;

    /// <summary>
    /// Wires up both controls. Safe to call more than once; listeners are cleared first.
    /// </summary>
    /// <param name="minValue">Lowest allowed value.</param>
    /// <param name="maxValue">Highest allowed value.</param>
    /// <param name="value">Starting value.</param>
    /// <param name="wholeNumbers">Whether the slider snaps to integers.</param>
    /// <param name="changed">Called with the new value whenever the player changes it.</param>
    public void Init(float minValue, float maxValue, float value, bool wholeNumbers, Action<float> changed)
    {
        min = minValue;
        max = maxValue;
        onChanged = changed;

        if (slider == null)
        {
            Debug.LogError("[SliderFieldBinding] No slider assigned.");
            return;
        }

        slider.onValueChanged.RemoveListener(HandleSliderChanged);
        slider.wholeNumbers = wholeNumbers;
        slider.minValue = min;
        slider.maxValue = max;
        slider.onValueChanged.AddListener(HandleSliderChanged);

        if (field != null)
        {
            field.onEndEdit.RemoveListener(HandleFieldSubmitted);
            field.contentType = decimals > 0
                ? TMP_InputField.ContentType.DecimalNumber
                : TMP_InputField.ContentType.IntegerNumber;
            field.onEndEdit.AddListener(HandleFieldSubmitted);
        }

        SetValue(value);
    }

    /// <summary>
    /// Pushes a value into both controls without firing the change callback. Used when the
    /// settings menu opens, and after a reset to defaults.
    /// </summary>
    public void SetValue(float value)
    {
        value = Mathf.Clamp(value, min, max);

        suppressCallbacks = true;

        if (slider != null)
        { slider.value = value; }

        WriteField(value);

        suppressCallbacks = false;
    }

    /// <summary>Replaces the field text with a label instead of a number (used by the frame cap's Unlimited).</summary>
    public void SetFieldLabel(string text)
    {
        if (field == null)
            return;
    
        suppressCallbacks = true;
        // Labels are not numbers, and a numeric content type can strip the text.
        field.contentType = TMP_InputField.ContentType.Standard;
        field.text = text;
        suppressCallbacks = false;
    }

    /// <summary>Makes the input field read-only, for sliders whose value is an index rather than a number.</summary>
    public void SetFieldInteractable(bool interactable)
    {
        if (field != null)
        { field.interactable = interactable; }
    }

    private void HandleSliderChanged(float value)
    {
        if (suppressCallbacks)
            return;

        WriteField(value);
        onChanged?.Invoke(value);
    }

    private void HandleFieldSubmitted(string text)
    {
        if (suppressCallbacks)
            return;

        // An unparseable entry snaps back to the slider's current value rather than to zero,
        // so a stray keystroke cannot wipe the setting.
        if (!float.TryParse(text, out float parsed))
        {
            SetValue(slider != null ? slider.value : min);
            return;
        }

        parsed = Mathf.Clamp(parsed, min, max);
        if (slider != null && slider.wholeNumbers)
        { parsed = Mathf.Round(parsed); }

        SetValue(parsed);
        onChanged?.Invoke(parsed);
    }

    private void WriteField(float value)
    {
        if (field == null)
            return;

        field.text = value.ToString("F" + Mathf.Max(0, decimals)) + suffix;
    }
}
