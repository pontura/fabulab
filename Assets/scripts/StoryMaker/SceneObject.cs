using UnityEngine;

namespace Yaguar.StoryMaker.Editor
{
    public class SceneObject : MonoBehaviour
    {
        [SerializeField] protected SOData data;

        private float startPosX, startPosY;
        protected bool isBeingHeld;
        private Vector3 originalScale;

        protected float MAX_SCALE = 2f;
        protected float MIN_SCALE = 0.5f;
        protected float MIN_DISTANCE = 2f;

        protected Vector2 initDragPos;

        // The collider is fitted to what the object draws. A work of another user is loaded from the server, so it
        // may draw nothing yet: the fit is tried again until it does (every FitRetrySeconds, MaxFitTries times)
        protected const float FitRetrySeconds = 0.25f;
        protected const int MaxFitTries = 60;
        // Once it draws something, it is fitted once more after this time (its inner objects may still be loading)
        protected const float RefitSeconds = 1f;

        // Fits its collider again to what it draws (ex: its pieces finished coming in: Items.AppearPieces)
        public virtual void Refit() { }

        public void SetData(SOData data)
        {

            this.data = data;
        }
        public SOData GetData()
        {
            return data;
        }
        public void Init(SOData data)
        {
         //   Debug.Log("$$ "+gameObject.name + ": " + data.id);
            this.data = data;
            BoxCollider2D box = GetComponent<BoxCollider2D>();
            if (box == null)
                box = gameObject.AddComponent<BoxCollider2D>();

            foreach (Renderer r in GetComponentsInChildren<Renderer>())
            {
                Vector3 scale = r.transform.localScale;
                //Debug.Log(scale);
                float x = box.size.x;
                float y = box.size.y;
                bool change = false;
                if (box.size.x < r.bounds.size.x)
                {
                    x = r.bounds.size.x / scale.x;
                    //Debug.Log(r.name + " X: " + x);
                    change = true;
                }
                if (box.size.y < r.bounds.size.y)
                {
                    y = r.bounds.size.y / scale.y;
                    //Debug.Log(r.name + " Y: " + y);
                    change = true;
                }

                if (change)
                    box.size = new Vector2(x, y);
            }

            originalScale = Vector3.one;
            OnInit();
        }


        public virtual void BeginDrag()
        {
            StoryMakerEvents.HideSoButtons();
            Vector3 mousePos = Input.mousePosition + Scenario.Instance.Offset;
            Vector3 pos = Scenario.Instance.Cam.ScreenToWorldPoint(mousePos);

            startPosX = pos.x - transform.localPosition.x;
            startPosY = pos.y - transform.localPosition.y;

            initDragPos = transform.localPosition;

            isBeingHeld = true;
            //Debug.Log("BeingHeld=" + isBeingHeld);
        }

        public virtual void StopDrag() {

            //UpdatePos();
            //Events.ShowSoButtons(Scenario.Instance.cam.WorldToScreenPoint(gameObject.transform.localPosition), data);
            if (Mathf.Approximately(initDragPos.x, transform.localPosition.x) &&
               Mathf.Approximately(initDragPos.y, transform.localPosition.y))
                OnClickedWithoutMoving();
            if (Vector2.Distance(initDragPos, transform.position) < MIN_DISTANCE) {
                data.pos = new V3(initDragPos.x, initDragPos.y, data.pos.z);
                transform.position = new Vector3(data.pos.x, data.pos.y, data.pos.z);
            }
            isBeingHeld = false;
            StoryMakerEvents.ReorderSceneObjectsInZ();
        }

        public void FlipX() {
            data.goLeft = !data.goLeft;
            FlipX(data.goLeft);
        }

        public void FlipX(bool setLeft) {
            if (setLeft) {
                if(transform.localScale.x>0)
                    transform.localScale = new Vector3(-1 * transform.localScale.x, transform.localScale.y, transform.localScale.z);
            } else {
                if (transform.localScale.x < 0)
                    transform.localScale = new Vector3(-1 * transform.localScale.x, transform.localScale.y, transform.localScale.z);
            }
        }

