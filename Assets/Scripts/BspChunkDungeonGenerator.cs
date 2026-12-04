using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Tilemaps;

// Builds a logical floor layout first, then paints it into the assigned scene Tilemap.
public class BspChunkDungeonGenerator : MonoBehaviour
{
    [Header("Scene output")]
    [SerializeField] private Tilemap dungeonTilemap = null;
    [SerializeField] private TileBase floorRuleTile = null;
    [SerializeField] private TileBase wallRuleTile = null;

    [Header("Starting room")]
    [SerializeField] private Transform player = null;
    [SerializeField, Min(4)] private int spawnRoomWidth = 10;
    [SerializeField, Min(4)] private int spawnRoomHeight = 8;

    [Header("Doors")]
    [SerializeField] private TileBase horizontalDoorTile = null;
    [SerializeField] private TileBase verticalDoorTile = null;
    [SerializeField] private DoorPreviewPanel doorPreviewPanel = null;
    [SerializeField] private string doorImageCategory = "";
    [Tooltip("Additional blocker layers. The dungeon Tilemap's own layer is always checked.")]
    [SerializeField] private LayerMask wallClickBlockerLayers;
    [SerializeField, Min(0.5f)] private float doorInteractionRadius = 3f;
    // Corrects the orientation of the door artwork without rotating the wall or floor tiles.
    [SerializeField] private float doorRotationDegrees = 180f;
    // Minimum spacing applies across the whole map; maximumDoorGap applies along a selected straight wall run.
    [SerializeField, Min(1)] private int minimumDoorSpacing = 4;
    [SerializeField, Min(1)] private int maximumDoorGap = 16;
    // Leave this many candidate wall cells unused at each end of a run.
    [SerializeField, Min(0)] private int cornerClearance = 2;
    [SerializeField, Range(0f, 1f)] private float wallRunDoorChance = 0.35f;

    // The total grid size is these chunk counts multiplied by each chunk's dimensions.
    [Header("Chunks")]
    [SerializeField, Range(1, 4)] private int chunksX = 2;
    [SerializeField, Range(1, 4)] private int chunksY = 2;
    [SerializeField, Min(24)] private int chunkWidth = 40;
    [SerializeField, Min(24)] private int chunkHeight = 32;
    [SerializeField, Min(2)] private int borderRingWidth = 3;
    [Tooltip("Number of separate room-network connections to carve into each chunk's outer ring.")]
    [SerializeField, Min(1)] private int ringConnectionsPerChunk = 2;
    [SerializeField, Min(2)] private int wallThickness = 2;
    [SerializeField, Min(2)] private int corridorWidth = 3;
    [SerializeField, Range(1, 4)] private int bspDepth = 2;
    // Portals are the shared openings between neighboring chunks.
    [SerializeField, Range(2, 4)] private int portalWidth = 2;
    [SerializeField, Min(0)] private int worldSeed = 1;

    [Header("BSP room sizes")]
    // roomPadding is the empty gap inside a leaf around its room; leaf size also limits BSP splitting.
    [SerializeField, Min(1)] private int roomPadding = 2;
    [SerializeField, Min(4)] private int minimumLeafSize = 10;
    [SerializeField, Min(4)] private int minimumRoomWidth = 6;
    [SerializeField, Min(4)] private int maximumRoomWidth = 12;
    [SerializeField, Min(4)] private int minimumRoomHeight = 5;
    [SerializeField, Min(4)] private int maximumRoomHeight = 9;
    [SerializeField, Range(0f, 1f)] private float cornerNotchChance = 0.35f;

    // This array is the generator's logical map: true means walkable floor, false means not floor.
    // Walls and doors are derived from it later when the layout is drawn.
    private bool[,] floorCells;
    private int worldWidth;
    private int worldHeight;
    private Vector2Int playerSpawnCell;
    private int ignoreDoorInputThroughFrame;

    private sealed class DoorWallRun
    {
        // Candidate wall cells in order along one straight wall edge.
        public readonly List<Vector2Int> Cells = new List<Vector2Int>();

        // True means the wall stretches along X; otherwise it stretches along Y.
        public bool Horizontal;

        // Sign of the direction from the wall cell toward its adjacent floor cell.
        public int FloorSide;
    }

    private void Start()
    {
        ignoreDoorInputThroughFrame = Time.frameCount;
        // Generate automatically when the scene starts; use the component menu to regenerate in the Editor.
        GenerateChunks();
    }

