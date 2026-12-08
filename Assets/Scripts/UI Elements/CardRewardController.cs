using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Canvas))]
public class CardRewardController : MonoBehaviour
{
    [SerializeField] private Canvas cardRewardScreen;
    [SerializeField] private PlayerDeck playerDeck;
    [SerializeField] private GameObject[] cardSlots;
    [SerializeField] private GameObject tooltipPanel;
    [SerializeField] private TMP_Text tooltipText;

    private List<TarotCard> currentSelection;
    private bool isEnabled = false;

    private void Awake()
    {
        currentSelection = new List<TarotCard>();
        cardRewardScreen = GetComponent<Canvas>();
    }
    private void Start()
    {
        Deactivate();
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.T))
        {
            if (isEnabled)
            {
                Deactivate();
            }
            else
            {
                Activate();
            }
        }
    }

    /// <summary>
    /// Activate the card reward screen and select tarot cards at random
    /// for the player to choose from
    /// </summary>  
    public void Activate()
    {
        cardRewardScreen.enabled = true;
        isEnabled = true;

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        // select cards
        PopulateCards();
    }

    /// <summary>
    /// Deactivate the card reward screen and clear the current selection of tarot cards
    /// </summary>  
    public void Deactivate()
    {
        cardRewardScreen.enabled = false;
        isEnabled = false;

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        currentSelection.Clear();
        HideTooltip();
    }

    /// <summary>
    /// Shows the tooltip for the card in the given slot.
    /// </summary>
    /// <param name="slotIndex"></param>
    public void ShowTooltip(int slotIndex)
    {
        if (slotIndex >= currentSelection.Count)
        {
            return;
        }

        tooltipText.SetText(currentSelection[slotIndex].CardDescription);
        tooltipPanel.SetActive(true);
    }

    /// <summary>
    /// Hides the card tooltip.
    /// </summary>
    public void HideTooltip()
    {
        tooltipPanel.SetActive(false);
    }

    /// <summary>
    /// Use CardPool to randomly select tarot cards and display them acccordingly
    /// </summary>  
    private void PopulateCards()
    {
        currentSelection = CardPool.Instance.DrawSelection(playerDeck);

        for (int i = 0; i < cardSlots.Length; i++)
        {
            bool hasCard = i < currentSelection.Count;
            cardSlots[i].SetActive(hasCard);
            if (!hasCard)
            {
                continue;
            }

            TarotCard card = currentSelection[i];
            cardSlots[i].GetComponent<Image>().sprite = card.CardArt;
            cardSlots[i].GetComponentInChildren<TMP_Text>().SetText(card.CardName);
        }
    }
}
