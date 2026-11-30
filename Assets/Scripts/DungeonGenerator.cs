using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Tilemaps;

public class DungeonGenerator : MonoBehaviour
{
    [Header("Scene tilemaps")]
    [Tooltip("Scene Tilemap that receives the generated floor cells.")]
    [SerializeField] private Tilemap floorTilemap = null;
    [Tooltip("Separate scene Tilemap that receives the generated wall cells.")]
    [SerializeField] private Tilemap wallTilemap = null;

    [Header("Sliced floor and wall sprites")]
    [Tooltip("Sliced floor sprite. A Tile asset is generated from it when you generate the dungeon.")]
    [SerializeField] private Sprite floorSprite = null;
    [Tooltip("Sliced wall sprite. A Tile asset is generated from it when you generate the dungeon.")]
    [SerializeField] private Sprite wallSprite = null;

    [Header("Door")]
    [Tooltip("The sliced sprite assigned to the generated door prefab's SpriteRenderer.")]
    [SerializeField] private Sprite doorSprite = null;
    [Tooltip("Needs a ClickableDoor component and a Collider2D. Add a SpriteRenderer to show the door sprite.")]
    [SerializeField] private GameObject doorPrefab = null;

    [Header("Layout")]
    [SerializeField, Min(24)] private int width = 64;
    [SerializeField, Min(24)] private int height = 40;
    [SerializeField, Min(2)] private int corridorWidth = 4;
    [SerializeField, Min(1)] private int seed = 1;
    [SerializeField, Min(1)] private int minimumRoomsPerRegion = 2;
    [SerializeField, Min(1)] private int maximumRoomsPerRegion = 4;

    private TileBase floorTile;
    private TileBase wallTile;
    private Tile runtimeFloorTile;
    private Tile runtimeWallTile;
    private bool[,] floor;
    private readonly List<RectInt> rooms = new List<RectInt>();

    [ContextMenu("Generate Dungeon In Scene")]
    public void GenerateDungeon()
    {
        if (!ValidateSetup())
        {
            return;
        }

        floorTile = GetTileForSprite(floorSprite, "Floor", Tile.ColliderType.None, ref runtimeFloorTile);
        wallTile = GetTileForSprite(wallSprite, "Wall", Tile.ColliderType.Grid, ref runtimeWallTile);
        if (floorTile == null || wallTile == null)
        {
            Debug.LogError("Could not create Tile assets from the assigned floor and wall sprites.", this);
            return;
        }

        ClearPreviousGeneration();
        floorTilemap.ClearAllTiles();
        wallTilemap.ClearAllTiles();

        floor = new bool[width, height];
        rooms.Clear();

        System.Random random = new System.Random(seed);
        CarveMainCorridors();
        CarveRooms(random);

        HashSet<Vector3Int> doorCells = new HashSet<Vector3Int>();
        if (doorPrefab != null)
        {
            for (int i = 0; i < rooms.Count; i++)
            {
                Vector3Int doorCell = FindDoorCell(rooms[i]);
                if (CreateDoor(doorCell, i + 1))
                {
                    doorCells.Add(doorCell);
                }
            }
        }
        else
        {
            Debug.LogWarning("Assign a door prefab to generate clickable doors. The dungeon will still be generated.", this);
        }

        DrawFloor();
        DrawWalls(doorCells);
    }