    private void Update()
    {
        Mouse mouse = Mouse.current;
        if (!Application.isPlaying || floorCells == null || mouse == null
            || Time.frameCount <= ignoreDoorInputThroughFrame
            || !mouse.leftButton.wasPressedThisFrame)
        {
            return;
        }

        if (doorPreviewPanel == null)
        {
            doorPreviewPanel = FindFirstObjectByType<DoorPreviewPanel>();
        }

        if (doorPreviewPanel != null && doorPreviewPanel.IsOpen)
        {
            return;
        }

        Camera inputCamera = Camera.main;
        if (inputCamera == null)
        {
            Debug.LogError("A camera tagged MainCamera is required to click generated doors.", this);
            return;
        }

        Vector2 screenPosition = mouse.position.ReadValue();
        Vector3 worldPosition = inputCamera.ScreenToWorldPoint(
            new Vector3(screenPosition.x, screenPosition.y, Mathf.Abs(inputCamera.transform.position.z)));
        Vector3Int cell = dungeonTilemap.WorldToCell(worldPosition);
        TileBase clickedTile = dungeonTilemap.GetTile(cell);
        if (clickedTile != horizontalDoorTile && clickedTile != verticalDoorTile)
        {
            return;
        }

        if (player == null)
        {
            Debug.LogError("Assign the Player Transform to enable door interaction range checks.", this);
            return;
        }

        Vector2 doorPosition = dungeonTilemap.GetCellCenterWorld(cell);
        Vector2 playerPosition = player.position;
        if ((playerPosition - doorPosition).sqrMagnitude > doorInteractionRadius * doorInteractionRadius
            || DoorClickBlocker.IsBlocked(worldPosition, wallClickBlockerLayers)
            || DoorClickBlocker.IsBlockedBetween(
                playerPosition,
                doorPosition,
                wallClickBlockerLayers,
                dungeonTilemap.gameObject.layer,
                player.gameObject,
                null))
        {
            return;
        }

        doorPreviewPanel = DoorPreviewPanel.GetOrCreate();
        string doorId = "seed_" + worldSeed + "_x" + cell.x + "_y" + cell.y;
        int doorSeed = DoorPoemWriter.SeedFor(doorId);
        Sprite image = DoorImagePool.Pick(doorSeed, doorImageCategory);
        if (image == null)
        {
            Debug.LogWarning(
                "No door images were found. Use Tools > Pixabay Door Image Fetcher to download images into Resources/DoorImages/Pixabay.",
                this);
        }

        doorPreviewPanel.ShowForDoor(
            image,
            "Door - " + doorId + " (seed " + doorSeed + ")",
            DoorPoemWriter.Write(doorId),
            player,
            doorPosition,
            doorInteractionRadius);
    }

    // High-level pipeline: validate settings, build each chunk, connect borders, draw tiles, then add doors.
    // With unchanged settings and seed, the seeded random choices reproduce the same layout.
    [ContextMenu("Generate BSP Chunks")]
    public void GenerateChunks()
    {
        if (!ValidateSetup())
        {
            return;
        }

        worldWidth = chunksX * chunkWidth;
        worldHeight = chunksY * chunkHeight;
        floorCells = new bool[worldWidth, worldHeight];

        // Chunk origins are offsets into the one larger world grid, not separate Tilemaps.
        for (int chunkY = 0; chunkY < chunksY; chunkY++)
        {
            for (int chunkX = 0; chunkX < chunksX; chunkX++)
            {
                GenerateChunk(chunkX, chunkY);
            }
        }

        // Connect neighboring chunks before drawing walls around the finished floor plan.
        CarveSharedPortals();
        DrawWorld();
        PlaceDoors();
        MovePlayerToSpawn();
    }

    private bool ValidateSetup()
    {
        // Stop early with a clear Console error rather than generating a blank or partial map.
        if (dungeonTilemap == null || floorRuleTile == null || wallRuleTile == null)
        {
            Debug.LogError("Assign a Tilemap, a floor RuleTile, and a wall RuleTile.", this);
            return false;
        }

        if (floorRuleTile == wallRuleTile)
        {
            Debug.LogError("Floor and wall must use different RuleTiles.", this);
            return false;
        }

        // Make sure the room area left after the border ring can still hold the smallest BSP leaf and room.
        int innerMargin = wallThickness + borderRingWidth + 1;
        int minimumLeafForRoom = Mathf.Max(minimumRoomWidth, minimumRoomHeight) + 2 * roomPadding;
        int innerWidth = chunkWidth - 2 * innerMargin;
        int innerHeight = chunkHeight - 2 * innerMargin;
        if (chunksX < 1 || chunksY < 1 || chunkWidth < 24 || chunkHeight < 24
            || wallThickness < 2 || borderRingWidth < 3 || corridorWidth < 2
            || ringConnectionsPerChunk < 1
            || innerWidth < minimumLeafSize
            || innerHeight < minimumLeafSize
            || minimumLeafSize < minimumLeafForRoom)
        {
            Debug.LogError("Chunk dimensions, border sizes, or minimum leaf size cannot fit the requested rooms.", this);
            return false;
        }

        if (spawnRoomWidth < 4 || spawnRoomHeight < 4
            || spawnRoomWidth > innerWidth || spawnRoomHeight > innerHeight
            || innerWidth - wallThickness - spawnRoomWidth - roomPadding < minimumLeafSize)
        {
            Debug.LogError("The starting room must fit inside the first chunk while leaving enough width for BSP rooms beside it.", this);
            return false;
        }

        if (minimumRoomWidth < 4 || minimumRoomHeight < 4
            || maximumRoomWidth < minimumRoomWidth || maximumRoomHeight < minimumRoomHeight
            || portalWidth < 2 || portalWidth > borderRingWidth + corridorWidth)
        {
            Debug.LogError("Room size or portal width settings are invalid.", this);
            return false;
        }

        if (minimumDoorSpacing < 1 || maximumDoorGap < minimumDoorSpacing || cornerClearance < 0)
        {
            Debug.LogError("Door spacing must be positive, the maximum gap must not be smaller than minimum spacing, and corner clearance cannot be negative.", this);
            return false;
        }

        return true;
    }

