using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

public class DungeonGenerator : MonoBehaviour
{
    [Header("Scene output")]
    [SerializeField] private Tilemap dungeonTilemap = null;
    [SerializeField] private TileBase floorRuleTile = null;
    [SerializeField] private TileBase wallRuleTile = null;

    [Header("Grid")]
    [SerializeField, Min(24)] private int width = 64;
    [SerializeField, Min(24)] private int height = 40;
    [SerializeField, Min(2)] private int corridorWidth = 4;
    [SerializeField, Range(0, 5)] private int branchCount = 3;

    [Header("Rooms")]
    [SerializeField, Range(0, 24)] private int roomCount = 10;
    [SerializeField, Min(4)] private int minimumRoomWidth = 6;
    [SerializeField, Min(4)] private int maximumRoomWidth = 14;
    [SerializeField, Min(4)] private int minimumRoomHeight = 5;
    [SerializeField, Min(4)] private int maximumRoomHeight = 11;
    [SerializeField, Min(0)] private int seed = 1;

    private static readonly Vector2Int[] Directions =
    {
        Vector2Int.up,
        Vector2Int.down,
        Vector2Int.left,
        Vector2Int.right
    };

    private bool[,] corridorCells;
    private bool[,] floorCells;
    private bool[,] roomCells;
    private readonly List<RectInt> rooms = new List<RectInt>();

    private struct CorridorEdge
    {
        public Vector2Int Cell;
        public Vector2Int Direction;

        public CorridorEdge(Vector2Int cell, Vector2Int direction)
        {
            Cell = cell;
            Direction = direction;
        }
    }

    [ContextMenu("Generate Dungeon")]
    public void GenerateDungeon()
    {
        if (!ValidateSetup())
        {
            return;
        }

        corridorCells = new bool[width, height];
        floorCells = new bool[width, height];
        roomCells = new bool[width, height];
        rooms.Clear();

        System.Random random = new System.Random(seed);
        CarveCorridors(random);
        PlaceRooms(random);
        DrawLayout();
    }

    private bool ValidateSetup()
    {
        if (dungeonTilemap == null || floorRuleTile == null || wallRuleTile == null)
        {
            Debug.LogError("Assign a scene Tilemap, a floor RuleTile, and a wall RuleTile.", this);
            return false;
        }

        if (floorRuleTile == wallRuleTile)
        {
            Debug.LogError("Floor and wall must use different RuleTiles.", this);
            return false;
        }

        if (width < 24 || height < 24)
        {
            Debug.LogError("Grid width and height must each be at least 24 cells.", this);
            return false;
        }

        if (corridorWidth < 2 || corridorWidth > Mathf.Min(width, height) - 12)
        {
            Debug.LogError("Corridor width must leave room for rooms on both sides.", this);
            return false;
        }

        if (branchCount < 0 || branchCount > 5 || roomCount < 0 || roomCount > 24)
        {
            Debug.LogError("Branch count or room count is outside its supported range.", this);
            return false;
        }

        if (minimumRoomWidth < 4 || minimumRoomHeight < 4
            || maximumRoomWidth < minimumRoomWidth || maximumRoomHeight < minimumRoomHeight
            || maximumRoomWidth > width - 4 || maximumRoomHeight > height - 4)
        {
            Debug.LogError("Room size settings are invalid for this grid.", this);
            return false;
        }

        return true;
    }

    private void CarveCorridors(System.Random random)
    {
        int spineY = height / 2;
        CarveHorizontalCorridor(spineY, 1, width - 2);

        for (int i = 0; i < branchCount; i++)
        {
            int branchX = (i + 1) * width / (branchCount + 1);
            bool branchGoesUp = random.Next(0, 2) == 0;
            int branchEndY = branchGoesUp ? height - 2 : 1;
            CarveVerticalCorridor(branchX, spineY, branchEndY);
        }
    }

    private void CarveHorizontalCorridor(int centerY, int startX, int endX)
    {
        int firstY = centerY - corridorWidth / 2;
        for (int x = startX; x <= endX; x++)
        {
            for (int offset = 0; offset < corridorWidth; offset++)
            {
                SetCorridorCell(x, firstY + offset);
            }
        }
    }

    private void CarveVerticalCorridor(int centerX, int startY, int endY)
    {
        int firstX = centerX - corridorWidth / 2;
        int step = startY <= endY ? 1 : -1;
        for (int y = startY; ; y += step)
        {
            for (int offset = 0; offset < corridorWidth; offset++)
            {
                SetCorridorCell(firstX + offset, y);
            }

            if (y == endY)
            {
                break;
            }
        }
    }

    private void SetCorridorCell(int x, int y)
    {
        if (!IsInsideGrid(x, y))
        {
            return;
        }

        corridorCells[x, y] = true;
        floorCells[x, y] = true;
    }

