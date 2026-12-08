using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Asset holding every possible tarot card implementation. Lives in Resources so it can be
/// reached from anywhere, and persists across scenes because it's an asset.
/// </summary>
[CreateAssetMenu(fileName = "CardPool", menuName = "Tarot/Card Pool")]
public class CardPool : ScriptableObject
{
    public bool excludeFromPlayerDeck = true;
    public int cardSelectionSize = 3;

    [Header("RNG")]
    [SerializeField] private RngStreamsConfig rngConfig;

    [Header("Tarot Card Rarity Weights")]
    [SerializeField] private float commonWeight = 10;
    [SerializeField] private float rareWeight = 3.5f;
    [SerializeField] private float epicWeight = 1;


    /// <summary>
    /// The TarotCards stream from the run's RNG config, used for every card draw.
    /// </summary>
    private RngStream LootRng => rngConfig.Get(RngStreamsConfig.RngStreamType.TarotCards);
    private static CardPool instance;

    public static CardPool Instance
    {
        get
        {
            if (instance == null)
            {
                instance = Resources.Load<CardPool>("CardPool");
                if (instance == null)
                {
                    Debug.LogError("No CardPool asset found at Resources/CardPool.");
                }
            }
            return instance;
        }
    }

    [Header("Card Pool")]
    [SerializeField] private List<TarotCard> cards = new List<TarotCard>();

    /// <summary>
    /// Returns a list of all available cards
    /// </summary>
    public List<TarotCard> GetAllCards() => cards;

    /// <summary>
    /// Returns one selection of cards from the pool based on the selection size, weighted card rarity 
    /// and exclusion setting
    /// </summary>    
    public List<TarotCard> DrawSelection(PlayerDeck playerDeck)
    {
        List<TarotCard> eligible = new List<TarotCard>();

        if (excludeFromPlayerDeck && playerDeck == null)
        {
            Debug.LogError("CardPool.DrawSelection: no PlayerDeck given, so owned cards can't be excluded.");
            return eligible;
        }

        foreach (TarotCard card in cards)
        {
            if (!excludeFromPlayerDeck || !playerDeck.Owns(card))
            {
                eligible.Add(card);
            }
        }

        int numCards = Mathf.Min(cardSelectionSize, eligible.Count);
        List<TarotCard> selection = new List<TarotCard>(numCards);

        for (int i = 0; i < numCards; i++)
        {
            float totalWeight = 0f;

            foreach (TarotCard card in eligible)
            {
                totalWeight += GetCardWeight(card.Rarity);
            }

            if (totalWeight <= 0f)
            {
                Debug.LogWarning("CardPool.DrawSelection: Every remaining card has weight 0!");
                break;
            }

            float roll = LootRng.Value() * totalWeight;

            int index = eligible.Count - 1; // fall back option

            for (int j = 0; j < eligible.Count; j++)
            {
                roll -= GetCardWeight(eligible[j].Rarity); // want to end up going below 0

                if (roll < 0f)
                {
                    index = j;
                    break;
                }
            }

            selection.Add(eligible[index]);
            eligible.RemoveAt(index); // no duplicates
        }

        return selection;
    }

    /// <summary>
    /// Returns the weight for a tarot card depending on it's rarity. 
    /// </summary>
    /// <param name="rarity">The tarot card's rarity.</param>
    /// <returns>The tarot card's weight.</returns>
    private float GetCardWeight(TarotCard.CardRarity rarity)
    {
        switch (rarity)
        {
            case TarotCard.CardRarity.Common:
                return Mathf.Max(0f, commonWeight);

            case TarotCard.CardRarity.Rare:
                return Mathf.Max(0f, rareWeight);

            case TarotCard.CardRarity.Epic:
                return Mathf.Max(0f, epicWeight);

            default:
                return 0f;
        }
    }
}
