using UnityEngine;
using UnityEngine.UI;

public class DoorPreviewPanel : MonoBehaviour
{
    [SerializeField] private GameObject panelRoot;
    [SerializeField] private Image previewImage = null;
    [SerializeField] private Text titleText = null;
    [SerializeField] private Text descriptionText = null;

    public bool IsOpen
    {
        get { return panelRoot != null && panelRoot.activeSelf; }
    }

    public void Show(Sprite image, string title, string description)
    {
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

    public void Close()
    {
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
}