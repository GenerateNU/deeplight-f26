using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Plays the AudioManager's UI click sound when this Button is pressed (mouse or gamepad submit)
/// and its hover sound when the mouse moves onto it. Added to every Button automatically by
/// AudioManager on scene load, so it never needs to be placed by hand, except on Buttons
/// instantiated at runtime.
/// </summary>
[RequireComponent(typeof(Button))]
public class UIButtonSound : MonoBehaviour, IPointerEnterHandler
{
    private Button _button;

    private void Awake()
    {
        _button = GetComponent<Button>();
        // onClick only fires for interactable buttons, so disabled buttons stay silent
        _button.onClick.AddListener(HandleClick);
    }

    private void OnDestroy()
    {
        if (_button != null)
            _button.onClick.RemoveListener(HandleClick);
    }

    private static void HandleClick() => AudioManager.Instance?.PlayUIClick();

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (_button != null && _button.IsInteractable())
            AudioManager.Instance?.PlayUIHover();
    }
}
