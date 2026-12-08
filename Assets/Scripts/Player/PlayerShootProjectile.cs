using System;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// This class deals with the behavior of shooting a projectile, for specifically a player.
/// Supports both fire modes from the settings screen: one shot per click, or continuous fire
/// while the button is held.
/// TODO: Potentially an abstract shoot projectile class and make children for enemy and player, etc.
/// </summary>
public class PlayerShootProjectile : MonoBehaviour
{
    [Header("Projectile Prefab")]
    [SerializeField] private GameObject projectilePrefab;

    [Header("Aiming")]
    [SerializeField] private Camera aimCamera;          // defaults to Camera.main
    [SerializeField] private float spawnDistance = 2f;  // how far along the center ray the projectile appears
    [Tooltip("Where projectiles spawn. Put an empty child at the player's hand/staff tip. If empty, falls back to spawning along the camera ray.")]
    [SerializeField] private Transform firePoint;
    [Tooltip("How far the crosshair ray looks for something to aim at. If nothing is hit, aims at a point this far away.")]
    [SerializeField] private float maxAimDistance = 100f;

    [Header("Fire mode")]
    [Tooltip("Overwritten by the player's setting at runtime. False is one shot per click.")]
    [SerializeField] private bool holdToShoot = false;
    [Tooltip("Seconds between shots when not using the AttackRate stat.")]
    [SerializeField] private float fallbackFireInterval = 0.25f;
    [Tooltip("Take the fire rate from StatHandler's AttackRate stat (shots per second) instead " +
             "of the interval above. Leave off until that stat's base value is tuned - a base " +
             "value of 1 means one shot per second, which looks broken.")]
    [SerializeField] private bool useAttackRateStat = false;
    [Tooltip("Also rate-limit single clicks. Off restores the old unlimited click-spam behaviour.")]
    [SerializeField] private bool enforceFireRateOnClick = true;
    [SerializeField] private StatHandler statHandler;
    [Tooltip("Used to read the Attack button's live state, which is more reliable than waiting " +
             "for a release message. Resolved from the parent if left empty.")]
    [SerializeField] private PlayerInput playerInput;

    //animation controller
    [SerializeField] private Animator playerAnimator;

    /// <summary>
    /// event that raises when the player fires a projectile.
    /// </summary>
    public event Action OnPlayerShoot;

    /// <summary>
    /// event that raises after the player's projectile has been activated. Passes the projectile that was fired,
    /// so listeners (like the Split Shot tarot card) can spawn or modify projectiles based on it.
    /// </summary>
    public event Action<GameObject> OnProjectileFired;

    private readonly RaycastHit[] aimHits = new RaycastHit[16];

    /// <summary>
    /// Fallback record of the button state, from the input messages. Only used when the Attack
    /// action could not be resolved.
    /// </summary>
    private bool attackHeld;

    /// <summary>Earliest time the next shot is allowed.</summary>
    private float nextShotTime;

    private InputAction attackAction;

    /// <summary>False outside of inPlay/tutorial, so menus cannot be shot through.</summary>
    private bool gameplayInputEnabled = true;

    /// <summary>
    /// Whether the attack button is currently down.
    ///
    /// Read from the action itself rather than from the cached flag: with PlayerInput's Send
    /// Messages behaviour, a Button action's release does not reliably produce a message (Value
    /// actions like Move do, which is why movement stops correctly), so a cached flag can stick
    /// true after the player lets go and fire forever.
    /// </summary>
    private bool AttackHeld => attackAction != null ? attackAction.IsPressed() : attackHeld;

    private void Awake()
    {
        if (aimCamera == null)
        {
            aimCamera = Camera.main;
        }

        if (statHandler == null)
        {
            statHandler = GetComponent<StatHandler>();
        }
        if (statHandler == null)
        {
            statHandler = GetComponentInParent<StatHandler>();
        }

        if (playerInput == null)
        {
            playerInput = GetComponentInParent<PlayerInput>();
        }

        if (playerInput != null && playerInput.actions != null)
        {
            // Name must match the action in the .inputactions asset.
            attackAction = playerInput.actions.FindAction("Attack");
        }

        if (attackAction == null)
        {
            Debug.LogWarning("[PlayerShootProjectile] Could not find the 'Attack' action, so " +
                             "hold-to-shoot falls back to input messages and may keep firing " +
                             "after release. Assign the PlayerInput component.", this);
        }
    }

    private void OnEnable()
    {
        SettingsManager.OnSettingsChanged += ApplySettings;
        StateManager.OnStateChanged += HandleStateChanged;

        if (SettingsManager.Instance != null)
        { ApplySettings(SettingsManager.Instance.Current); }
        if (StateManager.Instance != null)
        { HandleStateChanged(StateManager.Instance.GetCurrentState()); }
    }

    private void OnDisable()
    {
        SettingsManager.OnSettingsChanged -= ApplySettings;
        StateManager.OnStateChanged -= HandleStateChanged;

        // Dropping the held flag matters: without it, disabling the script mid-hold leaves
        // attackHeld true and the next enable starts firing with no button pressed.
        attackHeld = false;
    }

