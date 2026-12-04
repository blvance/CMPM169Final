using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

public class DoorPreviewPanel : MonoBehaviour
{
    private static DoorPreviewPanel runtimeInstance;

    [SerializeField] private GameObject panelRoot;
    [SerializeField] private Image previewImage = null;
    [SerializeField] private Text titleText = null;
    [SerializeField] private Text descriptionText = null;

    private Transform autoCloseTarget;
    private Vector2 autoCloseDoorPosition;
    private float autoCloseDistance;
    private bool closeWhenOutOfRange;

    private void Awake()
    {
        runtimeInstance = this;
        if (panelRoot == null && previewImage == null && titleText == null && descriptionText == null)
        {
            BuildDefaultPanel();
        }
        else
        {
            ResolvePanelRoot();
            panelRoot.SetActive(false);
        }
    }

    private void Update()
    {
        if (IsOpen && closeWhenOutOfRange)
        {
            if (autoCloseTarget == null
                || ((Vector2)autoCloseTarget.position - autoCloseDoorPosition).sqrMagnitude
                    > autoCloseDistance * autoCloseDistance)
            {
                Close();
                return;
            }
        }

        Keyboard keyboard = Keyboard.current;
        if (IsOpen && keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
        {
            Close();
        }
    }

    public bool IsOpen
    {
        get { return panelRoot != null && panelRoot.activeSelf; }
    }

    public static DoorPreviewPanel GetOrCreate()
    {
        if (runtimeInstance == null)
        {
            runtimeInstance = FindFirstObjectByType<DoorPreviewPanel>();
        }

        if (runtimeInstance == null)
        {
            runtimeInstance = new GameObject("Door Preview").AddComponent<DoorPreviewPanel>();
        }

        return runtimeInstance;
    }

    public void Show(Sprite image, string title, string description)
    {
        closeWhenOutOfRange = false;
        autoCloseTarget = null;
        ResolvePanelRoot();
        if (panelRoot == null || titleText == null || descriptionText == null)
        {
            Debug.LogError("Assign the panel root, title text, and description text on DoorPreviewPanel.", this);
            return;
        }

        titleText.text = title;
        descriptionText.text = description;

        if (previewImage != null)
        {
            previewImage.sprite = image;
            previewImage.gameObject.SetActive(image != null);
        }

        panelRoot.SetActive(true);
    }

    public void ShowForDoor(
        Sprite image,
        string title,
        string description,
        Transform rangeTarget,
        Vector2 doorPosition,
        float interactionRadius)
    {
        Show(image, title, description);
        if (!IsOpen)
        {
            return;
        }

        autoCloseTarget = rangeTarget;
        autoCloseDoorPosition = doorPosition;
        autoCloseDistance = interactionRadius;
        closeWhenOutOfRange = true;
    }

    public void Close()
    {
        closeWhenOutOfRange = false;
        autoCloseTarget = null;
        ResolvePanelRoot();
        if (panelRoot != null)
        {
            panelRoot.SetActive(false);
        }
    }

    private void ResolvePanelRoot()
    {
        if (panelRoot == null)
        {
            panelRoot = gameObject;
        }
    }

    private void BuildDefaultPanel()
    {
        if (FindFirstObjectByType<EventSystem>() == null)
        {
            new GameObject("Door Preview EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        }

        GameObject canvasObject = new GameObject(
            "Door Preview Canvas",
            typeof(RectTransform),
            typeof(Canvas),
            typeof(CanvasScaler),
            typeof(GraphicRaycaster));
        canvasObject.transform.SetParent(transform, false);

        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;

        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);

        RectTransform panelRect = CreateRect("Panel", canvasObject.transform, new Vector2(800f, 640f), Vector2.zero);
        panelRoot = panelRect.gameObject;
        Image background = panelRoot.AddComponent<Image>();
        background.color = new Color(0.08f, 0.07f, 0.06f, 0.96f);

        RectTransform imageRect = CreateRect("Preview Image", panelRect, new Vector2(720f, 360f), new Vector2(0f, 20f));
        previewImage = imageRect.gameObject.AddComponent<Image>();
        previewImage.preserveAspect = true;
        previewImage.raycastTarget = false;

        titleText = CreateText(panelRect, "Title", new Vector2(0f, 280f), new Vector2(680f, 50f), 32, TextAnchor.MiddleCenter);
        descriptionText = CreateText(panelRect, "Description", new Vector2(0f, -238f), new Vector2(720f, 150f), 18, TextAnchor.MiddleCenter);

        RectTransform closeRect = CreateRect("Close Button", panelRect, new Vector2(48f, 48f), new Vector2(355f, 280f));
        Image closeImage = closeRect.gameObject.AddComponent<Image>();
        closeImage.color = new Color(0.55f, 0.18f, 0.16f, 1f);
        Button closeButton = closeRect.gameObject.AddComponent<Button>();
        closeButton.onClick.AddListener(Close);

        Text closeText = CreateText(closeRect, "X", Vector2.zero, new Vector2(48f, 48f), 24, TextAnchor.MiddleCenter);
        closeText.raycastTarget = false;

        panelRoot.SetActive(false);
    }

    private static RectTransform CreateRect(string name, Transform parent, Vector2 size, Vector2 position)
    {
        GameObject element = new GameObject(name, typeof(RectTransform));
        RectTransform rect = element.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = size;
        rect.anchoredPosition = position;
        return rect;
    }

    private static Text CreateText(
        Transform parent,
        string name,
        Vector2 position,
        Vector2 size,
        int fontSize,
        TextAnchor alignment)
    {
        RectTransform rect = CreateRect(name, parent, size, position);
        Text text = rect.gameObject.AddComponent<Text>();
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.fontSize = fontSize;
        text.color = Color.white;
        text.alignment = alignment;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        return text;
    }
}