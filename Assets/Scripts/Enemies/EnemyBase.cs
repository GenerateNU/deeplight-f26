using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Basic class for enemy prefab with state machine, holding minimal basic fields.
/// Attack timing and projectile spawning are delegated to an AttackPattern asset.
/// </summary>
public abstract class EnemyBase : MonoBehaviour
{
    // Basic Enemy state machine, open to additions!
    public enum EnemyState
    {
        Idle,
        Chase,
        Attack,
        Dead
    }

    /// <summary>
    /// How the enemy closes distance before attacking.
    /// ChasePlayer - walks straight at the player, attacks once in range.
    /// RandomRoam  - walks to a random reachable NavMesh point, then attacks from there.
    /// </summary>
    public enum ChaseMode
    {
        ChasePlayer,
        RandomRoam,
        RandomOrbit
    }

    [Header("Generics")]
    [Tooltip("Currently obsolete since attack damage is projectile-dependent.")]
    [SerializeField] protected int attackDamage = 10;
    [SerializeField] protected Transform playerLocation;
    [SerializeField] protected float distanceFromPlayer;
    [SerializeField] protected EnemyState currentState = EnemyState.Idle;
    [SerializeField] protected Transform _desiredTarget;

    [Header("Enemy Movement Specifics")]
    [Tooltip("Enemy movement speed during chase phase.")]
    [SerializeField] protected float speed = 10f;
    [Tooltip("The range from the player at which the enemy will begin to chase.")]
    [SerializeField] protected float detectionRange = 10f;
    [Tooltip("ChasePlayer: the range at which an enemy will stop chasing the player and begin it's attack. RandomOrbit: default radius from player the enemy will orbit if roamOrbitRadius is 0.")]
    [SerializeField] protected float attackRange = 5f;
    [Tooltip("ChasePlayer only: enemy will idle when the player is detectionRange * exitChaseRangeMultiplier away.")]
    [SerializeField][Range(1f, 2f)] protected float exitChaseRangeMultiplier = 1.1f;
    [Tooltip("ChasePlayer only: enemy will chase when the player is attackRange * exitAttackRangeMultiplier away.")]
    [SerializeField][Range(1f, 2f)] protected float exitAttackRangeMultiplier = 1.1f;
    [Tooltip("The interval of time between the each time the enemy will check the player's position (longer interval => less accurate position but less taxing on hardware)")]
    [SerializeField] protected float pathUpdateInterval = 0.2f;
    protected float pathUpdateTimer = 0f;

    [Header("Chase Behaviour")]
    [Tooltip("The behavior of the enemy between attacks: ChasePlayer => chases player until in attack range; RandomRoam => randomly roams within its roam radius; RandomOrbit => moves to a random position around the player at its roam orbit radius.")]
    [SerializeField] protected ChaseMode chaseMode = ChaseMode.ChasePlayer;
    [Tooltip("RandomRoam only: how far from the enemy to look for a reposition point.")]
    [SerializeField] protected float roamRadius = 12f;
    [Tooltip("RandomOrbit only: how far from the player the enemy tries to hold. 0 uses attack range.")]
    [SerializeField] protected float roamOrbitRadius = 0f;
    [Tooltip("RandomOrbit only: how much the orbit distance varies per reposition, plus or minus.")]
    [SerializeField] protected float roamRadiusJitter = 2f;
    [Tooltip("RandomOrbit only: smallest arc around the player the enemy will move, in degrees.")]
    [SerializeField] protected float minRoamAngle = 40f;
    [Tooltip("RandomOrbit only: largest arc around the player the enemy will move, in degrees.")]
    [SerializeField] protected float maxRoamAngle = 140f;
    [Tooltip("Both roaming modes: give up and attack in place if the point is not reached in this long.")]
    [SerializeField] protected float roamTimeout = 6f;
    protected Vector3 roamDestination;
    protected bool hasRoamDestination;
    protected float roamTimer;

    [Header("Line of Sight")]
    [Tooltip("Layers that block a shot: walls, floors, static props. MUST be set or every position counts as a clear shot. Leave the Player and Enemy layers out of this.")]
    [SerializeField] protected LayerMask sightBlockingLayers;
    [Tooltip("Abort an attack partway through if the shot gets blocked. Off commits to the whole volley once it has started, which is the original behaviour.")]
    [SerializeField] protected bool abortAttackWhenSightLost;

