using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEngine;

/// <summary>
/// Builds the floor in the scene from a generated layout: places one room prefab per unit, links
/// the doors between neighboring rooms, and bakes a NavMesh over the placed rooms. Rooms do not
/// spawn their contents here: each room spawns when the player first enters it. Corridors are
/// not built yet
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
    private Dictionary<Vector2Int, RoomDoors> roomDoorsByPosition = new Dictionary<Vector2Int, RoomDoors>();
    private List<RoomSpawner> roomsGenerated = new List<RoomSpawner>();
    private StateManager stateManager;

    // ----------------------------------- UNITY DEFAULTS ---------------------------------------//

    /// <summary>
    /// Builds the floor when the scene starts.
    /// </summary>
    void Start()
    {
        if (StateManager.Instance != null)
        {
            stateManager = StateManager.Instance;
        }

        Build();
    }

    // ----------------------------------------- BUILDING ---------------------------------------//

    /// <summary>
    /// Generates a layout from the LevelGen stream, places a room for every unit, links the doors
    /// between neighbors, and bakes the NavMesh. Room contents are not spawned here; each room
    /// spawns when the player first enters it, which is always after this bake, so enemies'
    /// NavMeshAgents have a NavMesh under them when they are created.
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

        roomDoorsByPosition.Clear();

        RngStream rng = rngConfig.Get(RngStreamsConfig.RngStreamType.LevelGen);
        layout = FloorGenerator.Generate(rng, layoutParams, roomPrefabs.Count);

        // place every room
        foreach (LayoutNode node in layout.placementOrder)
        {
            BuildRoom(node, rng);
        }

        // link doors that are connected through corridors for locking mechanic
        foreach (LayoutNode node in layout.placementOrder)
        {
            LinkDoors(node);
        }

        BakeNavMesh();
    }

    /// <summary>
    /// Places the room prefab for one unit at its world position, stops it from spawning on its
    /// own, and sets up its doors. Its contents are spawned later, when the player first enters it
    /// </summary>
    /// <param name="node">The unit to build</param>
    /// <param name="rng">The LevelGen stream, used to give the room its own seed</param>
    private void BuildRoom(LayoutNode node, RngStream rng)
    {
        // Drawn before anything can fail, so every room takes exactly one value from the stream
        // in placement order and the seeds stay the same for a given floor seed
        int roomSeed = rng.Range(int.MinValue, int.MaxValue);

        GameObject prefab = roomPrefabs[node.roomNum];
        GameObject room = Instantiate(prefab, GridToWorld(node.gridPosition), Quaternion.identity, transform);

        RoomSpawner spawner = room.GetComponentInChildren<RoomSpawner>();
        RoomDoors roomDoorsListener = room.GetComponent<RoomDoors>();

        if (spawner == null || roomDoorsListener == null)
        {
            Debug.LogWarning($"{prefab.name} has no RoomSpawner or RoomDoors (listener).", room);
            return;
        }

        spawner.DisableAutoSpawn();
        spawner.SetSeed(roomSeed);
        spawner.OnRoomCleared += CheckAllRoomsForCompletion;
        roomDoorsListener.Init(spawner, node.GetConnectedDirections());
        roomDoorsByPosition[node.gridPosition] = roomDoorsListener;
        roomsGenerated.Add(spawner);
    }

    /// <summary>
    /// Links doors that are connected by corridors together. Rooms that failed to build (e.g. a
    /// prefab missing its RoomSpawner or RoomDoors) are skipped with a warning instead of throwing
    /// </summary>
    /// <param name="node">The unit whose doors to link to its neighbors</param>
    private void LinkDoors(LayoutNode node)
    {
        if (!roomDoorsByPosition.TryGetValue(node.gridPosition, out RoomDoors thisRoom))
        {
            Debug.LogWarning($"No RoomDoors at {node.gridPosition}, so its doors were not linked.", this);
            return;
        }

        foreach (Direction dir in node.GetConnectedDirections())
        {
            Vector2Int neighborPosition = dir.GetNeighbor(node.gridPosition);
            if (!roomDoorsByPosition.TryGetValue(neighborPosition, out RoomDoors otherRoom))
            {
                Debug.LogWarning($"No RoomDoors at {neighborPosition}, so the {dir} door of " +
                                 $"{node.gridPosition} was not linked.", this);
                continue;
            }

            Door.LinkPartners(thisRoom.GetDoor(dir), otherRoom.GetDoor(dir.Opposite()));
        }
    }

    /// <summary>
    /// Bakes the NavMesh over the placed rooms. Without one, enemies spawn but cannot move
    /// </summary>
    private void BakeNavMesh()
    {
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

    public void CheckAllRoomsForCompletion()
    {
        foreach (RoomSpawner spawner in roomsGenerated)
        {
            if (spawner.IsCleared == false)
            {
                return;
            }
        }

        stateManager.SetState(GameState.win);
    }
}
