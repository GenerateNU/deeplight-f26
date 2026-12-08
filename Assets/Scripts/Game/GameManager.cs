using System;
using UnityEngine;

/// <summary>
/// A class that manages and delegates state behavior to StateManager and updates MetaProgression
/// fields. Lives on a persistent bootstrap object alongside StateManager and MetaProgression, in
/// a small boot scene at build index 0 - if it sat in the main menu scene instead, the
/// SetState(mainMenu) call below would reload that scene and destroy this object on a loop.
/// </summary>
public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

    public StateManager stateManager;

    public PauseMenu pauseMenu;

    [SerializeField] private GameObject currentRoom;
    [SerializeField] private GameObject nextRoom;

    public static event Action<bool> OnRunEnded;
    public static event Action OnEnemyKilled;
    public static event Action OnRoomEntered;

    /// <summary>
    /// Raised when the player clears a room of enemies and earns a tarot card. The argument is a
    /// callback the listener (the card reward screen) must call once the player has picked or
    /// skipped a card, which unlocks the room's doors
    /// </summary>
    public static event Action<Action> OnRoomRewardEarned;

    // May need to adjust this for pausing on window close / alt-tab
    private GameState stateBeforePause;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);

        if (stateManager == null)
        { stateManager = GetComponent<StateManager>(); }
        if (stateManager == null)
        { Debug.LogError("[GameManager] StateManager must be on the same GameObject.", this); }

        if (pauseMenu == null)
        { pauseMenu = GetComponentInChildren<PauseMenu>(true); }
        if (pauseMenu == null)
        { Debug.LogError("[GameManager] PauseMenu must be on a child object of the GameManager.", this); }
    }

    private void OnEnable()
    {
        StateManager.OnLoadingFinished += FinishedLoading;
    }

    private void OnDisable()
    {
        StateManager.OnLoadingFinished -= FinishedLoading;
    }

    /// <summary>
    /// Start is called before the first frame update, sets the run state to the main menu.
    /// </summary>
    void Start()
    {
        if (Instance != this)
        {
            return;
        }
        // Direct SetState on boot: there is nothing to show a loading screen over yet.
        stateManager.SetState(GameState.mainMenu);
    }

    /// <summary>
    /// Update is called once per frame.
    /// </summary>
    void Update()
    {
        if (Instance != this)
        {
            return;
        }
    }

    // ---------------------------------------- Methods called by other scripts ------------------------------------------ //

    /// <summary>
    /// Starts the run after pressing the Main menu play button.
    /// </summary>
    public void StartRun()
    {
        if (stateManager.GetCurrentState() != GameState.mainMenu)
            return;
        Debug.Log("Starting new run");
        stateManager.LoadGameplay();
    }

    /// <summary>
    /// Starts the tutorial after pressing the tutorial button.
    /// </summary>
    public void StartTutorial()
    {
        if (stateManager.GetCurrentState() != GameState.mainMenu)
            return;
        Debug.Log("Starting tutorial");
        stateManager.SetState(GameState.tutorial);
    }

    /// <summary>
    /// Called when loading has finished. The destination comes from the load request, so going
    /// back to the menu lands in the menu instead of dropping into play.
    /// </summary>
    public void FinishedLoading()
    {
        stateManager.SetState(stateManager.StateAfterLoad);
    }

    /// <summary>
    /// Records which room the player is leaving and which one they are entering.
    /// Is called by a door between rooms.
    /// </summary>
    /// <param name="from">The room the player is leaving.</param>
    /// <param name="to">The room the player is entering.</param>
    public void SetUpRoomTransition(GameObject from, GameObject to)
    {
        currentRoom = from;
        nextRoom = to;
        NotifyRoomEntered();
    }

    /// <summary>
    /// Raises OnRoomEntered. Called by RoomEntryTrigger the first time the player walks into a room.
    /// Static so it works even when there is no GameManager in the scene (e.g. test scenes).
    /// </summary>
    public static void NotifyRoomEntered()
    {
        OnRoomEntered?.Invoke();
    }

    /// <summary>
    /// Asks for a tarot card reward for a cleared room. Called by RoomDoors when a room with
    /// enemies is cleared. Static so rooms work in scenes with no GameManager or reward screen.
    /// </summary>
    /// <param name="onResolved">Called once the player has picked or skipped a card</param>
    /// <returns>
    /// (bool) true if a listener took the reward and will call onResolved; false if nothing is
    /// listening or no run is in play, in which case the caller should carry on right away
    /// </returns>
    public static bool RequestRoomReward(Action onResolved)
    {
        if (OnRoomRewardEarned == null)
        {
            return false;
        }

        // e.g. the player died on the same frame as the last enemy
        if (StateManager.Instance != null && StateManager.Instance.GetCurrentState() != GameState.inPlay)
        {
            return false;
        }

        OnRoomRewardEarned.Invoke(onResolved);
        return true;
    }

    /// <summary>
    /// A method that is called when the player dies.
    /// Should be called by the player's health script.
    /// </summary>
    public void PlayerDied()
    {
        GameState s = stateManager.GetCurrentState();
        if (s != GameState.inPlay && s != GameState.tutorial)
        {
            return;
        }
        bool countsTowardMeta = s == GameState.inPlay;
        stateManager.SetState(GameState.death);
        if (countsTowardMeta)
        {
            OnRunEnded?.Invoke(false);
        }
    }

    /// <summary>
    /// A method that is called when the player defeats the game.
    /// Called by the final room's exit.
    /// </summary>
    public void PlayerWonGame()
    {
        if (stateManager.GetCurrentState() != GameState.inPlay)
        {
            return;
        }
        stateManager.SetState(GameState.win);
        OnRunEnded?.Invoke(true);
    }

    /// <summary>
    /// A method that is called when the player dies/wins the game and goes back to the menu.
    /// Goes through the loading state so the loading screen covers the scene swap.
    /// </summary>
    public void ReturnToMainMenu()
    {
        if (stateManager.GetCurrentState() == GameState.mainMenu)
            return;
        stateManager.LoadMainMenu();
    }

    /// <summary>
    /// Clears run data and restarts a brand new run.
    /// </summary>
    public void RestartRun()
    {
        stateManager.SetState(GameState.restart);
    }

    /// <summary>
    /// A method that is called when an enemy dies.
    /// </summary>
    public void EnemyKilled()
    {
        if (stateManager.GetCurrentState() != GameState.inPlay)
        {
            return;
        }
        OnEnemyKilled?.Invoke();
    }

    /// <summary>
    /// Freezes the run while the card reward screen is open. Called by the reward screen once its
    /// delay after the room clear has passed.
    /// </summary>
    /// <returns>
    /// (bool) true if the game is now in the card reward state; false if no run is in play
    /// (e.g. the player died during the delay), in which case the screen should not open
    /// </returns>
    public bool OpenCardReward()
    {
        if (stateManager.GetCurrentState() != GameState.inPlay)
        {
            return false;
        }

        stateManager.SetState(GameState.cardReward);
        return stateManager.GetCurrentState() == GameState.cardReward;
    }

    /// <summary>
    /// Resumes the run after the player picks or skips a card.
    /// </summary>
    public void CloseCardReward()
    {
        if (stateManager.GetCurrentState() != GameState.cardReward)
        {
            return;
        }

        stateManager.SetState(GameState.inPlay);
    }

    /// <summary>
    /// A method that either pauses or unpauses the game depending on the current state.
    /// Remembers which state the pause was entered from, so unpausing returns to the tutorial
    /// rather than dropping into inPlay.
    /// </summary>
    public void TogglePause()
    {
        GameState current = stateManager.GetCurrentState();

        if (current == GameState.inPlay || current == GameState.tutorial)
        {
            stateBeforePause = current;
            stateManager.SetState(GameState.pause);
        }
        else if (current == GameState.pause)
        {
            stateManager.SetState(stateBeforePause);
        }
    }

#if UNITY_EDITOR
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
        OnRunEnded = null;
        OnEnemyKilled = null;
        OnRoomEntered = null;
        OnRoomRewardEarned = null;
    }
#endif
}