    [Header("Core Attack Pattern")]
    [SerializeField] protected AttackPattern coreAttackPattern;
    [Tooltip("Where projectiles spawn from. Falls back to this transform if empty.")]
    [SerializeField] protected Transform firePoint;
    [Tooltip("Scales the pattern's windup for this enemy class. 1 is the pattern's full windup.")]
    [SerializeField][Range(0f, 2f)] protected float windupMultiplier = 1f;
    [Tooltip("Pause between finishing one attack cycle and re-evaluating.")]
    [SerializeField] protected float attackRepeatDelay = 0.5f;
    [Tooltip("How fast the enemy body turns to face its aim direction while attacking.")]
    [SerializeField] protected float turnSpeed = 540f;

    protected AttackPatternRuntime attackRuntime;
    protected float attackRepeatTimer;
    protected bool attackInProgress;
    protected NavMeshAgent agent;

    private HealthComponent health;

    [Header("Animation")]
    [Tooltip("Body animator. If empty, the first Animator found in children is used.")]
    [SerializeField] protected Animator animator;

    [Header("Audio")]
    [Tooltip("Played every time this enemy begins an attack.")]
    [SerializeField] protected AudioSource attackAudio;

    /// <summary>
    /// A method that is run when the object is enabled and subscribes to the Health Component OnDied event.
    /// </summary>
    void OnEnable()
    {
        health = GetComponent<HealthComponent>();
        if (health)
        {
            health.OnDeath += OnDied;
        }
    }

    /// <summary>
    /// A method that is run when the object is disabled and unsubscribes from the Health Component OnDied event.
    /// </summary>
    void OnDisable()
    {
        if (health)
        {
            health.OnDeath -= OnDied;
        }
    }

    /// <summary>
    /// Update enemy state machine
    /// </summary>
    protected void SetState(EnemyState newState)
    {
        if (currentState == newState)
        {
            return;
        }

        EnemyState previousState = currentState;
        currentState = newState;
        OnStateChanged(previousState, newState);
    }

    /// <summary>
    /// Hook for reacting to state transitions. Override to add animation triggers etc.
    /// </summary>
    protected virtual void OnStateChanged(EnemyState previousState, EnemyState newState)
    {
        switch (newState)
        {
            case EnemyState.Chase:
                pathUpdateTimer = pathUpdateInterval;
                hasRoamDestination = false;
                break;

            case EnemyState.Attack:
                BeginAttack();
                break;
        }
    }

    /// <summary>
    /// returns the current enemy state
    /// </summary>
    public EnemyState GetState()
    {
        return currentState;
    }

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    protected virtual void Start()
    {
        playerLocation = GameObject.FindGameObjectWithTag("Player")?.transform;
        agent = GetComponent<NavMeshAgent>();
        agent.speed = speed;

        if (animator == null)
            animator = GetComponentInChildren<Animator>();

        attackRuntime = new AttackPatternRuntime();
        attackRuntime.SetContext(transform, firePoint, playerLocation);
    }

    // Update is called once per frame
    protected virtual void Update()
    {

        if (DecoyDashTarotCard.ActivePlayerDecoy != null)
        {
            _desiredTarget = DecoyDashTarotCard.ActivePlayerDecoy.transform; // Target the active decoy if one exists, otherwise the player.
        }
        else
        {
            _desiredTarget = playerLocation;
        }

        // Swap only the target. SetContext would also reset BaseDirection, which makes
        // fixed/rotating patterns snap mid-attack; the pattern's own tick re-aims at the new target.
        if (attackRuntime.Target != _desiredTarget)
        {
            attackRuntime.Target = _desiredTarget;
            attackRuntime.ResetTargetTracking();
        }

        if (playerLocation == null)
            return;
        distanceFromPlayer = Vector3.Distance(transform.position, playerLocation.position);

        switch (currentState)
        {
            case EnemyState.Idle:
                HandleIdle();
                break;

            case EnemyState.Chase:
                HandleChase();
                break;

            case EnemyState.Attack:
                HandleAttack();
                break;

            case EnemyState.Dead:
                HandleDead();
                break;
        }
    }

    // ------------------------------- Line of sight -------------------------------- //

