using UnityEngine;


/// <summary>
/// Test class for sample enemy
/// </summary>
public class TestEnemy : EnemyBase
{
    // >>> NEW: cached hash of general enemy attack trigger (must match the Animator parameter name)
    static readonly int AttackHash = Animator.StringToHash("Attack");

    [SerializeField] Animator gunAnimator;
    // <<< NEW

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    protected override void Start()
    {
        base.Start(); // keeps starting navmesh setup
    }

    // Update is called once per frame
    protected override void Update()
    {
        base.Update(); // keeps state machine logic
    }

    protected override void PlayAttackAnimation()
    {
        if (animator != null)
            animator.SetTrigger(AttackHash);
        if (gunAnimator != null)
            gunAnimator.SetTrigger(AttackHash);
    }
}