    private void PlaceRooms(System.Random random)
    {
        List<CorridorEdge> corridorEdges = FindCorridorEdges();

        for (int roomIndex = 0; roomIndex < roomCount; roomIndex++)
        {
            bool placed = false;
            for (int attempt = 0; attempt < 80 && corridorEdges.Count > 0; attempt++)
            {
                CorridorEdge edge = corridorEdges[random.Next(corridorEdges.Count)];
                int roomWidth = random.Next(minimumRoomWidth, maximumRoomWidth + 1);
                int roomHeight = random.Next(minimumRoomHeight, maximumRoomHeight + 1);
                RectInt room = MakeRoomRect(edge, roomWidth, roomHeight, random);

                if (!CanPlaceRoom(room))
                {
                    continue;
                }

                CarveRoom(room);
                placed = true;
                break;
            }

            if (!placed)
            {
                Debug.LogWarning(
                    "Could place only " + rooms.Count + " of " + roomCount
                    + " rooms. Try a larger grid or smaller rooms.",
                    this);
                return;
            }
        }
    }

    private List<CorridorEdge> FindCorridorEdges()
    {
        List<CorridorEdge> edges = new List<CorridorEdge>();

        for (int x = 1; x < width - 1; x++)
        {
            for (int y = 1; y < height - 1; y++)
            {
                if (!corridorCells[x, y])
                {
                    continue;
                }

                Vector2Int cell = new Vector2Int(x, y);
                for (int directionIndex = 0; directionIndex < Directions.Length; directionIndex++)
                {
                    Vector2Int direction = Directions[directionIndex];
                    int nextX = x + direction.x;
                    int nextY = y + direction.y;
                    if (IsInsideGrid(nextX, nextY) && !corridorCells[nextX, nextY])
                    {
                        edges.Add(new CorridorEdge(cell, direction));
                    }
                }
            }
        }

        return edges;
    }

    private static RectInt MakeRoomRect(
        CorridorEdge edge,
        int roomWidth,
        int roomHeight,
        System.Random random)
    {
        if (edge.Direction == Vector2Int.up)
        {
            return new RectInt(edge.Cell.x - random.Next(roomWidth), edge.Cell.y + 1, roomWidth, roomHeight);
        }

        if (edge.Direction == Vector2Int.down)
        {
            return new RectInt(edge.Cell.x - random.Next(roomWidth), edge.Cell.y - roomHeight, roomWidth, roomHeight);
        }

        if (edge.Direction == Vector2Int.right)
        {
            return new RectInt(edge.Cell.x + 1, edge.Cell.y - random.Next(roomHeight), roomWidth, roomHeight);
        }

        return new RectInt(edge.Cell.x - roomWidth, edge.Cell.y - random.Next(roomHeight), roomWidth, roomHeight);
    }

    private bool CanPlaceRoom(RectInt room)
    {
        if (room.xMin < 1 || room.yMin < 1 || room.xMax > width - 1 || room.yMax > height - 1)
        {
            return false;
        }

        for (int x = room.xMin - 1; x <= room.xMax; x++)
        {
            for (int y = room.yMin - 1; y <= room.yMax; y++)
            {
                bool insideRoom = x >= room.xMin && x < room.xMax
                    && y >= room.yMin && y < room.yMax;

                if (roomCells[x, y] || (insideRoom && floorCells[x, y]))
                {
                    return false;
                }
            }
        }

        return true;
    }

    private void CarveRoom(RectInt room)
    {
        rooms.Add(room);
        for (int x = room.xMin; x < room.xMax; x++)
        {
            for (int y = room.yMin; y < room.yMax; y++)
            {
                roomCells[x, y] = true;
                floorCells[x, y] = true;
            }
        }
    }

    private void DrawLayout()
    {
#if UNITY_EDITOR
        if (!Application.isPlaying)
        {
            UnityEditor.Undo.RecordObject(dungeonTilemap, "Generate Dungeon");
        }
#endif

        dungeonTilemap.ClearAllTiles();

        for (int x = 0; x < width; x++)
        {
            for (int y = 0; y < height; y++)
            {
                if (!floorCells[x, y])
                {
                    continue;
                }

                dungeonTilemap.SetTile(new Vector3Int(x, y, 0), floorRuleTile);
                for (int directionIndex = 0; directionIndex < Directions.Length; directionIndex++)
                {
                    Vector2Int direction = Directions[directionIndex];
                    int neighborX = x + direction.x;
                    int neighborY = y + direction.y;
                    if (!IsInsideGrid(neighborX, neighborY) || !floorCells[neighborX, neighborY])
                    {
                        dungeonTilemap.SetTile(new Vector3Int(neighborX, neighborY, 0), wallRuleTile);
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

    private bool IsInsideGrid(int x, int y)
    {
        return x >= 0 && x < width && y >= 0 && y < height;
    }
}
