using UnityEngine;
using System;
using System.Collections;
using System.Collections.Generic;

public enum ProjectileType
{
    Player,
    Enemy
}

public class BaseProjectileBehavior : MonoBehaviour
{
    // Fires when a player projectile damages an enemy.
    public static event Action OnPlayerProjectileHitEnemy;

    // Fires when an enemy projectile hits the player.
    public static event Action OnEnemyProjectileHitPlayer;

    // Fires when a player shoots a projectile
    public static event Action OnPlayerProjectileFired;

    [Header("Projectile Stats")]

    [SerializeField] private int _baseProjectileDamage = 1;
    [SerializeField] private float _baseProjectileSpeed = 5f;
    [SerializeField] private float _baseProjectileLifespan = 3f;
    [SerializeField] private int _baseProjectilePierce = 1;
    [SerializeField] private int _baseHeadshotMultiplier = 2;

    private float _currentProjectileDamage;
    private float _currentProjectileSpeed;
    private float _currentProjectileLifespan;
    private float _currentProjectilePierce;
    private float _currentHeadshotMultiplier;

    [Header("Projectile Settings")]

    [SerializeField] private ProjectileType _type;

    [SerializeField] private GameObject enemyWhoShotThisProjectile;

    MeshFilter meshFilter;
    MeshRenderer meshRenderer;

    [Header("Explosion Settings")]
    [SerializeField] private GameObject explosionPrefab;
    [SerializeField] private float _explosionRadius = 3f;
    [SerializeField] private LayerMask _enemyLayers;

    [Header("Reflected Projectile Visuals")]

    [Tooltip("Optional. If both of these are assigned, the Resources paths below are never used.")]
    [SerializeField] private Mesh _reflectedMesh;
    [SerializeField] private Material _reflectedMaterial;

    [Tooltip("Path under a folder named Resources, with no file extension. " +
             "Used only for whichever of the two fields above is left empty. " +
             "The mesh path may point at a model (.fbx) and the mesh inside it will be found.")]
    [SerializeField] private string _reflectedMeshResourcePath;
    [SerializeField] private string _reflectedMaterialResourcePath;

    // ------------------------------------------ Internal Utilities ------------------------------------------ //

    private float _timer;
    private int _currentRemainingPierce;
    private readonly Dictionary<HealthComponent, bool> _alreadyHit = new Dictionary<HealthComponent, bool>();
    private readonly HashSet<HealthComponent> _explosionHits = new HashSet<HealthComponent>();

    private int BodyDamage() => Mathf.Max(1, Mathf.RoundToInt(_currentProjectileDamage));
    private int HeadDamage() => Mathf.Max(1, Mathf.RoundToInt(_currentProjectileDamage * _currentHeadshotMultiplier));

    protected Rigidbody _rb;

    private Mesh _originalMesh;
    private Material _originalMaterial;

    private Mesh _resolvedReflectedMesh;
    private Material _resolvedReflectedMaterial;

    private ProjectileType _initialType;

    private static ThirdPersonController _playerController;
    private static StatHandler _statHandler;

    // Run-time state set by the Exploding Projectiles tarot card. Kept static (not on the prefab) so
    // projectiles already sitting in the object pool pick up the change, and the prefab asset is never edited.
    private static bool s_playerProjectilesExplode = false;
    private static int s_playerExplosionDamage = 5;

