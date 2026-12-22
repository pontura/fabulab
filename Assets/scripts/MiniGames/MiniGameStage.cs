using System.Collections.Generic;
using BoardItems;
using BoardItems.BoardData;
using BoardItems.Characters;
using BoardItems.SceneObjects;
using UnityEngine;
using UnityEngine.UI;
using Yaguar.StoryMaker.Editor;

namespace MiniGames
{
    // World space where minigames are played. It lives far from the rest of the app and renders
    // through its own camera into a square RenderTexture that the minigame screen shows in a RawImage
    public class MiniGameStage : MonoBehaviour
    {
        [SerializeField] CharacterManager characterPrefab;
        [SerializeField] SceneObjectManager objectPrefab;
        [SerializeField] Vector3 worldPosition = new Vector3(0, -5000, 0);
        [SerializeField] float cameraSize = 5;
        [SerializeField] Color backgroundColor = new Color(0.75f, 0.9f, 1f);
        [SerializeField] int textureSize = 1024;
        [SerializeField] float characterScale = 1;
        [Header("Containers (the same for every minigame)")]
        [Tooltip("The picture of every container of the minigames: the machine and the time bar of the tower, the pads " +
                 "of the simon, the cards of the memotest, the frame of the puzzle... Ex: Images/ui/plane.png. Empty: a " +
                 "plain white square")]
        [SerializeField] Sprite containerSprite;
        [Header("Particle effects (the same for every minigame)")]
        [SerializeField] MiniGameEffects effects = new MiniGameEffects();
        [Header("Light of the background (MiniGameConfig.backgroundLight)")]
        [Tooltip("The palettes of the stories. Empty: the one of the story editor of the scene")]
        [SerializeField] BackgroundLighting backgroundLighting;
        [Tooltip("Over the backgrounds (RunnerBackground: -300) and under the rest (the parallax of the runner: -200)")]
        [SerializeField] int backgroundLightOrder = -299;

        // The layer of the light: a square of the color of the light that covers the view, child of the camera
        SpriteRenderer backgroundLight;

        public BackgroundLighting BackgroundLighting => backgroundLighting;

        Camera cam;
        RenderTexture renderTexture;
        // Copies of the works of the minigame being played, by id (null: it shows the originals)
        Dictionary<string, SOPartData> works;

        // The copies of the works of the minigame: while the stage is open, they are loaded instead of the originals
        // (Items.WorksOverride). Null: the originals
        public void SetWorks(StoryAssetsData assets)
        {
            works = assets != null ? StoryAssets.ToWorks(assets) : null;
            Items.WorksOverride = works != null ? FindWork : null;
        }

        // The copy of a work of the minigame. Null when it has none
        public SOPartData FindWork(string id)
        {
            return works != null && id != null && works.TryGetValue(id, out SOPartData work) ? work : null;
        }

        public Transform Content { get; private set; }
        public Camera Cam => cam;
        // The particle effects of the minigames (also used out of them, ex: the character view of the web editor)
        public MiniGameEffects Effects => effects;
        public float CameraSize => cameraSize;

        // containerSprite, 1 unit wide (as WhiteSprite and the shapes of MiniGameShapes: the games scale it to the size
        // they want). WhiteSprite without one
        Sprite unitContainer;
        public Sprite ContainerSprite {
            get {
                if (containerSprite == null) return WhiteSprite;
                if (unitContainer == null) {
                    Rect r = containerSprite.textureRect;
                    unitContainer = Sprite.Create(containerSprite.texture, r, new Vector2(0.5f, 0.5f),
                        Mathf.Max(1, Mathf.Max(r.width, r.height)), 0, SpriteMeshType.FullRect);
                    unitContainer.name = containerSprite.name + "_unit";
                }
                return unitContainer;
            }
        }

#if UNITY_EDITOR
        // The default picture of the containers, set once in the editor
        const string DefaultContainerPath = "Assets/Images/ui/plane.png";

        void OnValidate()
        {
            if (containerSprite != null) return;
            UnityEditor.EditorApplication.delayCall += () => {
                if (this == null || containerSprite != null) return;
                containerSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>(DefaultContainerPath);
                if (containerSprite != null) UnityEditor.EditorUtility.SetDirty(this);
            };
        }
#endif

#if UNITY_EDITOR
        // Fills the variants of the effects (the ones the minigames can pick) with the prefabs of prefabs/eyecandy
        [ContextMenu("Cargar partículas de prefabs/eyecandy")]
        void FillEffectVariants()
        {
            UnityEditor.Undo.RecordObject(this, "Cargar partículas");
            effects.FillVariantsFromFolder();
            UnityEditor.EditorUtility.SetDirty(this);
        }
#endif