    private void GenerateChunk(int chunkX, int chunkY)
    {
        int originX = chunkX * chunkWidth;
        int originY = chunkY * chunkHeight;
        // Each chunk gets its own random stream, so changing another chunk does not consume its random values.
        System.Random random = new System.Random(HashSeed(worldSeed, chunkX, chunkY, 1));

        // The ring is a predictable hallway; rooms and connectors go inside it.
        CarveBorderRing(originX, originY);

        // Keep BSP rooms away from the border ring and the wall band around the chunk edge.
        int innerMargin = wallThickness + borderRingWidth + 1;
        RectInt innerArea = new RectInt(
            innerMargin,
            innerMargin,
            chunkWidth - 2 * innerMargin,
            chunkHeight - 2 * innerMargin);
        List<Vector2Int> roomCenters = new List<Vector2Int>();

        if (chunkX == 0 && chunkY == 0)
        {
            // Reserve the left side of the first chunk for a fixed room; BSP fills the area beside it.
            Vector2Int spawnRoomCenter = CarveSpawnRoom(innerArea, originX, originY);
            playerSpawnCell = new Vector2Int(originX + spawnRoomCenter.x, originY + spawnRoomCenter.y);
            roomCenters.Add(spawnRoomCenter);

            int bspStartX = innerArea.xMin + wallThickness + spawnRoomWidth + roomPadding;
            RectInt bspArea = new RectInt(
                bspStartX,
                innerArea.yMin,
                innerArea.xMax - bspStartX,
                innerArea.height);

            Vector2Int representativeRoom = BuildBsp(
                bspArea,
                bspDepth,
                originX,
                originY,
                random,
                roomCenters);

            // Connect the fixed room to the BSP network before adding its extra ring exits.
            CarvePassage(spawnRoomCenter, representativeRoom, originX, originY, random);
            ConnectRoomsToRing(roomCenters, spawnRoomCenter, originX, originY, random);
        }
        else
        {
            Vector2Int representativeRoom = BuildBsp(
                innerArea,
                bspDepth,
                originX,
                originY,
                random,
                roomCenters);

            // Multiple exits let players reach the ring without retracing one corridor.
            ConnectRoomsToRing(roomCenters, representativeRoom, originX, originY, random);
        }
    }

    private Vector2Int CarveSpawnRoom(RectInt innerArea, int originX, int originY)
    {
        int roomY = innerArea.yMin + (innerArea.height - spawnRoomHeight) / 2;
        RectInt spawnRoom = new RectInt(
            innerArea.xMin + wallThickness,
            roomY,
            spawnRoomWidth,
            spawnRoomHeight);

        for (int x = spawnRoom.xMin; x < spawnRoom.xMax; x++)
        {
            for (int y = spawnRoom.yMin; y < spawnRoom.yMax; y++)
            {
                SetFloor(originX + x, originY + y);
            }
        }

        return new Vector2Int(
            spawnRoom.xMin + spawnRoom.width / 2,
            spawnRoom.yMin + spawnRoom.height / 2);
    }

    private void MovePlayerToSpawn()
    {
        // Editor generation previews the map but should not move the player's scene object.
        if (!Application.isPlaying)
        {
            return;
        }

        if (player == null)
        {
            Debug.LogWarning("Assign the Player Transform to place the player in the starting room.", this);
            return;
        }

        Vector3 spawnPosition = dungeonTilemap.GetCellCenterWorld(
            new Vector3Int(playerSpawnCell.x, playerSpawnCell.y, 0));
        Rigidbody2D playerBody = player.GetComponent<Rigidbody2D>();
        if (playerBody != null)
        {
            playerBody.position = new Vector2(spawnPosition.x, spawnPosition.y);
        }
        else
        {
            player.position = new Vector3(spawnPosition.x, spawnPosition.y, player.position.z);
        }
    }

    private void CarveBorderRing(int originX, int originY)
    {
        // Leave wallThickness cells at the chunk edge, then carve a hallway band inside them.
        // The overlapping bands at the four sides form a continuous rectangular ring.
        int horizontalStart = wallThickness;
        int horizontalEnd = chunkWidth - wallThickness;
        int bottomStart = wallThickness;
        int topStart = chunkHeight - wallThickness - borderRingWidth;
        int leftStart = wallThickness;
        int rightStart = chunkWidth - wallThickness - borderRingWidth;
        int verticalEnd = chunkHeight - wallThickness;

        for (int x = horizontalStart; x < horizontalEnd; x++)
        {
            for (int offset = 0; offset < borderRingWidth; offset++)
            {
                SetFloor(originX + x, originY + bottomStart + offset);
                SetFloor(originX + x, originY + topStart + offset);
            }
        }

        for (int y = leftStart; y < verticalEnd; y++)
        {
            for (int offset = 0; offset < borderRingWidth; offset++)
            {
                SetFloor(originX + wallThickness + offset, originY + y);
                SetFloor(originX + rightStart + offset, originY + y);
            }
        }
    }

