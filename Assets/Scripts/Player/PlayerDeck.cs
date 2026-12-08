using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The player's tarot cards for the current run. Builds the TarotContext the cards need, applies
/// each card as it's added, and removes every card's effect as soon as the run ends (death, win,
/// restart, or returning to the main menu), before the gameplay scene unloads.
///
/// Lives on the root of the Player prefab, next to StatHandler and PlayerShootProjectile.
/// Cards placed in the list in the Inspector are applied on Start, which is handy for testing.
/// </summary>
[RequireComponent(typeof(StatHandler))]
public class PlayerDeck : MonoBehaviour
{
    [Header("Deck")]
    [SerializeField] private List<TarotCard> playerCards = new List<TarotCard>();

    private TarotContext context;

    // Cards are only applied once Start has run, so StatHandler and the rest of the player are
    // set up first. Cards added before then are applied by Start along with the Inspector ones.
    private bool hasStarted;

    // ----------------------------------- UNITY DEFAULTS ---------------------------------------//

    /// <summary>
    /// Builds the context every card is applied with, from the components on this player
    /// </summary>
    private void Awake()
    {
        PlayerShootProjectile shooter = GetComponent<PlayerShootProjectile>();

        context = new TarotContext
        {
            Player = gameObject,
            StatsHandler = GetComponent<StatHandler>(),
            PlayerProjectilePrefab = shooter != null ? shooter.GetPlayerProjectile() : null,
        };
    }

    /// <summary>
    /// Applies any cards already in the deck (e.g. ones placed in the Inspector for testing)
    /// </summary>
    private void Start()
    {
        hasStarted = true;

        foreach (TarotCard card in playerCards)
        {
            ApplyCard(card);
        }
    }

    private void OnEnable()
    {
        StateManager.OnStateChanged += HandleStateChanged;
    }

    private void OnDisable()
    {
        StateManager.OnStateChanged -= HandleStateChanged;
    }

    /// <summary>
    /// Fallback for scenes with no StateManager (e.g. test scenes): removes the cards when the
    /// player is destroyed. In a real run they are already gone by then (see HandleStateChanged),
    /// so this does nothing
    /// </summary>
    private void OnDestroy()
    {
        RemoveAllCards();
    }

    /// <summary>
    /// Removes every card's effect as soon as the run ends: on death, win, returning to the main
    /// menu, or restarting (which goes through loading). This runs before the scene unloads, while
    /// the player, its StatHandler and the cards' coroutines are all still alive. Cards are
    /// ScriptableObjects subscribed to static events, so without this they would keep firing in
    /// the next run with this run's player.
    /// </summary>
    /// <param name="state">The state the game just entered</param>
    private void HandleStateChanged(GameState state)
    {
        switch (state)
        {
            case GameState.death:
            case GameState.win:
            case GameState.mainMenu:
            case GameState.loading:
                RemoveAllCards();
                break;
        }
    }

    // ---------------------------------------- DECK ----------------------------------------//

    /// <summary>Stores the card and applies its effect.</summary>
    public void AddCard(TarotCard card)
    {
        if (card == null)
        {
            Debug.LogError("PlayerDeck.AddCard: card is null.", this);
            return;
        }

        if (Owns(card))
        {
            Debug.LogError("Player already has " + card.CardName + ", cannot add to deck.", this);
            return;
        }

        playerCards.Add(card);

        if (hasStarted)
        {
            ApplyCard(card);
        }
    }

    /// <summary>True if the player already owns this card.</summary>
    public bool Owns(TarotCard card)
    {
        return playerCards.Contains(card); // equality check based on card name
    }

    /// <summary>The cards the player owns this run.</summary>
    public IReadOnlyList<TarotCard> Cards => playerCards;

    /// <summary>Removes every card's effect and empties the deck. Call when the run ends.</summary>
    public void EndRun()
    {
        RemoveAllCards();
    }

    /// <summary>
    /// Applies one card with this player's context
    /// </summary>
    /// <param name="card">The card to apply</param>
    private void ApplyCard(TarotCard card)
    {
        if (card == null)
        {
            return;
        }

        card.ApplyTarotCard(context);
    }

    /// <summary>
    /// Removes every card's effect and empties the deck. Each removal is isolated, so one card
    /// throwing (e.g. touching something already destroyed on scene unload) can't leave the
    /// remaining cards subscribed.
    /// </summary>
    private void RemoveAllCards()
    {
        if (hasStarted)
        {
            foreach (TarotCard card in playerCards)
            {
                if (card == null)
                {
                    continue;
                }

                try
                {
                    card.RemoveTarotCard();
                }
                catch (Exception e)
                {
                    Debug.LogException(e, this);
                }
            }
        }

        playerCards.Clear();
    }
}
