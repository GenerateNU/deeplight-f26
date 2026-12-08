using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// <summary>
/// The tarot card reward screen. When the player clears a room of enemies, GameManager raises
/// OnRoomRewardEarned; after a short delay this freezes the run, plays the reward jingle and offers
/// a selection of cards from the CardPool. Picking a card adds it to the player's deck; the player
/// can also skip. Either way the room's doors unlock once the screen closes.
///
/// Each card slot needs an Image (the card art), a Button, and a child named CardTitle holding TMP
/// text (drawn on the art's nameplate). A card's description shows in a tooltip: it follows the
/// mouse while a card is hovered, and sits under the selected card when using a gamepad/keyboard.
/// </summary>
[RequireComponent(typeof(Canvas))]
public class CardRewardController : MonoBehaviour
{
    private const string TitleChildName = "CardTitle";

    [Tooltip("Found automatically if left empty")]
    [SerializeField] private PlayerDeck playerDeck;
    [SerializeField] private GameObject[] cardSlots;
    [SerializeField] private Button skipButton;

    [Header("Timing")]
    [Tooltip("Seconds between the last enemy dying and the screen opening. Uses game time, so " +
             "pausing during the delay holds it")]
    [SerializeField, Min(0f)] private float revealDelay = 2f;

    [Header("Tooltip")]
    [Tooltip("Panel showing the hovered/selected card's description (the name is already on the " +
             "card). Must not be a raycast target, or it would steal the hover from the card under it")]
    [SerializeField] private RectTransform tooltip;
    [SerializeField] private TMP_Text tooltipDescription;
    [Tooltip("Offset from the cursor, in reference pixels (x right, y up)")]
    [SerializeField] private Vector2 tooltipCursorOffset = new Vector2(24f, -24f);
    [Tooltip("Gap between a selected card's bottom edge and the tooltip, in reference pixels")]
    [SerializeField] private float tooltipCardGap = 12f;
    [Tooltip("Closest the tooltip may get to the screen edge, in reference pixels")]
    [SerializeField] private float tooltipEdgePadding = 16f;

    // Per-slot components, cached in Awake
    private Image[] slotArt;
    private TMP_Text[] slotTitles;
    private RectTransform[] slotRects;

    // The Canvas on this object (required); hidden and shown to close and open the screen
    private Canvas cardRewardScreen;

    // Reused by PlaceTooltipUnderCard so moving the selection doesn't allocate
    private readonly Vector3[] cardCorners = new Vector3[4];

    // Which slot the mouse is over / which is selected, or -1. Hover wins over selection
    private int hoveredSlot = -1;
    private int selectedSlot = -1;

    // True once the player navigates with a gamepad/keyboard; only then does the selected card
    // show its tooltip. The selection made when the screen opens (or by a click) doesn't count,
    // so mouse players only ever see the tooltip while hovering. Moving onto a card with the
    // mouse switches back to hover-only
    private bool usingNavigation;

    private List<TarotCard> currentSelection = new List<TarotCard>();

    // Unlocks the cleared room's doors. Must be called exactly once per reward, however it ends
    private Action pendingOnResolved;

    // True from the moment a reward is earned until the screen closes (covers the reveal delay)
    private bool rewardInProgress;
    private bool isOpen;

    // ----------------------------------- UNITY DEFAULTS ---------------------------------------//

    private void Awake()
    {
        cardRewardScreen = GetComponent<Canvas>();
        CacheSlots();

        if (skipButton != null)
        {
            skipButton.onClick.AddListener(Skip);
        }
        else
        {
            Debug.LogWarning("CardRewardController: no skip button assigned.", this);
        }

        Hide();
    }

    private void OnEnable()
    {
        GameManager.OnRoomRewardEarned += HandleRewardEarned;
    }

    private void OnDisable()
    {
        GameManager.OnRoomRewardEarned -= HandleRewardEarned;
    }