    private Vector2Int BuildBsp(
        RectInt area,
        int depth,
        int originX,
        int originY,
        System.Random random,
        List<Vector2Int> roomCenters)
    {
        // A split is allowed only when both resulting leaves can meet minimumLeafSize.
        bool canSplitVertically = area.width >= minimumLeafSize * 2;
        bool canSplitHorizontally = area.height >= minimumLeafSize * 2;

        // A leaf becomes a room. Otherwise split it and connect the two resulting rooms.
        if (depth == 0 || (!canSplitVertically && !canSplitHorizontally))
        {
            Vector2Int roomCenter = CarveRoom(area, originX, originY, random);
            roomCenters.Add(roomCenter);
            return roomCenter;
        }

        // Prefer splitting along the longer dimension, but occasionally use the other axis for variety.
        bool splitVertically = canSplitVertically
            && (!canSplitHorizontally
                || (area.width >= area.height ? random.Next(3) != 0 : random.Next(3) == 0));

        RectInt firstArea;
        RectInt secondArea;
        if (splitVertically)
        {
            // Choose a split point that leaves enough width on both sides.
            int split = random.Next(
                area.xMin + minimumLeafSize,
                area.xMax - minimumLeafSize + 1);
            firstArea = new RectInt(area.xMin, area.yMin, split - area.xMin, area.height);
            secondArea = new RectInt(split, area.yMin, area.xMax - split, area.height);
        }
        else
        {
            // The same minimum-leaf constraint applies to the upper and lower halves.
            int split = random.Next(
                area.yMin + minimumLeafSize,
                area.yMax - minimumLeafSize + 1);
            firstArea = new RectInt(area.xMin, area.yMin, area.width, split - area.yMin);
            secondArea = new RectInt(area.xMin, split, area.width, area.yMax - split);
        }

        // Recurse until the leaves become rooms; then connect these sibling subtrees.
        Vector2Int firstRoom = BuildBsp(firstArea, depth - 1, originX, originY, random, roomCenters);
        Vector2Int secondRoom = BuildBsp(secondArea, depth - 1, originX, originY, random, roomCenters);
        CarvePassage(firstRoom, secondRoom, originX, originY, random);
        return firstRoom;
    }

    private Vector2Int CarveRoom(
        RectInt area,
        int originX,
        int originY,
        System.Random random)
    {
        // Padding keeps each room away from its leaf boundary, leaving space for corridors and walls.
        int roomWidthLimit = Mathf.Min(maximumRoomWidth, area.width - 2 * roomPadding);
        int roomHeightLimit = Mathf.Min(maximumRoomHeight, area.height - 2 * roomPadding);
        // Random.Next uses an exclusive upper bound, so add one to allow the configured maximum.
        int roomWidth = random.Next(minimumRoomWidth, roomWidthLimit + 1);
        int roomHeight = random.Next(minimumRoomHeight, roomHeightLimit + 1);
        int roomX = random.Next(area.xMin + roomPadding, area.xMax - roomPadding - roomWidth + 1);
        int roomY = random.Next(area.yMin + roomPadding, area.yMax - roomPadding - roomHeight + 1);
        RectInt room = new RectInt(roomX, roomY, roomWidth, roomHeight);

        for (int x = room.xMin; x < room.xMax; x++)
        {
            for (int y = room.yMin; y < room.yMax; y++)
            {
                SetFloor(originX + x, originY + y);
            }
        }

        // Remove one seeded corner cell occasionally to make rooms less perfectly rectangular.
        if (roomWidth >= 4 && roomHeight >= 4 && random.NextDouble() < cornerNotchChance)
        {
            int notchX = random.Next(0, 2) == 0 ? room.xMin : room.xMax - 1;
            int notchY = random.Next(0, 2) == 0 ? room.yMin : room.yMax - 1;
            floorCells[originX + notchX, originY + notchY] = false;
        }

        return new Vector2Int(room.xMin + room.width / 2, room.yMin + room.height / 2);
    }

    private void CarvePassage(
        Vector2Int start,
        Vector2Int end,
        int originX,
        int originY,
        System.Random random)
    {
        // Connect room centers with a two-segment L. Randomizing the bend order avoids one repeated layout pattern.
        if (random.Next(0, 2) == 0)
        {
            CarveHorizontal(start.y, start.x, end.x, originX, originY);
            CarveVertical(end.x, start.y, end.y, originX, originY);
        }
        else
        {
            CarveVertical(start.x, start.y, end.y, originX, originY);
            CarveHorizontal(end.y, start.x, end.x, originX, originY);
        }
    }

    private void CarveHorizontal(int centerY, int startX, int endX, int originX, int originY)
    {
        // Convert endpoints to increasing bounds, then paint corridorWidth cells around the center line.
        int firstX = Mathf.Min(startX, endX);
        int lastX = Mathf.Max(startX, endX);
        int firstY = centerY - corridorWidth / 2;
        for (int x = firstX; x <= lastX; x++)
        {
            for (int offset = 0; offset < corridorWidth; offset++)
            {
                SetChunkFloor(originX, originY, x, firstY + offset);
            }
        }
    }

    private void CarveVertical(int centerX, int startY, int endY, int originX, int originY)
    {
        // Vertical equivalent of CarveHorizontal; SetChunkFloor clips cells to this chunk.
        int firstY = Mathf.Min(startY, endY);
        int lastY = Mathf.Max(startY, endY);
        int firstX = centerX - corridorWidth / 2;
        for (int y = firstY; y <= lastY; y++)
        {
            for (int offset = 0; offset < corridorWidth; offset++)
            {
                SetChunkFloor(originX, originY, firstX + offset, y);
            }
        }
    }

