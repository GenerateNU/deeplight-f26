using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEngine;

/// <summary>
/// Builds the floor in the scene from a generated layout: places one room prefab per unit, links
/// the doors between neighboring rooms, bakes a NavMesh over the placed rooms, then has each room
/// spawn its contents in placement order. Corridors are not built yet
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
    private List<RoomSpawner> spawners = new List<RoomSpawner>();
    private Dictionary<Vector2Int, RoomDoors> roomDoorsByPosition = new Dictionary<Vector2Int, RoomDoors>();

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
    /// between neighbors, bakes the NavMesh, then spawns each room's contents. Spawning waits for
    /// the bake because enemies use NavMeshAgents, which need a NavMesh under them when they are
    /// created. Rooms are visited in placement order so they draw from the shared stream in the
    /// same order every run.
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

        spawners.Clear();
        roomDoorsByPosition.Clear();

        RngStream rng = rngConfig.Get(RngStreamsConfig.RngStreamType.LevelGen);
        layout = FloorGenerator.Generate(rng, layoutParams, roomPrefabs.Count);

        // place every room
        foreach (LayoutNode node in layout.placementOrder)
        {
            BuildRoom(node);
        }

        // link doors that are connected through corridors for locking mechanic
        foreach (LayoutNode node in layout.placementOrder)
        {
            LinkDoors(node);
        }

        BakeNavMesh();

        // spawn spawners last
        foreach (RoomSpawner spawner in spawners)
        {
            spawner.Spawn();
        }
    }

    /// <summary>
    /// Places the room prefab for one unit at its world position, stops it from spawning on its
    /// own, and sets up its doors. Its contents are spawned later, after the NavMesh is baked
    /// </summary>
    /// <param name="node">The unit to build</param>
    private void BuildRoom(LayoutNode node)
    {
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
        roomDoorsListener.Init(spawner, node.GetConnectedDirections());
        roomDoorsByPosition[node.gridPosition] = roomDoorsListener;
        spawners.Add(spawner);
    }

    /// <summary>
    /// Links doors that are connected by corridors together.
    /// </summary>
    /// <param name="node">The unit whose doors to link to its neighbors</param>
    private void LinkDoors(LayoutNode node)
    {
        RoomDoors thisRoom = roomDoorsByPosition[node.gridPosition];

        foreach (Direction dir in node.GetConnectedDirections())
        {
            RoomDoors otherRoom = roomDoorsByPosition[dir.GetNeighbor(node.gridPosition)];
            Door.LinkPartners(thisRoom.GetDoor(dir), otherRoom.GetDoor(dir.Opposite()));
        }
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
