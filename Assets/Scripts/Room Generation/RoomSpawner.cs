using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using System;

/// <summary>
/// Functionality for spawning entities in rooms using a roomData file
/// </summary>
public class RoomSpawner : MonoBehaviour
{
    [Header("Room Data File")]
    [SerializeField] private RoomData roomData;

    [Header("RNG")]
    [SerializeField] private RngStreamsConfig rngConfig;

    [Header("Spawning")]
    [Tooltip("Spawn contents on Start. Turned off at runtime by FloorBuilder, which spawns rooms itself.")]
    [SerializeField] private bool spawnOnStart = true;

    [Header("Enemy Appear Effect")]
    [Tooltip("Dust gathers where each enemy spawns (the door effect), then the enemy appears with a poof. Enemies are inactive until then")]
    [SerializeField] private bool enemiesAppearWithDust = true;
    [Tooltip("World size of the dust cloud if the enemy has no renderers to measure")]
    [SerializeField] private Vector3 fallbackEnemyDustSize = new Vector3(1f, 2f, 1f);

    private List<GameObject> spawnedObjects = new List<GameObject>();

    // Set by FloorBuilder so this room's contents don't depend on the order rooms are entered in
    private bool hasSeed;
    private int seed;

    private int enemyCount = 0;

    /// <summary>
    /// True once Spawn has run. Spawn does nothing while this is true
    /// </summary>
    public bool HasSpawned { get; private set; }

    /// <summary>
    /// True once every enemy spawned in this room is dead (or the room spawned with none)
    /// </summary>
    public bool IsCleared { get; private set; }

    /// <summary>
    /// True if this room spawned at least one enemy. Only rooms that were fought through earn a
    /// tarot card reward; a room that spawns empty is cleared during Spawn and gives nothing
    /// </summary>
    public bool HadEnemies { get; private set; }

    /// <summary>
    /// Called when all enemies in the room die
    /// </summary>
    public event Action OnRoomCleared;

    // ----------------------------------- UNITY DEFAULTS ---------------------------------------//

    /// <summary>
    /// Runs at the start of the scene. Spawns the room's contents unless auto spawning was turned
    /// off, which FloorBuilder does so it can spawn rooms itself in a fixed order.
    /// </summary>
    void Start()
    {
        if (spawnOnStart)
        {
            Spawn();
        }
    }

    // ---------------------------------------- ENEMY SPAWNING -----------------------------------//

    /// <summary>
    /// Stops this room from spawning its contents on Start. Call this right after instantiating
    /// the room (before its Start runs) when something else will call Spawn, so the room does
    /// not spawn twice or draw from the RNG out of order.
    /// </summary>
    public void DisableAutoSpawn()
    {
        spawnOnStart = false;
    }

    /// <summary>
    /// Gives this room its own seed, so its contents are the same no matter when or in what order
    /// the player enters rooms. Without a seed the room draws from the shared LevelGen stream
    /// </summary>
    /// <param name="roomSeed">The seed for this room's contents</param>
    public void SetSeed(int roomSeed)
    {
        seed = roomSeed;
        hasSeed = true;
    }

    /// <summary>
    /// Spawns entities of each category (Enemy, Item) at randomly selected spawn points. Only
    /// spawns once: later calls do nothing until Despawn resets the room
    /// </summary>
    public void Spawn()
    {
        if (HasSpawned)
        {
            return;
        }

        if (roomData == null)
        {
            Debug.LogWarning("No RoomData assigned.", this);
            return;
        }

        RngStream rng = GetRng();
        if (rng == null)
        {
            Debug.LogWarning("No seed set and no RngStreamsConfig assigned.", this);
            return;
        }

        Despawn();
        HasSpawned = true;

        SpawnPoint[] points = GetComponentsInChildren<SpawnPoint>();

        SpawnCategory(points, SpawnType.Enemy, roomData.RollEnemyCount(rng), roomData.PickEnemyPrefab, rng);
        SpawnCategory(points, SpawnType.Item, roomData.RollItemCount(rng), roomData.PickItemPrefab, rng);

        HadEnemies = enemyCount > 0;

        if (enemyCount == 0)
        {
            MarkCleared();
        }
    }

    /// <summary>
    /// Gets the stream to spawn from. A seeded room gets a fresh stream from its seed every
    /// time, so a respawn rolls the same contents
    /// </summary>
    /// <returns>
    /// (RngStream) this room's stream, the shared LevelGen stream, or null if neither is available
    /// </returns>
    private RngStream GetRng()
    {
        if (hasSeed)
        {
            RngStream stream = new RngStream();
            stream.Init(seed);
            return stream;
        }

        return rngConfig != null ? rngConfig.Get(RngStreamsConfig.RngStreamType.LevelGen) : null;
    }

    /// <summary>
    /// Despawns all enemies left in spawnedObjects and resets the room so it can spawn again
    /// </summary>
    public void Despawn()
    {
        foreach (GameObject obj in spawnedObjects)
        {
            if (obj != null)
            {
                Destroy(obj);
            }
        }
        spawnedObjects.Clear();
        enemyCount = 0;
        HasSpawned = false;
        IsCleared = false;
        HadEnemies = false;
    }

