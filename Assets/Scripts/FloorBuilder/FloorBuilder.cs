using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEngine;

/// <summary>
/// Builds the floor in the scene from a generated layout: places one room prefab per unit, bakes
/// a NavMesh over the placed rooms, then has each room spawn its contents in placement order.
/// Doors and corridors are not built yet
/// </summary>
public class FloorBuilder : MonoBehaviour
{
    [Header("Layout")]
    [SerializeField] private LayoutParams layoutParams = new LayoutParams();

    [Header("Rooms")]
    [SerializeField] private List<GameObject> roomPrefabs = new List<GameObject>();

    [Header("RNG")]
    [SerializeField] private RngStreamsConfig rngConfig;

    [Header("Navigation")]
    [Tooltip("Baked at runtime after the rooms are placed and before enemies spawn. Set it to " +
             "collect Children so it only reads the rooms, which are placed under this object.")]
    [SerializeField] private NavMeshSurface navMeshSurface;

    private FloorLayout layout;

    // ----------------------------------- UNITY DEFAULTS ---------------------------------------//

    /// <summary>
    /// Builds the floor when the scene starts.
    /// </summary>
    void Start()
    {
        Build();
    }

    // ----------------------------------------- BUILDING ---------------------------------------//

    /// <summary>
    /// Generates a layout from the LevelGen stream, places a room for every unit, bakes the
    /// NavMesh, then spawns each room's contents. Spawning waits for the bake because enemies use
    /// NavMeshAgents, which need a NavMesh under them when they are created. Rooms are visited in
    /// placement order so they draw from the shared stream in the same order every run.
    /// </summary>
    public void Build()
    {
        if (rngConfig == null)
        {
            Debug.LogWarning("No RngStreamsConfig assigned.", this);
            return;
        }

        if (roomPrefabs.Count == 0)
        {
            Debug.LogWarning("No room prefabs assigned.", this);
            return;
        }

        RngStream rng = rngConfig.Get(RngStreamsConfig.RngStreamType.LevelGen);
        layout = FloorGenerator.Generate(rng, layoutParams, roomPrefabs.Count);

        List<RoomSpawner> spawners = new List<RoomSpawner>();
        foreach (LayoutNode node in layout.placementOrder)
        {
            RoomSpawner spawner = PlaceRoom(node);
            if (spawner != null)
            {
                spawners.Add(spawner);
            }
        }

        BakeNavMesh();

        foreach (RoomSpawner spawner in spawners)
        {
            spawner.Spawn();
        }
    }

    /// <summary>
    /// Places the room prefab for one unit at its world position and stops it from spawning on
    /// its own, so its contents can be spawned after the NavMesh is baked
    /// </summary>
    /// <param name="node">The unit to place</param>
    /// <returns>
    /// (RoomSpawner) the room's spawner, or null if the room has none
    /// </returns>
    private RoomSpawner PlaceRoom(LayoutNode node)
    {
        GameObject prefab = roomPrefabs[node.roomNum];
        GameObject room = Instantiate(prefab, GridToWorld(node.gridPosition), Quaternion.identity, transform);

        RoomSpawner spawner = room.GetComponentInChildren<RoomSpawner>();
        if (spawner == null)
        {
            Debug.LogWarning($"{prefab.name} has no RoomSpawner.", room);
            return null;
        }

        spawner.DisableAutoSpawn();
        return spawner;
    }

    /// <summary>
    /// Bakes the NavMesh over the placed rooms. Without one, enemies spawn but cannot move
    /// </summary>
    private void BakeNavMesh()
    {
        // TODO: Consider the performance of this bake once dynamic loading is added
        if (navMeshSurface == null)
        {
            Debug.LogWarning("No NavMeshSurface assigned, so enemies will not be able to move.", this);
            return;
        }

        navMeshSurface.BuildNavMesh();
    }

    /// <summary>
    /// Converts a grid position to a world position. Each grid position is one whole
    /// node (room plus corridors), so neighboring positions are unitSize apart. Grid x maps to
    /// world x and grid y maps to world z
    /// </summary>
    /// <param name="gridPosition">The grid position of a unit</param>
    /// <returns>
    /// (Vector3) the world position of the unit's center, relative to this object
    /// </returns>
    private Vector3 GridToWorld(Vector2Int gridPosition)
    {
        float size = LayoutParams.UnitSize;
        return transform.position + new Vector3(gridPosition.x * size, 0f, gridPosition.y * size);
    }
}
