using BoardItems;
using BoardItems.Characters;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

namespace UI
{
    // With the group on, a click on an item selects every item of its part (BodyPart): a frame with corner handles
    // around all of them, and the handles rotate / scale the whole group. While a handle is dragged the items hang
    // from a pivot at the center of the group; when it is released they go back to the part with their data updated
    public class GroupSelection
    {
        public BodyPart Part { get; private set; }
        Transform frame;
        BordersCreator borders;
        Transform pivot;
        readonly List<ItemInScene> items = new List<ItemInScene>();

        public Vector3 Center => frame.position;
        public IReadOnlyList<ItemInScene> Items => items;

        // The frame again around the items as they are now (ex: after flipping or cloning them)
        public void Refresh()
        {
            BodyPart part = Part;
            bool round = borders != null && borders.HandlesRound;
            Close();
            if (part != null && Open(part))
                SetHandlesRound(round);
        }

        // Turns the whole group around its center
        public void RotateBy(float angle)
        {
            BeginTransform();
            SetRotation(angle);
            EndTransform();
        }

        // Scales the whole group around its center
        public void ScaleBy(float ratio)
        {
            BeginTransform();
            SetScale(ratio, frame.position);
            EndTransform();
        }

        // Mirrors the whole group: each item is flipped and goes to the other side of the center
        public void FlipX()
        {
            EndTransform();
            float centerX = Part.transform.InverseTransformPoint(frame.position).x;
            Items boardItems = UIManager.Instance.boardUI.items;
            foreach (ItemInScene item in items)
            {
                if (item == null) continue;
                item.FlipX();
                item.SetRotationValue(-item.transform.localEulerAngles.z);
                Vector3 pos = item.transform.localPosition;
                pos.x = 2 * centerX - pos.x;
                item.transform.localPosition = pos;
                item.data.position = pos;
                boardItems.FinishEditingItem(item);
            }
            Refresh();
        }

        // False when the part has no items drawn
        public bool Open(BodyPart part)
        {
            Part = part;
            items.Clear();
            foreach (Transform child in part.transform)
            {
                ItemInScene item = child.GetComponent<ItemInScene>();
                if (item != null) items.Add(item);
            }
            Bounds bounds = default;
            bool found = false;
            foreach (ItemInScene item in items)
                foreach (SpriteRenderer sr in item.GetComponentsInChildren<SpriteRenderer>())
                {
                    if (!sr.enabled || !sr.gameObject.activeInHierarchy || sr.sprite == null) continue;
                    if (found) bounds.Encapsulate(sr.bounds);
                    else { bounds = sr.bounds; found = true; }
                }
            if (!found) return false;
            frame = new GameObject("GroupSelection").transform;
            frame.SetParent(part.transform, false);
            frame.position = new Vector3(bounds.center.x, bounds.center.y, part.transform.position.z);
            borders = frame.gameObject.AddComponent<BordersCreator>();
            borders.Init(frame, bounds);
            borders.Show(true);
            borders.ShowHandles(true);
            return true;
        }

        public void Close()
        {
            EndTransform();
            if (frame != null) Object.Destroy(frame.gameObject);
            frame = null;
            borders = null;
            Part = null;
            items.Clear();
        }

        public int GetHandleAt(Vector2 screenPos, Camera cam) => borders == null ? -1 : borders.GetHandleAt(screenPos, cam);
        public Vector3 GetHandleCorner(int i) => borders.GetCorner(i);
        public void SetHandlesRound(bool round)
        {
            if (borders != null) borders.SetHandlesRound(round);
        }

        // The items (and the frame) hang from a pivot at the center of the group while a handle is dragged
        public void BeginTransform()
        {
            EndTransform();
            pivot = new GameObject("GroupPivot").transform;
            pivot.SetParent(Part.transform, false);
            pivot.position = frame.position;
            foreach (ItemInScene item in items)
                if (item != null) item.transform.SetParent(pivot, true);
            frame.SetParent(pivot, true);
        }

        // ratio: of the scale when the handle was pressed. center: where the center of the group goes
        public void SetScale(float ratio, Vector3 center)
        {
            if (pivot == null) return;
            pivot.localScale = new Vector3(ratio, ratio, 1);
            pivot.position = new Vector3(center.x, center.y, pivot.position.z);
        }

