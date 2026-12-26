using BoardItems.BoardData;
using BoardItems.Characters;
using BoardItems.SceneObjects;
using System.Collections;
using System.Collections.Generic;
using UI;
using UI.MainApp;
using UnityEngine;

namespace BoardItems
{
    public class Items : MonoBehaviour
    {
        public AnimationClip GetItemAnim;
        public AnimationClip ReleaseItemAnim;
        public ItemInScene itemInScene_to_instantiate;
        float _z;

        [SerializeField] ItemInScene itemSelected;
        [SerializeField] ItemInScene newItemFromMenu;

        public Inventary inventary;
        public Transform container;

        // The pieces of a work that is opened (or of a preset), and each piece added, come in building themselves
        readonly PiecesAssembly assembly = new PiecesAssembly();
        int cascadeSoundIndex; // the note of the next piece that comes in (one higher each time)
        // Pieces that come in without their note (ex: a piece added with a click has its own sound)
        readonly HashSet<ItemInScene> silentPieces = new HashSet<ItemInScene>();

        // Its new pieces come in (the ones already in the board stay)
        public void AppearPieces(Transform root, bool sound = true)
        {
            if (root == null) return;
            if (!sound) {
                silentPieces.RemoveWhere(i => i == null);
                foreach (ItemInScene item in root.GetComponentsInChildren<ItemInScene>())
                    silentPieces.Add(item);
            }
            assembly.StartBatch(Time.time);
            assembly.Collect(root);
        }

        // Every piece coming in at its place now (ex: before a picture of the work, or before it is measured)
        public void FinishAppearing()
        {
            assembly.Finish();
        }

        void LateUpdate()
        {
            assembly.Tick(null, UIManager.Instance != null ? UIManager.Instance.boardUI.cam : null, Time.time);
        }

        void OnPieceStarted(ItemInScene item)
        {
            if (silentPieces.Remove(item))
                return;
            item.SetAudioForCascade(cascadeSoundIndex++);
            item.PlayAudioForCascade();
        }

        void Start()
        {
            assembly.PieceStarted = OnPieceStarted;
            Events.EditMode += EditMode;
            Events.OnStopDrag += OnStopDrag;
            Events.InitGallery += InitGallery;            
            Events.Colorize += Colorize;
            Events.AnimateItem += AnimateItem;
            Events.ResetItems += ResetItems;
            Events.LoadBoardItemForStory += LoadBoardItemForStory;
            Events.LoadBgForStory += LoadBgForStory;
            Events.ShowScreen += ShowScreen;
        }
        public bool storyMode;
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
        void OnDestroy()
        {
            Events.EditMode -= EditMode;
            Events.OnStopDrag -= OnStopDrag;
            Events.InitGallery -= InitGallery;
            Events.Colorize -= Colorize;
            Events.AnimateItem -= AnimateItem;
            Events.ResetItems -= ResetItems;
            Events.LoadBoardItemForStory -= LoadBoardItemForStory;
            Events.ShowScreen -= ShowScreen;
        }
        public List<ItemInScene> all
        {
            get
            {
                List<ItemInScene> a = new List<ItemInScene>();
                if (UIManager.Instance.boardUI.AllBodyParts == null) return a;
                foreach (BodyPart bp in UIManager.Instance.boardUI.AllBodyParts)
                {
                    foreach (ItemInScene i in bp.GetComponentsInChildren<ItemInScene>())
                    {
                        a.Add(i);
                    }
                }
                return a;
            }
        }
        void ResetItems()
        {
            StopAllCoroutines();
            int i = all.Count;
            while (i > 0)
            {
                ItemInScene itemInScene = all[i - 1];
                if (itemInScene.data.part > 0)
                {
                    bool wasMirrorer = Delete(itemInScene);
                    if (wasMirrorer)
                    {
                        i--;
                    }
                }
                i--;
            }
            inventary.Reset();
        }