    private void ConnectRoomsToRing(
        List<Vector2Int> roomCenters,
        Vector2Int anchor,
        int originX,
        int originY,
        System.Random random)
    {
        int connectionCount = Mathf.Min(ringConnectionsPerChunk, roomCenters.Count);
        if (connectionCount == 0)
        {
            return;
        }

        List<Vector2Int> connectedRooms = new List<Vector2Int> { anchor };
        List<Vector2Int> usedRingPoints = new List<Vector2Int>();
        Vector2Int firstRingPoint = FindNearestRingPoint(anchor);
        CarvePassage(anchor, firstRingPoint, originX, originY, random);
        usedRingPoints.Add(firstRingPoint);

        for (int i = 1; i < connectionCount; i++)
        {
            Vector2Int room = FindMostDistantUnconnectedRoom(roomCenters, connectedRooms);
            Vector2Int ringPoint;
            if (!TryFindDistinctRingPoint(room, usedRingPoints, out ringPoint))
            {
                Debug.LogWarning("Could not find another distinct outer-ring exit for this chunk.", this);
                break;
            }

            CarvePassage(room, ringPoint, originX, originY, random);
            connectedRooms.Add(room);
            usedRingPoints.Add(ringPoint);
        }
    }

    private Vector2Int FindMostDistantUnconnectedRoom(
        List<Vector2Int> roomCenters,
        List<Vector2Int> connectedRooms)
    {
        Vector2Int bestRoom = roomCenters[0];
        int bestDistance = -1;
        for (int i = 0; i < roomCenters.Count; i++)
        {
            Vector2Int candidate = roomCenters[i];
            bool alreadyConnected = false;
            int minimumDistance = int.MaxValue;
            for (int j = 0; j < connectedRooms.Count; j++)
            {
                int distance = (candidate - connectedRooms[j]).sqrMagnitude;
                if (distance == 0)
                {
                    alreadyConnected = true;
                    break;
                }

                minimumDistance = Mathf.Min(minimumDistance, distance);
            }

            if (!alreadyConnected && minimumDistance > bestDistance)
            {
                bestRoom = candidate;
                bestDistance = minimumDistance;
            }
        }

        return bestRoom;
    }

    private bool TryFindDistinctRingPoint(
        Vector2Int point,
        List<Vector2Int> usedRingPoints,
        out Vector2Int ringPoint)
    {
        ringPoint = Vector2Int.zero;
        Vector2Int[] candidates = GetRingPoints(point);
        int minimumSeparation = Mathf.Max(1, corridorWidth);
        for (int separationPass = 0; separationPass < 2; separationPass++)
        {
            int bestDistance = int.MaxValue;
            bool found = false;
            for (int i = 0; i < candidates.Length; i++)
            {
                int distance = (point - candidates[i]).sqrMagnitude;
                bool used = false;
                bool farEnough = true;
                for (int j = 0; j < usedRingPoints.Count; j++)
                {
                    int separation = (candidates[i] - usedRingPoints[j]).sqrMagnitude;
                    if (separation == 0)
                    {
                        used = true;
                        break;
                    }

                    if (separation < minimumSeparation * minimumSeparation)
                    {
                        farEnough = false;
                    }
                }

                if (!used && (separationPass == 1 || farEnough) && distance < bestDistance)
                {
                    ringPoint = candidates[i];
                    bestDistance = distance;
                    found = true;
                }
            }

            if (found)
            {
                return true;
            }
        }

        return false;
    }

    private Vector2Int FindNearestRingPoint(Vector2Int point)
    {
        Vector2Int[] ringPoints = GetRingPoints(point);
        Vector2Int nearest = ringPoints[0];
        int nearestDistance = (point - nearest).sqrMagnitude;
        for (int i = 1; i < ringPoints.Length; i++)
        {
            int distance = (point - ringPoints[i]).sqrMagnitude;
            if (distance < nearestDistance)
            {
                nearest = ringPoints[i];
                nearestDistance = distance;
            }
        }

        return nearest;
    }

    private Vector2Int[] GetRingPoints(Vector2Int point)
    {
        int ringOffset = wallThickness + (borderRingWidth - 1) / 2;
        return new[]
        {
            new Vector2Int(ringOffset, Mathf.Clamp(point.y, wallThickness, chunkHeight - wallThickness - 1)),
            new Vector2Int(chunkWidth - ringOffset - 1, Mathf.Clamp(point.y, wallThickness, chunkHeight - wallThickness - 1)),
            new Vector2Int(Mathf.Clamp(point.x, wallThickness, chunkWidth - wallThickness - 1), ringOffset),
            new Vector2Int(Mathf.Clamp(point.x, wallThickness, chunkWidth - wallThickness - 1), chunkHeight - ringOffset - 1)
        };
    }

    private void CarveSharedPortals()
    {
        // Open every internal chunk seam once. The shared-edge hash means either neighbor would get
        // the same portal position, independent of which chunk was generated first.
        for (int chunkY = 0; chunkY < chunksY; chunkY++)
        {
            for (int chunkX = 0; chunkX < chunksX; chunkX++)
            {
                if (chunkX < chunksX - 1)
                {
                    int edgeX = chunkX + 1;
                    int offset = GetPortalOffset(edgeX, chunkY, true, chunkHeight);
                    int centerX = edgeX * chunkWidth;
                    int centerY = chunkY * chunkHeight + offset;
                    CarveVerticalPortal(centerX, centerY);
                }

                if (chunkY < chunksY - 1)
                {
                    int edgeY = chunkY + 1;
                    int offset = GetPortalOffset(chunkX, edgeY, false, chunkWidth);
                    int centerX = chunkX * chunkWidth + offset;
                    int centerY = edgeY * chunkHeight;
                    CarveHorizontalPortal(centerX, centerY);
                }
            }
        }
    }