    /// <summary>
    /// Resets the exploding state when entering play mode, in case domain reload is turned off.
    /// </summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        s_playerProjectilesExplode = false;
        s_playerExplosionDamage = 5;
    }

    // ----------------------------------------- Unity Defaults -------------------------------------------- //

    /// <summary>
    /// A method that runs once when this GameObject is created
    /// </summary>
    protected virtual void Awake()
    {
        TryGetComponent(out _rb);

        meshFilter = GetComponent<MeshFilter>();
        meshRenderer = GetComponent<MeshRenderer>();

        _originalMesh = meshFilter.sharedMesh;
        _originalMaterial = meshRenderer.sharedMaterial;

        _initialType = _type;

        ResolveReflectedVisuals();
    }

    /// <summary>
    /// A method that runs once per frame
    /// </summary>
    protected virtual void Update()
    {
        _timer -= Time.deltaTime;

        if (_timer <= 0f)
        {
            DisableProjectile();
        }
    }

    /// <summary>
    /// A method that runs when this GameObject is enabled
    /// </summary>
    protected virtual void OnEnable()
    {
        if (TryGetComponent<TrailRenderer>(out TrailRenderer trail))
        {
            trail.Clear();
        }

        // Undo anything a reflect changed on this instance before it was pooled.
        _type = _initialType;

        ResetProjectileMeshAndMaterial();
        SetProjectileStats();

        _timer = _currentProjectileLifespan;

        // Use the stat-modified pierce, not the base value, or pierce upgrades do nothing.
        _currentRemainingPierce = Mathf.Max(1, Mathf.RoundToInt(_currentProjectilePierce));
        _alreadyHit.Clear();

        Move();
    }

    /// <summary>
    /// A method that runs when this GameObject is disabled, which for a pooled projectile is the
    /// moment it is returned to the pool.
    /// </summary>
    protected virtual void OnDisable()
    {
        // Don't carry a stale shooter reference into the next use of this object.
        enemyWhoShotThisProjectile = null;
    }

    // --------------------------------------- Projectile Motion ------------------------------------------------//

    /// <Summary>
    /// Zeros the projectile's linear and angular velocity, then launches it forward with the current projectile speed
    /// </Summary>
    private void Move()
    {
        if (_rb == null)
        { return; }

        _rb.linearVelocity = Vector3.zero;
        _rb.angularVelocity = Vector3.zero;
        _rb.AddForce(transform.forward * _currentProjectileSpeed, ForceMode.VelocityChange);
    }

    // --------------------------------------- Collision Behavior -----------------------------------------------//

    /// <Summary>
    /// Runs when the projectile is triggered by another collider. Checks if the object collided with is an enemy or player, and causes them to take damage
    /// depending on if the projectile came from the other. Reduces projectile's remaining pierce and disables it if pierce reaches 0.
    /// </Summary>
    private void OnTriggerEnter(Collider otherCollider)
    {
        GameObject objectHit = otherCollider.gameObject;

        if (otherCollider.CompareTag("Environment"))
        {
            PlayExplosionSFX();
            DisableProjectile();
            return;
        }

        bool isHead = otherCollider.CompareTag("EnemyHead");
        bool isPlayer = objectHit.CompareTag("Player");
        bool isEnemy = objectHit.CompareTag("Enemy") || isHead;

        // Ignore our own team: player shots pass through the player,
        // enemy shots pass through enemies. Nothing is used up.
        if ((_type == ProjectileType.Player && isPlayer) ||
            (_type == ProjectileType.Enemy && isEnemy))
        {
            return;
        }

        HealthComponent hc = otherCollider.GetComponentInParent<HealthComponent>();

        // Hit something solid with no health (wall, floor, prop): stop here.
        if (!otherCollider.isTrigger && hc == null)
        {
            PlayExplosionSFX();
            DisableProjectile();
            return;
        }

        if (hc != null)
        {
            if (hc.gameObject.CompareTag("Player") && PlayerIsParrying())
            {
                ReflectProjectile();
                _playerController.NotifyParrySuccess();
                return;
            }

            if (_alreadyHit.TryGetValue(hc, out bool wasHead))
            {
                // Already hit this target. Only upgrade body -> head, never double-dip.
                if (wasHead || !isHead)
                    return;

                hc.Damage(HeadDamage() - BodyDamage());
                _alreadyHit[hc] = true;
                return;
            }

            _alreadyHit[hc] = isHead;
            hc.Damage(isHead ? HeadDamage() : BodyDamage());
            if (_type == ProjectileType.Player)
            {
                OnPlayerProjectileHitEnemy?.Invoke();
            }
            else
            {
                OnEnemyProjectileHitPlayer?.Invoke();
            }

            _currentRemainingPierce -= 1;

            if (_currentRemainingPierce <= 0)
            {
                PlayExplosionSFX();
                DisableProjectile();
            }
        }
    }

    /// <Summary>
    /// Turns an enemy projectile into a player projectile aimed back at whoever fired it, swaps in the
    /// reflected visuals, and doubles its damage.
    /// </Summary>
    private void ReflectProjectile()
    {
        _type = ProjectileType.Player;

        if (enemyWhoShotThisProjectile != null)
        {
            transform.LookAt(enemyWhoShotThisProjectile.transform.position);
        }

        SwitchProjectileMeshAndMaterial(_resolvedReflectedMesh, _resolvedReflectedMaterial);

        _currentProjectileDamage *= 2;

        Move();
    }

    /// <Summary>
    /// True if the player is currently parrying. Resolves and caches the controller on first use.
    /// </Summary>
    private bool PlayerIsParrying()
    {
        if (_playerController == null)
        {
            _playerController = FindAnyObjectByType<ThirdPersonController>();
        }

        return _playerController != null && _playerController.ParryActive();
    }

    /// <summary>
    ///  This method calls the SetActive() method to disable the object from the scene.
    /// </summary>
    private void DisableProjectile()
    {
        if (gameObject.activeSelf)
        {
            Detonate(transform.position);
            ObjectPool.instance.ReturnPooledObject(gameObject);
        }
    }

    /// <Summary>
    /// Plays the fizzle/impact sound at the projectile's position. Played through the AudioManager
    /// so the sound isn't cut off when this projectile is returned to the pool.
    /// Only player projectiles (including reflected ones) make a sound for now.
    /// </Summary>
    private void PlayExplosionSFX()
    {
        // TODO: play a sound when an enemy projectile hits the player. Needs its own SFX (not the
        // player impact sound): add a clip + macro to AudioManager, e.g. PlayPlayerHit().
        if (_type != ProjectileType.Player)
        {
            return;
        }

        AudioManager.Instance?.PlayProjectileImpact(transform.position);
    }

    void Detonate(Vector3 point)
    {
        // Only projectiles the player fired explode (reflected enemy shots don't).
        if (!s_playerProjectilesExplode || _initialType != ProjectileType.Player)
        {
            return;
        }

        if (explosionPrefab != null)
        {
            Instantiate(explosionPrefab, point, Quaternion.identity);
        }

        _explosionHits.Clear();

        Collider[] inRadius = Physics.OverlapSphere(point, _explosionRadius, _enemyLayers);

        foreach (Collider col in inRadius)
        {
            HealthComponent hc = col.GetComponentInParent<HealthComponent>();

            // One enemy owns several colliders (body + EnemyHead), so only damage it once.
            // Skip enemies this projectile already hit directly: the explosion is bonus damage for the others.
            if (hc == null || _alreadyHit.ContainsKey(hc) || !_explosionHits.Add(hc))
            {
                continue;
            }

            // No OnPlayerProjectileHitEnemy here: that event counts projectile hits (e.g. Lifesteal Shot),
            // and one shot should count once, not once per enemy in the blast.
            hc.Damage(s_playerExplosionDamage);
        }
    }

    // ------------------------------------- Switching Projectile Mesh/Material -------------------------------------------//

    /// <summary>
    /// Switches the projectile's mesh and material to the given ones, if they are not null. If either is null, that property is left unchanged.
    /// </summary>
    /// <param name="newMesh"></param> the new mesh to use for the projectile. If null, the projectile's mesh is not changed.
    /// <param name="newMaterial"></param> the new material to use for the projectile. If null, the projectile's material is not changed.
    public void SwitchProjectileMeshAndMaterial(Mesh newMesh, Material newMaterial)
    {
        if (meshFilter == null || meshRenderer == null)
        {
            return;
        }

        if (newMesh != null)
        {
            meshFilter.sharedMesh = newMesh;
        }

        if (newMaterial != null)
        {
            meshRenderer.sharedMaterial = newMaterial;
        }
    }

    /// <summary>
    /// Resets the projectile's mesh and material to the original ones it had when it was first created. This is useful for pooled projectiles that may have been reflected and had their visuals changed.
    /// </summary>
    private void ResetProjectileMeshAndMaterial()
    {
        if (meshFilter == null || meshRenderer == null)
        {
            return;
        }

        meshFilter.sharedMesh = _originalMesh;
        meshRenderer.sharedMaterial = _originalMaterial;
    }

    /// <Summary>
    /// Works out the mesh and material used for reflected projectiles, once, at Awake.
    /// </Summary>
    private void ResolveReflectedVisuals()
    {
        _resolvedReflectedMesh = _reflectedMesh;
        _resolvedReflectedMaterial = _reflectedMaterial;

        if (_resolvedReflectedMesh == null && !string.IsNullOrEmpty(_reflectedMeshResourcePath))
        {
            _resolvedReflectedMesh = LoadMeshFromModel(_reflectedMeshResourcePath);
        }

        if (_resolvedReflectedMaterial == null && !string.IsNullOrEmpty(_reflectedMaterialResourcePath))
        {
            _resolvedReflectedMaterial = Resources.Load<Material>(_reflectedMaterialResourcePath);
        }

        if (_resolvedReflectedMesh == null && _resolvedReflectedMaterial == null)
        {
            Debug.LogWarning(
                $"{name}: reflected visuals unresolved, parried shots will keep their original look. " +
                $"mesh={(_resolvedReflectedMesh == null ? "null" : _resolvedReflectedMesh.name)} " +
                $"(path '{_reflectedMeshResourcePath}'), " +
                $"material={(_resolvedReflectedMaterial == null ? "null" : _resolvedReflectedMaterial.name)} " +
                $"(path '{_reflectedMaterialResourcePath}').",
                this);
        }
    }

    /// <Summary>
    /// Loads a model asset (an .fbx, for instance) from Resources and returns the mesh its own MeshFilter uses.
    /// </Summary>
    private static Mesh LoadMeshFromModel(string resourcePath)
    {
        GameObject model = Resources.Load<GameObject>(resourcePath);

        if (model == null)
        {
            return null;
        }

        MeshFilter modelFilter = model.GetComponentInChildren<MeshFilter>();

        return modelFilter != null ? modelFilter.sharedMesh : null;
    }

    // --------------------------------------------- Projectile Stats -------------------------------------------------- //

    /// <Summary>
    /// Sets the projetile's stats if it's a player projectile based on the stat handler's current stat values. Has protections for if the stat doesn't exist in
    /// the Stat enum by setting the current value to the base value.
    /// </Summary>
    private void SetProjectileStats()
    {
        _currentProjectileDamage = _baseProjectileDamage;
        _currentProjectileSpeed = _baseProjectileSpeed;
        _currentProjectileLifespan = _baseProjectileLifespan;
        _currentProjectilePierce = _baseProjectilePierce;
        _currentHeadshotMultiplier = _baseHeadshotMultiplier;

        if (_type == ProjectileType.Enemy)
        {
            return;
        }

        if (_statHandler == null)
        {
            _statHandler = FindAnyObjectByType<StatHandler>();
        }

        if (_statHandler == null)
        {
            return;
        }

        _currentProjectileDamage = (_statHandler.GetStat(Stat.AttackDamage) != 0f) ? _statHandler.GetStat(Stat.AttackDamage) * _baseProjectileDamage : _baseProjectileDamage;
        _currentProjectileSpeed = (_statHandler.GetStat(Stat.ProjectileSpeed) != 0f) ? _statHandler.GetStat(Stat.ProjectileSpeed) * _baseProjectileSpeed : _baseProjectileSpeed;
        _currentProjectileLifespan = (_statHandler.GetStat(Stat.ProjectileLifespan) != 0f) ? _statHandler.GetStat(Stat.ProjectileLifespan) * _baseProjectileLifespan : _baseProjectileLifespan;
        _currentProjectilePierce = (_statHandler.GetStat(Stat.ProjectilePierce) != 0f) ? _statHandler.GetStat(Stat.ProjectilePierce) * _baseProjectilePierce : _baseProjectilePierce;
        _currentHeadshotMultiplier = (_statHandler.GetStat(Stat.HeadshotMultiplier) != 0f) ? _statHandler.GetStat(Stat.HeadshotMultiplier) * _baseHeadshotMultiplier : _baseHeadshotMultiplier;
    }

    /// <Summary>
    /// Raises OnPlayerProjectileFired. Called by the shooter after the projectile is activated, so
    /// the shot's stats are already locked in. Not raised from OnEnable, because the object pool
    /// also enables projectiles when it creates them, which would fire the event without a shot.
    /// </Summary>
    public static void NotifyPlayerProjectileFired()
    {
        OnPlayerProjectileFired?.Invoke();
    }

    /// <Summary>
    /// Sets only the currentProjectileDamage to a specific value
    /// </Summary>
    public void SetOnlyDamage(int damage)
    {
        _currentProjectileDamage = damage;
    }

    /// <Summary>
    /// Sets only the currentProjectileSpeed to a specific value
    /// </Summary>
    public void SetOnlySpeed(float speed)
    {
        _currentProjectileSpeed = speed;
    }

    /// <Summary>
    /// Sets only the currentProjectileLifespan to a specific value
    /// </Summary>
    public void SetOnlyLifespan(float lifespan)
    {
        _currentProjectileLifespan = lifespan;
    }

    /// <Summary>
    /// Sets only the currentProjectilePierce to a specific value
    /// </Summary>
    public void SetOnlyPierce(int pierce)
    {
        _currentProjectilePierce = pierce;
    }

    // ------------------------------------------------ Generic Setters -------------------------------------------------- //

    /// <summary>
    /// Sets the enemy who shot this projectile, so that it can be reflected back at them if the player parries it.
    /// </summary>
    /// <param name="enemy"></param> The GameObject of the enemy who shot this projectile. This is used to determine where to aim the projectile when it is reflected by the player.
    public void SetEnemyWhoShotThisProjectile(GameObject enemy)
    {
        enemyWhoShotThisProjectile = enemy;
    }

    /// <summary>
    /// Turns exploding on or off for every player projectile, including ones already in the pool.
    /// </summary>
    public static void SetPlayerProjectilesExplode(bool isExploding)
    {
        s_playerProjectilesExplode = isExploding;
    }

    /// <summary>
    /// Sets the explosion damage dealt by every player projectile.
    /// </summary>
    public static void SetPlayerExplosionDamage(int damage)
    {
        s_playerExplosionDamage = damage;
    }
}
