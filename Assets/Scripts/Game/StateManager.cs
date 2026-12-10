using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// A class that manages the current state of the game, including transitions between menu, tutorial,
/// loading, play, room transitions, win, and death.
/// </summary>
public class StateManager : MonoBehaviour
{
    public static StateManager Instance { get; private set; }

    public static event Action<GameState> OnStateChanged;

    public static event Action OnLoadingFinished;

    public static event Action OnRunReset;

    [Header("Scene names - must match Build Settings exactly")]
    [SerializeField] private string mainMenuSceneName = "MainMenu";
    [SerializeField] private string gameplaySceneName = "Gameplay";
    [SerializeField] private string tutorialSceneName = "Tutorial";

    [Tooltip("Optional. The scene holding the loading screen. Leave empty if the loading screen " +
             "is instead a canvas on the persistent bootstrap object.")]
    [SerializeField] private string loadingSceneName = "Loading";

    [Tooltip("Shortest time the loading screen stays up, in seconds. The bar fills over this time " +
             "even when the scene loads faster. 0 shows it only for as long as the real load takes.")]
    [Min(0f)]
    [SerializeField] private float minimumLoadTime = 1.5f;

    [Header("Win and Lose Screens")]
    [SerializeField] private GameObject winScreen;

    private GameState state = GameState.mainMenu;
    private bool hasEnteredAState;
    private Coroutine loadRoutine;

    // Which scene the loading state is currently working on. Set by LoadGameplay/LoadMainMenu/
    // RestartState rather than guessed from the active scene, so "loading" always has one meaning.
    private string sceneToLoad;

    public float LoadProgress { get; private set; }

    /// <summary>
    /// The state to enter once the loading state has finished its scene load.
    /// </summary>
    public GameState StateAfterLoad { get; private set; } = GameState.inPlay;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    // ---------------------------------------- Load requests ------------------------------------------ //

    /// <summary>
    /// Shows the loading screen, loads the gameplay scene, then starts play.
    /// </summary>
    public void LoadGameplay()
    {
        LoadWithScreen(gameplaySceneName, GameState.inPlay);
    }

    /// <summary>
    /// Shows the loading screen, loads the main menu scene, then enters the menu. Use this instead
    /// of SetState(GameState.mainMenu) when coming back from a run, so the loading screen appears.
    /// </summary>
    public void LoadMainMenu()
    {
        LoadWithScreen(mainMenuSceneName, GameState.mainMenu);
    }

    /// <summary>
    /// Enters the loading state with an explicit destination.
    /// </summary>
    /// <param name="sceneName">The scene to load behind the loading screen.</param>
    /// <param name="nextState">The state to enter once that scene is active.</param>
    public void LoadWithScreen(string sceneName, GameState nextState)
    {
        if (state == GameState.loading)
            return;

        sceneToLoad = sceneName;
        StateAfterLoad = nextState;
        SetState(GameState.loading);
    }

    // ---------------------------------------- State setup ------------------------------------------ //

    /// <summary>
    /// Sets the game to the main menu state.
    /// </summary>
    private void MainMenuState()
    {
        Time.timeScale = 1f;
        AudioListener.pause = false;

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        // Skip the reload when MainMenu is already open - on boot, or because the loading state
        // just finished loading it. Reloading it would spawn a second Game Manager from the scene,
        // which briefly duplicates its EventSystem.
        if (SceneManager.GetActiveScene().name != mainMenuSceneName)
        {
            LoadSceneSingle(mainMenuSceneName);
        }
        if (winScreen != null)
        {
            winScreen.SetActive(false);
        }
    }

    /// <summary>
    /// Sets the game to the pause state.
    /// </summary>
    private void PauseState()
    {
        Time.timeScale = 0f;
        AudioListener.pause = true;

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }


    /// <summary>
    /// Sets the game to the tutorial state.
    /// </summary>
    private void TutorialState(bool resuming)
    {
        Time.timeScale = 1f;
        AudioListener.pause = false;

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        if (!resuming)
        {
            LoadSceneSingle(tutorialSceneName);
        }
        if (winScreen != null)
        {
            winScreen.SetActive(false);
        }
    }