        void AnimateItem(AnimationsManager.AnimData anim)
        {
            // A group selected (group on): every item of it
            GroupSelection group = UIManager.Instance.inputManager.Group;
            if (group != null)
            {
                foreach (ItemInScene item in group.Items)
                    if (item != null) DoAnimate(anim, item);
                return;
            }
            DoAnimate(anim, itemSelected);
        }
        void DoAnimate(AnimationsManager.AnimData anim, ItemInScene item)
        {
          //  ResetAllAnims();
            item.data.anim = anim.animName;
            Animation animComponent = item.GetComponent<Animation>();
            if (animComponent == null)
                animComponent = item.gameObject.AddComponent<Animation>();

            bool hasAnimSfx = false;
            if (anim.animName != AnimationsManager.anim.NONE)
            {
                int sfxCount = 0;
                foreach (ItemInScene iis in all)
                {
                    if (iis != item)
                    {
                        AnimSfx asfx = iis.GetComponent<AnimSfx>();
                        if (asfx != null)
                        {
                            if (asfx.animName == anim.animName)
                            {
                                hasAnimSfx = true;
                                break;
                            }
                            if (AudioManager.Instance.modSfx.Contains(asfx.animName))
                            {
                                sfxCount++;
                                if (sfxCount >= AudioManager.Instance.modSfx.MaxModeSfx)
                                {
                                    hasAnimSfx = true;
                                    break;
                                }
                            }
                        }
                    }
                }
            }

            //AnimSfx aSfx = item.GetComponent<AnimSfx>();
            //if (aSfx == null)
            //{
            //    if (anim.animName != AnimationsManager.anim.NONE)
            //    {
            //        aSfx = item.gameObject.AddComponent<AnimSfx>();
            //        aSfx.animName = hasAnimSfx ? AnimationsManager.anim.NONE : anim.animName;
            //    }
            //}
            //else
            //{
            //    aSfx.Init();
            //    aSfx.animName = hasAnimSfx ? AnimationsManager.anim.NONE : anim.animName;
            //}


            //animComponent.AddClip(anim.clip, "myAnim");
            //animComponent.Play("myAnim");
        }

        public void NextStepAnims(int frameN, int frameRate)
        {
            //float timeStep = 1f / frameRate;
            //foreach (ItemInScene iis in all)
            //{
            //    Animation anim = iis.GetComponent<Animation>();
            //    if (anim != null)
            //    {
            //        if (anim["myAnim"] != null)
            //        {
            //            anim["myAnim"].time = frameN * timeStep;
            //            anim["myAnim"].speed = 0;
            //        }
            //    }
            //}
        }

        void AnimateItemDragDrop(bool drag)
        {
            Animation animComponent = itemSelected.GetComponent<Animation>();
            if (animComponent == null)
                animComponent = itemSelected.gameObject.AddComponent<Animation>();

            //if (animComponent.isPlaying) return;
            //if (drag)
            //    animComponent.AddClip(GetItemAnim, "myAnim");
            //else
            //    animComponent.AddClip(ReleaseItemAnim, "myAnim");
            //animComponent.Play("myAnim");
        }
        void Colorize(PalettesManager.colorNames name)
        {
            print("COLOR " + name);
            // A group selected (group on): every item of it
            GroupSelection group = UIManager.Instance.inputManager.Group;
            if (group != null)
            {
                foreach (ItemInScene item in group.Items)
                    if (item != null) Colorize(item, name);
                return;
            }
            Colorize(itemSelected, name);
        }
        public void Colorize(ItemInScene item, PalettesManager.colorNames name)
        {
            item.SetColor(name);
            ItemInScene mirror = item.GetMirror();
            if (mirror != null) mirror.SetColor(name);
        }
        
        public ItemInScene GetItemSelected()
        {
            return itemSelected;
        }

        public void SetItemSelected(ItemInScene iInScene)
        {
            if(!IsAMirroredPart(iInScene))
                itemSelected = iInScene;
        }
        bool initialized = false;
        void InitGallery(GaleriasData.GalleryData gallery, bool editMode, System.Action OnAllLoaded)
        {
            print("InitGallery " + initialized);
            if (initialized)
            {
                if (OnAllLoaded != null)
                    OnAllLoaded();
            }
            else
            {
                initialized = true;
                print("InitGallery " + gallery.id);
                //all.Clear();
                StopAllCoroutines();
                inventary.Init(this, gallery.id, gallery.gallery, editMode, OnAllLoaded);
            }
        }

