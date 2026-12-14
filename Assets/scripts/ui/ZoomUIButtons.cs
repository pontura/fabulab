using UnityEngine;
using UnityEngine.EventSystems;

public class ZoomUIButtons : MonoBehaviour
{
    [SerializeField] Camera cam;
    [SerializeField] float speed = 0.1f;
    int zoomType = 0;
    private void Awake()
    {
        Events.DragAndDropActive += OnDragAndDropActive;
    }
    private void OnDestroy()
    {
        Events.DragAndDropActive -= OnDragAndDropActive;
    }
    void OnDragAndDropActive(bool active)
    {
        gameObject.SetActive(active);
    }
    private void Update()
    {
        UpdateMouseWheel();
        if (zoomType == 0) return;
        else if (zoomType == 1) cam.orthographicSize += -speed;
        else if (zoomType == -1) cam.orthographicSize += speed;
    }
    // Each notch of the wheel changes the size of the camera by this fraction (proportional: same feel at any zoom)
    [SerializeField] float wheelStep = 0.1f;
    const float minOrthographicSize = 0.1f;
    // Wheel up: zoom in. Not over the UI, where the wheel scrolls lists
    void UpdateMouseWheel()
    {
        float scroll = Input.mouseScrollDelta.y;
        if (scroll == 0) return;
        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;
        float size = cam.orthographicSize * (1 - scroll * wheelStep);
        cam.orthographicSize = Mathf.Max(size, minOrthographicSize);
    }
    public void OnPointerZoomIn(bool isOn)
    {
        if (isOn) zoomType = 1;
        else zoomType = 0;
    }
    public void OnPointerZoomOut(bool isOn)
    {
        if (isOn) zoomType = -1;
        else zoomType = 0;
    }
}