    /// <summary>
    /// Sets the game to the loading state.
    /// </summary>
    private void LoadingState()
    {
        Time.timeScale = 1f;
        AudioListener.pause = false;
        LoadProgress = 0f;

        // The loading screen is UI, so free the cursor. Whichever state comes next re-locks it.
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        if (string.IsNullOrEmpty(sceneToLoad))
        {
            // Nothing asked for a specific scene, so this came from a plain SetState(loading).
            // Starting a run is the only sensible default.
            Debug.LogWarning("[StateManager] Entered loading with no target scene; " +
                             "defaulting to gameplay. Call LoadGameplay/LoadMainMenu instead.", this);
            sceneToLoad = gameplaySceneName;
            StateAfterLoad = GameState.inPlay;
        }

        if (loadRoutine != null)
            StopCoroutine(loadRoutine);
        loadRoutine = StartCoroutine(LoadRoutine(sceneToLoad));
        if (winScreen != null)
        {
            winScreen.SetActive(false);
        }
    }

    private IEnumerator LoadRoutine(string targetScene)
    {
        // Swap to the loading screen scene first, if there is one. A single-mode async load keeps
        // the outgoing scene on screen until activation, so without this the player stares at a
        // frozen gameplay frame instead of the loading screen.
        bool useLoadingScene = !string.IsNullOrEmpty(loadingSceneName)
            && loadingSceneName != targetScene
            && SceneManager.GetActiveScene().name != loadingSceneName;

        if (useLoadingScene)
        {
            if (Application.CanStreamedLevelBeLoaded(loadingSceneName))
            {
                SceneManager.LoadScene(loadingSceneName, LoadSceneMode.Single);
                // LoadScene finishes at the end of the frame. Give the loading screen a frame to
                // become active and a second one to actually draw before the heavy load begins.
                yield return null;
                yield return null;
            }
            else
            {
                Debug.LogWarning($"[StateManager] Loading scene '{loadingSceneName}' is not in " +
                                 "Build Settings; loading without it.", this);
            }
        }

        AsyncOperation op = SceneManager.LoadSceneAsync(targetScene, LoadSceneMode.Single);

        if (op == null)
        {
            Debug.LogError($"[StateManager] Scene '{targetScene}' is not in Build Settings.", this);
            loadRoutine = null;
            sceneToLoad = null;
            SetState(GameState.mainMenu);
            yield break;
        }

        // Hold activation so the loading screen stays up for at least minimumLoadTime. The bar
        // follows whichever is slower: the real load or the timer, so it fills smoothly even when
        // the scene loads in a frame, and never runs ahead of the real load.
        op.allowSceneActivation = false;
        float elapsed = 0f;

        // Unity caps progress at 0.9 until activation is allowed, so rescale it for the bar.
        while (op.progress < 0.9f || elapsed < minimumLoadTime)
        {
            elapsed += Time.unscaledDeltaTime;
            float real = Mathf.Clamp01(op.progress / 0.9f);
            float timed = minimumLoadTime > 0f ? Mathf.Clamp01(elapsed / minimumLoadTime) : 1f;
            LoadProgress = Mathf.Min(real, timed);
            yield return null;
        }

        LoadProgress = 1f;
        op.allowSceneActivation = true;
        while (!op.isDone)
            yield return null;

        loadRoutine = null;
        sceneToLoad = null;

        OnLoadingFinished?.Invoke();

        // Safety net: if nothing acted on the event, don't sit in the loading state forever.
        if (state == GameState.loading)
            SetState(StateAfterLoad);
    }

    /// <summary>
    /// Sets the game to the in play state.
    /// </summary>
    private void InPlayState()
    {
        Time.timeScale = 1f;
        AudioListener.pause = false;

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        if (winScreen != null)
        {
            winScreen.SetActive(false);
        }
    }

