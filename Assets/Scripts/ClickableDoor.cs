using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Collider2D))]
public class ClickableDoor : MonoBehaviour
{
    [SerializeField] private DoorPreviewPanel previewPanel = null;
    [Tooltip("Used only when no downloaded Pixabay images are available.")]
    [SerializeField] private Sprite previewSprite = null;
    [SerializeField] private string doorLabel = "Door";
    [SerializeField, TextArea] private string previewDescription = "A view of what lies beyond this door.";
    [Tooltip("Optional folder under Resources/DoorImages, for example 'forest' or 'city_night'.")]
    [SerializeField] private string imageCategory = "";
    [Tooltip("Stable ID displayed for this door. Leave blank to derive one from its position.")]
    [SerializeField] private string doorId = "";
    [SerializeField] private Camera inputCamera;
    [SerializeField] private Transform player;
    [SerializeField, Min(0.5f)] private float interactionRadius = 3f;
    [Tooltip("Only colliders on these layers block this door's clicks. Leave empty to disable blocking.")]
    [SerializeField] private LayerMask wallClickBlockerLayers;

    private Collider2D doorCollider;
    private int ignoreDoorInputThroughFrame;

    private void Awake()
    {
        ignoreDoorInputThroughFrame = Time.frameCount;
        Vector3 position = transform.position;
        string positionId = "scene_x" + Mathf.RoundToInt(position.x * 100f)
            + "_y" + Mathf.RoundToInt(position.y * 100f);
        doorId = string.IsNullOrWhiteSpace(doorId)
            ? positionId
            : doorId.Trim() + "_" + positionId;

        doorCollider = GetComponent<Collider2D>();
        if (previewPanel == null)
        {
            previewPanel = DoorPreviewPanel.GetOrCreate();
        }

        if (inputCamera == null)
        {
            inputCamera = Camera.main;
        }
    }

    private void Update()
    {
        Mouse mouse = Mouse.current;
        if (mouse == null || Time.frameCount <= ignoreDoorInputThroughFrame
            || !mouse.leftButton.wasPressedThisFrame)
        {
            return;
        }

        if (previewPanel != null && previewPanel.IsOpen)
        {
            return;
        }

        if (inputCamera == null)
        {
            inputCamera = Camera.main;
        }

        if (inputCamera == null)
        {
            Debug.LogError("Assign a camera tagged MainCamera or set the door's Input Camera.", this);
            return;
        }

        Vector2 screenPosition = mouse.position.ReadValue();
        Vector3 worldPosition = inputCamera.ScreenToWorldPoint(
            new Vector3(screenPosition.x, screenPosition.y, Mathf.Abs(inputCamera.transform.position.z)));

        if (doorCollider.OverlapPoint(worldPosition))
        {
            if (player == null)
            {
                Debug.LogError("Assign the Player Transform to enable door interaction range checks.", this);
                return;
            }

            Vector2 doorPosition = transform.position;
            Vector2 playerPosition = player.position;
            if ((playerPosition - doorPosition).sqrMagnitude > interactionRadius * interactionRadius
                || DoorClickBlocker.IsBlocked(worldPosition, wallClickBlockerLayers)
                || DoorClickBlocker.IsBlockedBetween(
                    playerPosition,
                    doorPosition,
                    wallClickBlockerLayers,
                    -1,
                    player.gameObject,
                    gameObject))
            {
                return;
            }

            if (previewPanel == null)
            {
                Debug.LogError("Assign a DoorPreviewPanel to this door.", this);
                return;
            }

            int doorSeed = DoorPoemWriter.SeedFor(doorId);
            Sprite image = DoorImagePool.Pick(doorSeed, imageCategory);
            if (image == null)
            {
                image = previewSprite;
                Debug.LogWarning(
                    "No door images were found. Use Tools > Pixabay Door Image Fetcher to download images into Resources/DoorImages/Pixabay.",
                    this);
            }

            string poem = DoorPoemWriter.Write(doorId);
            string description = string.IsNullOrWhiteSpace(previewDescription)
                ? poem
                : previewDescription + "\n\n" + poem;
            previewPanel.ShowForDoor(
                image,
                doorLabel + " - " + doorId + " (seed " + doorSeed + ")",
                description,
                player,
                doorPosition,
                interactionRadius);
        }
    }

    public void SetDoorLabel(string label)
    {
        doorLabel = label;
    }
}

internal static class DoorClickBlocker
{
    public static bool IsBlocked(Vector2 worldPosition, LayerMask blockerLayers)
    {
        return blockerLayers.value != 0
            && Physics2D.OverlapPoint(worldPosition, blockerLayers) != null;
    }

    public static bool IsBlockedBetween(
        Vector2 start,
        Vector2 end,
        LayerMask blockerLayers,
        int fallbackLayer,
        GameObject ignoredObjectA,
        GameObject ignoredObjectB)
    {
        int layerMask = blockerLayers.value;
        if (fallbackLayer >= 0)
        {
            layerMask |= 1 << fallbackLayer;
        }

        if (layerMask == 0)
        {
            return false;
        }

        RaycastHit2D[] hits = Physics2D.LinecastAll(start, end, layerMask);
        for (int i = 0; i < hits.Length; i++)
        {
            Collider2D hitCollider = hits[i].collider;
            if (hitCollider != null
                && hitCollider.gameObject != ignoredObjectA
                && hitCollider.gameObject != ignoredObjectB)
            {
                return true;
            }
        }

        return false;
    }
}