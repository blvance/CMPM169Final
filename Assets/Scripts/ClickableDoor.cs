using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Collider2D))]
public class ClickableDoor : MonoBehaviour
{
    [SerializeField] private DoorPreviewPanel previewPanel = null;
    [SerializeField] private Sprite previewSprite = null;
    [SerializeField] private string doorLabel = "Door";
    [SerializeField, TextArea] private string previewDescription = "A view of what lies beyond this door.";
    [SerializeField] private Camera inputCamera;

    private Collider2D doorCollider;

    private void Awake()
    {
        doorCollider = GetComponent<Collider2D>();
        if (inputCamera == null)
        {
            inputCamera = Camera.main;
        }
    }

    private void Update()
    {
        Mouse mouse = Mouse.current;
        if (mouse == null || !mouse.leftButton.wasPressedThisFrame)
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

            previewPanel.Show(previewSprite, doorLabel, previewDescription);
        }
    }

    public void SetDoorLabel(string label)
    {
        doorLabel = label;
    }
}