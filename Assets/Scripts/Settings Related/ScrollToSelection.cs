using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Keeps the keyboard/controller selection inside the visible part of a ScrollRect.
///
/// Unity's ScrollRect does not do this on its own: navigating down with a gamepad moves the
/// selection onto controls that are scrolled off screen while the view stays put. Put this on
/// the same object as the ScrollRect.
///
/// It only recalculates when the selection changes, so scrolling with the mouse wheel or the
/// scrollbar is never fought over while a control happens to be selected.
/// </summary>
[RequireComponent(typeof(ScrollRect))]
public class ScrollToSelection : MonoBehaviour
{
    [Tooltip("Extra margin kept between the selected control and the edge of the viewport.")]
    [SerializeField] private float padding = 24f;

    [Tooltip("How quickly the view catches up. 0 snaps instantly.")]
    [SerializeField] private float smoothing = 14f;

    private ScrollRect scrollRect;
    private RectTransform viewport;
    private RectTransform content;

    private GameObject lastSelected;
    private float targetNormalized = -1f;

    private void Awake()
    {
        scrollRect = GetComponent<ScrollRect>();
        viewport = scrollRect.viewport != null ? scrollRect.viewport : (RectTransform)transform;
        content = scrollRect.content;

        if (content == null)
        { Debug.LogError("[ScrollToSelection] The ScrollRect has no Content assigned.", this); }
    }

    private void Update()
    {
        if (content == null || EventSystem.current == null)
            return;

        GameObject selected = EventSystem.current.currentSelectedGameObject;

        if (selected != lastSelected)
        {
            lastSelected = selected;

            bool isOurs = selected != null && selected.transform.IsChildOf(content);
            targetNormalized = isOurs ? CalculateNormalizedPosition((RectTransform)selected.transform) : -1f;
        }

        if (targetNormalized < 0f)
            return;

        // Unscaled, because the settings screen can be open while paused at timeScale 0.
        float current = scrollRect.verticalNormalizedPosition;
        float next = smoothing <= 0f
            ? targetNormalized
            : Mathf.Lerp(current, targetNormalized, 1f - Mathf.Exp(-smoothing * Time.unscaledDeltaTime));

        scrollRect.verticalNormalizedPosition = next;

        // Stop steering once we have arrived, so the player can scroll freely again.
        if (Mathf.Abs(next - targetNormalized) < 0.001f)
        {
            scrollRect.verticalNormalizedPosition = targetNormalized;
            targetNormalized = -1f;
        }
    }

    /// <summary>
    /// Works out the vertical normalized position that brings the given rect just inside the
    /// viewport. Returns the current position when nothing needs to move.
    /// </summary>
    private float CalculateNormalizedPosition(RectTransform target)
    {
        float contentHeight = content.rect.height;
        float viewportHeight = viewport.rect.height;
        float scrollableHeight = contentHeight - viewportHeight;

        // Nothing to scroll: the content fits.
        if (scrollableHeight <= 0f)
            return scrollRect.verticalNormalizedPosition;

        // Content's pivot sits at its top edge, so local y runs negative downwards.
        Vector2 local = content.InverseTransformPoint(target.position);
        float targetTop = -(local.y + target.rect.height * (1f - target.pivot.y));
        float targetBottom = targetTop + target.rect.height;

        // How far down the content the viewport currently starts.
        float viewTop = (1f - scrollRect.verticalNormalizedPosition) * scrollableHeight;
        float viewBottom = viewTop + viewportHeight;

        float newViewTop = viewTop;

        if (targetTop - padding < viewTop)
        { newViewTop = targetTop - padding; }
        else if (targetBottom + padding > viewBottom)
        { newViewTop = targetBottom + padding - viewportHeight; }

        newViewTop = Mathf.Clamp(newViewTop, 0f, scrollableHeight);

        return 1f - newViewTop / scrollableHeight;
    }
}