    private bool ValidateSetup()
    {
        if (floorTilemap == null || wallTilemap == null || floorSprite == null || wallSprite == null)
        {
            Debug.LogError("Assign both Tilemaps and the floor and wall sprites before generating the dungeon.", this);
            return false;
        }

        if (floorTilemap == wallTilemap)
        {
            Debug.LogError("Floor and wall tiles must use separate Tilemaps.", this);
            return false;
        }

        if (width < 24 || height < 24)
        {
            Debug.LogError("Dungeon width and height must each be at least 24 cells.", this);
            return false;
        }

        if (minimumRoomsPerRegion < 1 || maximumRoomsPerRegion < minimumRoomsPerRegion)
        {
            Debug.LogError("Room count settings are invalid. Maximum rooms must be at least the minimum.", this);
            return false;
        }

        if (doorPrefab != null && doorPrefab.GetComponent<ClickableDoor>() == null)
        {
            Debug.LogError("The door prefab needs a ClickableDoor component.", this);
            return false;
        }

        if (doorPrefab != null && doorSprite != null
            && doorPrefab.GetComponentInChildren<SpriteRenderer>() == null)
        {
            Debug.LogError("The door prefab needs a SpriteRenderer to display the assigned door sprite.", this);
            return false;
        }

        if (corridorWidth < 2 || corridorWidth > Mathf.Min(width, height) - 12)
        {
            Debug.LogError("Corridor width must leave at least 12 cells in both room regions.", this);
            return false;
        }

        return true;
    }

    private TileBase GetTileForSprite(
        Sprite sprite,
        string tileName,
        Tile.ColliderType colliderType,
        ref Tile runtimeTile)
    {
#if UNITY_EDITOR
        if (!Application.isPlaying)
        {
            return GetOrCreateEditorTile(sprite, tileName, colliderType);
        }
#endif

        if (runtimeTile == null)
        {
            runtimeTile = ScriptableObject.CreateInstance<Tile>();
            runtimeTile.name = tileName + "Tile";
        }

        runtimeTile.sprite = sprite;
        runtimeTile.colliderType = colliderType;
        return runtimeTile;
    }

#if UNITY_EDITOR
    private static TileBase GetOrCreateEditorTile(
        Sprite sprite,
        string tileName,
        Tile.ColliderType colliderType)
    {
        const string folderPath = "Assets/GeneratedDungeonTiles";
        if (!UnityEditor.AssetDatabase.IsValidFolder(folderPath))
        {
            UnityEditor.AssetDatabase.CreateFolder("Assets", "GeneratedDungeonTiles");
        }

        string safeSpriteName = sprite.name;
        foreach (char invalidCharacter in Path.GetInvalidFileNameChars())
        {
            safeSpriteName = safeSpriteName.Replace(invalidCharacter, '_');
        }

        string sourceGuid = UnityEditor.AssetDatabase.AssetPathToGUID(
            UnityEditor.AssetDatabase.GetAssetPath(sprite));
        string assetName = tileName + "_" + safeSpriteName;
        if (!string.IsNullOrEmpty(sourceGuid))
        {
            assetName += "_" + sourceGuid.Substring(0, 8);
        }

        string assetPath = folderPath + "/" + assetName + ".asset";
        Tile tile = UnityEditor.AssetDatabase.LoadAssetAtPath<Tile>(assetPath);
        if (tile == null)
        {
            tile = ScriptableObject.CreateInstance<Tile>();
            tile.name = assetName;
            tile.sprite = sprite;
            tile.colliderType = colliderType;
            UnityEditor.AssetDatabase.CreateAsset(tile, assetPath);
            UnityEditor.AssetDatabase.SaveAssets();
        }
        else if (tile.sprite != sprite || tile.colliderType != colliderType)
        {
            UnityEditor.Undo.RecordObject(tile, "Update Generated Dungeon Tile");
            tile.sprite = sprite;
            tile.colliderType = colliderType;
            UnityEditor.EditorUtility.SetDirty(tile);
            UnityEditor.AssetDatabase.SaveAssets();
        }

        return tile;
    }
#endif

    private void ClearPreviousGeneration()
    {
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            Transform child = transform.GetChild(i);
            if (child.name != "Generated Door")
            {
                continue;
            }

#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                UnityEditor.Undo.DestroyObjectImmediate(child.gameObject);
                continue;
            }
#endif
            Destroy(child.gameObject);
        }

#if UNITY_EDITOR
        if (!Application.isPlaying)
        {
            UnityEditor.Undo.RecordObject(floorTilemap, "Generate Dungeon Floor");
            UnityEditor.Undo.RecordObject(wallTilemap, "Generate Dungeon Walls");
        }