        ItemData InstantiateNewItem(int galleryID, ItemData itemData)
        {
            ItemData originalGO = Data.Instance.galeriasData.GetItem(galleryID, itemData.id);
            ItemData newGO = Instantiate(
                originalGO,
                originalGO.transform.position,
                Quaternion.identity
            );
            return newGO;
        }
        public void DeleteAll(CharacterPartsHelper.parts exludePart)
        {
            StopAllCoroutines();

            int i = all.Count;
            while (i > 0)
            {
                ItemInScene itemInScene = all[i - 1];
                CharacterPartsHelper.parts thisPart = itemInScene.data.part;

                if (thisPart == CharacterPartsHelper.parts.HAND_LEFT)
                    thisPart = CharacterPartsHelper.parts.HAND;
                if (thisPart == CharacterPartsHelper.parts.FOOT_LEFT)
                    thisPart = CharacterPartsHelper.parts.FOOT;

                if (thisPart != 0 && thisPart != exludePart)
                {
                    bool mirrorDeleted = Delete(itemInScene);
                    if (mirrorDeleted) i--;
                }
                i--;
            }
        }
        public void DeleteAll()
        {
            StopAllCoroutines();
            int i = all.Count;
            while (i > 0)
            {
                ItemInScene itemInScene = all[i - 1];
                if (itemInScene != null)
                    Delete(itemInScene);
                i--;
            }
        }
        public void DeleteInPart(int partID)
        {
            StopAllCoroutines();
            int i = all.Count;
            while (i > 0)
            {
                ItemInScene itemInScene = all[i - 1];
                if (itemInScene != null)
                {
                    if (itemInScene.data.part == (CharacterPartsHelper.parts)partID)
                        Delete(itemInScene);
                }
                i--;
            }
        }
        public void Delete()
        {
            Delete(itemSelected);
        }
        public void SetItemInScene(BoardItemManager target, ItemInScene item, CharacterPartsHelper.parts part)
        {
            target.AttachItem(item);
            SetItemSelected(item);
        }
        public bool snap = true;
        void OnStopDrag(ItemInScene item, Vector3 pos)
        {
            newItemFromMenu = null;
            if (item == null) return;
            item.StopBeingDrag();
            UIManager.Instance.undoManager.OnNewStep();
            float posX = Camera.main.WorldToScreenPoint(pos).x;
            bool isOverBodyPart = item.IsOverBodyPart();
            if (!isOverBodyPart)
            {
                Delete(item);
                if (all.Count == 0)
                    Events.ActivateUIButtons(false);
            }
            else
            {
                SetItemInScene(item.data.BoardItemManager, item, item.data.part);
                item.data.position = item.transform.localPosition;
                item.data.rotation = item.transform.localEulerAngles;
                item.data.scale = new Vector3(Mathf.Abs(item.transform.localScale.x), item.transform.localScale.y, item.transform.localScale.z);

                item.data.SetTransformByData();

                AnimateItemDragDrop(false);
                FinishEditingItem(item);
                Events.ActivateUIButtons(true);
                Events.SetChangesMade(true);

                item.data.BoardItemManager.OnStopDrag(item);
            }
        }