    /// <summary>
    /// What attacks are actually aimed at: normally the player, or the active decoy. Line of
    /// sight is tested against this rather than playerLocation, so an enemy shooting a decoy
    /// needs a clear shot at the decoy.
    /// </summary>
    protected Transform GetAimTarget()
    {
        if (attackRuntime != null && attackRuntime.Target != null)
        {
            return attackRuntime.Target;
        }

        return playerLocation;
    }

    /// <summary>
    /// Whether this enemy's pattern needs a clear shot before it is worth attacking.
    /// </summary>
    protected bool NeedsLineOfSight()
    {
        return coreAttackPattern != null && coreAttackPattern.RequiresLineOfSight;
    }

    /// <summary>
    /// Height of the muzzle above the enemy's root. Used to test line of sight from where the
    /// muzzle *would* sit at a candidate position. The muzzle's horizontal offset is ignored
    /// deliberately: it is small, and it depends on a facing the enemy has not adopted yet.
    /// </summary>
    protected float GetMuzzleHeight()
    {
        if (firePoint == null)
        {
            return 0f;
        }

        return firePoint.position.y - transform.position.y;
    }

    /// <summary>
    /// Whether a shot fired with this enemy's root at rootPosition would reach the target's
    /// aim point, or whether level geometry is in the way.
    /// </summary>
    protected bool HasLineOfSightFrom(Vector3 rootPosition)
    {
        if (!NeedsLineOfSight())
        {
            return true;
        }

        Transform target = GetAimTarget();
        if (target == null || attackRuntime == null)
        {
            return false;
        }

        // Nothing configured to block shots: behave exactly as before rather than
        // silently refusing to ever attack.
        if (sightBlockingLayers.value == 0)
        {
            WarnMissingSightLayers();
            return true;
        }

        Vector3 muzzle = rootPosition + (Vector3.up * GetMuzzleHeight());
        Vector3 aimPoint = coreAttackPattern.GetTargetAimPoint(attackRuntime);

        // Triggers are ignored: projectiles and hitboxes are triggers and must not count as cover.
        return !Physics.Linecast(muzzle, aimPoint, sightBlockingLayers, QueryTriggerInteraction.Ignore);
    }

    /// <summary>
    /// Whether this enemy has a clear shot from where it currently stands.
    /// </summary>
    protected bool HasLineOfSight()
    {
        return HasLineOfSightFrom(transform.position);
    }

    private static bool _warnedAboutSightLayers;

    private void WarnMissingSightLayers()
    {
        if (_warnedAboutSightLayers)
        {
            return;
        }

        _warnedAboutSightLayers = true;
        Debug.LogWarning(
            $"{name}: attack pattern requires line of sight but Sight Blocking Layers is empty, " +
            "so every position counts as a clear shot. Set it to your environment layer(s).", this);
    }

    /// <summary>
    /// Handles enemy Idle state
    /// </summary>
    protected virtual void HandleIdle()
    {
        agent.isStopped = true;
        if (distanceFromPlayer <= detectionRange)
        {
            SetState(EnemyState.Chase);
        }
    }

    /// <summary>
    /// Moves the enemy into attack position, either by advancing on the player or by
    /// repositioning to a random point on the NavMesh, depending on chaseMode.
    /// </summary>
    protected virtual void HandleChase()
    {
        agent.isStopped = false;

        if (chaseMode == ChaseMode.RandomRoam || chaseMode == ChaseMode.RandomOrbit)
        {
            HandleRoam();
            return;
        }

        // Lost the player entirely, go back to idle in either mode.
        if (distanceFromPlayer > detectionRange * exitChaseRangeMultiplier)
        {
            SetState(EnemyState.Idle);
            return;
        }

        pathUpdateTimer += Time.deltaTime;
        if (pathUpdateTimer >= pathUpdateInterval)
        {
            agent.SetDestination(playerLocation.position);
            pathUpdateTimer = 0f;
        }

        // Player is close enough to attack, go to attack state. Euclidean range on its own
        // would let an enemy open fire through a wall it happens to be standing 4m from, so a
        // clear shot is part of the condition. Chase keeps re-pathing, which walks it around.
        if (distanceFromPlayer <= attackRange && HasLineOfSight())
        {
            SetState(EnemyState.Attack);
        }
    }

