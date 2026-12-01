using UnityEngine;
using UnityEngine.Tilemaps;

public class BspChunkDungeonGenerator : MonoBehaviour
{
    [Header("Scene output")]
    [SerializeField] private Tilemap dungeonTilemap = null;
    [SerializeField] private TileBase floorRuleTile = null;
    [SerializeField] private TileBase wallRuleTile = null;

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
