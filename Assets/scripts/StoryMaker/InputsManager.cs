using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Yaguar.StoryMaker.Editor
{
    public class InputsManager : MonoBehaviour
    {
        [SerializeField] SceneObjectsManager sceneObjectsManager;
        [SerializeField] bool isEnabled;

        bool isDragging;
        bool isResize;
        bool isRotating;

        Vector2 startVector;
        Vector3 startPoint;
        float rotGestureWidth = 1f;
        float rotAngleMinimum = 1f;

        private void Awake() {
            StoryMakerEvents.EnableInputManager += EnableInputManager;
        }

        private void OnDestroy() {
            StoryMakerEvents.EnableInputManager -= EnableInputManager;
        }

        void EnableInputManager(bool enable) {
            isEnabled = enable;
        }

        public void ResetAll()
        {
            if (pausedEvents != null) {
                pausedEvents.enabled = true;
                pausedEvents = null;
            }
            isHandleDragging = false;
            handleSO = null;
            isDragging = false;
            isResize = false;
            isRotating = false;
        }

        void Update()
        {
            if (!isEnabled)
                return;

            if (isHandleDragging)
            {
                UpdateHandleDrag();
                return;
            }

            if (!isDragging)
            {
                if (Input.GetMouseButtonDown(0) && !TryStartHandleDrag())
                {
                    SelectSO();
                }
            }
            else
            {

#if UNITY_EDITOR
            if (Input.GetKey(KeyCode.LeftShift)) {
                EditorRotateSO();
            }else if (Input.GetKey(KeyCode.LeftControl)) {
                EditorResizeSo();
            }
#endif

                // If there are two touches on the device...
                if (Input.touchCount == 2)
                {
                    ResizeSo();
                    RotateSO();
                }
                else
                {
                    if (Input.GetMouseButtonUp(0))
                    {
                        sceneObjectsManager.selected.StopDrag();
                        sceneObjectsManager.Commit(sceneObjectsManager.selected);
                        AudioManager.Instance.sfxManager.PlayTransp("drop", -2);
                        ResetAll();
                        StoryMakerEvents.UpdateDraw();
                    }
                    else if (!isResize && !isRotating)
                    {
                        sceneObjectsManager.selected.Move();
                    }
                }
            }
        }


        void SelectSO()
        {
            // Only a control of the UI (a button, a slider...) gets the click: the pictures over the scene (the masks
            // around the frame of the story, the ghost of the previous keyframe...) do not, else what is under them
            // could never be selected
            if (UIControlUnderPointer() != null)
                return;

            // Pressing again the one selected (with its handles) switches its handles, if it is a click (SceneObject)
            SceneObject previous = sceneObjectsManager.selected;
            bool previousShown = previous != null && previous.HandlesShown;
            if (previous != null && previous.Borders != null)
                previous.Borders.Show(false);
            sceneObjectsManager.selected = null;
            StoryMakerEvents.HideSoButtons();

            Ray ray = Scenario.Instance.Cam.ScreenPointToRay(Input.mousePosition + Scenario.Instance.Offset);

            int layer_mask = LayerMask.GetMask("story");

            RaycastHit2D[] hits = Physics2D.RaycastAll(ray.origin, ray.direction, Mathf.Infinity, layerMask:layer_mask);
            SceneObject hitSO = FrontmostOf(hits);

            if (hitSO == null)
            {
                StoryMakerEvents.NoneItemSelected();
                return;
            }

            sceneObjectsManager.selected = hitSO;
            hitSO.SwitchHandlesOnClick = previousShown && hitSO == previous;
            isDragging = true;
            hitSO.BeginDrag();
            AudioManager.Instance.sfxManager.PlayTransp("get", -2);
        }

        // The one in front of the others under the pointer: the hits come in no order. The one with the lowest z is drawn
        // over the rest (SceneObjectsOrderer: the lower in the scene, the more in front; the balloons, in front of all)
        static SceneObject FrontmostOf(RaycastHit2D[] hits)
        {
            SceneObject front = null;
            foreach (RaycastHit2D hit in hits) {
                SceneObject so = hit.collider.GetComponent<SceneObject>();
                if (so != null && (front == null || so.transform.position.z < front.transform.position.z))
                    front = so;
            }
            return front;
        }

        // ---------- Corner handles of the selected one (like the items in the board, UI.InputManager) ----------
        // Squares: the opposite corner stays fixed and the dragged one follows the pointer. Circles: it turns around
        // its center, in steps of RotateSnapAngle degrees

        const float RotateSnapAngle = 5;
        // Pixels the pointer moves before a handle is dragged: less, it is a click (it switches scale / rotate)
        const float HandleClickPx = 6;
        Vector2 handleStartPointer;
        bool handleMoved;
        bool isHandleDragging;
        SceneObject handleSO;
        bool handleRotate;
        Vector3 handlePivot;    // world center when the handle was pressed
        Vector3 handleAnchor;   // scale: world corner opposite to the dragged one
        Vector3 handleDiagonal; // scale: from the anchor to the dragged corner
        float handleStartAngle;
        float handleStartSize;
        float handleStartRot;

        static Vector2 Pointer => Input.mousePosition + Scenario.Instance.Offset;

        // The control of the UI (a button, a slider...) that gets the click under the pointer, not counting the ones
        // that cover most of the screen: the tools of the selected one put a full screen layer over the scene, and the
        // handles are over it. Only the topmost element counts: the ones under it (ex: the timeline under the layer of
        // the tools) get no click. Null: none
        static Selectable UIControlUnderPointer()
        {
            EventSystem events = EventSystem.current;
            if (events == null)
                return null;
            PointerEventData pointer = new PointerEventData(events) { position = Input.mousePosition };
            List<RaycastResult> results = new List<RaycastResult>();
            events.RaycastAll(pointer, results);
            if (results.Count == 0)
                return null;
            Selectable control = results[0].gameObject.GetComponentInParent<Selectable>();
            if (control == null || !control.IsInteractable() || !(control.transform is RectTransform rt))
                return null;
            Vector3[] corners = new Vector3[4];
            rt.GetWorldCorners(corners);
            Canvas canvas = rt.GetComponentInParent<Canvas>();
            Camera uiCam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            Vector2 min = RectTransformUtility.WorldToScreenPoint(uiCam, corners[0]);
            Vector2 max = RectTransformUtility.WorldToScreenPoint(uiCam, corners[2]);
            float area = Mathf.Abs((max.x - min.x) * (max.y - min.y));
            float screenArea = (float)Screen.width * Screen.height;
            return area < screenArea * 0.5f ? control : null;
        }

        // While a handle is dragged the UI gets no events: the release would click the layer under it (closing the
        // tools and the frame). Back once the button is released
        EventSystem pausedEvents;

        void PauseUIEvents()
        {
            pausedEvents = EventSystem.current;
            if (pausedEvents != null)
                pausedEvents.enabled = false;
        }

        IEnumerator ResumeUIEvents()
        {
            yield return null; // not on the frame of the release
            if (pausedEvents != null)
                pausedEvents.enabled = true;
            pausedEvents = null;
        }

        bool TryStartHandleDrag()
        {
            SceneObject so = sceneObjectsManager.selected;
            if (so == null || !so.HandlesShown)
                return false;
            Camera cam = Scenario.Instance.Cam;
            int handle = so.Borders.GetHandleAt(Pointer, cam);
            if (handle < 0)
                return false;
            Selectable blocking = UIControlUnderPointer();
            if (blocking != null) {
                Debug.Log("[InputsManager] The handle " + handle + " is under the control \"" + blocking.name +
                          "\" of the UI: it gets the click", blocking);
                return false;
            }
            handlePivot = so.transform.position;
            handleAnchor = so.Borders.GetCorner(3 - handle);
            handleDiagonal = so.Borders.GetCorner(handle) - handleAnchor;
            handleDiagonal.z = 0;
            if (handleDiagonal.sqrMagnitude < 0.000001f)
                return false;
            Vector2 fromCenter = Pointer - (Vector2)cam.WorldToScreenPoint(handlePivot);
            handleStartAngle = Mathf.Atan2(fromCenter.y, fromCenter.x) * Mathf.Rad2Deg;
            handleStartSize = Mathf.Abs(so.GetData().size) > 0.0001f ? so.GetData().size : 1;
            handleStartRot = so.GetData().rot;
            handleRotate = so.HandlesRound;
            handleStartPointer = Pointer;
            handleMoved = false;
            handleSO = so;
            isHandleDragging = true;
            PauseUIEvents();
            AudioManager.Instance.sfxManager.PlayLoop("mod", 0.25f);
            return true;
        }

        void UpdateHandleDrag()
        {
            if (handleSO == null) {
                isHandleDragging = false;
                StartCoroutine(ResumeUIEvents());
                return;
            }
            // Released (also when the release was missed, ex: outside the window)
            if (Input.GetMouseButtonUp(0) || !Input.GetMouseButton(0)) {
                isHandleDragging = false;
                StartCoroutine(ResumeUIEvents());
                AudioManager.Instance.sfxManager.StopLoop();
                if (handleMoved) {
                    sceneObjectsManager.Commit(handleSO);
                    StoryMakerEvents.UpdateDraw();
                } else {
                    // A click on a handle: squares -> circles (rotate), circles -> squares (scale)
                    handleSO.SwitchHandles();
                }
                handleSO = null;
                return;
            }
            // Nothing changes until it is a drag (a small move of a click does not scale or rotate it)
            if (!handleMoved) {
                if ((Pointer - handleStartPointer).sqrMagnitude < HandleClickPx * HandleClickPx)
                    return;
                handleMoved = true;
            }
            Camera cam = Scenario.Instance.Cam;
            if (handleRotate) {
                Vector2 fromCenter = Pointer - (Vector2)cam.WorldToScreenPoint(handlePivot);
                float angle = Mathf.Atan2(fromCenter.y, fromCenter.x) * Mathf.Rad2Deg;
                float rot = handleStartRot + Mathf.DeltaAngle(handleStartAngle, angle);
                handleSO.Rotate(Mathf.Round(rot / RotateSnapAngle) * RotateSnapAngle);
            } else {
                Vector3 pointerWorld = cam.ScreenToWorldPoint(Pointer);
                pointerWorld.z = 0;
                Vector3 anchor = new Vector3(handleAnchor.x, handleAnchor.y, 0);
                float ratio = Vector3.Dot(pointerWorld - anchor, handleDiagonal) / handleDiagonal.sqrMagnitude;
                float size = Mathf.Clamp(handleStartSize * ratio, handleSO.MinSize, handleSO.MaxSize);
                handleSO.SetSize(size);
                // The opposite corner stays where it was
                handleSO.SetWorldCenter(handleAnchor + (handlePivot - handleAnchor) * (size / handleStartSize));
            }
        }

        void RotateSO()
        {
            if (!isRotating)
            {
                startVector = Input.GetTouch(1).position - Input.GetTouch(0).position;
                isRotating = startVector.sqrMagnitude > rotGestureWidth * rotGestureWidth;
            }
            else
            {
                Vector2 currVector = Input.GetTouch(1).position - Input.GetTouch(0).position;
                float angleOffset = Vector2.Angle(startVector, currVector);
                Vector3 LR = Vector3.Cross(startVector, currVector);

                if (angleOffset > rotAngleMinimum)
                {
                    if (LR.z > 0)
                    {
                        // Anticlockwise turn equal to angleOffset.
                        sceneObjectsManager.selected.Rotate(angleOffset);
                    }
                    else if (LR.z < 0)
                    {
                        // Clockwise turn equal to angleOffset.
                        sceneObjectsManager.selected.Rotate(-1.0f * angleOffset);
                    }
                }
            }
        }

        void ResizeSo()
        {
            isResize = true;
            // Store both touches.
            Touch touchZero = Input.GetTouch(0);
            Touch touchOne = Input.GetTouch(1);

            // Find the position in the previous frame of each touch.
            Vector2 touchZeroPrevPos = touchZero.position - touchZero.deltaPosition;
            Vector2 touchOnePrevPos = touchOne.position - touchOne.deltaPosition;

            // Find the magnitude of the vector (the distance) between the touches in each frame.
            float prevTouchDeltaMag = (touchZeroPrevPos - touchOnePrevPos).magnitude;
            float touchDeltaMag = (touchZero.position - touchOne.position).magnitude;

            // Find the difference in the distances between each frame.
            float deltaMagnitudeDiff = touchDeltaMag - prevTouchDeltaMag;

            sceneObjectsManager.selected.Resize(deltaMagnitudeDiff);
        }

        void EditorRotateSO() {
            if (!isRotating) {
                startPoint = Input.mousePosition;
                isRotating = true;
            } else {
                float delta = (Input.mousePosition.y - startPoint.y) / (Screen.height * 0.5f);
                float mapped = 180 * delta;
                float rotateVal = Mathf.Clamp(mapped, -180f, 180f);

                sceneObjectsManager.selected.Rotate(rotateVal);
            }
        }

        void EditorResizeSo() {
            if (!isResize) {
                startPoint = Input.mousePosition;
                isResize = true;
            } else {
                float delta = (Input.mousePosition.y - startPoint.y) / (Screen.height * 0.5f);
                float mapped = 1 + delta;
                float sizeFactor = Mathf.Clamp(mapped, 0f, 2f);

                sceneObjectsManager.selected.Resize(sizeFactor);
            }
        }
    }
}