        void Build()
        {
            if (cam != null) return;

            transform.position = worldPosition;

            Content = new GameObject("Content").transform;
            Content.SetParent(transform, false);

            cam = new GameObject("MiniGameCamera").AddComponent<Camera>();
            cam.transform.SetParent(transform, false);
            cam.transform.localPosition = new Vector3(0, 0, -10);
            cam.orthographic = true;
            cam.orthographicSize = cameraSize;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = backgroundColor;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 100;
            cam.aspect = 1; // square view
            cam.enabled = false;
        }

        public void Open(RawImage view)
        {
            Build();
            gameObject.SetActive(true);

            if (renderTexture == null) {
                renderTexture = new RenderTexture(textureSize, textureSize, 16) { name = "MiniGameRT" };
                renderTexture.Create();
            }
            cam.targetTexture = renderTexture;
            cam.aspect = 1;
            cam.enabled = true;
            view.texture = renderTexture;
            this.view = view;
        }

        // Where the stage is shown (the game screen or the preview of the editor)
        RawImage view;

        // The point of the stage (local to Content) under that point of the screen (ex: Input.mousePosition). False
        // when it is not over the view of the stage
        public bool ScreenToStage(Vector2 screenPoint, out Vector3 local)
        {
            local = default;
            if (cam == null || Content == null || view == null || !view.isActiveAndEnabled)
                return false;
            RectTransform rect = view.rectTransform;
            Canvas canvas = view.canvas;
            Camera uiCamera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, screenPoint, uiCamera, out Vector2 inRect))
                return false;
            Rect r = rect.rect;
            Vector2 normalized = new Vector2((inRect.x - r.xMin) / r.width, (inRect.y - r.yMin) / r.height);
            if (normalized.x < 0 || normalized.x > 1 || normalized.y < 0 || normalized.y > 1)
                return false;
            // The part of the texture the view shows
            Rect uv = view.uvRect;
            Vector2 viewport = new Vector2(uv.x + normalized.x * uv.width, uv.y + normalized.y * uv.height);
            Vector3 world = cam.ViewportToWorldPoint(new Vector3(viewport.x, viewport.y, -cam.transform.localPosition.z));
            local = Content.InverseTransformPoint(world);
            local.z = 0;
            return true;
        }

        // Turns off the camera while the stage is not visible
        public void SetRendering(bool isOn)
        {
            if (cam != null)
                cam.enabled = isOn;
        }

        public void SetBackgroundColor(Color color)
        {
            if (cam != null)
                cam.backgroundColor = color;
        }

        public void ResetBackgroundColor()
        {
            SetBackgroundColor(backgroundColor);
        }

        // The light of the background of the minigame being played ("<palette>:<step>", MiniGameBackgroundLight). Empty
        // or unknown: none. It stays across Clear: each minigame sets its own when it starts (MiniGame.Init)
        public void SetBackgroundLight(string value)
        {
            Build();
            bool on = MiniGameBackgroundLight.TryGetColor(MiniGameBackgroundLight.Lighting(this), value, out Color color);
            if (!on) {
                if (backgroundLight != null) backgroundLight.gameObject.SetActive(false);
                return;
            }
            if (backgroundLight == null) {
                backgroundLight = new GameObject("BackgroundLight").AddComponent<SpriteRenderer>();
                backgroundLight.transform.SetParent(cam.transform, false);
                backgroundLight.transform.localPosition = new Vector3(0, 0, 1); // in front of the camera, inside its clip
                backgroundLight.sprite = WhiteSprite;
            }
            backgroundLight.sortingOrder = backgroundLightOrder;
            backgroundLight.color = color;
            backgroundLight.gameObject.SetActive(true);
            FitBackgroundLight();
        }

        // Covers the whole view (with a margin), also when the camera zooms
        void FitBackgroundLight()
        {
            if (backgroundLight == null || cam == null) return;
            backgroundLight.transform.localScale = Vector3.one * cam.orthographicSize * 2 * 1.2f;
        }

        public void Close()
        {
            Clear();
            SetWorks(null);
            SetBackgroundLight(null);
            if (cam != null) {
                cam.enabled = false;
                cam.targetTexture = null;
            }
            if (renderTexture != null) {
                renderTexture.Release();
                Destroy(renderTexture);
                renderTexture = null;
            }
            gameObject.SetActive(false);
        }

        public void Clear()
        {
            ResetView();
            if (Content == null) return;
            foreach (Transform child in Content)
                Destroy(child.gameObject);
        }

        // Moves and zooms the camera (center in local units of Content, half the height of the view). Only the
        // demolition moves it; Clear puts it back, so the other minigames always find it centered
        public void SetView(Vector2 center, float size)
        {
            if (cam == null) return;
            cam.transform.localPosition = new Vector3(center.x, center.y, -10);
            cam.orthographicSize = Mathf.Max(0.1f, size);
            FitBackgroundLight();
        }

        public void ResetView() => SetView(Vector2.zero, cameraSize);

        // A burst of particles at that world position (ex: where the character crashed). scale: of the effect (ex: the
        // scale of the character). Removed with the rest of the stage when it is cleared
        public void PlayEffect(MiniGameEffect effect, Vector3 worldPosition, float scale = 1)
        {
            if (Content == null) return;
            effects.Play(effect, Content, worldPosition, scale);
        }

        // Instantiates a character and loads its parts (same flow used by the story avatars)
        public CharacterManager SpawnCharacter(string characterId, Vector3 localPosition)
        {
            CharacterManager character = Instantiate(characterPrefab, Content);
            character.name = "MiniGameCharacter_" + characterId;
            character.transform.localPosition = localPosition;
            character.transform.localEulerAngles = Vector3.zero;
            character.transform.localScale = Vector3.one * characterScale;
            character.gameObject.SetActive(true);
            character.characterID = characterId;
            character.Init();
            Events.LoadBoardItemForStory(character, characterId);

            DisableColliders(character.gameObject);
            return character;
        }

        // Instantiates an object and loads its items (same flow used by the story props).
        // Init() is not called on purpose: it activates the drag & drop UI of the object editor
        public SceneObjectManager SpawnObject(string objectId, Vector3 localPosition)
        {
            SceneObjectManager obj = Instantiate(objectPrefab, Content);
            obj.name = "MiniGameObject_" + objectId;
            obj.transform.localPosition = localPosition;
            obj.transform.localEulerAngles = Vector3.zero;
            obj.gameObject.SetActive(true);
            obj.id = objectId;

            PlayState(obj, "generic");
            Events.LoadBoardItemForStory(obj, objectId);
            SetStatic(obj);
            return obj;
        }

        // Scale the stories give to their background container before loading a background
        const float StoryBgContainerScale = 2.4f;

        // Instantiates a background with the objects placed inside it (same flow used by the story backgrounds).
        // Returns the root: its position is the origin of the background.
        // The loading places the items of the inner objects using world positions, so it only works in the
        // place of the stories: the background is loaded there, in a copy of the story background container,
        // and then moved to the stage (everything inside keeps its layout)
        // The frame of a background (what its thumbnail shows): the container where a background is drawn in the editor,
        // 7 x 7 around the origin (animations/cameraZooms/SOContainer/background: m_Size of "container"; scaled x8 in
        // the editor it is the 56 x 56 square the screenshot captures, screenshot/background). The objects of a
        // background are placed in frameSpace at the positions they had in that container
        // (BoardItemManager.SetInteractableObject), so the frame is that square there.
        // sizeFactor / offsetY: to calibrate it against the thumbnails (RunnerBackground)
        public const float EditorFrameSize = 7;

        public static Rect BackgroundFrame(Transform frameSpace, Transform target, float sizeFactor = 1, float offsetY = 0)
        {
            float half = EditorFrameSize * 0.5f * Mathf.Max(0.01f, sizeFactor);
            Vector3 min = target.InverseTransformPoint(frameSpace.TransformPoint(new Vector3(-half, offsetY - half, 0)));
            Vector3 max = target.InverseTransformPoint(frameSpace.TransformPoint(new Vector3(half, offsetY + half, 0)));
            return Rect.MinMaxRect(Mathf.Min(min.x, max.x), Mathf.Min(min.y, max.y), Mathf.Max(min.x, max.x), Mathf.Max(min.y, max.y));
        }

        public Transform SpawnBackground(string backgroundId, Vector3 localPosition, float scale)
        {
            return SpawnBackground(backgroundId, localPosition, scale, out _);
        }

        // frameSpace: where the items of the background are placed (BackgroundFrame)
        public Transform SpawnBackground(string backgroundId, Vector3 localPosition, float scale, out Transform frameSpace)
        {
            Transform storyContainer = Scenario.Instance != null ? Scenario.Instance.sceneObjectsManager.BgContainer : null;
            Vector3 storyLocalPos = storyContainer != null ? storyContainer.localPosition : new Vector3(0, 19, 0);
            Quaternion storyLocalRot = storyContainer != null ? storyContainer.localRotation : Quaternion.identity;

            // Space of the stories: same world transform as the parent of the story background container
            Transform storySpace = new GameObject("StoryBgSpace").transform;
            if (storyContainer != null && storyContainer.parent != null) {
                Transform storyParent = storyContainer.parent;
                storySpace.SetPositionAndRotation(storyParent.position, storyParent.rotation);
                storySpace.localScale = storyParent.lossyScale;
            }

            // Copy of the story background container (the loading reads its local scale and Y)
            Transform container = new GameObject("StoryBgContainer").transform;
            container.SetParent(storySpace, false);
            container.localPosition = storyLocalPos;
            container.localRotation = storyLocalRot;
            container.localScale = Vector3.one * StoryBgContainerScale;

            SceneObjectManager bg = Instantiate(objectPrefab, container);
            bg.name = "MiniGameBackground_" + backgroundId;
            bg.transform.localPosition = Vector3.zero;
            bg.transform.localEulerAngles = Vector3.zero;
            bg.transform.localScale = objectPrefab.transform.localScale;
            bg.gameObject.SetActive(true);
            bg.id = backgroundId;

            PlayState(bg, "background");
            Events.LoadBgForStory(bg, backgroundId, container, bg.GetContainer());
            SetStatic(bg);
            frameSpace = bg.GetContainer();

            // Moves it to the stage. The offset cancels the position of the container inside the stories,
            // so the root is the origin of the background
            Transform root = new GameObject("Background_" + backgroundId).transform;
            root.SetParent(Content, false);
            root.localPosition = localPosition;
            root.localScale = Vector3.one * scale;

            Transform offset = new GameObject("StoryOffset").transform;
            offset.SetParent(root, false);
            offset.localPosition = -storyLocalPos;

            Vector3 containerScale = container.localScale; // the loading halves it
            container.SetParent(offset, false);
            container.localPosition = storyLocalPos;
            container.localRotation = Quaternion.identity;
            container.localScale = containerScale;
            Destroy(storySpace.gameObject);

            return root;
        }

        static void PlayState(SceneObjectManager obj, string stateName)
        {
            Animator anim = obj.GetComponent<Animator>();
            int state = Animator.StringToHash(stateName);
            if (anim != null && anim.HasState(0, state)) {
                anim.Play(state);
                anim.Update(0); // applies the pose now, so the bounds are right from the first frame
            }
        }

        // Hides the editor selection and turns off the colliders
        static void SetStatic(SceneObjectManager obj)
        {
            foreach (BodyPart bp in obj.GetComponentsInChildren<BodyPart>(true))
                bp.SetSelection(false);
            DisableColliders(obj.gameObject);
        }

        // Simple colored square, used when there is no asset to show
        public SpriteRenderer CreatePlaceholder(string name, Color color, Vector3 localPosition, Vector3 localScale)
        {
            SpriteRenderer sr = new GameObject(name).AddComponent<SpriteRenderer>();
            sr.transform.SetParent(Content, false);
            sr.transform.localPosition = localPosition;
            sr.transform.localScale = localScale;
            sr.sprite = WhiteSprite;
            sr.color = color;
            return sr;
        }

        static Sprite whiteSprite;
        public static Sprite WhiteSprite {
            get {
                if (whiteSprite == null) {
                    Texture2D tex = new Texture2D(1, 1);
                    tex.SetPixel(0, 0, Color.white);
                    tex.Apply();
                    whiteSprite = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1);
                }
                return whiteSprite;
            }
        }

        // The minigames handle their own collisions: the editor colliders are not needed
        static void DisableColliders(GameObject go)
        {
            foreach (Collider2D coll in go.GetComponentsInChildren<Collider2D>(true))
                coll.enabled = false;
        }

        void OnDestroy()
        {
            if (works != null)
                Items.WorksOverride = null;
            if (renderTexture != null) {
                renderTexture.Release();
                Destroy(renderTexture);
            }
        }
    }
}
