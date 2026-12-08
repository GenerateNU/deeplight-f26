using System;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// Relays pointer hover and UI selection on one card reward slot, so CardRewardController can show
/// that card's tooltip. Added to each slot at runtime by CardRewardController.
/// </summary>
public class CardSlotHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler, IMoveHandler
{
    /// <summary>The slot's index in CardRewardController's card slots</summary>
    public int Index { get; set; }

    /// <summary>Raised when the mouse moves onto this slot</summary>
    public event Action<int> PointerEntered;

    /// <summary>Raised when the mouse moves off this slot</summary>
    public event Action<int> PointerExited;

    /// <summary>Raised when this slot is selected (gamepad / keyboard navigation, or a click)</summary>
    public event Action<int> Selected;

    /// <summary>Raised when this slot stops being selected</summary>
    public event Action<int> Deselected;

    public void OnPointerEnter(PointerEventData eventData) => PointerEntered?.Invoke(Index);

    public void OnPointerExit(PointerEventData eventData) => PointerExited?.Invoke(Index);

    public void OnSelect(BaseEventData eventData) => Selected?.Invoke(Index);

    public void OnDeselect(BaseEventData eventData) => Deselected?.Invoke(Index);

    /// <summary>
    /// Raised when a gamepad / keyboard navigation input arrives while this slot is selected,
    /// just before the selection moves on
    /// </summary>
    public event Action<int> Navigated;

    public void OnMove(AxisEventData eventData) => Navigated?.Invoke(Index);
}