        // Degrees from when the handle was pressed
        public void SetRotation(float angle)
        {
            if (pivot != null) pivot.localRotation = Quaternion.Euler(0, 0, angle);
        }

        // Back to the part, with the position, rotation and scale they have now in their data
        public void EndTransform()
        {
            if (pivot == null) return;
            Items boardItems = UIManager.Instance.boardUI.items;
            foreach (ItemInScene item in items)
            {
                if (item == null) continue;
                item.transform.SetParent(Part.transform, true);
                item.SetRotationValue(item.transform.localEulerAngles.z);
                item.SetScaleValue(item.transform.localScale.y);
                item.data.position = item.transform.localPosition;
                boardItems.FinishEditingItem(item);
            }
            if (frame != null) frame.SetParent(Part.transform, true);
            Object.Destroy(pivot.gameObject);
            pivot = null;
        }
    }

    public class InputManager : MonoBehaviour
    {
        [SerializeField] GameObject dragContainer;
        [SerializeField] Camera cam;
        public ItemDragHandler itemDragHandler;
        public ToolsMenu toolsMenu;
        public states state;
        Vector3 clickPosition;
        bool hasDragged = false;
        Vector3 dragOrigin;
        public Items items;
        [SerializeField] CharacterPartsHelper.parts partActive;
        public bool groupOn = false;

        public enum states
        {
            IDLE,
            DRAGGING,
            TOOLS,
            CANVAS_DRAGGING,
            HANDLE_DRAGGING // dragging a corner handle of the selected item
        }
        public enum handleModes
        {
            SCALE,
            ROTATE
        }
        public handleModes handleMode = handleModes.SCALE;
        const float rotateSnapAngle = 5;
        float handleStartAngle;
        float handleStartScale;
        float handleStartRotation;
        Vector3 handleAnchor; // scale: world corner opposite to the dragged one, it stays fixed
        Vector3 handleStartDiagonal; // scale: from the anchor to the dragged corner, in world
        Vector3 handleStartPivot;
        private void Start()
        {
            Events.OnBodyPartActive += OnBodyPartActive;
            Events.OnBGColorizerOpen += OnBGColorizerOpen;
            Events.SetGroupToolsOn += SetGroupToolsOn;
            Events.ShowScreen += ShowScreen;
        }
        private void OnDestroy()
        {
            Events.OnBodyPartActive -= OnBodyPartActive;
            Events.OnBGColorizerOpen -= OnBGColorizerOpen;
            Events.SetGroupToolsOn -= SetGroupToolsOn;
            Events.ShowScreen -= ShowScreen;
        }
        public void Back()
        {
            toolsMenu.SetOff();
        }
        bool storyMode;
        private void ShowScreen(UIManager.screenType type)
        {
            switch (type)
            {
                case UIManager.screenType.StoryMaker:
                    storyMode = true;
                    break;
                default:
                    storyMode = false;
                    break;
            }
        }
        private void OnBodyPartActive(CharacterPartsHelper.parts p)
        {
            this.partActive = (CharacterPartsHelper.parts)(int)p;
        }
        [SerializeField] BodyPart container;

        void OnStartDrag(ItemInScene item, Vector3 originalPosition)
        {
            AudioManager.Instance.sfxManager.PlayTransp("get", -5);
            state = states.DRAGGING;
            if(groupOn)
            {
                container = item.GetComponentInParent<BodyPart>();
                if(container != null)
                {
                    cam.gameObject.GetComponent<Animator>().enabled = false;
                    Vector3 containerOriginalPosition = cam.WorldToScreenPoint(container.transform.position);
                    itemDragHandler.OnStartDragContainer(container.gameObject, containerOriginalPosition);
                }
                else
                {
                    Events.SetGroupToolsOn(false);
                    itemDragHandler.OnStartDrag(item, originalPosition);
                }
            } else
                itemDragHandler.OnStartDrag(item, originalPosition);
        }
        float lastMouseX;
        void LateUpdate()
        {
            if(partActive == CharacterPartsHelper.parts.none)
                return;

#if UNITY_EDITOR
            //UpdateTouch();
            UpdateMouseInput();
#elif UNITY_ANDROID || UNITY_IOS
            UpdateTouch();   
#else
            UpdateMouseInput();
#endif
        }
        float originalDistanceInTouches;

