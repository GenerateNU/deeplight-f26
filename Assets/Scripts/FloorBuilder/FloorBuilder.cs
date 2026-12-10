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

    [Header("Player Spawn")]
    [Tooltip("The player to move into the start room. If empty, it is found by the Player tag.")]
    [SerializeField] private Transform player;
    [Tooltip("Layers the floor is on. The spawn ray only hits these, so props and enemies are ignored.")]
    [SerializeField] private LayerMask floorMask;
    [Tooltip("How far above the floor the player is placed.")]
    [SerializeField] private float spawnHeightAboveFloor = 1.5f;
    [Tooltip("How far above the spawn point the floor ray starts. Must be above the floor but below any ceiling.")]
    [SerializeField] private float spawnRayStartHeight = 10f;

    // The player spawns at one of these offsets from the start room's center, checked by hand to
    // be clear in every room
    private static readonly Vector3[] PlayerSpawnOffsets =
    {
        new Vector3(0f, 0f, 3f),
        new Vector3(3f, 0f, 0f),
        new Vector3(0f, 0f, -3f),
        new Vector3(-3f, 0f, 0f)
    };

    private FloorLayout layout;
    private GameObject startRoom;
    private Dictionary<Vector2Int, RoomDoors> roomDoorsByPosition = new Dictionary<Vector2Int, RoomDoors>();
    private List<RoomSpawner> roomsGenerated = new List<RoomSpawner>();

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
        startRoom = null;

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
        PlacePlayer();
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

        if (node.type == RoomType.Start)
        {
            startRoom = room;
        }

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
    /// Moves the player into the start room at one of a few spots near its center, picked from the
    /// Cosmetic stream so it never shifts the layout or room contents. A ray cast down finds the
    /// floor there, and the player is placed spawnHeightAboveFloor above it. If the ray misses,
    /// the player is placed that same height above the start room's own position instead
    /// </summary>
    private void PlacePlayer()
    {
        if (startRoom == null)
        {
            Debug.LogWarning("No start room was built, so the player was not moved.", this);
            return;
        }

        if (player == null)
        {
            GameObject found = GameObject.FindGameObjectWithTag("Player");
            if (found == null)
            {
                Debug.LogWarning("No player found to place in the start room.", this);
                return;
            }
            player = found.transform;
        }

        RngStream rng = rngConfig.Get(RngStreamsConfig.RngStreamType.Cosmetic);
        Vector3 offset = PlayerSpawnOffsets[rng.Range(0, PlayerSpawnOffsets.Length)];
        Vector3 spot = startRoom.transform.position + offset;

        Vector3 position;
        Vector3 rayOrigin = spot + Vector3.up * spawnRayStartHeight;
        if (Physics.Raycast(rayOrigin, Vector3.down, out RaycastHit hit, spawnRayStartHeight * 2f,
                floorMask, QueryTriggerInteraction.Ignore))
        {
            position = hit.point + Vector3.up * spawnHeightAboveFloor;
        }
        else
        {
            Debug.LogWarning("Spawn ray found no floor in the start room, using a fixed height.", this);
            position = spot + Vector3.up * spawnHeightAboveFloor;
        }

        if (player.TryGetComponent(out Rigidbody rb))
        {
            rb.position = position;
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }
        player.position = position;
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

        // Goes through GameManager so the win counts toward meta progression (OnRunEnded)
        GameManager.Instance?.PlayerWonGame();
    }
}
