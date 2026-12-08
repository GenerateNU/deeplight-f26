using UnityEngine;

/// <summary>
/// The Split Shot Tarot Card which is in the Wands (offense) suit under the Attack category.
/// When equipped, this Tarot Card does the following behavior:
/// Every third projectile splits into 3 smaller projectiles on firing
/// All 3 smaller projectiles deal 75% of normal projectile damage
/// Compatible with Tracking and Pierce
/// </summary>
[CreateAssetMenu(fileName = "TheSplitShot", menuName = "Tarot/The Split Shot")]
public class SplitShotTarotCard : TarotCard
{
    public override string CardName
    {
        get
        {
            return "The Split Shot";
        }
    }

    public override string CardDescription
    {
        get
        {
            return "Every third projectile splits into 3 smaller projectiles on firing, each dealing 75% of normal projectile damage.";
        }
    }

    public override CardRarity Rarity
    {
        get
        {
            return CardRarity.Rare;
        }
    }

    [SerializeField] private int _shotsPerSplit = 3;
    [SerializeField] private float _spreadAngle = 30f;
    [SerializeField] private float _pieceDamageMultiplier = 0.75f;
    [SerializeField] private float _pieceScaleMultiplier = 0.6f;

    private TarotContext _context;
    private PlayerShootProjectile _shooter;
    private int _shotCount;

    /// <summary>
    /// To apply tarot card, resets the shot counter and subscribes to the player's OnProjectileFired event.
    /// It takes in TarotContext which holds objects needed for each tarot card to apply their changes.
    /// </summary>
    /// <param name="context">A class that holds objects needed for tarot cards.</param>
    public override void ApplyTarotCard(TarotContext context)
    {
        _context = context;

        // Reset here because ScriptableObject fields carry over between play sessions.
        _shotCount = 0;

        if (_shooter != null)
        {
            _shooter.OnProjectileFired -= HandleProjectileFired;
        }

        _shooter = _context.Player.GetComponentInChildren<PlayerShootProjectile>();

        if (_shooter == null)
        {
            Debug.LogWarning("SplitShotTarotCard: no PlayerShootProjectile found on the player.", this);
            return;
        }

        // Unsubscribe first so applying twice never double-subscribes.
        _shooter.OnProjectileFired -= HandleProjectileFired;
        _shooter.OnProjectileFired += HandleProjectileFired;
    }

    /// <summary>
    /// To remove tarot card, unsubscribes from the player's OnProjectileFired event.
    /// </summary>
    public override void RemoveTarotCard()
    {
        if (_context == null)
        { return; }

        if (_shooter != null)
        {
            _shooter.OnProjectileFired -= HandleProjectileFired;
            _shooter = null;
        }

        _shotCount = 0;
    }

    /// <summary>
    /// Runs after the player fires a projectile. Counts the shot, and on every Nth shot spawns the two side pieces.
    /// The shot that was just fired becomes the middle piece, and is shrunk and weakened like the side pieces.
    /// Split pieces are spawned here, not through the shooter, so they never count toward the next split.
    /// </summary>
    /// <param name="original">The projectile the player just fired.</param>
    private void HandleProjectileFired(GameObject original)
    {
        _shotCount++;

        if (_shotCount < _shotsPerSplit)
        {
            return;
        }

        _shotCount = 0;

        ChangeDamage(original);
        SpawnSidePiece(original, -_spreadAngle);
        SpawnSidePiece(original, _spreadAngle);
    }

    /// <summary>
    /// Spawns one smaller side projectile, turned by the given angle around the original's up axis.
    /// Uses the player's current projectile prefab so effects like homing carry over to the side pieces.
    /// </summary>
    /// <param name="original">The projectile the player just fired.</param>
    /// <param name="yawAngle">Degrees to turn the side piece away from the original's direction.</param>
    private void SpawnSidePiece(GameObject original, float yawAngle)
    {
        GameObject piece = ObjectPool.instance.GetPooledObject(_shooter.GetPlayerProjectile());

        if (piece == null)
        {
            return;
        }

        // Rotation must be set before SetActive, since the projectile launches along its forward on enable.
        Quaternion rotation = original.transform.rotation * Quaternion.Euler(0f, yawAngle, 0f);
        piece.transform.SetPositionAndRotation(original.transform.position, rotation);
        piece.SetActive(true);

        // Must come after SetActive: OnEnable resets the projectile's damage and scale.
        ChangeDamage(piece);
    }

    /// <summary>
    /// Shrinks the given projectile and lowers its damage to the split piece values.
    /// Must be called after the projectile is active, since OnEnable resets its damage and scale.
    /// </summary>
    /// <param name="projectile">The projectile to turn into a split piece.</param>
    private void ChangeDamage(GameObject projectile)
    {
        if (projectile.TryGetComponent<BaseProjectileBehavior>(out BaseProjectileBehavior behavior))
        {
            behavior.MakeSplitShard(_pieceDamageMultiplier, _pieceScaleMultiplier);
        }
    }
}