        void UpdateTouch()
        {

            if (Input.touchCount > 0)
            {
                switch (state)
                {
                    case states.CANVAS_DRAGGING:
                        if (Input.touchCount == 2)
                        {
                            Touch touch1 = Input.GetTouch(0);
                            Touch touch2 = Input.GetTouch(1);

                            if (touch2.phase == TouchPhase.Began)
                            {
                                originalDistanceInTouches = Vector2.Distance(touch1.position, touch2.position);
                            }
                            else if (touch1.phase == TouchPhase.Moved || touch2.phase == TouchPhase.Moved)
                            {
                                cam.gameObject.GetComponent<Animator>().enabled = false;
                                
                                float currentDistance = Vector2.Distance(touch1.position, touch2.position);
                                float distanceDifference = originalDistanceInTouches - currentDistance;
                                // Multitouch only zooms: adjust orthographic size based on pinch distance (multiplier controls zoom speed)
                                cam.orthographicSize += distanceDifference * 0.1f;

                                // Clamp the camera size so it doesn't zoom infinitely or flip upside down
                                cam.orthographicSize = Mathf.Clamp(cam.orthographicSize, 10f, 128f);

                                originalDistanceInTouches = currentDistance;
                            }
                        }
                        else if (Input.touchCount == 1)
                        {
                            if (Input.touches[0].phase == TouchPhase.Moved)
                            {
                                if (!storyMode)
                                {
                                    cam.gameObject.GetComponent<Animator>().enabled = false;
                                    Vector3 difference = dragOrigin - cam.ScreenToWorldPoint(Input.touches[0].position);
                                    cam.transform.position += new Vector3(difference.x, difference.y, 0f);
                                }
                            }
                            else if (Input.touches[0].phase == TouchPhase.Ended)
                            {
                               // Events.OnCanvasDragger(false);
                                state = states.IDLE;
                            }
                        }
                        break;
                    case states.DRAGGING:
                        Vector3 centerPos = Input.GetTouch(0).position;
                        if (Input.touches[0].phase == TouchPhase.Ended)
                        {
                            state = states.IDLE;

                            if(container!= null)
                                container.OnStopTransformModify();

                            itemDragHandler.StopDragging(centerPos);
                            if (!hasDragged && Vector3.Distance(clickPosition, centerPos) < 4 && !IsPointerOverUIObject())
                                OpenTools();
                            else
                                AudioManager.Instance.sfxManager.PlayTransp("drop", -4);
                        }
                        else
                        {
                            if (Vector3.Distance(clickPosition, centerPos) >= 4)
                                hasDragged = true;

                            if (hasDragged)
                                itemDragHandler.UpdateDrag(centerPos);
                        }
                        break;
                    case states.HANDLE_DRAGGING:
                        Touch handleTouch = Input.GetTouch(0);
                        UpdateHandleDrag(handleTouch.position, handleTouch.phase == TouchPhase.Ended || handleTouch.phase == TouchPhase.Canceled);
                        break;
                }
                if (Input.touchCount == 1 && Input.touches[0].phase == TouchPhase.Began)
                    OnPress();
                lastMouseX = Input.mousePosition.x;
            }
        }
        void UpdateMouseInput()
        {
            switch (state)
            {
                case states.CANVAS_DRAGGING:
                    if (Input.GetMouseButtonUp(0))
                    {
                       // Events.OnCanvasDragger(false);
                        state = states.IDLE;
                    }
                    else if (Input.GetMouseButton(0))
                    {
                        if (!storyMode)
                        {
                            cam.gameObject.GetComponent<Animator>().enabled = false;
                            Vector3 difference = dragOrigin - cam.ScreenToWorldPoint(Input.mousePosition);                        
                            cam.transform.position += new Vector3(difference.x, difference.y, 0f);
                        }
                    }
                    break;
                case states.DRAGGING:
                    if (Input.GetMouseButtonUp(0))
                    {
                        state = states.IDLE;

                       
                        if (!hasDragged && Vector3.Distance(clickPosition, Input.mousePosition) < 4 && !IsPointerOverUIObject())
                            OpenTools();
                        else
                        {
                            if (container != null)
                            {
                                container.OnStopTransformModify();
                                container = null;
                            }
                            AudioManager.Instance.sfxManager.PlayTransp("drop", -4);
                            itemDragHandler.StopDragging(Input.mousePosition);
                        }
                    }
                    else
                    {
                        if (Vector3.Distance(clickPosition, Input.mousePosition) >= 4)
                            hasDragged = true;

                        if (hasDragged)
                            itemDragHandler.UpdateDrag(Input.mousePosition);
                    }
                    break;
                case states.HANDLE_DRAGGING:
                    UpdateHandleDrag(Input.mousePosition, Input.GetMouseButtonUp(0));
                    break;
            }
            if (Input.GetMouseButtonDown(0))
                OnPress();
            lastMouseX = Input.mousePosition.x;
        }