        public void FinishEditingItem(ItemInScene item)
        {
            if (IsInMirrorPart(item))
                CheckMirror(item);
        }
        bool IsInMirrorPart(ItemInScene item)
        {
            return item.data.part == CharacterPartsHelper.parts.FOOT
                || item.data.part == CharacterPartsHelper.parts.HAND;
        }
        bool IsAMirroredPart(ItemInScene item)
        {
            return item.data.part == CharacterPartsHelper.parts.FOOT_LEFT
                || item.data.part == CharacterPartsHelper.parts.HAND_LEFT;
        }
        void CheckMirror(ItemInScene item)
        {
            ItemInScene mirror = item.GetMirror();
            if (mirror != null)
                EditMirror(item, mirror);
            else 
                AddMirror(item);
        }
        void EditMirror(ItemInScene item, ItemInScene mirror)
        {
            switch (item.data.part)
            {
                case CharacterPartsHelper.parts.FOOT: mirror.data.part = CharacterPartsHelper.parts.FOOT_LEFT; break;
                case CharacterPartsHelper.parts.HAND: mirror.data.part = CharacterPartsHelper.parts.HAND_LEFT; break;
            }
            SetItemInScene(item.data.BoardItemManager, mirror, mirror.data.part);


            mirror.transform.localPosition = item.transform.localPosition;
            mirror.transform.localEulerAngles = item.transform.localEulerAngles;
            mirror.transform.localScale = item.transform.localScale;

            mirror.data.position = item.transform.localPosition;
            mirror.data.rotation = item.transform.localEulerAngles;
            mirror.data.scale = new Vector3(Mathf.Abs(item.transform.localScale.x), item.transform.localScale.y, item.transform.localScale.z);
            mirror.data.flipX = item.data.flipX;
        }
        void AddMirror(ItemInScene item)
        {
            Vector3 pos = item.data.position;
            ItemInScene newItemInScene = Clonate(pos);
            item.SetMirror(newItemInScene);
            newItemInScene.SetMirror(item);
            EditMirror(item, newItemInScene);
        }
        public void StartDrag(ItemInScene item)
        {

            SetItemSelected(item);

            item.data.position = item.transform.localPosition;


            if (item == newItemFromMenu)
            {
                _z = -1;
                item.data.position.z = _z;
            }

            item.transform.localPosition = item.data.position;

            item.StartBeingDrag();
            AnimateItemDragDrop(true);
        }
        public ItemInScene AddNewItemFromMenu(ItemInScene newItem)
        {
            SetItemSelected(newItem);
            Vector3 pos = Camera.main.ScreenToWorldPoint(Input.mousePosition);
            pos.z = -0.1f;
            ItemInScene itemInScene = Clonate(pos);
            newItemFromMenu = itemInScene;
            return itemInScene;
        }
        public ItemInScene Clonate(Vector3 pos)
        {
            itemSelected.data.position = pos;
            ItemData newItem = InstantiateNewItem(itemSelected.data.galleryID, itemSelected.data);
            ItemInScene itemInScene = newItem.gameObject.AddComponent<ItemInScene>();
            newItem.galleryID = itemSelected.data.galleryID;
            newItem.colorName = itemSelected.data.colorName;
            newItem.id = itemSelected.data.id;
            newItem.position = pos;
            newItem.rotation = itemSelected.data.rotation;
            newItem.scale = itemSelected.data.scale;
            newItem.flipX = itemSelected.data.flipX;
            newItem.anim = itemSelected.data.anim;
            itemInScene.data = newItem;

            itemInScene.transform.position = pos;

            newItem.transform.localScale = itemSelected.data.scale;
            newItem.transform.SetParent(container);
            newItem.transform.rotation = itemSelected.transform.rotation;
            newItem.transform.position = itemSelected.data.position + new Vector3(0.2f, 0, 0);
            newItem.anim = itemSelected.data.anim;
            if (newItem.gameObject.GetComponent<Rigidbody2D>() == null)
            {
                Rigidbody2D rb = newItem.gameObject.AddComponent<Rigidbody2D>();
                rb.constraints = RigidbodyConstraints2D.FreezeAll;
            }
            itemInScene.SetPos(newItem.transform.position);
            newItem.Init();

            SetItemSelected(itemInScene);

            if (newItem.anim != AnimationsManager.anim.NONE)
            {
                AnimationsManager.AnimData animData = Data.Instance.animationsManager.GetAnimByName(itemSelected.data.anim);
                Events.AnimateItem(animData);
            }
            return itemInScene;
        }
        float back_z;
        public void MoveBack()
        {
            itemSelected.data.BoardItemManager.MoveBack(itemSelected);
            //board.MoveBack(itemSelected);
            FinishEditingItem(itemSelected);
        }
        public void MoveUp()
        {
            itemSelected.data.BoardItemManager.MoveUp(itemSelected);
            FinishEditingItem(itemSelected);
        }
        public void ResetItemTransform()
        {
            itemSelected.data.rotation = Vector3.zero;
            itemSelected.transform.localEulerAngles = Vector3.zero;
            itemSelected.data.ResetScale();            
            if(itemSelected.data.flipX)
                itemSelected.transform.localScale = new Vector3(itemSelected.data.scale.x*-1, itemSelected.data.scale.y, itemSelected.data.scale.z);
            else
                itemSelected.transform.localScale = itemSelected.data.scale;
            print("scale " + itemSelected.data.scale);
            FinishEditingItem(itemSelected);
        }
        public void RotateSnaped()
        {
            float z = itemSelected.data.rotation.z;
            z += Data.Instance.settings.snapAngle;
            z = Data.Instance.settings.snapAngle * (int)(z / Data.Instance.settings.snapAngle);
            itemSelected.data.rotation = new Vector3(0f, 0f, z);
            itemSelected.transform.localEulerAngles = itemSelected.data.rotation;
            FinishEditingItem(itemSelected);
        }
        public bool Delete(ItemInScene item)
        {
            print("delete " + item);
            ItemInScene mirror = item.GetMirror();
            if (mirror != null)
            {
                Destroy(mirror.gameObject);
            }
            Destroy(item.gameObject);
            return mirror != null;
        }
        public void ScaleSnaped(bool up)
        {
            float snapScale = Data.Instance.settings.snapScale;
            float scale = itemSelected.data.scale.x;

            if (up)
                scale += snapScale;
            else
                scale -= snapScale;

            if (scale < snapScale) scale = snapScale;

            scale = snapScale * (scale / snapScale);
            ScaleSnaped(scale);
        }
        public void ScaleSnaped(float scale)
        {
            itemSelected.data.scale = new Vector3(scale, scale, scale);
            if (itemSelected.data.flipX)
                itemSelected.transform.localScale = new Vector3(itemSelected.data.scale.x * -1, itemSelected.data.scale.y, itemSelected.data.scale.z);
            else
                itemSelected.transform.localScale = itemSelected.data.scale;
            FinishEditingItem(itemSelected);
        }
        public void Rotate(float _x)
        {
            itemSelected.RotateSetValue(_x);
            FinishEditingItem(itemSelected);
        }
        public void SetRotation(float angle)
        {
            itemSelected.SetRotationValue(angle);
            FinishEditingItem(itemSelected);
        }
        // Scale and move at the same time (scaling around a point that is not the pivot)
        public void SetScale(float value, Vector3 worldPos)
        {
            itemSelected.SetScaleValue(value);
            itemSelected.transform.position = new Vector3(worldPos.x, worldPos.y, itemSelected.transform.position.z);
            itemSelected.data.position = itemSelected.transform.localPosition;
            FinishEditingItem(itemSelected);
        }
        public void Scale(float _x)
        {
            itemSelected.ScaleSetValue(_x);
            print("scale " + _x);
            FinishEditingItem(itemSelected);
        }
        void EditMode(bool isEditMode)
        {
            print("EditMode " + isEditMode);
            foreach (ItemInScene item in all)
                item.SetCollider(isEditMode);
        }