    /// <summary>
    /// Keeps the tooltip on the cursor while a card is hovered, and gives gamepad / keyboard
    /// players a starting selection on their first navigation press.
    /// DEBUG (editor only): T opens the screen right away (no doors are waiting on it)
    /// </summary>
    private void Update()
    {
        if (isOpen)
        {
            SelectFirstCardOnNavigate();

            if (hoveredSlot >= 0)
            {
                PlaceTooltipAtCursor();
            }
        }

#if UNITY_EDITOR
        if (Input.GetKeyDown(KeyCode.T) && !rewardInProgress)
        {
            HandleRewardEarned(null);
        }
#endif
    }

    // ---------------------------------------- FLOW ----------------------------------------//

    /// <summary>
    /// Runs when the player clears a room of enemies. Waits out the reveal delay, then opens
    /// </summary>
    /// <param name="onResolved">Unlocks the room's doors; called once the screen closes</param>
    private void HandleRewardEarned(Action onResolved)
    {
        // Shouldn't happen (the doors are locked until this one resolves), but never leave a
        // room locked forever
        if (rewardInProgress)
        {
            onResolved?.Invoke();
            return;
        }

        rewardInProgress = true;
        pendingOnResolved = onResolved;
        StartCoroutine(RevealAfterDelay());
    }

    /// <summary>
    /// Waits for the reveal delay, freezes the run and shows the cards. If no run is in play by
    /// then (e.g. the player died) or there are no cards left to offer, it resolves without opening
    /// </summary>
    private IEnumerator RevealAfterDelay()
    {
        if (revealDelay > 0f)
        {
            yield return new WaitForSeconds(revealDelay);
        }

        if (playerDeck == null)
        {
            playerDeck = FindAnyObjectByType<PlayerDeck>();
        }

        if (playerDeck == null)
        {
            Debug.LogError("CardRewardController: no PlayerDeck found, skipping the reward.", this);
            Resolve();
            yield break;
        }

        // Freeze the run first, so nothing is drawn if the player died during the delay.
        // With no GameManager (test scenes) the screen still opens, just without freezing.
        if (GameManager.Instance != null && !GameManager.Instance.OpenCardReward())
        {
            Resolve();
            yield break;
        }

        currentSelection = CardPool.Instance.DrawSelection(playerDeck);

        // Every card is owned already: nothing to offer
        if (currentSelection.Count == 0)
        {
            GameManager.Instance?.CloseCardReward();
            Resolve();
            yield break;
        }

        Show();
    }

    /// <summary>
    /// Hook for each card's button. Adds the card to the player's deck and closes the screen
    /// </summary>
    /// <param name="index">The slot that was clicked</param>
    public void ChooseCard(int index)
    {
        if (!isOpen || index < 0 || index >= currentSelection.Count)
        {
            return;
        }

        playerDeck.AddCard(currentSelection[index]);
        Close();
    }

    /// <summary>
    /// Hook for the skip button. Closes the screen without taking a card
    /// </summary>
    public void Skip()
    {
        if (!isOpen)
        {
            return;
        }

        Close();
    }

    /// <summary>
    /// Hides the screen, resumes the run and unlocks the room's doors
    /// </summary>
    private void Close()
    {
        Hide();
        GameManager.Instance?.CloseCardReward();
        Resolve();
    }

    /// <summary>
    /// Ends the current reward and calls its callback (unlocking the doors) once
    /// </summary>
    private void Resolve()
    {
        Action callback = pendingOnResolved;
        pendingOnResolved = null;
        rewardInProgress = false;

        callback?.Invoke();
    }

    // ---------------------------------------- DISPLAY ----------------------------------------//

    /// <summary>
    /// Fills the slots with the current selection, shows the screen and plays the jingle
    /// </summary>
    private void Show()
    {
        PopulateCards();

        cardRewardScreen.enabled = true;
        isOpen = true;

        AudioManager.Instance?.PlayCardReward();

        // Nothing is selected on open: a selected Button is tinted like a hovered one, so
        // pre-selecting a card made it look hovered for mouse players. The first gamepad /
        // keyboard direction press selects the first card instead (see SelectFirstCardOnNavigate)
    }