    /// <summary>
    /// Picks a random reachable point, walks to it, and attacks on arrival rather than
    /// closing on the player directly.
    /// </summary>
    protected virtual void HandleRoam()
    {
        if (!hasRoamDestination)
        {
            bool found = chaseMode == ChaseMode.RandomOrbit
                ? TryGetRoamPointNearPlayer(out roamDestination)
                : TryGetRandomNavMeshPoint(transform.position, roamRadius, out roamDestination);

            if (found)
            {
                agent.SetDestination(roamDestination);
                hasRoamDestination = true;
                roamTimer = 0f;
            }
            else if (NeedsLineOfSight())
            {
                // No sampled point had a clear shot. Closing on the target is the reliable
                // way back around cover, so advance instead of attacking blind.
                AdvanceOnTargetForSight();
                return;
            }
            else
            {
                // Nowhere reachable to go, attack from where we stand.
                SetState(EnemyState.Attack);
                return;
            }
        }

        roamTimer += Time.deltaTime;

        bool arrived = roamTimer > 0.1f
                       && !agent.pathPending
                       && agent.remainingDistance <= agent.stoppingDistance + 0.25f;

        if (arrived || roamTimer >= roamTimeout)
        {
            agent.ResetPath();
            hasRoamDestination = false;

            // The target may have moved behind cover during the walk over. Bailing out here
            // with no destination makes the next frame sample a fresh point.
            if (NeedsLineOfSight() && !HasLineOfSight())
            {
                return;
            }

            SetState(EnemyState.Attack);
        }
    }

    /// <summary>
    /// Walks at the target until a shot opens up, for when no roam point had one. Attacks as
    /// soon as line of sight is clear, matching how the roam modes attack on arrival without
    /// a range check of their own.
    /// </summary>
    protected virtual void AdvanceOnTargetForSight()
    {
        hasRoamDestination = false;

        Transform target = GetAimTarget();
        if (target == null)
        {
            SetState(EnemyState.Idle);
            return;
        }

        pathUpdateTimer += Time.deltaTime;
        if (pathUpdateTimer >= pathUpdateInterval)
        {
            agent.SetDestination(target.position);
            pathUpdateTimer = 0f;
        }

        if (HasLineOfSight())
        {
            agent.ResetPath();
            SetState(EnemyState.Attack);
        }
    }

    /// <summary>
    /// Samples the NavMesh for a reachable point within radius of center.
    /// </summary>
    protected bool TryGetRandomNavMeshPoint(Vector3 center, float radius, out Vector3 result)
    {
        for (int i = 0; i < 10; i++)
        {
            Vector3 candidate = center + Random.insideUnitSphere * radius;

            if (NavMesh.SamplePosition(candidate, out NavMeshHit hit, 2f, NavMesh.AllAreas))
            {
                // Checked before pathing: a linecast is far cheaper than CalculatePath.
                if (NeedsLineOfSight() && !HasLineOfSightFrom(hit.position))
                {
                    continue;
                }

                NavMeshPath path = new NavMeshPath();
                if (agent.CalculatePath(hit.position, path) && path.status == NavMeshPathStatus.PathComplete)
                {
                    result = hit.position;
                    return true;
                }
            }
        }

        result = center;
        return false;
    }

    /// <summary>
    /// Picks a reachable point on a ring around the player, a random arc away from where the
    /// enemy currently stands, so roamers circle the player instead of wandering the level.
    /// </summary>
    protected bool TryGetRoamPointNearPlayer(out Vector3 result)
    {
        result = transform.position;

        if (playerLocation == null)
        {
            return false;
        }

        Vector3 center = playerLocation.position;
        float radius = roamOrbitRadius > 0f ? roamOrbitRadius : attackRange;

        // Where the enemy sits on the ring right now. If it is standing on the player,
        // any starting angle will do.
        Vector3 fromPlayer = AttackPatternRuntime.Flatten(transform.position - center);
        if (fromPlayer == Vector3.zero)
        {
            fromPlayer = Vector3.forward;
        }

        float currentAngle = Mathf.Atan2(fromPlayer.x, fromPlayer.z) * Mathf.Rad2Deg;

        for (int i = 0; i < 10; i++)
        {
            // Move a meaningful arc around the ring, either way round.
            float arc = Random.Range(minRoamAngle, maxRoamAngle);
            if (Random.value < 0.5f)
            {
                arc = -arc;
            }

            float distance = Mathf.Max(1f, radius + Random.Range(-roamRadiusJitter, roamRadiusJitter));
            Vector3 direction = Quaternion.Euler(0f, currentAngle + arc, 0f) * Vector3.forward;
            Vector3 candidate = center + (direction * distance);

            if (NavMesh.SamplePosition(candidate, out NavMeshHit hit, 2f, NavMesh.AllAreas))
            {
                if (NeedsLineOfSight() && !HasLineOfSightFrom(hit.position))
                {
                    continue;
                }

                NavMeshPath path = new NavMeshPath();
                if (agent.CalculatePath(hit.position, path) && path.status == NavMeshPathStatus.PathComplete)
                {
                    result = hit.position;
                    return true;
                }
            }
        }

        return false;
    }