        void OnPress()
        {
            if (IsPointerOverUIObject()) return;
            AudioManager.Instance.sfxManager.StopLoop();
            clickPosition = Input.mousePosition;
            hasDragged = false;
            if (paintColor.HasValue && TryPaintItem(paintColor.Value))
                return;
            if (state == states.TOOLS && TryStartHandleDrag(Input.mousePosition))
                return;
            switch (state)
            {
                case states.TOOLS:
                    OnCloseTools(states.IDLE);
                    goto case states.IDLE;
                case states.IDLE:
                    Vector3 pos = cam.ScreenToWorldPoint(Input.mousePosition);
                    RaycastHit2D hit = Physics2D.Raycast(pos, Vector3.forward);
                   
                    if (hit && hit.transform.gameObject.tag == "DragItem")
                    {
                        ItemInScene itemInScene = hit.transform.gameObject.GetComponent<ItemInScene>();
                        itemInScene.SetTools(false);
                        if (itemInScene.IsBeingUse() && itemInScene.data.part != partActive) return;

                        Vector3 _offset = cam.WorldToScreenPoint(hit.transform.position);

                        OnStartDrag(itemInScene, _offset);
                        UIManager.Instance.boardUI.items.StartDrag(itemInScene);
                    }
                    else
                    {
                        if (!IsPointerOverUIObject())
                        {
                            //  Events.OnCanvasDragger(true);
                            state = states.CANVAS_DRAGGING;
                            dragOrigin = cam.ScreenToWorldPoint(Input.mousePosition);
                        }
                    }
                    break;
            }
        }
        // Paint mode (see ColorizeButton): while it has a color, a click on an item paints it instead of selecting it.
        // Null: off
        PalettesManager.colorNames? paintColor;
        public void SetPaintColor(PalettesManager.colorNames? color)
        {
            paintColor = color;
            if (color.HasValue && state == states.TOOLS)
                OnCloseTools(states.IDLE);
        }
        bool TryPaintItem(PalettesManager.colorNames color)
        {
            Vector3 pos = cam.ScreenToWorldPoint(Input.mousePosition);
            RaycastHit2D hit = Physics2D.Raycast(pos, Vector3.forward);
            if (!hit || hit.transform.gameObject.tag != "DragItem") return false;
            ItemInScene itemInScene = hit.transform.gameObject.GetComponent<ItemInScene>();
            if (itemInScene.IsBeingUse() && itemInScene.data.part != partActive) return true;
            UIManager.Instance.undoManager.OnNewStep();
            items.Colorize(itemInScene, color);
            return true;
        }
        // Scale (square handles) or rotate (round handles): chosen with the buttons of the tools menu, scale when it opens
        public void SetHandleMode(handleModes mode)
        {
            handleMode = mode;
            if (GroupSelected)
                group.SetHandlesRound(mode == handleModes.ROTATE);
            else if (itemSelected != null)
                itemSelected.SetHandlesRound(mode == handleModes.ROTATE);
            toolsMenu.SetHandleModeButtons(mode);
        }
        // Pressing a corner handle of the selected item starts scaling it (from the opposite corner) or rotating it
        // (around its pivot)
        bool TryStartHandleDrag(Vector2 pointer)
        {
            if (GroupSelected)
                return TryStartGroupHandleDrag(pointer);
            if (itemSelected == null) return false;
            int handle = itemSelected.GetHandleAt(pointer, cam);
            if (handle < 0) return false;
            handleStartPivot = itemSelected.transform.position;
            handleAnchor = itemSelected.GetHandleCorner(3 - handle);
            handleStartDiagonal = itemSelected.GetHandleCorner(handle) - handleAnchor;
            handleStartDiagonal.z = 0;
            if (handleStartDiagonal.sqrMagnitude < 0.000001f) return false;
            Vector2 fromCenter = pointer - (Vector2)cam.WorldToScreenPoint(handleStartPivot);
            handleStartAngle = Mathf.Atan2(fromCenter.y, fromCenter.x) * Mathf.Rad2Deg;
            handleStartScale = itemSelected.data.scale.x;
            handleStartRotation = itemSelected.transform.localEulerAngles.z;
            state = states.HANDLE_DRAGGING;
            AudioManager.Instance.sfxManager.PlayLoop("mod", 0.25f);
            return true;
        }
        void UpdateHandleDrag(Vector2 pointer, bool released)
        {
            if (released)
            {
                AudioManager.Instance.sfxManager.StopLoop();
                if (GroupSelected)
                    group.EndTransform();
                state = states.TOOLS;
                UIManager.Instance.undoManager.OnNewStep();
                return;
            }
            if (handleMode == handleModes.SCALE)
                UpdateHandleScale(pointer);
            else
                UpdateHandleRotate(pointer);
        }
        // The opposite corner stays fixed and the dragged corner follows the pointer (projected on the diagonal),
        // landing on a line of the invisible grid (Settings.snapGride, the same of the drag)
        void UpdateHandleScale(Vector2 pointer)
        {
            Vector3 pointerWorld = cam.ScreenToWorldPoint(pointer);
            pointerWorld.z = 0;
            Vector3 anchor = new Vector3(handleAnchor.x, handleAnchor.y, 0);
            float ratio = Vector3.Dot(pointerWorld - anchor, handleStartDiagonal) / handleStartDiagonal.sqrMagnitude;
            ratio = SnapScaleRatioToGrid(ratio);
            float minRatio = ItemInScene.minHandleScale / Mathf.Max(Mathf.Abs(handleStartScale), 0.0001f);
            if (ratio < minRatio) ratio = minRatio;
            Vector3 pivot = handleAnchor + (handleStartPivot - handleAnchor) * ratio;
            if (GroupSelected)
                group.SetScale(handleStartScale * ratio, pivot);
            else
                items.SetScale(handleStartScale * ratio, pivot);
        }
        // Of the ratios that put the dragged corner on a vertical or on a horizontal grid line, the closest one
        float SnapScaleRatioToGrid(float ratio)
        {
            float grid = Data.Instance.settings.snapGride;
            if (grid <= 0) return ratio;
            Vector3 corner = handleAnchor + handleStartDiagonal * ratio;
            float best = ratio;
            float bestDiff = float.MaxValue;
            for (int axis = 0; axis < 2; axis++)
            {
                float diagonal = handleStartDiagonal[axis];
                if (Mathf.Abs(diagonal) < 0.0001f) continue;
                float snapped = Mathf.Round(corner[axis] / grid) * grid;
                float candidate = (snapped - handleAnchor[axis]) / diagonal;
                if (candidate <= 0) continue; // the corner would cross the anchor
                float diff = Mathf.Abs(candidate - ratio);
                if (diff < bestDiff)
                {
                    bestDiff = diff;
                    best = candidate;
                }
            }
            return best;
        }
        // Follows the angle of the pointer around the pivot, in steps of rotateSnapAngle degrees
        void UpdateHandleRotate(Vector2 pointer)
        {
            Vector2 fromCenter = pointer - (Vector2)cam.WorldToScreenPoint(handleStartPivot);
            float angle = Mathf.Atan2(fromCenter.y, fromCenter.x) * Mathf.Rad2Deg;
            float rotation = handleStartRotation + Mathf.DeltaAngle(handleStartAngle, angle);
            float snapped = Mathf.Round(rotation / rotateSnapAngle) * rotateSnapAngle;
            if (GroupSelected)
                group.SetRotation(snapped);
            else
                items.SetRotation(snapped);
        }