    /// <summary>
    /// While the screen is open with nothing selected, the first UI navigation press (gamepad
    /// stick/d-pad, arrow keys) selects the first card, so gamepad players get a starting point
    /// without the card looking hovered to mouse players
    /// </summary>
    private void SelectFirstCardOnNavigate()
    {
        EventSystem eventSystem = EventSystem.current;
        if (eventSystem == null || eventSystem.currentSelectedGameObject != null || cardSlots.Length == 0)
        {
            return;
        }

        InputSystemUIInputModule module = eventSystem.currentInputModule as InputSystemUIInputModule;
        if (module == null || module.move == null || module.move.action == null ||
            !module.move.action.WasPressedThisFrame())
        {
            return;
        }

        usingNavigation = true; // so the newly selected card shows its tooltip
        eventSystem.SetSelectedGameObject(cardSlots[0]);
    }

    /// <summary>
    /// Hides the screen and clears the selection. Deselects the UI so a gamepad's submit button
    /// doesn't press a hidden card during gameplay
    /// </summary>
    private void Hide()
    {
        cardRewardScreen.enabled = false;
        isOpen = false;
        currentSelection.Clear();

        if (EventSystem.current != null)
        {
            EventSystem.current.SetSelectedGameObject(null);
        }

        hoveredSlot = -1;
        selectedSlot = -1;
        usingNavigation = false;
        RefreshTooltip();
    }

    /// <summary>
    /// Shows each drawn card in a slot, and hides slots left over when fewer cards were drawn
    /// </summary>
    private void PopulateCards()
    {
        for (int i = 0; i < cardSlots.Length; i++)
        {
            bool hasCard = i < currentSelection.Count;
            cardSlots[i].SetActive(hasCard);
            if (!hasCard)
            {
                continue;
            }

            TarotCard card = currentSelection[i];

            if (slotArt[i] != null)
            {
                slotArt[i].sprite = card.CardArt;
            }
            if (slotTitles[i] != null)
            {
                slotTitles[i].SetText(card.CardName);
            }
        }
    }

    // ---------------------------------------- TOOLTIP ----------------------------------------//

    private void HandleSlotPointerEntered(int index)
    {
        hoveredSlot = index;
        usingNavigation = false;
        RefreshTooltip();
    }

    private void HandleSlotNavigated(int index)
    {
        usingNavigation = true;
        RefreshTooltip();
    }

    private void HandleSlotPointerExited(int index)
    {
        if (hoveredSlot == index)
        {
            hoveredSlot = -1;
        }
        RefreshTooltip();
    }

    private void HandleSlotSelected(int index)
    {
        selectedSlot = index;
        RefreshTooltip();
    }

    private void HandleSlotDeselected(int index)
    {
        if (selectedSlot == index)
        {
            selectedSlot = -1;
        }
        RefreshTooltip();
    }

    /// <summary>
    /// Shows the tooltip for the hovered card (on the cursor), else, while navigating with a
    /// gamepad/keyboard, the selected card (under it), else hides it
    /// </summary>
    private void RefreshTooltip()
    {
        if (tooltip == null)
        {
            return;
        }

        int slot = hoveredSlot >= 0 ? hoveredSlot : (usingNavigation ? selectedSlot : -1);
        bool show = isOpen && slot >= 0 && slot < currentSelection.Count;
        tooltip.gameObject.SetActive(show);
        if (!show)
        {
            return;
        }

        TarotCard card = currentSelection[slot];
        if (tooltipDescription != null)
        {
            tooltipDescription.SetText(card.CardDescription);
        }

        if (hoveredSlot >= 0)
        {
            PlaceTooltipAtCursor();
        }
        else
        {
            PlaceTooltipUnderCard(slot);
        }
    }