        public void FlipX() {
            itemSelected.FlipX();
            print("FlipX: " + itemSelected.data.flipX);
        }
                    
        // The objects inside the background (soIDs, set by OpenWork) and its scale are applied once it is open: a
        // background of another user is loaded from the server, so it opens later
        void LoadBgForStory(BoardItemManager itemManager, string id, Transform bgContainer, Transform container) {
            LoadBoardItemForStory(itemManager, id, () => LoadBgSos(itemManager, bgContainer, container));
        }

        // Copies of works carried by what is being shown (a minigame, a story: StoryAssetsData), found by id before
        // the works of the user and of other users. Null: none. Set by who shows them (ex: MiniGameStage) and cleared
        // when it is closed. Static: every Items of the scene loads with the same works
        public static System.Func<string, SOPartData> WorksOverride;

        static SOPartData FindOverride(string id) {
            return string.IsNullOrEmpty(id) ? null : WorksOverride?.Invoke(id);
        }

        void LoadBoardItemForStory(BoardItemManager itemManager, string id) {
            LoadBoardItemForStory(itemManager, id, null);
        }

        // onOpened: called right after the work is open (at once, or once loaded when it is of another user)
        void LoadBoardItemForStory(BoardItemManager itemManager, string id, System.Action onOpened)
        {
            SOPartData copy = FindOverride(id);
            if ((itemManager is CharacterManager && copy is CharacterData) || (itemManager is SceneObjectManager && copy is SObjectData)) {
                if (copy is SObjectData copiedObject && copiedObject.type == SObjectData.types.background)
                    Events.ColorizeBG(copiedObject.bg);
                OpenWork(itemManager, copy);
                onOpened?.Invoke();
                return;
            }

            SOPartData pd = null;
            if (itemManager is CharacterManager) {
                pd = Data.Instance.charactersData.GetUserCharacter(id);
                if (pd == null) {
                    Data.Instance.charactersData.LoadOthersCharacter(id, (partData) => {
                        OpenWork(itemManager, partData);
                        onOpened?.Invoke();
                    });
                    return;
                }
            } else if (itemManager is SceneObjectManager) {
                pd = Data.Instance.sObjectsData.SetCurrentID(id);
                if (pd == null) {
                    Data.Instance.sObjectsData.LoadOthersObject(id, (partData) => {
                        if (partData is SObjectData soData) {
                            if (soData.type == SObjectData.types.background)
                                Events.ColorizeBG(soData.bg);
                        }
                        OpenWork(itemManager, partData);
                        onOpened?.Invoke();
                    });
                    return;
                }
                if (pd is SObjectData soData) {
                    if (soData.type == SObjectData.types.background)
                        Events.ColorizeBG(soData.bg);
                }
            }

            OpenWork(itemManager, pd);
            onOpened?.Invoke();
        }

