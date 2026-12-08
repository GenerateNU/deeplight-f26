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

        currentSelection.Clear();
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