        public void Move()
        {
            if (isBeingHeld)
            {
                UpdatePos();
                gameObject.transform.localPosition = data.pos.ToVector3();
            }
        }

        public virtual void UpdatePos()
        {
            Vector3 mousePos = Input.mousePosition + Scenario.Instance.Offset;
            Vector3 pos = Scenario.Instance.Cam.ScreenToWorldPoint(mousePos);
            data.pos = new V3(pos.x - startPosX, pos.y - startPosY, data.pos.z);
        }

        public void Resize(float factor)
        {
            data.goLeft = false;

            data.size = Mathf.Lerp(data.size, data.size * factor, 0.001f);
            if (data.size < MIN_SCALE)
                data.size = MIN_SCALE;
            else if (data.size > MAX_SCALE)
                data.size = MAX_SCALE;
            transform.localScale = new Vector3(data.size * originalScale.x, data.size * originalScale.y, 1);

        }

        public void Rotate(float z)
        {
            transform.localRotation = Quaternion.Euler(0, 0, z);
            data.rot = z;
        }

        // ---------- Selection: a frame around it, with handles at the corners (like the items in the board) ----------
        // Squares scale it from the opposite corner, circles rotate it around its center (InputsManager)

        public BordersCreator Borders { get; private set; }
        // The handles rotate (circles) instead of scaling (squares)
        public bool HandlesRound { get; private set; }
        // Set by InputsManager when it is pressed while selected: the click switches scale / rotate
        public bool SwitchHandlesOnClick { get; set; }

        public bool HandlesShown => Borders != null && Borders.IsShown;

        // Scale (squares) <-> rotate (circles), keeping the frame (ex: a click on a handle without dragging it)
        public void SwitchHandles()
        {
            HandlesRound = !HandlesRound;
            if (Borders != null)
                Borders.SetHandlesRound(HandlesRound);
        }

        // The frame again, around the collider as it is now (it is fitted again while it loads)
        public void ShowSelection()
        {
            if (SwitchHandlesOnClick)
                HandlesRound = !HandlesRound;
            else
                HandlesRound = false;
            SwitchHandlesOnClick = false;
            if (Borders != null)
                Borders.Remove();
            Borders = null;
            BoxCollider2D box = GetComponent<BoxCollider2D>();
            if (box == null)
                return;
            Borders = gameObject.AddComponent<BordersCreator>();
            Borders.cam = Scenario.Instance != null ? Scenario.Instance.Cam : null;
            Borders.InitLocal(transform, box.offset, box.size);
            Borders.Show(true);
            Borders.ShowHandles(true);
            Borders.SetHandlesRound(HandlesRound);
        }

        // The frame again, with the same handles, if it is shown (ex: a balloon that grew with its text)
        protected void RefreshSelection()
        {
            if (!HandlesShown)
                return;
            bool round = HandlesRound;
            SwitchHandlesOnClick = false;
            ShowSelection();
            if (round)
                SwitchHandles();
        }

        // A click on it without moving it: its buttons, and the frame with the handles
        protected void OnClickedWithoutMoving()
        {
            StoryMakerEvents.ShowSoButtons(Input.mousePosition, data);
            if (HasHandles)
                ShowSelection();
        }

        protected virtual bool HasHandles => true;

        // Its size (data.size), kept between the limits and keeping its side (goLeft)
        public void SetSize(float size)
        {
            data.size = Mathf.Clamp(size, MIN_SCALE, MAX_SCALE);
            transform.localScale = new Vector3(data.goLeft ? -data.size : data.size, data.size, 1);
        }

        // Moves it so its center (the pivot) is at that world position
        public void SetWorldCenter(Vector3 world)
        {
            transform.position = new Vector3(world.x, world.y, transform.position.z);
            Vector3 local = transform.localPosition;
            data.pos = new V3(local.x, local.y, data.pos.z);
        }

        public float MinSize => MIN_SCALE;
        public float MaxSize => MAX_SCALE;
        public virtual void OnInit() { }
        public void ForceZ(float value)
        {
            data.force_z = value;
            data.pos = new V3(data.pos.x, data.pos.y, value);
            transform.position = new Vector3(data.pos.x, data.pos.y, data.pos.z);
        }
    }
}