    private int GetPortalOffset(int edgeX, int edgeY, bool verticalEdge, int edgeLength)
    {
        // Keep portals away from chunk corners. Orientation is part of the hash so horizontal
        // and vertical edges at the same coordinates do not accidentally share a random stream.
        int margin = wallThickness + borderRingWidth;
        int minimum = margin + 1;
        int maximum = edgeLength - margin - 2;
        if (maximum < minimum)
        {
            return edgeLength / 2;
        }

        int orientation = verticalEdge ? 101 : 202;
        System.Random random = new System.Random(HashSeed(worldSeed, edgeX, edgeY, orientation));
        return random.Next(minimum, maximum + 1);
    }

    private void CarveVerticalPortal(int centerX, int centerY)
    {
        // A vertical seam is a wall running up/down, so the opening spans wall thickness in X
        // and portalWidth along the seam in Y.
        int firstX = centerX - wallThickness;
        int firstY = centerY - portalWidth / 2;
        for (int x = firstX; x < centerX + wallThickness; x++)
        {
            for (int offset = 0; offset < portalWidth; offset++)
            {
                SetFloor(x, firstY + offset);
            }
        }
    }

    private void CarveHorizontalPortal(int centerX, int centerY)
    {
        // A horizontal seam is the rotated equivalent: wall thickness in Y, opening width in X.
        int firstX = centerX - portalWidth / 2;
        int firstY = centerY - wallThickness;
        for (int y = firstY; y < centerY + wallThickness; y++)
        {
            for (int offset = 0; offset < portalWidth; offset++)
            {
                SetFloor(firstX + offset, y);
            }
        }
    }

    private void DrawWorld()
    {
#if UNITY_EDITOR
        if (!Application.isPlaying)
        {
            UnityEditor.Undo.RecordObject(dungeonTilemap, "Generate BSP Chunks");
        }
#endif

        // The logical grid does not store walls. Rebuild the Tilemap from scratch, draw floor,
        // then derive wall cells around every floor cell so no stale tiles remain between runs.
        dungeonTilemap.ClearAllTiles();
        // Use a square/Chebyshev neighborhood, which gives the wall band consistent thickness
        // around horizontal, vertical, and diagonal edges.
        for (int x = 0; x < worldWidth; x++)
        {
            for (int y = 0; y < worldHeight; y++)
            {
                if (!floorCells[x, y])
                {
                    continue;
                }

                dungeonTilemap.SetTile(new Vector3Int(x, y, 0), floorRuleTile);
            }
        }

        for (int x = 0; x < worldWidth; x++)
        {
            for (int y = 0; y < worldHeight; y++)
            {
                if (!floorCells[x, y])
                {
                    continue;
                }

                for (int offsetX = -wallThickness; offsetX <= wallThickness; offsetX++)
                {
                    for (int offsetY = -wallThickness; offsetY <= wallThickness; offsetY++)
                    {
                        if (Mathf.Max(Mathf.Abs(offsetX), Mathf.Abs(offsetY)) == 0)
                        {
                            continue;
                        }

                        int wallX = x + offsetX;
                        int wallY = y + offsetY;
                        if (IsInsideWorld(wallX, wallY) && !floorCells[wallX, wallY])
                        {
                            dungeonTilemap.SetTile(new Vector3Int(wallX, wallY, 0), wallRuleTile);
                        }
                    }
                }
            }
        }

#if UNITY_EDITOR
        if (!Application.isPlaying)
        {
            UnityEditor.EditorUtility.SetDirty(dungeonTilemap);
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(gameObject.scene);
        }
#endif
    }