        ItemData CreateItem(SavedIData itemData, BoardItemManager target)
        {
            ItemData originalGO = Data.Instance.galeriasData.GetItem(itemData.galleryID, itemData.id);
            ItemData newItem = Instantiate(
                originalGO
            );
            newItem.galleryID = itemData.galleryID;
            newItem.part = (CharacterPartsHelper.parts)itemData.part;
            newItem.position = itemData.position;
            newItem.rotation = itemData.rotation;
            newItem.scale = itemData.scale;
            newItem.colorName = itemData.color;
            newItem.anim = itemData.anim;
            newItem.flipX = itemData.flipX;

            ItemInScene itemInScene = newItem.gameObject.AddComponent<ItemInScene>();
            itemInScene.SetCollider(false);
            itemInScene.data = newItem;

            SetItemInScene(target, itemInScene, newItem.part);
            itemInScene.data.SetTransformByData();

            FinishEditingItem(itemInScene);
            return newItem;
        }
        // Returns the object made, inside the container
        public BoardItemManager AddSceneObjectTo(SOPartData wd, BoardItemManager newBoardItemManager, Transform container, SavedIData savedIOData = null)
        {
            BoardItemManager boardItemManager = Instantiate(newBoardItemManager, container);
            boardItemManager.name = "Object " + wd.id;
            boardItemManager.transform.SetParent(container);
            boardItemManager.transform.localPosition = Vector3.zero;
            ItemData newItem;
            List<GameObject> childs = new List<GameObject>();
            float _z = 0;
            foreach (SavedIData itemData in wd.items)
            {
                _z -= 0.001f;
                itemData.position.z = _z;
                newItem = CreateItem(itemData, newBoardItemManager);
                newItem.transform.SetParent(boardItemManager.transform);
                childs.Add(newItem.gameObject);
            }
            boardItemManager.transform.localScale = new Vector3(8,8,1);
            foreach(GameObject go in childs)
                go.transform.SetParent(transform);
            boardItemManager.transform.localScale = new Vector3(1, 1, 1);
            foreach (GameObject go in childs)
                go.transform.SetParent(boardItemManager.transform);

            //float snapScale = Data.Instance.settings.snapScale*8;
            //float scale = snapScale * (8 / snapScale);
            //UIManager.Instance.boardUI.items.ScaleSnaped(-snapScale);

            boardItemManager.SetInteractableObject(wd.id,  OnObjectMerged, savedIOData);
            return boardItemManager;
        }

        // An object added inside a work comes in as one piece: its own pieces stop being pieces at the end of this
        // frame (SetInteractableObject). They are collected now, so they are hidden from the start, and the object
        // on the next frame (PiecesAssembly keeps hidden the pieces merged into it until it comes in)
        public void AppearObjectNextFrame(BoardItemManager added)
        {
            if (added != null)
                StartCoroutine(AppearObject(added));
        }