        // --- Group (groupOn): the whole part of the item clicked is selected, the handles transform all its items ---

        readonly GroupSelection group = new GroupSelection();
        bool GroupSelected => group.Part != null;
        // The group selected (group on), null: none (the tools are of one item)
        public GroupSelection Group => GroupSelected ? group : null;

        bool TryStartGroupHandleDrag(Vector2 pointer)
        {
            int handle = group.GetHandleAt(pointer, cam);
            if (handle < 0) return false;
            handleStartPivot = group.Center;
            handleAnchor = group.GetHandleCorner(3 - handle);
            handleStartDiagonal = group.GetHandleCorner(handle) - handleAnchor;
            handleStartDiagonal.z = 0;
            if (handleStartDiagonal.sqrMagnitude < 0.000001f) return false;
            Vector2 fromCenter = pointer - (Vector2)cam.WorldToScreenPoint(handleStartPivot);
            handleStartAngle = Mathf.Atan2(fromCenter.y, fromCenter.x) * Mathf.Rad2Deg;
            // Relative to how the group is now: the pivot starts at scale 1 and without rotation
            handleStartScale = 1;
            handleStartRotation = 0;
            group.BeginTransform();
            state = states.HANDLE_DRAGGING;
            AudioManager.Instance.sfxManager.PlayLoop("mod", 0.25f);
            return true;
        }