    private void PlaceDoors()
    {
        // Doors are optional while the art assets are being set up; rooms and walls still draw without them.
        if (horizontalDoorTile == null && verticalDoorTile == null)
        {
            Debug.LogWarning("No door tiles are assigned. Assign horizontal and vertical door tiles to generate doors.", this);
            return;
        }

        // Detect straight wall sections, then shuffle them so selection does not follow scan order.
        List<DoorWallRun> runs = FindDoorWallRuns();
        System.Random random = new System.Random(HashSeed(worldSeed, chunksX, chunksY, 303));
        Shuffle(runs, random);

        bool missingHorizontalTile = false;
        bool missingVerticalTile = false;
        for (int i = 0; i < runs.Count; i++)
        {
            if (runs[i].Horizontal && horizontalDoorTile == null)
            {
                missingHorizontalTile = true;
            }
            else if (!runs[i].Horizontal && verticalDoorTile == null)
            {
                missingVerticalTile = true;
            }
        }

        if (missingHorizontalTile || missingVerticalTile)
        {
            Debug.LogWarning("Assign a door Tile asset for each wall orientation you want to use.", this);
        }

        List<Vector2Int> placedDoors = new List<Vector2Int>();
        // Select a random subset of runs. A selected long run may receive multiple doors to honor maximumDoorGap.
        for (int i = 0; i < runs.Count; i++)
        {
            DoorWallRun run = runs[i];
            if (GetDoorTile(run) == null || random.NextDouble() >= wallRunDoorChance)
            {
                continue;
            }

            TryPlaceDoorsOnRun(run, placedDoors, random);
        }

        if (placedDoors.Count == 0)
        {
            // Avoid an empty result when candidates exist but the random subset selected none.
            for (int i = 0; i < runs.Count; i++)
            {
                if (GetDoorTile(runs[i]) != null && TryPlaceDoorsOnRun(runs[i], placedDoors, random))
                {
                    break;
                }
            }
        }

        for (int i = 0; i < placedDoors.Count; i++)
        {
            // The run tells us which orientation-specific tile belongs at this position.
            DoorWallRun run = FindRunForDoor(placedDoors[i], runs);
            if (run != null)
            {
#if UNITY_EDITOR
                if (!Application.isPlaying && i == 0)
                {
                    UnityEditor.Undo.RecordObject(dungeonTilemap, "Place Generated Doors");
                }
#endif
                Vector3Int cell = new Vector3Int(placedDoors[i].x, placedDoors[i].y, 0);
                dungeonTilemap.SetTile(cell, GetDoorTile(run));
                // Tilemap transforms are per-cell, so this correction affects only the door artwork.
                dungeonTilemap.SetTransformMatrix(
                    cell,
                    Matrix4x4.Rotate(Quaternion.Euler(0f, 0f, doorRotationDegrees)));
            }
        }

#if UNITY_EDITOR
        if (!Application.isPlaying && placedDoors.Count > 0)
        {
            UnityEditor.EditorUtility.SetDirty(dungeonTilemap);
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(gameObject.scene);
        }
#endif
    }

    private List<DoorWallRun> FindDoorWallRuns()
    {
        List<DoorWallRun> runs = new List<DoorWallRun>();
        // A cell can be reached from two scans; visited ensures each candidate belongs to one run only.
        bool[,] visited = new bool[worldWidth, worldHeight];

        // A door candidate must be a wall cell beside exactly one floor cell.
        for (int x = 0; x < worldWidth; x++)
        {
            for (int y = 0; y < worldHeight; y++)
            {
                bool horizontal;
                int floorSide;
                if (visited[x, y] || !TryGetDoorWallSide(x, y, out horizontal, out floorSide))
                {
                    continue;
                }

                DoorWallRun run = new DoorWallRun();
                run.Horizontal = horizontal;
                run.FloorSide = floorSide;
                run.Cells.Add(new Vector2Int(x, y));
                visited[x, y] = true;
                int stepX = horizontal ? 1 : 0;
                int stepY = horizontal ? 0 : 1;
                // Grow from the seed cell in both directions along the wall's tangent.
                AddRunCells(run, x - stepX, y - stepY, -stepX, -stepY, visited);
                AddRunCells(run, x + stepX, y + stepY, stepX, stepY, visited);
                // Put cells into wall order so spacing can be measured by list index.
                run.Cells.Sort((a, b) => horizontal
                    ? a.x.CompareTo(b.x)
                    : a.y.CompareTo(b.y));
                runs.Add(run);
            }
        }

        return runs;
    }

    private void AddRunCells(
        DoorWallRun run,
        int startX,
        int startY,
        int stepX,
        int stepY,
        bool[,] visited)
    {
        int x = startX;
        int y = startY;

        // Stop at a gap, corner, or change in which side contains the floor.
        while (IsInsideWorld(x, y) && !visited[x, y])
        {
            bool horizontal;
            int floorSide;
            if (!TryGetDoorWallSide(x, y, out horizontal, out floorSide)
                || horizontal != run.Horizontal
                || floorSide != run.FloorSide)
            {
                break;
            }

            visited[x, y] = true;
            run.Cells.Add(new Vector2Int(x, y));
            x += stepX;
            y += stepY;
        }
    }

    private bool TryGetDoorWallSide(int x, int y, out bool horizontal, out int floorSide)
    {
        horizontal = false;
        floorSide = 0;
        if (floorCells[x, y]
            || dungeonTilemap.GetTile(new Vector3Int(x, y, 0)) != wallRuleTile)
        {
            return false;
        }

        // Inspect only the four cardinal neighbors: diagonals are allowed around corners,
        // but a door candidate must have one clear room-facing direction.
        bool north = IsFloorCell(x, y + 1);
        bool south = IsFloorCell(x, y - 1);
        bool east = IsFloorCell(x + 1, y);
        bool west = IsFloorCell(x - 1, y);
        int adjacentFloorCount = (north ? 1 : 0) + (south ? 1 : 0)
            + (east ? 1 : 0) + (west ? 1 : 0);

        // Multiple floor neighbors indicate a corner or junction, not a straight wall face.
        if (adjacentFloorCount != 1)
        {
            return false;
        }

        if (north || south)
        {
            // Floor north/south means the wall itself runs horizontally.
            horizontal = true;
            floorSide = north ? 1 : -1;
        }
        else
        {
            // Floor east/west means the wall itself runs vertically.
            floorSide = east ? 1 : -1;
        }

        return true;
    }

    private bool IsFloorCell(int x, int y)
    {
        // Treat positions outside the world as solid/non-floor when checking a wall edge.
        return IsInsideWorld(x, y) && floorCells[x, y];
    }