        IEnumerator AppearObject(BoardItemManager added)
        {
            if (added == null) yield break;
            AppearPieces(added.transform, sound: false);
            yield return null;
            if (added != null)
                AppearPieces(added.transform);
        }
        void OnObjectMerged(BoardItemManager boardItemManager)
        {
            BodyPart bodyPart = boardItemManager.GetComponentInParent<BodyPart>();
            if (bodyPart != null)
                bodyPart.SetArrengedItems();
        }
        List<SavedIData> soIDs;
        public void OpenWork(BoardItemManager boardItemManager, SOPartData wd, bool cascade = false)
        {
            if (wd == null) { // para el caso de elementos borrados en historias de otros
                soIDs = null;
                return;
            }

            soIDs = new List<SavedIData>();
            if (Data.Instance.charactersData.PresetID == "" && cascade)
                Events.ColorizeBG(wd.bg);
            if (wd is CharacterData characterData)
            {
                Events.ColorizeArms(cascade ? "" : wd.id, characterData.armsColor);
                Events.ColorizeLegs(cascade ? "" : wd.id, characterData.legsColor);
                Events.ColorizeEyebrows(cascade ? "" : wd.id, characterData.eyebrowsColor);
            }
            print("open work boardItemManager: " + boardItemManager.name + " id: " + wd.id + " cascade: " + cascade);
            // Only its new pieces build themselves (ex: a preset of one part keeps the rest of the character still)
            if (cascade) {
                assembly.Ignore(boardItemManager.transform);
                cascadeSoundIndex = 0;
            }

            foreach (SavedIData itemData in wd.items)
            {
                if (itemData.soID != "" && itemData.soID != null)
                {
                    soIDs.Add(itemData);                   
                }
                else
                {
                    ItemData newItem = CreateItem(itemData, boardItemManager);
                //    print("open work newItem part: " + newItem.part);
                }
                //if (newItem.anim != AnimationsManager.anim.NONE)
                //{
                //    AnimationsManager.AnimData animData = Data.Instance.animationsManager.GetAnimByName(newItem.anim);
                //    Events.AnimateItem(animData);
                //}
                //newItem.GetComponent<ItemInScene>().Appear();
            }
            if (cascade) {
                AppearPieces(boardItemManager.transform);
                StartCoroutine(Cascade(boardItemManager, wd));
            }
        }

        void LoadBgSos(BoardItemManager boardItemManager, Transform bgContainer, Transform container) {
            if (soIDs == null) // para el caso de elementos borrados en historias de otros
                return;

            for (int i = 0; i < soIDs.Count; i++) {
                SavedIData soID = soIDs[i];
                int order = i; // its place in the saved background, whenever it arrives
             //   print("open SO in background soID: " + soID.soID);
                SOPartData soPartData = FindOverride(soID.soID) as SObjectData ?? Data.Instance.sObjectsData.GetSO(soID.soID);
                if(soPartData != null) {
                    LoadBgSo(soID, soPartData, boardItemManager, bgContainer, container, order);
                } else {
                    Data.Instance.sObjectsData.LoadOthersObject(soID.soID, (partData) => {
                        LoadBgSo(soID, partData, boardItemManager, bgContainer, container, order);
                    });
                }
            }
            bgContainer.localScale *= 0.5f;
        }

        // The objects inside the backgrounds, by their place in the saved background (LoadBgSos): the ones loaded from
        // the server arrive in any order, and their depth (BodyPart.SetArrengedItems) follows the order of the hierarchy
        readonly Dictionary<Transform, int> bgObjectOrder = new Dictionary<Transform, int>();

        // Puts it among the objects of the background already there, by its saved place (not by when it arrived)
        void PlaceByBgOrder(Transform child, int order)
        {
            Transform parent = child.parent;
            if (parent == null) return;
            // The ones already gone are forgotten
            List<Transform> gone = null;
            foreach (Transform t in bgObjectOrder.Keys)
                if (t == null) (gone ??= new List<Transform>()).Add(t);
            if (gone != null) foreach (Transform t in gone) bgObjectOrder.Remove(t);

            bgObjectOrder[child] = order;
            for (int i = 0; i < parent.childCount; i++) {
                Transform sibling = parent.GetChild(i);
                if (sibling != child && bgObjectOrder.TryGetValue(sibling, out int other) && other > order) {
                    child.SetSiblingIndex(sibling.GetSiblingIndex());
                    return;
                }
            }
            child.SetAsLastSibling();
        }