    /// <summary>
    /// Finds all candidate spawn points of the selected type, then randomly spawns entities
    /// at those spawn points from the room data's spawn table until there are no more
    /// available candidate spawn points, or there are no more available entities.
    /// </summary>
    /// <param name="allPoints"> All spawn points in the room.
    /// <param name="type"> The type of entities to spawn.
    /// <param name="desiredCount"> The number of entities to spawn in the room.
    /// <param name="pickPrefab"> A funtion call to the desired entity selection function in the
    /// room data file.
    private void SpawnCategory(
        SpawnPoint[] allPoints,
        SpawnType type,
        int desiredCount,
        System.Func<RngStream, GameObject> pickPrefab,
        RngStream rng)
    {
        var candidates = new List<SpawnPoint>();
        foreach (SpawnPoint point in allPoints)
        {
            if (point.Type == type)
            {
                candidates.Add(point);
            }
        }

        if (desiredCount > candidates.Count)
        {
            Debug.LogWarning("Less candidates available than the desired count.", this);
            desiredCount = candidates.Count;
        }

        for (int i = 0; i < desiredCount; i++)
        {
            int j = rng.Range(i, candidates.Count);
            (candidates[i], candidates[j]) = (candidates[j], candidates[i]);

            GameObject prefab = pickPrefab(rng);
            if (prefab == null)
            {
                Debug.LogWarning($"{name}: {type} spawn table has no valid entries.", this);
                return;
            }

            Transform point = candidates[i].transform;
            GameObject instance = Instantiate(prefab, point.position, point.rotation, transform);
            HealthComponent hp = instance.GetComponent<HealthComponent>();
            if (hp != null)
            {
                if (type == SpawnType.Enemy)
                {
                    enemyCount++;
                    hp.OnDeath += HandleEnemyDeath;
                }
            }
            spawnedObjects.Add(instance);

            if (type == SpawnType.Enemy && enemiesAppearWithDust)
            {
                StartCoroutine(AppearWithDust(instance));
            }
        }
    }

    /// <summary>
    /// Hides a just-spawned enemy while dust gathers where it stands, then turns it on with a poof.
    /// It is already counted for the room, so the room can't count as cleared while it is hidden.
    /// While inactive it can't move, shoot or be hit
    /// </summary>
    /// <param name="enemy">The enemy that was just spawned</param>
    private IEnumerator AppearWithDust(GameObject enemy)
    {
        Bounds bounds = GetDustBounds(enemy);
        enemy.SetActive(false);

        float gatherTime = DoorPoofEffect.PlayGather(bounds);
        if (gatherTime > 0f)
        {
            yield return new WaitForSeconds(gatherTime);
        }

        // The room may have been despawned while the dust gathered
        if (enemy == null)
        {
            yield break;
        }

        enemy.SetActive(true);
        DoorPoofEffect.PlayPoof(bounds);
    }

    /// <summary>
    /// The space an enemy fills, from its renderers, for sizing the dust cloud
    /// </summary>
    /// <param name="enemy">The spawned enemy</param>
    /// <returns>
    /// (Bounds) the combined bounds of its renderers, or fallbackEnemyDustSize around its position
    /// </returns>
    private Bounds GetDustBounds(GameObject enemy)
    {
        Renderer[] renderers = enemy.GetComponentsInChildren<Renderer>();
        Bounds bounds = new Bounds(enemy.transform.position + Vector3.up * fallbackEnemyDustSize.y * 0.5f, fallbackEnemyDustSize);
        bool found = false;

        foreach (Renderer rend in renderers)
        {
            // Particles and trails have unreliable bounds before they've played
            if (rend is ParticleSystemRenderer || rend is TrailRenderer)
            {
                continue;
            }

            if (!found)
            {
                bounds = rend.bounds;
                found = true;
            }
            else
            {
                bounds.Encapsulate(rend.bounds);
            }
        }

        return bounds;
    }

    /// <summary>
    /// When an enemy dies, subtracts from the enemy count and triggers OnRoomCleared
    /// when there are no more enemies.
    /// </summary>
    private void HandleEnemyDeath()
    {
        enemyCount--;
        if (enemyCount <= 0)
        {
            // The clear sound plays when the doors unlock (RoomDoors), after the tarot card reward
            MarkCleared();
        }
    }

    /// <summary>
    /// Marks the room cleared and raises OnRoomCleared, once per spawn
    /// </summary>
    private void MarkCleared()
    {
        if (IsCleared)
        {
            return;
        }

        IsCleared = true;
        OnRoomCleared?.Invoke();
    }

#if UNITY_EDITOR
    [ContextMenu("Debug: Kill All Enemies")]
    private void DebugKillAll()
    {
        foreach (GameObject obj in spawnedObjects)
        {
            if (obj == null)
            {
                continue;
            }

            HealthComponent hp = obj.GetComponent<HealthComponent>();
            if (hp != null)
            {
                hp.Damage(hp.GetCurrentHealth());
            }
        }
    }
#endif
}