    protected virtual void PlayAttackAnimation() { }   // new hook

    protected virtual void PlayAttackSound()
    {
        if (attackAudio != null)
            attackAudio.Play();
    }

    /// <summary>
    /// Starts one cycle of the attack pattern.
    /// </summary>
    ///
    protected virtual void BeginAttack()
    {
        if (coreAttackPattern == null || attackRuntime == null)
        {
            attackInProgress = false;
            return;
        }

        coreAttackPattern.Begin(attackRuntime, windupMultiplier);
        attackInProgress = true;
        attackRepeatTimer = 0f;
        PlayAttackAnimation();
        PlayAttackSound();   // <<< NEW
    }

    /// <summary>
    /// Runs the attack pattern to completion, then decides what to do next.
    /// The state is deliberately not re-evaluated mid-pattern so a volley is never cut
    /// off halfway through; range checks happen between cycles instead.
    /// </summary>
    protected virtual void HandleAttack()
    {
        agent.isStopped = true;

        if (coreAttackPattern == null || attackRuntime == null)
        {
            SetState(EnemyState.Chase);
            return;
        }

        FaceAimDirection();

        if (attackInProgress)
        {
            // Opt-in: off by default so a volley is still never cut off halfway through.
            if (abortAttackWhenSightLost && NeedsLineOfSight() && !HasLineOfSight())
            {
                attackInProgress = false;
                SetState(EnemyState.Chase);
                return;
            }

            attackInProgress = coreAttackPattern.Tick(attackRuntime, Time.deltaTime);
            return;
        }

        // Pattern finished, brief breather before committing to the next action.
        attackRepeatTimer += Time.deltaTime;
        if (attackRepeatTimer < attackRepeatDelay)
        {
            return;
        }

        if (chaseMode == ChaseMode.RandomRoam || chaseMode == ChaseMode.RandomOrbit)
        {
            SetState(EnemyState.Chase);
        }
        else if (distanceFromPlayer > detectionRange * exitChaseRangeMultiplier)
        {
            SetState(EnemyState.Idle);
        }
        else if (distanceFromPlayer > attackRange * exitAttackRangeMultiplier)
        {
            SetState(EnemyState.Chase);
        }
        else if (NeedsLineOfSight() && !HasLineOfSight())
        {
            // In range but the shot has been blocked since the last cycle: reposition
            // rather than firing another volley into cover.
            SetState(EnemyState.Chase);
        }
        else
        {
            BeginAttack();
        }
    }

    /// <summary>
    /// Turns the enemy body toward whatever the pattern is currently aiming at, so the
    /// visual facing matches the direction projectiles will leave in.
    /// </summary>
    protected virtual void FaceAimDirection()
    {
        Vector3 aim = AttackPatternRuntime.Flatten(attackRuntime.AimDirection);

        if (aim.sqrMagnitude < 0.0001f)
        {
            return;
        }

        transform.rotation = Quaternion.RotateTowards(
            transform.rotation,
            Quaternion.LookRotation(aim, Vector3.up),
            turnSpeed * Time.deltaTime);
    }

    /// <summary>
    /// Handles enemy Dead state
    /// </summary>
    protected virtual void HandleDead()
    {
        agent.isStopped = true;
        attackInProgress = false;
        //TODO: add death animation, remove from scene, etc.
    }

    /// <summary>
    /// Returns the attack damage of the enemy.
    /// </summary>
    /// <returns>Attack damage of the enemy.</returns>
    public int GetAttackDamage()
    {
        return attackDamage;
    }

    /// <summary>
    /// Method that listens to the health components death state.
    /// </summary>
    private void OnDied()
    {
        SetState(EnemyState.Dead);
        GameManager.Instance?.EnemyKilled();
    }
}
