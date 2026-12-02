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
    [SerializeField] private Camera inputCamera;

    private Collider2D doorCollider;
    private int ignoreDoorInputThroughFrame;

    private void Awake()
    {
        ignoreDoorInputThroughFrame = Time.frameCount;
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
            if (previewPanel == null)
            {
                Debug.LogError("Assign a DoorPreviewPanel to this door.", this);
                return;
            }

            Sprite image = DoorImagePool.PickRandom(imageCategory);
            if (image == null)
            {
                image = previewSprite;
                Debug.LogWarning(
                    "No door images were found. Use Tools > Pixabay Door Image Fetcher to download images into Resources/DoorImages/Pixabay.",
                    this);
            }

            previewPanel.Show(image, doorLabel, previewDescription);
        }
    }

    public void SetDoorLabel(string label)
    {
        doorLabel = label;
    }
}