#endif
    }

    private void CarveMainCorridors()
    {
        int corridorStartX = (width - corridorWidth) / 2;
        int corridorStartY = (height - corridorWidth) / 2;

        for (int x = 0; x < width; x++)
        {
            for (int offset = 0; offset < corridorWidth; offset++)
            {
                floor[x, corridorStartY + offset] = true;
            }
        }

        for (int y = 0; y < height; y++)
        {
            for (int offset = 0; offset < corridorWidth; offset++)
            {
                floor[corridorStartX + offset, y] = true;
            }
        }
    }

    private void CarveRooms(System.Random random)
    {
        int corridorStartX = (width - corridorWidth) / 2;
        int corridorEndX = corridorStartX + corridorWidth;
        int corridorStartY = (height - corridorWidth) / 2;
        int corridorEndY = corridorStartY + corridorWidth;

        RectInt[] regions =
        {
            new RectInt(0, 0, corridorStartX, corridorStartY),
            new RectInt(corridorEndX, 0, width - corridorEndX, corridorStartY),
            new RectInt(0, corridorEndY, corridorStartX, height - corridorEndY),
            new RectInt(corridorEndX, corridorEndY, width - corridorEndX, height - corridorEndY)
        };

        for (int regionIndex = 0; regionIndex < regions.Length; regionIndex++)
        {
            List<Rect> layouts = SquarifiedLayout(
                regions[regionIndex],
                random.Next(minimumRoomsPerRegion, maximumRoomsPerRegion + 1),
                random);

            for (int layoutIndex = 0; layoutIndex < layouts.Count; layoutIndex++)
            {
                Rect layout = layouts[layoutIndex];
                int minX = Mathf.Max(regions[regionIndex].xMin, Mathf.RoundToInt(layout.xMin)) + 1;
                int minY = Mathf.Max(regions[regionIndex].yMin, Mathf.RoundToInt(layout.yMin)) + 1;
                int maxX = Mathf.Min(regions[regionIndex].xMax, Mathf.RoundToInt(layout.xMax)) - 1;
                int maxY = Mathf.Min(regions[regionIndex].yMax, Mathf.RoundToInt(layout.yMax)) - 1;

                if (maxX - minX < 4 || maxY - minY < 4)
                {
                    continue;
                }

                RectInt room = new RectInt(minX, minY, maxX - minX, maxY - minY);
                CarveRoom(room, random);
                rooms.Add(room);
            }
        }
    }

    private List<Rect> SquarifiedLayout(RectInt region, int roomCount, System.Random random)
    {
        List<float> areas = new List<float>(roomCount);
        float weightTotal = 0f;
        for (int i = 0; i < roomCount; i++)
        {
            float weight = 0.55f + (float)random.NextDouble() * 2.1f;
            areas.Add(weight);
            weightTotal += weight;
        }

        float regionArea = region.width * region.height;
        for (int i = 0; i < areas.Count; i++)
        {
            areas[i] = areas[i] / weightTotal * regionArea;
        }
        areas.Sort((a, b) => b.CompareTo(a));

        List<Rect> result = new List<Rect>(roomCount);
        List<float> row = new List<float>();
        Rect remaining = new Rect(region.x, region.y, region.width, region.height);

        while (areas.Count > 0)
        {
            float nextArea = areas[0];
            float shortSide = Mathf.Min(remaining.width, remaining.height);
            if (row.Count == 0 || WorstAspectRatio(row, shortSide) >=
                WorstAspectRatioWith(row, nextArea, shortSide))
            {
                row.Add(nextArea);
                areas.RemoveAt(0);
            }
            else
            {
                PlaceTreemapRow(row, ref remaining, result);
                row.Clear();
            }
        }

        if (row.Count > 0)
        {
            PlaceTreemapRow(row, ref remaining, result);
        }

        return result;
    }

    private static float WorstAspectRatio(List<float> row, float shortSide)
    {
        float sum = 0f;
        float smallest = float.MaxValue;
        float largest = 0f;
        for (int i = 0; i < row.Count; i++)
        {
            sum += row[i];
            smallest = Mathf.Min(smallest, row[i]);
            largest = Mathf.Max(largest, row[i]);
        }

        float sideSquared = shortSide * shortSide;
        float sumSquared = sum * sum;
        return Mathf.Max(sideSquared * largest / sumSquared, sumSquared / (sideSquared * smallest));
    }

    private static float WorstAspectRatioWith(List<float> row, float nextArea, float shortSide)
    {
        float sum = nextArea;
        float smallest = nextArea;
        float largest = nextArea;
        for (int i = 0; i < row.Count; i++)
        {
            sum += row[i];
            smallest = Mathf.Min(smallest, row[i]);
            largest = Mathf.Max(largest, row[i]);
        }

        float sideSquared = shortSide * shortSide;
        float sumSquared = sum * sum;
        return Mathf.Max(sideSquared * largest / sumSquared, sumSquared / (sideSquared * smallest));
    }

    private static void PlaceTreemapRow(List<float> row, ref Rect remaining, List<Rect> result)
    {
        float rowArea = 0f;
        for (int i = 0; i < row.Count; i++)
        {
            rowArea += row[i];
        }

        if (remaining.width >= remaining.height)
        {
            float stripWidth = rowArea / remaining.height;
            float y = remaining.y;
            for (int i = 0; i < row.Count; i++)
            {
                float itemHeight = row[i] / stripWidth;
                result.Add(new Rect(remaining.x, y, stripWidth, itemHeight));
                y += itemHeight;
            }

            remaining.x += stripWidth;
            remaining.width -= stripWidth;
        }
        else
        {
            float stripHeight = rowArea / remaining.width;
            float x = remaining.x;
            for (int i = 0; i < row.Count; i++)
            {
                float itemWidth = row[i] / stripHeight;
                result.Add(new Rect(x, remaining.y, itemWidth, stripHeight));
                x += itemWidth;
            }

            remaining.y += stripHeight;
            remaining.height -= stripHeight;
        }
    }

    private void CarveRoom(RectInt room, System.Random random)
    {
        int notchSide = random.Next(4);
        int notchStart = random.Next(1, Mathf.Max(2, (notchSide % 2 == 0 ? room.width : room.height) / 2));
        int notchLength = random.Next(2, Mathf.Max(3, (notchSide % 2 == 0 ? room.width : room.height) / 2));
        int notchDepth = random.Next(1, 3);

        for (int x = room.xMin; x < room.xMax; x++)
        {
            for (int y = room.yMin; y < room.yMax; y++)
            {
                bool removeForNotch = false;
                if (notchSide == 0 && x < room.xMin + notchDepth)
                {
                    removeForNotch = y >= room.yMin + notchStart && y < room.yMin + notchStart + notchLength;
                }
                else if (notchSide == 1 && x >= room.xMax - notchDepth)
                {
                    removeForNotch = y >= room.yMin + notchStart && y < room.yMin + notchStart + notchLength;
                }
                else if (notchSide == 2 && y < room.yMin + notchDepth)
                {
                    removeForNotch = x >= room.xMin + notchStart && x < room.xMin + notchStart + notchLength;
                }
                else if (notchSide == 3 && y >= room.yMax - notchDepth)
                {
                    removeForNotch = x >= room.xMin + notchStart && x < room.xMin + notchStart + notchLength;
                }

                if (!removeForNotch)
                {
                    floor[x, y] = true;
                }
            }
        }
    }

    private Vector3Int FindDoorCell(RectInt room)
    {
        int centerX = width / 2;
        int centerY = height / 2;
        int roomCenterX = room.xMin + room.width / 2;
        int roomCenterY = room.yMin + room.height / 2;
        bool useHorizontalSide = Mathf.Abs(roomCenterX - centerX) >= Mathf.Abs(roomCenterY - centerY);

        Vector2Int direction;
        if (useHorizontalSide)
        {
            direction = roomCenterX < centerX ? Vector2Int.right : Vector2Int.left;
        }
        else
        {
            direction = roomCenterY < centerY ? Vector2Int.up : Vector2Int.down;
        }

        Vector3Int bestCell = new Vector3Int(roomCenterX, roomCenterY, 0);
        int bestDistance = int.MaxValue;

        for (int x = room.xMin; x < room.xMax; x++)
        {
            for (int y = room.yMin; y < room.yMax; y++)
            {
                if (!floor[x, y])
                {
                    continue;
                }

                int nextX = x + direction.x;
                int nextY = y + direction.y;
                if (nextX >= 0 && nextX < width && nextY >= 0 && nextY < height && floor[nextX, nextY])
                {
                    continue;
                }

                int distance = useHorizontalSide ? Mathf.Abs(nextX - centerX) : Mathf.Abs(nextY - centerY);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    bestCell = new Vector3Int(nextX, nextY, 0);
                }
            }
        }

        return bestCell;
    }

    private bool CreateDoor(Vector3Int cell, int number)
    {
        Vector3 position = floorTilemap.GetCellCenterWorld(cell);
        GameObject door;

#if UNITY_EDITOR
        if (!Application.isPlaying)
        {
            door = (GameObject)UnityEditor.PrefabUtility.InstantiatePrefab(doorPrefab);
            if (door == null)
            {
                Debug.LogError("The assigned door prefab could not be instantiated.", this);
                return false;
            }

            UnityEditor.Undo.RegisterCreatedObjectUndo(door, "Generate Dungeon Door");
        }
        else
#endif
        {
            door = Instantiate(doorPrefab);
        }

        door.name = "Generated Door";
        door.transform.SetParent(transform, true);
        door.transform.position = position;
        door.transform.rotation = Quaternion.identity;
        door.transform.localScale = Vector3.one;

        if (doorSprite != null)
        {
            SpriteRenderer spriteRenderer = door.GetComponentInChildren<SpriteRenderer>();
            if (spriteRenderer == null)
            {
                Debug.LogError("The generated door has no SpriteRenderer.", door);
                return false;
            }

#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                UnityEditor.Undo.RecordObject(spriteRenderer, "Set Generated Door Sprite");
            }
#endif
            spriteRenderer.sprite = doorSprite;
#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                UnityEditor.PrefabUtility.RecordPrefabInstancePropertyModifications(spriteRenderer);
            }
