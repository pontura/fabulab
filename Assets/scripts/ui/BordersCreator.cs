using UnityEngine;

public class BordersCreator : MonoBehaviour
{
    public float lineWidth = 3f;

    Transform container;

    public Color color = Color.white;

    // Handles at the corners of the border, dragged to scale (squares) or rotate (circles) the item. Size and hit
    // area in screen pixels
    public float handleSizePx = 14f * 4f / 3f;
    public float handleHitPx = 22f * 4f / 3f;

    // The camera that shows it (null: Camera.main). Ex: the story editor has its own (Scenario.Cam)
    public Camera cam;
    Camera Cam => cam != null ? cam : Camera.main;

    LineRenderer top, bottom, left, right;
    SpriteRenderer[] handles;
    bool handlesOn;
    public bool IsShown { get; private set; }
    bool handlesRound;
    public bool HandlesRound => handlesRound;
    static Sprite squareSprite;
    static Sprite circleSprite;

    public void Show(bool isOn)
    {
        IsShown = isOn;
        top.enabled = isOn;
        bottom.enabled = isOn;
        left.enabled = isOn;
        right.enabled = isOn;
        if (!isOn)
            ShowHandles(false);
    }
    public void ShowHandles(bool isOn)
    {
        if (isOn && handles == null)
            CreateHandles();
        handlesOn = isOn;
        if (handles == null) return;
        foreach (SpriteRenderer h in handles)
            h.gameObject.SetActive(isOn);
        if (isOn)
            UpdateHandles();
    }
    public void SetHandlesRound(bool round)
    {
        handlesRound = round;
        if (handles == null) return;
        foreach (SpriteRenderer h in handles)
            h.sprite = GetHandleSprite();
    }
    // Index of the corner handle under screenPos (0: top left, 1: top right, 2: bottom left, 3: bottom right), -1: none
    public int GetHandleAt(Vector2 screenPos, Camera cam)
    {
        if (!handlesOn || handles == null) return -1;
        int found = -1;
        float closest = handleHitPx;
        for (int i = 0; i < handles.Length; i++)
        {
            float d = Vector2.Distance(cam.WorldToScreenPoint(GetCorner(i)), screenPos);
            if (d <= closest)
            {
                closest = d;
                found = i;
            }
        }
        return found;
    }
    void LateUpdate()
    {
        if (handlesOn)
            UpdateHandles();
    }
    // World position of a corner (0: top left, 1: top right, 2: bottom left, 3: bottom right).
    // The lines keep the world space of when they were created (see CreateLine), so their points are mapped by their transform
    public Vector3 GetCorner(int i)
    {
        LineRenderer lr = i < 2 ? top : bottom;
        return lr.transform.TransformPoint(lr.GetPosition(i % 2));
    }
    void CreateHandles()
    {
        handles = new SpriteRenderer[4];
        for (int i = 0; i < handles.Length; i++)
        {
            GameObject go = new GameObject("Handle" + i);
            go.transform.SetParent(container, false);
            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = GetHandleSprite();
            sr.sortingOrder = 101;
            handles[i] = sr;
        }
    }
    // Same size on screen whatever the zoom and the scale of the item
    void UpdateHandles()
    {
        Camera cam = Cam;
        if (cam == null) return;
        float worldSize = handleSizePx * cam.orthographicSize * 2f / Screen.height;
        Vector3 parentScale = container.lossyScale;
        Vector3 localScale = new Vector3(
            worldSize / Mathf.Max(Mathf.Abs(parentScale.x), 0.0001f),
            worldSize / Mathf.Max(Mathf.Abs(parentScale.y), 0.0001f),
            1);
        for (int i = 0; i < handles.Length; i++)
        {
            Transform h = handles[i].transform;
            h.position = GetCorner(i);
            h.rotation = container.rotation;
            h.localScale = localScale;
        }
    }
    static readonly Color handleEdge = new Color(0.25f, 0.25f, 0.25f, 1);
    Sprite GetHandleSprite()
    {
        return handlesRound ? GetCircleSprite() : GetSquareSprite();
    }
    // Both sprites measure 1 world unit, so squares and circles have the same size
    static Sprite GetSquareSprite()
    {
        if (squareSprite != null) return squareSprite;
        const int size = 8;
        Texture2D tex = new Texture2D(size, size);
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;
        for (int x = 0; x < size; x++)
            for (int y = 0; y < size; y++)
                tex.SetPixel(x, y, (x == 0 || y == 0 || x == size - 1 || y == size - 1) ? handleEdge : Color.white);
        tex.Apply();
        squareSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        return squareSprite;
    }
    static Sprite GetCircleSprite()
    {
        if (circleSprite != null) return circleSprite;
        const int size = 32;
        const float edgeWidth = 3f;
        Texture2D tex = new Texture2D(size, size);
        tex.filterMode = FilterMode.Bilinear;
        tex.wrapMode = TextureWrapMode.Clamp;
        float radius = size / 2f;
        for (int x = 0; x < size; x++)
            for (int y = 0; y < size; y++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(radius, radius));
                Color c = d > radius - edgeWidth ? handleEdge : Color.white;
                c.a = Mathf.Clamp01(radius - d); // antialiased outline
                tex.SetPixel(x, y, c);
            }
        tex.Apply();
        circleSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        return circleSprite;
    }
    public void Init(BoxCollider2D sr)
    {
        print("BordersCreator init BoxCollider2D");
        this.container = sr.transform;
        InitBounds(sr.bounds);
    }
    public void Init(SpriteRenderer sr)
    {
        print("BordersCreatorinit sprite");
        this.container = sr.transform;
        InitBounds( sr.bounds);
    }

    public void Init(Transform container, Bounds bounds) {
        this.container = container;
        InitBounds(bounds);
    }

    // The frame of a box in the space of the container (ex: its BoxCollider2D: offset and size): it turns, scales
    // and flips with it, always fitting the box
    public void InitLocal(Transform container, Vector2 center, Vector2 size)
    {
        this.container = container;
        top = CreateLine("Top", true);
        bottom = CreateLine("Bottom", true);
        left = CreateLine("Left", true);
        right = CreateLine("Right", true);
        Vector2 min = center - size * 0.5f;
        Vector2 max = center + size * 0.5f;
        top.SetPosition(0, new Vector3(min.x, max.y, 0));
        top.SetPosition(1, new Vector3(max.x, max.y, 0));
        bottom.SetPosition(0, new Vector3(min.x, min.y, 0));
        bottom.SetPosition(1, new Vector3(max.x, min.y, 0));
        left.SetPosition(0, new Vector3(min.x, min.y, 0));
        left.SetPosition(1, new Vector3(min.x, max.y, 0));
        right.SetPosition(0, new Vector3(max.x, min.y, 0));
        right.SetPosition(1, new Vector3(max.x, max.y, 0));
    }

    // Takes away the frame, its handles and this component
    public void Remove()
    {
        foreach (LineRenderer lr in new[] { top, bottom, left, right })
            if (lr != null) Destroy(lr.gameObject);
        if (handles != null)
            foreach (SpriteRenderer h in handles)
                if (h != null) Destroy(h.gameObject);
        handles = null;
        handlesOn = false;
        IsShown = false;
        Destroy(this);
    }

    public void InitBounds(Bounds b)
    {

        top = CreateLine("Top");
        bottom = CreateLine("Bottom");
        left = CreateLine("Left");
        right = CreateLine("Right");

        Vector3 min = b.min;
        Vector3 max = b.max;

        // Top
        top.SetPosition(0, new Vector3(min.x, max.y, 0));
        top.SetPosition(1, new Vector3(max.x, max.y, 0));

        // Bottom
        bottom.SetPosition(0, new Vector3(min.x, min.y, 0));
        bottom.SetPosition(1, new Vector3(max.x, min.y, 0));

        // Left
        left.SetPosition(0, new Vector3(min.x, min.y, 0));
        left.SetPosition(1, new Vector3(min.x, max.y, 0));

        // Right
        right.SetPosition(0, new Vector3(max.x, min.y, 0));
        right.SetPosition(1, new Vector3(max.x, max.y, 0));
    }
   

    // local: the points are in the space of the container (InitLocal). Else they are world points of the moment it
    // is created (the line keeps that world space while the container does not change)
    LineRenderer CreateLine(string name, bool local = false)
    {
        GameObject go = new GameObject(name);
        if (local)
            go.transform.SetParent(container, false);
        else
            go.transform.SetParent(container);

        Camera cam = Cam;

        float worldHeight = cam.orthographicSize * 2f;
        float worldPerPixel = worldHeight / Screen.height;

        float worldWidth = lineWidth * worldPerPixel;

        // compensar el scale del objeto (flipped: negative)
        float compensatedWidth = worldWidth / Mathf.Max(Mathf.Abs(go.transform.lossyScale.x), 0.0001f);

        LineRenderer lr = go.AddComponent<LineRenderer>();
        lr.positionCount = 2;
        lr.startWidth = compensatedWidth;
        lr.endWidth = compensatedWidth;
        lr.material = new Material(Shader.Find("Sprites/Default"));
        lr.startColor = color;
        lr.endColor = color;
        lr.useWorldSpace = false;
        lr.sortingOrder = 100;
        return lr;
    }
}