using UnityEngine;
using System.Collections;

public class HomingProjectileBehavior : BaseProjectileBehavior
{
    [Header("Homing")]

    [SerializeField] private float homingTurnRate = 180f;
    [SerializeField] private float lockOnTime = 0.5f;
    [SerializeField] private float lockOnRange = 10f;
    [SerializeField] private int lockOnConeAngle = 60;
    [SerializeField] private float reacquireInterval = 0.1f;

    [Header("Homing Layers")]

    [SerializeField] private LayerMask enemyLayer;
    [SerializeField] private LayerMask environmentLayer;

    // Internal Utilities

    private Collider currentEnemyTarget;
    private HealthComponent currentEnemyHealth;
    private bool isArmed;

    private static readonly Collider[] _candidates = new Collider[64];

    // ----------------------------------------- Unity Defaults -------------------------------------------- //

    /// <Summary>
    /// Clears any stale lock from the previous time this projectile was in flight, then arms the lock-on sequence.
    /// </Summary>
    protected override void OnEnable()
    {
        ClearTarget();
        isArmed = false;

        base.OnEnable();

        StartCoroutine(LockOntoEnemyCoroutine());
    }

    /// <Summary>
    /// Drops the OnDeath subscription when this projectile goes back to the pool. Without this the projectile keeps
    /// listening to an enemy it no longer cares about, and that enemy's death would clear the lock on a later shot.
    /// </Summary>
    protected override void OnDisable()
    {
        ClearTarget();
        isArmed = false;

        base.OnDisable();
    }

    protected override void Update()
    {
        base.Update();
    }

    /// <Summary>
    /// Steering runs on the physics step because the projectile moves by Rigidbody velocity.
    /// </Summary>
    private void FixedUpdate()
    {
        HomeTowardsTarget();
    }

    // --------------------------------------- Target Acquisition ------------------------------------------------//

    /// <Summary>
    /// Waits out the arming delay, then keeps a target acquired for the rest of the flight. HandleTargetDeath covers
    /// the common case instantly; this loop is the backstop for a target lost without a death event, and for the
    /// first pass finding nothing in the cone.
    /// </Summary>
    private IEnumerator LockOntoEnemyCoroutine()
    {
        yield return new WaitForSeconds(lockOnTime);

        isArmed = true;

        while (true)
        {
            if (currentEnemyTarget == null)
            {
                FindEnemyTarget();
            }

            yield return new WaitForSeconds(reacquireInterval);
        }
    }

    /// <Summary>
    /// Searches a cone of lockOnConeAngle degrees and lockOnRange metres around the projectile's current heading and
    /// locks onto the nearest living enemy with line of sight. Clears the lock if nothing qualifies.
    /// </Summary>
    private void FindEnemyTarget()
    {
        Vector3 origin = transform.position;
        Vector3 forward = transform.forward;

        int hitCount = Physics.OverlapSphereNonAlloc(origin, lockOnRange, _candidates, enemyLayer, QueryTriggerInteraction.Collide);

        float cosHalfAngle = Mathf.Cos(lockOnConeAngle * 0.5f * Mathf.Deg2Rad);

        Collider bestCollider = null;
        HealthComponent bestHealth = null;
        float bestDistSqr = float.PositiveInfinity;

        for (int i = 0; i < hitCount; i++)
        {
            Collider candidate = _candidates[i];

            HealthComponent hc = candidate.GetComponentInParent<HealthComponent>();
            if (hc == null)
            { continue; }

            if (hc.GetCurrentHealth() <= 0)
            { continue; }

            Vector3 toTarget = candidate.bounds.center - origin;
            float distSqr = toTarget.sqrMagnitude;
            if (distSqr < 0.0001f)
            { continue; }

            float dist = Mathf.Sqrt(distSqr);
            Vector3 dir = toTarget / dist;

            if (Vector3.Dot(forward, dir) < cosHalfAngle)
            { continue; }

            if (distSqr >= bestDistSqr)
            { continue; }

            if (Physics.Raycast(origin, dir, dist, environmentLayer, QueryTriggerInteraction.Ignore))
            { continue; }

            bestDistSqr = distSqr;
            bestCollider = candidate;
            bestHealth = hc;
        }

        SetTarget(bestCollider, bestHealth);
    }

    /// <Summary>
    /// Takes the lock, swapping the OnDeath subscription over from whatever was previously targeted. Passing nulls is
    /// valid and simply means no lock.
    /// </Summary>
    private void SetTarget(Collider targetCollider, HealthComponent targetHealth)
    {
        ClearTarget();

        if (targetCollider == null || targetHealth == null)
        { return; }

        currentEnemyTarget = targetCollider;
        currentEnemyHealth = targetHealth;
        currentEnemyHealth.OnDeath += HandleTargetDeath;
    }

    /// <Summary>
    /// Releases the lock and the OnDeath subscription that goes with it.
    /// </Summary>
    private void ClearTarget()
    {
        if (currentEnemyHealth != null)
        {
            currentEnemyHealth.OnDeath -= HandleTargetDeath;
        }

        currentEnemyHealth = null;
        currentEnemyTarget = null;
    }

    /// <Summary>
    /// Runs from inside HealthComponent.Damage the moment the locked target reaches 0 health. Re-acquires in the same
    /// frame rather than waiting on reacquireInterval, so no part of the arming delay is paid twice.
    /// </Summary>
    private void HandleTargetDeath()
    {
        ClearTarget();

        if (isArmed)
        {
            FindEnemyTarget();
        }
    }

    // --------------------------------------- Projectile Motion ------------------------------------------------//

    /// <Summary>
    /// Rotates the projectile's velocity toward the current target at up to homingTurnRate degrees per second,
    /// preserving speed. No-ops without a live target, so the projectile just keeps flying straight.
    /// </Summary>
    private void HomeTowardsTarget()
    {
        if (_rb == null || currentEnemyTarget == null)
        { return; }

        if (!currentEnemyTarget.gameObject.activeInHierarchy)
        {
            ClearTarget();
            return;
        }

        float speed = _rb.linearVelocity.magnitude;
        if (speed < 0.001f)
        { return; }

        Vector3 currentDir = _rb.linearVelocity / speed;

        Vector3 toTarget = currentEnemyTarget.bounds.center - transform.position;
        if (toTarget.sqrMagnitude < 0.0001f)
        { return; }

        Vector3 desiredDir = toTarget.normalized;

        float maxRadians = homingTurnRate * Mathf.Deg2Rad * Time.fixedDeltaTime;
        Vector3 newDir = Vector3.RotateTowards(currentDir, desiredDir, maxRadians, 0f);

        _rb.linearVelocity = newDir * speed;

        transform.rotation = Quaternion.LookRotation(newDir);
    }
}