    /// <summary>
    /// Shooting only applies while a run is running. Update still ticks at timeScale 0, and
    /// left mouse is bound to both Attack and the UI's Click - so without this, clicking a
    /// button in the pause or settings panel fires a projectile.
    /// </summary>
    private void HandleStateChanged(GameState state)
    {
        gameplayInputEnabled = state == GameState.inPlay || state == GameState.tutorial;

        if (!gameplayInputEnabled)
        { attackHeld = false; }
    }

    /// <summary>Picks up the player's fire mode from the settings screen.</summary>
    private void ApplySettings(GameSettings settings)
    {
        holdToShoot = settings.holdToShoot;
    }

    /// <summary>
    /// Fires on input. Called by PlayerInput's Send Messages behaviour, which uses
    /// GameObject.SendMessage and therefore reaches this method even when this component is
    /// disabled - hence the isActiveAndEnabled guard.
    /// </summary>
    /// <param name="inputValue"> input for attacks </param>
    private void OnAttack(InputValue inputValue)
    {
        if (!isActiveAndEnabled || !gameplayInputEnabled)
            return;

        attackHeld = inputValue.isPressed;

        // In click mode the press itself fires. In hold mode Update drives it, so that a single
        // press does not fire twice.
        if (inputValue.isPressed && !holdToShoot)
        { TryShoot(ignoreCooldown: !enforceFireRateOnClick); }
    }

    private void Update()
    {
        if (gameplayInputEnabled && holdToShoot && AttackHeld)
        { TryShoot(ignoreCooldown: false); }
    }

    /// <summary>Shoots if the fire rate allows it.</summary>
    private void TryShoot(bool ignoreCooldown)
    {
        if (!ignoreCooldown && Time.time < nextShotTime)
            return;

        nextShotTime = Time.time + FireInterval;
        Shoot();
    }

    /// <summary>Seconds between shots.</summary>
    private float FireInterval
    {
        get
        {
            if (!useAttackRateStat || statHandler == null)
                return fallbackFireInterval;

            // AttackRate is shots per second, so the interval is its reciprocal.
            float rate = statHandler.GetStat(Stat.AttackRate);
            return rate <= 0.01f ? fallbackFireInterval : 1f / rate;
        }
    }

    /// <summary>
    /// This is the primary shoot method that pulls a player projectile from the pool and initializes its direction and spawn position.
    /// </summary>
    private void Shoot()
    {
        if (ObjectPool.instance == null)
        {
            Debug.LogError("[PlayerShootProjectile] No ObjectPool in this scene.", this);
            return;
        }

        if (projectilePrefab == null)
        {
            Debug.LogError("[PlayerShootProjectile] No projectile prefab assigned.", this);
            return;
        }

        if (aimCamera == null)
        {
            aimCamera = Camera.main;

            if (aimCamera == null)
            {
                Debug.LogError("[PlayerShootProjectile] No aim camera, and no Camera.main in the scene.", this);
                return;
            }
        }

        GameObject projectile = ObjectPool.instance.GetPooledObject(projectilePrefab);

        if (projectile)
        {
            Vector3 spawnPos;
            Vector3 direction;

            //FOR ANIMATOR
            if (playerAnimator != null)
            { playerAnimator.SetTrigger("attack"); }

            AudioManager.Instance?.PlayShoot();

            Ray ray = aimCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            direction = ray.direction;

            // Spawn from the fire point (hand/staff) if one is set, otherwise use the old camera-ray spawn.
            if (firePoint != null)
            {
                spawnPos = firePoint.position;

                Vector3 targetPoint = ray.origin + ray.direction * maxAimDistance;

                int hitCount = Physics.RaycastNonAlloc(ray, aimHits, maxAimDistance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                float closestDistance = float.MaxValue;

                for (int i = 0; i < hitCount; i++)
                {
                    if (aimHits[i].collider.transform.IsChildOf(transform))
                    {
                        continue;
                    }

                    if (aimHits[i].distance < closestDistance)
                    {
                        closestDistance = aimHits[i].distance;
                        targetPoint = aimHits[i].point;
                    }
                }

                Vector3 toTarget = targetPoint - spawnPos;


                if (toTarget.sqrMagnitude < 0.01f || Vector3.Dot(toTarget, ray.direction) <= 0f)
                {
                    direction = ray.direction;
                }
                else
                {
                    direction = toTarget.normalized;
                }
            }
            else
            {
                spawnPos = ray.origin + ray.direction * spawnDistance;
            }

            projectile.transform.SetPositionAndRotation(spawnPos, Quaternion.LookRotation(direction));
            OnPlayerShoot?.Invoke();
            projectile.SetActive(true);
            OnProjectileFired?.Invoke(projectile);
        }
    }

    /// <summary>
    /// Returns the projectile prefab the player is currently firing, so other systems (like tarot cards)
    /// can spawn the same kind of projectile.
    /// </summary>
    public GameObject GetPlayerProjectile() => projectilePrefab;

    public void SetPlayerProjectile(GameObject newProjectile)
    {
        projectilePrefab = newProjectile;
    }
}
