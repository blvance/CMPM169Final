using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

public class BspChunkDungeonGenerator : MonoBehaviour
{
    [Header("Scene output")]
    [SerializeField] private Tilemap dungeonTilemap = null;
    [SerializeField] private TileBase floorRuleTile = null;
    [SerializeField] private TileBase wallRuleTile = null;

    [Header("Doors")]
    [SerializeField] private TileBase horizontalDoorTile = null;
    [SerializeField] private TileBase verticalDoorTile = null;
    [SerializeField, Min(1)] private int minimumDoorSpacing = 4;
    [SerializeField, Min(1)] private int maximumDoorGap = 16;
    [SerializeField, Min(0)] private int cornerClearance = 2;
    [SerializeField, Range(0f, 1f)] private float wallRunDoorChance = 0.35f;

    [Header("Chunks")]
    [SerializeField, Range(1, 4)] private int chunksX = 2;
    [SerializeField, Range(1, 4)] private int chunksY = 2;
    [SerializeField, Min(24)] private int chunkWidth = 40;
    [SerializeField, Min(24)] private int chunkHeight = 32;
    [SerializeField, Min(2)] private int borderRingWidth = 3;
    [SerializeField, Min(2)] private int wallThickness = 2;
    [SerializeField, Min(2)] private int corridorWidth = 3;
    [SerializeField, Range(1, 4)] private int bspDepth = 2;
    [SerializeField, Range(2, 4)] private int portalWidth = 2;
    [SerializeField, Min(0)] private int worldSeed = 1;

    [Header("BSP room sizes")]
    [SerializeField, Min(1)] private int roomPadding = 2;
    [SerializeField, Min(4)] private int minimumLeafSize = 10;
    [SerializeField, Min(4)] private int minimumRoomWidth = 6;
    [SerializeField, Min(4)] private int maximumRoomWidth = 12;
    [SerializeField, Min(4)] private int minimumRoomHeight = 5;
    [SerializeField, Min(4)] private int maximumRoomHeight = 9;
    [SerializeField, Range(0f, 1f)] private float cornerNotchChance = 0.35f;

    private bool[,] floorCells;
    private int worldWidth;
    private int worldHeight;

    private sealed class DoorWallRun
    {
        public readonly List<Vector2Int> Cells = new List<Vector2Int>();
        public bool Horizontal;
        public int FloorSide;
    }

    private void Start()
    {
        GenerateChunks();
    }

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

        for (int chunkY = 0; chunkY < chunksY; chunkY++)
        {
            for (int chunkX = 0; chunkX < chunksX; chunkX++)
            {
                GenerateChunk(chunkX, chunkY);
            }
        }

