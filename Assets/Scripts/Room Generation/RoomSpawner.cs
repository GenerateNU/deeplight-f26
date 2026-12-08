using UnityEngine;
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
    [SerializeField] private KeyCode debugSpawnKey = KeyCode.R;
    [SerializeField] private bool debugKeyEnabled = false;
    [Tooltip("Spawn contents on Start. Turned off at runtime by FloorBuilder, which spawns rooms itself.")]
    [SerializeField] private bool spawnOnStart = true;

    [SerializeField] private AudioSource roomClearSFX;

    private List<GameObject> spawnedObjects = new List<GameObject>();

    private RngStream Rng => rngConfig.Get(RngStreamsConfig.RngStreamType.LevelGen);

    private int enemyCount = 0;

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

    /// <summary>
    /// Runs once per frame.
    /// </summary>
    void Update()
    {
        if (debugKeyEnabled && Input.GetKeyDown(debugSpawnKey))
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
    /// Checks if there is room data, an rng. Then Despawns any entities still in
    /// the spawn pool, and spawns new entities of each respective category (Enemy, Item) at their randomly
    /// selected spawn points.
    /// </summary>
    public void Spawn()
    {
        if (roomData == null)
        {
            Debug.LogWarning("No RoomData assigned.", this);
            return;
        }

        if (rngConfig == null)
        {
            Debug.LogWarning("No RngStreamsConfig assigned.", this);
            return;
        }

        Despawn();

        SpawnPoint[] points = GetComponentsInChildren<SpawnPoint>();
        RngStream rng = Rng;

        SpawnCategory(points, SpawnType.Enemy, roomData.RollEnemyCount(rng), roomData.PickEnemyPrefab, rng);
        SpawnCategory(points, SpawnType.Item, roomData.RollItemCount(rng), roomData.PickItemPrefab, rng);

        if (enemyCount == 0)
        {
            OnRoomCleared?.Invoke();
        }
    }

    /// <summary>
    /// Despawns all enemies left in spawnedObjects.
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
        }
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
            OnRoomCleared?.Invoke();
            roomClearSFX.Play();
            Debug.Log("Room cleared");
        }
    }

    // FOR TESTING PURPOSES CAN BE DELETED LATER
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
}