    /// <summary>
    /// Puts the tooltip's top-left corner just below-right of the mouse
    /// </summary>
    private void PlaceTooltipAtCursor()
    {
        Vector2 mouse = Mouse.current != null ? Mouse.current.position.ReadValue() : (Vector2)Input.mousePosition;

        tooltip.pivot = new Vector2(0f, 1f);
        PlaceTooltip(mouse + tooltipCursorOffset * cardRewardScreen.scaleFactor);
    }

    /// <summary>
    /// Hangs the tooltip centred under a card
    /// </summary>
    /// <param name="index">The card's slot</param>
    private void PlaceTooltipUnderCard(int index)
    {
        slotRects[index].GetWorldCorners(cardCorners); // 0 = bottom-left, 3 = bottom-right

        Vector2 bottomCentre = (cardCorners[0] + cardCorners[3]) * 0.5f;

        tooltip.pivot = new Vector2(0.5f, 1f);
        PlaceTooltip(bottomCentre + Vector2.down * (tooltipCardGap * cardRewardScreen.scaleFactor));
    }

    /// <summary>
    /// Moves the tooltip's pivot to a screen position, nudged so the whole panel stays on screen.
    /// The canvas is Screen Space - Overlay, so world positions are screen pixels
    /// </summary>
    /// <param name="screenPosition">Where the tooltip's pivot should go</param>
    private void PlaceTooltip(Vector2 screenPosition)
    {
        float scale = cardRewardScreen.scaleFactor;
        Vector2 size = tooltip.rect.size * scale;
        float pad = tooltipEdgePadding * scale;

        float left = screenPosition.x - tooltip.pivot.x * size.x;
        float bottom = screenPosition.y - tooltip.pivot.y * size.y;

        float shiftX = Mathf.Max(0f, pad - left) - Mathf.Max(0f, left + size.x - (Screen.width - pad));
        float shiftY = Mathf.Max(0f, pad - bottom) - Mathf.Max(0f, bottom + size.y - (Screen.height - pad));

        tooltip.position = screenPosition + new Vector2(shiftX, shiftY);
    }

    /// <summary>
    /// Finds each slot's art, title, description and button, and hooks each button to its slot
    /// </summary>
    private void CacheSlots()
    {
        int count = cardSlots.Length;
        slotArt = new Image[count];
        slotTitles = new TMP_Text[count];
        slotRects = new RectTransform[count];

        for (int i = 0; i < count; i++)
        {
            GameObject slot = cardSlots[i];
            slotArt[i] = slot.GetComponent<Image>();
            slotTitles[i] = FindChildText(slot, TitleChildName);
            Button button = slot.GetComponent<Button>();
            slotRects[i] = slot.GetComponent<RectTransform>();

            CardSlotHover hover = slot.GetComponent<CardSlotHover>();
            if (hover == null)
            {
                hover = slot.AddComponent<CardSlotHover>();
            }
            hover.Index = i;
            hover.PointerEntered += HandleSlotPointerEntered;
            hover.PointerExited += HandleSlotPointerExited;
            hover.Selected += HandleSlotSelected;
            hover.Deselected += HandleSlotDeselected;
            hover.Navigated += HandleSlotNavigated;

            if (button == null)
            {
                Debug.LogWarning($"CardRewardController: {slot.name} has no Button, so it can't be picked.", slot);
                continue;
            }

            int index = i; // captured per slot
            button.onClick.AddListener(() => ChooseCard(index));
        }
    }

    /// <summary>
    /// Gets the TMP text on a slot's direct child with the given name
    /// </summary>
    /// <returns>(TMP_Text) the text, or null (with a warning) if the child or text is missing</returns>
    private TMP_Text FindChildText(GameObject slot, string childName)
    {
        Transform child = slot.transform.Find(childName);
        TMP_Text text = child != null ? child.GetComponent<TMP_Text>() : null;

        if (text == null)
        {
            Debug.LogWarning($"CardRewardController: {slot.name} has no {childName} text.", slot);
        }

        return text;
    }
}
