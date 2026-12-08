using UnityEngine;

/// <summary>
/// An enum represents the different states of the game
/// </summary>
public enum GameState
{
    mainMenu,
    pause,
    tutorial,
    loading,
    inPlay,
    win,
    death,
    restart,
    // Added last so the values above keep their numbers in anything already serialized
    cardReward,
}