        // A click on an item of that part with the group on: the frame and handles around the whole part
        void OpenGroupTools(BodyPart part)
        {
            group.Close();
            if (!group.Open(part))
            {
                state = states.IDLE;
                return;
            }
            state = states.TOOLS;
            itemSelected = null;
            toolsMenu.InitGroupTools(this, Input.mousePosition);
            SetHandleMode(handleModes.SCALE);
        }
        public void OnInitDragging(ItemInScene itemInScene)
        {
            state = states.IDLE;

            Vector3 _offset = cam.ScreenToWorldPoint(Input.mousePosition);
            _offset.z = 0;
            itemInScene.transform.position = _offset;
            itemInScene.GetComponent<ItemData>().position = _offset;

            OnStartDrag(itemInScene, Input.mousePosition);
            UIManager.Instance.boardUI.items.StartDrag(itemInScene);
        }
        [SerializeField] AnimationClip clip;
        [SerializeField] ItemInScene itemSelected;
        void OpenTools()
        {
            if (groupOn && container != null)
            {
                OpenGroupTools(container);
                return;
            }
            state = states.TOOLS;
            Vector3 pos = Input.mousePosition;
            itemSelected = items.GetItemSelected();
            toolsMenu.Init(itemSelected.data, pos, this);
            itemSelected.SetTools(true, clip);
            SetHandleMode(handleModes.SCALE);
        }
        void OnBGColorizerOpen(bool isOn)
        {
            if (isOn)
            {
                state = states.TOOLS;
                Vector3 pos = Vector2.zero;
                toolsMenu.Init(null, pos, this);
                toolsMenu.SetBGColors();
            }
            else
            {
                OnCloseTools();
            }
        }
        void SetGroupToolsOn(bool isOn)
        {
            print("SetGroupToolsOn " + isOn);
            groupOn = isOn;
            if (!isOn)
                container = null;
            // The tools open were of the other mode (a group or one item)
            if (state == states.TOOLS && (GroupSelected || itemSelected != null))
                OnCloseTools();
        }
        public void OnCloseTools(states _state = states.IDLE)
        {
            group.Close();
            if(itemSelected != null)
                itemSelected.SetTools(false);
            toolsMenu.SetOff();
            state = _state;
        }
        public void Delete()
        {
            UIManager.Instance.boardUI.items.Delete();
        }
        public static bool IsPointerOverUIObject()
        {
            PointerEventData eventDataCurrentPosition = new PointerEventData(EventSystem.current);
            eventDataCurrentPosition.position = new Vector2(Input.mousePosition.x, Input.mousePosition.y);
            List<RaycastResult> results = new List<RaycastResult>();
            EventSystem.current.RaycastAll(eventDataCurrentPosition, results);
            return results.Count > 1;
        }
    }

}