        void LoadBgSo(SavedIData soID, SOPartData soPartData, BoardItemManager boardItemManager, Transform bgContainer, Transform container, int order = -1) {
            if (soPartData == null) // objeto borrado (o sin metadata) usado dentro de un fondo
                return;

            GameObject go = new GameObject();
            BoardItemManager boardItemManager_to_add = go.AddComponent<BoardItemManager>();

            if (container == null) {
                container = boardItemManager.GetBodyPart((CharacterPartsHelper.parts)soID.part)?.transform;
                if (container == null) {
                    Destroy(go.gameObject);
                    return;
                }
            }
            Destroy(go.gameObject);

            //AddSceneObjectTo(o, boardItemManager_to_add, container, soID);
            //AddSceneObjectTo(SOPartData wd, BoardItemManager newBoardItemManager, Transform container, SavedIData savedIOData = null)

            BoardItemManager childBoardItemManager = Instantiate(boardItemManager_to_add, container);
            childBoardItemManager.name = "Object " + soPartData.id;
            childBoardItemManager.transform.SetParent(container);
            childBoardItemManager.transform.localPosition = Vector3.zero;
            ItemData newItem;
            List<GameObject> childs = new List<GameObject>();
            float _z = 0;
            foreach (SavedIData itemData in soPartData.items) {
                _z -= 0.001f;
                itemData.position.z = _z;
                newItem = CreateItem(itemData, boardItemManager_to_add);
                newItem.transform.SetParent(childBoardItemManager.transform);
                childs.Add(newItem.gameObject);
            }

            float scale = bgContainer.localScale.x;
            float offsetY = bgContainer.localPosition.y;
            childBoardItemManager.transform.localScale = new Vector3(8 * scale, 8 * scale, 1);
            childBoardItemManager.transform.localPosition = new Vector3(0, offsetY, 0);

            foreach (GameObject gO in childs)
                gO.transform.SetParent(transform);

            childBoardItemManager.transform.localScale = new Vector3(1f, 1f, 1f);
            childBoardItemManager.transform.localPosition = new Vector3(childBoardItemManager.transform.localPosition.x, 0, 0);
            foreach (GameObject gO in childs)
                gO.transform.SetParent(childBoardItemManager.transform);


            //float snapScale = Data.Instance.settings.snapScale*8;
            //float scale = snapScale * (8 / snapScale);
            //UIManager.Instance.boardUI.items.ScaleSnaped(-snapScale);

            // Before its depth is set (OnObjectMerged): in front of or behind the others as it was saved
            if (order >= 0) PlaceByBgOrder(childBoardItemManager.transform, order);
            childBoardItemManager.SetInteractableObject(soPartData.id, OnObjectMerged, soID);
        }

        IEnumerator Cascade(BoardItemManager boardItemManager, SOPartData wd) {
            // The pieces come in building themselves (AppearPieces, called by OpenWork), each one with its note
            CharacterPartsHelper.parts partActive = UIManager.Instance.part;
            foreach (ItemInScene i in boardItemManager.GetComponentsInChildren<ItemInScene>())
                if (i.data.part == partActive)
                    i.SetCollider(true);
            yield return new WaitForSeconds(0.05f);
            foreach (SavedIData soID in soIDs) {
                print("open SO in background soID: " + soID.soID);
                SOPartData soPartData = Data.Instance.sObjectsData.GetSO(soID.soID);
                if (soPartData != null) {
                    GameObject go = new GameObject();
                    BoardItemManager boardItemManager_to_add = go.AddComponent<BoardItemManager>();

                    Destroy(go.gameObject);
                    StartCoroutine(AppearObject(AddSceneObjectTo(soPartData, boardItemManager_to_add, boardItemManager.GetBodyPart((CharacterPartsHelper.parts)soID.part).transform, soID)));
                } else {
                    print("open work itemData.soID not found: " + soID.soID);

                    Data.Instance.sObjectsData.LoadOthersObject(soID.soID, (partData) => {
                        GameObject go = new GameObject();
                        BoardItemManager boardItemManager_to_add = go.AddComponent<BoardItemManager>();

                        Destroy(go.gameObject);
                        StartCoroutine(AppearObject(AddSceneObjectTo(partData, boardItemManager_to_add, boardItemManager.GetBodyPart((CharacterPartsHelper.parts)soID.part).transform, soID)));
                    });
                }
            }
        }
        public void SetColliders(BoardItemManager boardItemManager, bool isOn)
        {
            foreach (ItemInScene i in boardItemManager.GetComponentsInChildren<ItemInScene>())
            {
                i.SetCollider(isOn);
            }
        }

    }

}