    private bool TryPlaceDoorsOnRun(
        DoorWallRun run,
        List<Vector2Int> placedDoors,
        System.Random random)
    {
        // Trim both ends first, then choose positions that keep spacing constraints along the run.
        int firstUsable = cornerClearance;
        int usableCount = run.Cells.Count - cornerClearance * 2;
        if (usableCount <= 0)
        {
            return false;
        }

        List<Vector2Int> runDoors = new List<Vector2Int>();
        int lastIndex = usableCount - 1;
        // The first door must be within maximumDoorGap of the run's start.
        int firstDoorMax = Mathf.Min(maximumDoorGap, lastIndex);
        List<int> firstChoices = new List<int>();
        for (int i = 0; i <= firstDoorMax; i++)
        {
            firstChoices.Add(i);
        }
        Shuffle(firstChoices, random);

        int currentIndex = -1;
        for (int i = 0; i < firstChoices.Count; i++)
        {
            Vector2Int candidate = run.Cells[firstUsable + firstChoices[i]];
            if (IsFarEnoughFromDoors(candidate, placedDoors, runDoors))
            {
                currentIndex = firstChoices[i];
                runDoors.Add(candidate);
                break;
            }
        }

        if (currentIndex < 0)
        {
            return false;
        }

        while (lastIndex - currentIndex > maximumDoorGap)
        {
            // If the remaining tail is too long, add another door between minimumDoorSpacing and maximumDoorGap
            // cells after the previous one. Randomizing valid indices avoids evenly spaced patterns.
            int firstNext = currentIndex + minimumDoorSpacing;
            int lastNext = Mathf.Min(currentIndex + maximumDoorGap, lastIndex);
            List<int> nextChoices = new List<int>();
            for (int i = firstNext; i <= lastNext; i++)
            {
                nextChoices.Add(i);
            }
            Shuffle(nextChoices, random);

            bool foundNextDoor = false;
            for (int i = 0; i < nextChoices.Count; i++)
            {
                Vector2Int candidate = run.Cells[firstUsable + nextChoices[i]];
                if (IsFarEnoughFromDoors(candidate, placedDoors, runDoors))
                {
                    currentIndex = nextChoices[i];
                    runDoors.Add(candidate);
                    foundNextDoor = true;
                    break;
                }
            }

            if (!foundNextDoor)
            {
                return false;
            }
        }

        placedDoors.AddRange(runDoors);
        return true;
    }

    private bool IsFarEnoughFromDoors(
        Vector2Int candidate,
        List<Vector2Int> placedDoors,
        List<Vector2Int> runDoors)
    {
        // Compare squared distances to avoid a square root for every candidate check.
        int minimumDistanceSquared = minimumDoorSpacing * minimumDoorSpacing;
        for (int i = 0; i < placedDoors.Count; i++)
        {
            if ((candidate - placedDoors[i]).sqrMagnitude < minimumDistanceSquared)
            {
                return false;
            }
        }

        for (int i = 0; i < runDoors.Count; i++)
        {
            if ((candidate - runDoors[i]).sqrMagnitude < minimumDistanceSquared)
            {
                return false;
            }
        }

        return true;
    }

    private TileBase GetDoorTile(DoorWallRun run)
    {
        // Horizontal wall runs need the horizontal art; vertical runs need the vertical art.
        return run.Horizontal ? horizontalDoorTile : verticalDoorTile;
    }

    private static void Shuffle<T>(List<T> items, System.Random random)
    {
        // Fisher-Yates gives every list ordering an equal chance using this generator's seeded stream.
        for (int i = items.Count - 1; i > 0; i--)
        {
            int swapIndex = random.Next(i + 1);
            T item = items[i];
            items[i] = items[swapIndex];
            items[swapIndex] = item;
        }
    }

    private static DoorWallRun FindRunForDoor(Vector2Int doorPosition, List<DoorWallRun> runs)
    {
        // Recover the run so the door tile matches the wall's horizontal or vertical direction.
        for (int i = 0; i < runs.Count; i++)
        {
            if (runs[i].Cells.Contains(doorPosition))
            {
                return runs[i];
            }
        }

        return null;
    }

    private void SetChunkFloor(int originX, int originY, int localX, int localY)
    {
        // Corridors are planned in chunk-local coordinates; convert them to world-grid coordinates here.
        if (localX >= 0 && localX < chunkWidth && localY >= 0 && localY < chunkHeight)
        {
            SetFloor(originX + localX, originY + localY);
        }
    }

    private void SetFloor(int x, int y)
    {
        // All carving writes through this bounds-checked helper to prevent cross-world array access.
        if (IsInsideWorld(x, y))
        {
            floorCells[x, y] = true;
        }
    }

    private bool IsInsideWorld(int x, int y)
    {
        // Used by both floor carving and wall/portal neighbor checks.
        return x >= 0 && x < worldWidth && y >= 0 && y < worldHeight;
    }

    private static int HashSeed(int seed, int x, int y, int salt)
    {
        // Mix coordinates and a purpose-specific salt into a repeatable random seed.
        unchecked
        {
            int hash = seed;
            hash = (hash ^ x) * 16777619;
            hash = (hash ^ y) * 16777619;
            hash = (hash ^ salt) * 16777619;
            return hash;
        }
    }
}