        CarveSharedPortals();
        DrawWorld();
        PlaceDoors();
    }

    private bool ValidateSetup()
    {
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

        int innerMargin = wallThickness + borderRingWidth + 1;
        int minimumLeafForRoom = Mathf.Max(minimumRoomWidth, minimumRoomHeight) + 2 * roomPadding;
        if (chunksX < 1 || chunksY < 1 || chunkWidth < 24 || chunkHeight < 24
            || wallThickness < 2 || borderRingWidth < 3 || corridorWidth < 2
            || chunkWidth - 2 * innerMargin < minimumLeafSize
            || chunkHeight - 2 * innerMargin < minimumLeafSize
            || minimumLeafSize < minimumLeafForRoom)
        {
            Debug.LogError("Chunk dimensions, border sizes, or minimum leaf size cannot fit the requested rooms.", this);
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
        System.Random random = new System.Random(HashSeed(worldSeed, chunkX, chunkY, 1));

        CarveBorderRing(originX, originY);

        int innerMargin = wallThickness + borderRingWidth + 1;
        RectInt innerArea = new RectInt(
            innerMargin,
            innerMargin,
            chunkWidth - 2 * innerMargin,
            chunkHeight - 2 * innerMargin);

        Vector2Int representativeRoom = BuildBsp(
            innerArea,
            bspDepth,
            originX,
            originY,
            random);

        Vector2Int ringPoint = FindNearestRingPoint(representativeRoom);
        CarvePassage(representativeRoom, ringPoint, originX, originY, random);
    }

    private void CarveBorderRing(int originX, int originY)
    {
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
        System.Random random)
    {
        bool canSplitVertically = area.width >= minimumLeafSize * 2;
        bool canSplitHorizontally = area.height >= minimumLeafSize * 2;

        if (depth == 0 || (!canSplitVertically && !canSplitHorizontally))
        {
            return CarveRoom(area, originX, originY, random);
        }

        bool splitVertically = canSplitVertically
            && (!canSplitHorizontally
                || (area.width >= area.height ? random.Next(3) != 0 : random.Next(3) == 0));

        RectInt firstArea;
        RectInt secondArea;
        if (splitVertically)
        {
            int split = random.Next(
                area.xMin + minimumLeafSize,
                area.xMax - minimumLeafSize + 1);
            firstArea = new RectInt(area.xMin, area.yMin, split - area.xMin, area.height);
            secondArea = new RectInt(split, area.yMin, area.xMax - split, area.height);
        }
        else
        {
            int split = random.Next(
                area.yMin + minimumLeafSize,
                area.yMax - minimumLeafSize + 1);
            firstArea = new RectInt(area.xMin, area.yMin, area.width, split - area.yMin);
            secondArea = new RectInt(area.xMin, split, area.width, area.yMax - split);
        }

        Vector2Int firstRoom = BuildBsp(firstArea, depth - 1, originX, originY, random);
        Vector2Int secondRoom = BuildBsp(secondArea, depth - 1, originX, originY, random);
        CarvePassage(firstRoom, secondRoom, originX, originY, random);
        return firstRoom;
    }

    private Vector2Int CarveRoom(
        RectInt area,
        int originX,
        int originY,
        System.Random random)
    {
        int roomWidthLimit = Mathf.Min(maximumRoomWidth, area.width - 2 * roomPadding);
        int roomHeightLimit = Mathf.Min(maximumRoomHeight, area.height - 2 * roomPadding);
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

    private Vector2Int FindNearestRingPoint(Vector2Int point)
    {
        int ringOffset = wallThickness + (borderRingWidth - 1) / 2;
        Vector2Int[] ringPoints =
        {
            new Vector2Int(ringOffset, Mathf.Clamp(point.y, wallThickness, chunkHeight - wallThickness - 1)),
            new Vector2Int(chunkWidth - ringOffset - 1, Mathf.Clamp(point.y, wallThickness, chunkHeight - wallThickness - 1)),
            new Vector2Int(Mathf.Clamp(point.x, wallThickness, chunkWidth - wallThickness - 1), ringOffset),
            new Vector2Int(Mathf.Clamp(point.x, wallThickness, chunkWidth - wallThickness - 1), chunkHeight - ringOffset - 1)
        };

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

    private void CarveSharedPortals()
    {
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

        dungeonTilemap.ClearAllTiles();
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
        if (horizontalDoorTile == null && verticalDoorTile == null)
        {
            Debug.LogWarning("No door tiles are assigned. Assign horizontal and vertical door tiles to generate doors.", this);
            return;
        }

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
            DoorWallRun run = FindRunForDoor(placedDoors[i], runs);
            if (run != null)
            {
#if UNITY_EDITOR
                if (!Application.isPlaying && i == 0)
                {
                    UnityEditor.Undo.RecordObject(dungeonTilemap, "Place Generated Doors");
                }
#endif
                dungeonTilemap.SetTile(
                    new Vector3Int(placedDoors[i].x, placedDoors[i].y, 0),
                    GetDoorTile(run));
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
        bool[,] visited = new bool[worldWidth, worldHeight];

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
                AddRunCells(run, x - stepX, y - stepY, -stepX, -stepY, visited);
                AddRunCells(run, x + stepX, y + stepY, stepX, stepY, visited);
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

        bool north = IsFloorCell(x, y + 1);
        bool south = IsFloorCell(x, y - 1);
        bool east = IsFloorCell(x + 1, y);
        bool west = IsFloorCell(x - 1, y);
        int adjacentFloorCount = (north ? 1 : 0) + (south ? 1 : 0)
            + (east ? 1 : 0) + (west ? 1 : 0);

        if (adjacentFloorCount != 1)
        {
            return false;
        }

        if (north || south)
        {
            horizontal = true;
            floorSide = north ? 1 : -1;
        }
        else
        {
            floorSide = east ? 1 : -1;
        }

        return true;
    }

    private bool IsFloorCell(int x, int y)
    {
        return IsInsideWorld(x, y) && floorCells[x, y];
    }

    private bool TryPlaceDoorsOnRun(
        DoorWallRun run,
        List<Vector2Int> placedDoors,
        System.Random random)
    {
        int firstUsable = cornerClearance;
        int usableCount = run.Cells.Count - cornerClearance * 2;
        if (usableCount <= 0)
        {
            return false;
        }

        List<Vector2Int> runDoors = new List<Vector2Int>();
        int lastIndex = usableCount - 1;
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
        return run.Horizontal ? horizontalDoorTile : verticalDoorTile;
    }

    private static void Shuffle<T>(List<T> items, System.Random random)
    {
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
        if (localX >= 0 && localX < chunkWidth && localY >= 0 && localY < chunkHeight)
        {
            SetFloor(originX + localX, originY + localY);
        }
    }

    private void SetFloor(int x, int y)
    {
        if (IsInsideWorld(x, y))
        {
            floorCells[x, y] = true;
        }
    }

    private bool IsInsideWorld(int x, int y)
    {
        return x >= 0 && x < worldWidth && y >= 0 && y < worldHeight;
    }

    private static int HashSeed(int seed, int x, int y, int salt)
    {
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
