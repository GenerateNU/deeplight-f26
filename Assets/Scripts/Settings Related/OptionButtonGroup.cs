using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// A row of buttons behaving as a radio group - exactly one is selected at a time. Used for the
/// quality presets, window mode and colorblind modes.
///
/// The selected button is tinted and made non-interactable, so it reads as the current state
/// rather than as something to press again. Put the buttons in the array in the same order as
/// the enum they map to, since the group reports the index.
/// </summary>
public class OptionButtonGroup : MonoBehaviour
{
    [Tooltip("In the same order as the values they represent.")]
    [SerializeField] private Button[] buttons;

    [Header("Appearance")]
    [SerializeField] private Color selectedColor = new Color(0.25f, 0.70f, 0.85f);
    [SerializeField] private Color normalColor = Color.white;
    [Tooltip("Leave the selected button clickable. Off by default so it reads as current state.")]
    [SerializeField] private bool selectedStaysInteractable = false;

    private Action<int> onSelected;
    private int selectedIndex = -1;

    /// <summary>The currently selected index, or -1 before Init.</summary>
    public int SelectedIndex => selectedIndex;

    /// <summary>
    /// Wires up the buttons. Safe to call more than once.
    /// </summary>
    /// <param name="startingIndex">Which option is selected on open.</param>
    /// <param name="selected">Called with the index the player picked.</param>
    public void Init(int startingIndex, Action<int> selected)
    {
        onSelected = selected;

        if (buttons == null || buttons.Length == 0)
        {
            Debug.LogError($"[OptionButtonGroup] '{name}' has no buttons assigned.", this);
            return;
        }

        for (int i = 0; i < buttons.Length; i++)
        {
            if (buttons[i] == null)
            {
                Debug.LogError($"[OptionButtonGroup] Button {i} on '{name}' is not assigned.", this);
                continue;
            }

            int index = i; // captured per iteration, otherwise every button reports the last index
            buttons[i].onClick.RemoveAllListeners();
            buttons[i].onClick.AddListener(() => Choose(index));
        }

        SetSelected(startingIndex);
    }

    /// <summary>
    /// Selects an option without firing the callback. Used when the menu opens or settings are reset.
    /// </summary>
    public void SetSelected(int index)
    {
        if (buttons == null || buttons.Length == 0)
            return;

        selectedIndex = Mathf.Clamp(index, 0, buttons.Length - 1);

        for (int i = 0; i < buttons.Length; i++)
        {
            if (buttons[i] == null)
                continue;

            bool isSelected = i == selectedIndex;

            if (buttons[i].targetGraphic != null)
            { buttons[i].targetGraphic.color = isSelected ? selectedColor : normalColor; }

            buttons[i].interactable = selectedStaysInteractable || !isSelected;
        }
    }

    private void Choose(int index)
    {
        if (index == selectedIndex)
            return;

        SetSelected(index);
        onSelected?.Invoke(index);
    }
}