#endif
        }

        ClickableDoor clickableDoor = door.GetComponent<ClickableDoor>();
        if (clickableDoor == null)
        {
            Debug.LogError("The door prefab needs a ClickableDoor component to open its preview.", door);
            return true;
        }
        else
        {
#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                UnityEditor.Undo.RecordObject(clickableDoor, "Set Generated Door Label");
            }
#endif
            clickableDoor.SetDoorLabel("Door " + number);
#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                UnityEditor.PrefabUtility.RecordPrefabInstancePropertyModifications(clickableDoor);
            }
#endif
        }

        return true;
    }

    private void DrawFloor()
    {
        for (int x = 0; x < width; x++)
        {
            for (int y = 0; y < height; y++)
            {
                if (floor[x, y])
                {
                    floorTilemap.SetTile(new Vector3Int(x, y, 0), floorTile);
                }
            }
        }
    }

    private void DrawWalls(HashSet<Vector3Int> doorCells)
    {
        Vector2Int[] directions =
        {
            Vector2Int.up,
            Vector2Int.down,
            Vector2Int.left,
            Vector2Int.right
        };

        for (int x = 0; x < width; x++)
        {
            for (int y = 0; y < height; y++)
            {
                if (!floor[x, y])
                {
                    continue;
                }

                for (int i = 0; i < directions.Length; i++)
                {
                    Vector3Int neighbor = new Vector3Int(x + directions[i].x, y + directions[i].y, 0);
                    bool neighborIsFloor = neighbor.x >= 0 && neighbor.x < width
                        && neighbor.y >= 0 && neighbor.y < height
                        && floor[neighbor.x, neighbor.y];

                    if (!neighborIsFloor && !doorCells.Contains(neighbor))
                    {
                        wallTilemap.SetTile(neighbor, wallTile);
                    }
                }
            }
        }
    }
}