    /// <summary>
    /// Sets the game to the card reward state: gameplay freezes and the cursor is freed so the
    /// player can pick a card. Audio keeps playing so the reward jingle and music are heard.
    /// Player input is already off here, since it only runs in inPlay/tutorial.
    /// </summary>
    private void CardRewardState()
    {
        Time.timeScale = 0f;
        AudioListener.pause = false;

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    /// <summary>
    /// Sets the game to the win state.
    /// </summary>
    private void WinState()
    {
        AudioListener.pause = false;
        Time.timeScale = 0f;

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        if (winScreen != null)
        {
            winScreen.SetActive(true);
        }

        AudioManager.Instance?.PlayWin();
    }

    /// <summary>
    /// Handles the death state of the game.
    /// </summary>
    private void DeathState()
    {
        AudioListener.pause = false;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        Time.timeScale = 0f;
        AudioManager.Instance?.FadeOutMusic();
    }

    /// <summary>
    /// Restarts the game by reloading a new run from the beginning.
    /// </summary>
    private void RestartState()
    {
        if (state == GameState.loading)
            return;
        OnRunReset?.Invoke();

        // Be explicit about the destination; a restart always means a fresh gameplay scene, even
        // when the gameplay scene is the one currently loaded.
        sceneToLoad = gameplaySceneName;
        StateAfterLoad = GameState.inPlay;
        SetState(GameState.loading);
    }

    /// <summary>
    /// Gets the current state of the game.
    /// </summary>
    public GameState GetCurrentState()
    {
        return state;
    }

    /// <summary>
    /// Sets the current state of the game to the specified new state.
    /// </summary>
    public void SetState(GameState newState)
    {
        // restart resolves immediately rather than being stored.
        if (newState == GameState.restart)
        {
            RestartState();
            return;
        }

        // Re-entering the same state would re-run its setup (and restart a scene load).
        // The flag lets the very first SetState(mainMenu) through on boot.
        if (hasEnteredAState && newState == state)
            return;

        if (hasEnteredAState && !IsTransitionAllowed(state, newState))
        {
            Debug.LogWarning($"[StateManager] Ignored illegal transition {state} -> {newState}", this);
            return;
        }

        hasEnteredAState = true;
        GameState from = state;
        state = newState;

        // Add HandleStateChange(state) funtions to scripts that need reduced functionality in specific cases and
        // subscribe them to OnStateChanged.
        // This is called before the state change, so if that state change destroys the object it won't cause a bug
        // (ie. NullReferenceException).
        //
        // Where to add HandleStateChange(state) in the future:
        // - Enemy: setting the enemy state to idle or just disabling the other states on death so they don't keep attacking an empty corpse
        // - Death Screen: enabling it when the player dies (GameState.death)
        // - Pause Screen: enabling it when the game is paused (GameState.pause)
        // - Player Controller: disabling movement and action input when the win screen or death screen comes up
        OnStateChanged?.Invoke(state);

        //Switch case for each state to call corresponding method
        switch (state)
        {
            case GameState.mainMenu:
                MainMenuState();
                break;
            case GameState.pause:
                PauseState();
                break;
            case GameState.tutorial:
                TutorialState(from == GameState.pause);
                break;
            case GameState.loading:
                LoadingState();
                break;
            case GameState.inPlay:
                InPlayState();
                break;
            case GameState.win:
                WinState();
                break;
            case GameState.death:
                DeathState();
                break;
            case GameState.cardReward:
                CardRewardState();
                break;
        }
    }

    /// <summary>
    /// Guards against transitions that indicate a bug elsewhere, e.g. pausing from the menu or
    /// the death screen.
    /// </summary>
    private static bool IsTransitionAllowed(GameState from, GameState to)
    {
        if (to == GameState.pause)
            return from == GameState.inPlay || from == GameState.tutorial;

        if (from == GameState.pause)
            return to == GameState.inPlay || to == GameState.tutorial
                || to == GameState.mainMenu || to == GameState.loading;

        // The reward screen only opens mid-run, and only closes back into the run (or out of it
        // entirely, e.g. a restart). Pausing is already blocked by the rule above.
        if (to == GameState.cardReward)
            return from == GameState.inPlay;

        if (from == GameState.cardReward)
            return to == GameState.inPlay || to == GameState.mainMenu || to == GameState.loading;

        return true;
    }

    /// <summary>
    /// Loads a single scene with sceneName
    /// </summary>
    /// <param name="sceneName"> the name of the scene in the build settings that needs to be loaded
    private void LoadSceneSingle(string sceneName)
    {
        if (loadRoutine != null)
        {
            StopCoroutine(loadRoutine);
            loadRoutine = null;
        }
        SceneManager.LoadScene(sceneName, LoadSceneMode.Single);
    }

#if UNITY_EDITOR
    // With "Enter Play Mode Options" / domain reload disabled, statics survive between play
    // sessions and stale subscribers pile up. Clear them on each run. (tbh I was getting errors that I had
    // no idea how to fix and John Claude put this here to fix it)
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
        OnStateChanged = null;
        OnLoadingFinished = null;
        OnRunReset = null;
    }
#endif

}
