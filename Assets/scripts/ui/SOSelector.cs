using BoardItems;
using BoardItems.BoardData;
using System.Collections.Generic;
using UI.MainApp;
using UI.MainApp.Home.User;
using UnityEngine;
using UnityEngine.UI;
using static PalettesManager;

namespace UI
{
    public class SOSelector : ThumbsScreen
    {
        [SerializeField] Transform target;
        [SerializeField] PresetButton itemButton;
        [SerializeField] Dictionary<ItemData, ItemButton> all;
        private void Awake()
        {
            Reset();
        }
        public void SetOn(bool isOn)
        {
            gameObject.SetActive(isOn);
        }
        public void SetColores()
        {
            isActive = false;
            Utils.RemoveAllChildsIn(worksContainer);
            OpenColors();
        }
        // The "+" first (like in the story editor: create a new object, or use one of another user)
        [SerializeField] Button addBtn;

        // Only the public objects of other users ("Elegir de otros" of the "+")
        bool onlyOthers;

        public void SetObjects()
        {
            onlyOthers = false;
            ShowObjects();
        }

        // The objects of the user, then the public ones of the community
        void ShowObjects()
        {
            firstImageCache = false;
            if (imageCache == null)
                imageCache = new Dictionary<int, Texture2D>();
            imageCache.Clear();
            downloading.Clear();
            Init();

            Utils.RemoveAllChildsIn(worksContainer);
            if (addBtn != null) {
                Button add = Instantiate(addBtn, worksContainer);
                add.onClick.AddListener(New);
            }
            SObjectsData so = Data.Instance.sObjectsData;
            if (!onlyOthers) {
                foreach (SObjectData cd in so.GetDataByType(SObjectData.types.generic))
                {
                    ItemSelectorBtn go = Instantiate(workBtn_prefab, worksContainer);
                    go.InitForStoryEdition(cd.id, OpenWork);
                }
            }
            string uid = Data.Instance.userData.userDataInDatabase.uid;
            foreach (PropMetaData meta in so.metaData)
            {
                if (meta.isPublic && meta.type == SObjectData.types.generic && meta.userID != uid && so.GetSO(meta.id) == null) {
                    ItemSelectorBtn go = Instantiate(workBtn_prefab, worksContainer);
                    go.InitForStoryEdition(meta.id, OpenWork);
                    go.SetCreator(meta);
                }
            }
            isActive = true;
            Invoke(nameof(OnLoadedDone), Time.deltaTime * 3);
        }

        void New()
        {
            Events.OnConfirm("Agregar un objeto al fondo", "Crear uno nuevo", "Elegir de otros", create => {
                if (create)
                    BackgroundObjectCreation.Begin();
                else {
                    onlyOthers = true;
                    ShowObjects();
                }
            });
        }

        // An object of another user is loaded first: the background keeps it by its id (Items.OpenWork loads it
        // again when the background is opened)
        public override void OpenWork(string id)
        {
            print("abre " + id);
            SOPartData o = Data.Instance.sObjectsData.GetSO(id);
            if (o != null)
                AddToBackground(o);
            else
                Data.Instance.sObjectsData.LoadOthersObject(id, others => {
                    if (others != null)
                        AddToBackground(others);
                });
        }

        void AddToBackground(SOPartData o)
        {
            GameObject go = new GameObject();
            BoardItemManager boardItemManager_to_add = go.AddComponent<BoardItemManager>();
            UIManager.Instance.boardUI.items.AddSceneObjectTo(o, boardItemManager_to_add, target);
            Destroy(go);
            Events.SetChangesMade(true);
        }

        public void Reset()
        {
            all = new Dictionary<ItemData, ItemButton>();
            Utils.RemoveAllChildsIn(worksContainer);
        }
        public void OnClicked(PresetButton pb)
        {
            Events.ColorizeBG(pb.color);
        }
        void OpenColors()
        {
            foreach (colorNames s in Data.Instance.palettesManager.backgrounds)
            {
                PresetButton b = Instantiate(itemButton, worksContainer);
                b.Init(OnClicked, s);
            }
        }

        protected override void LoadImage(int index, ItemSelectorBtn isb) {
            PropMetaData pMD = Data.Instance.sObjectsData.metaData.Find(x => x.id == isb.Id);
            if (pMD != null) {
                downloading.Add(index);
                Debug.Log($"$ DownloadTexture index: {index} Id: {pMD.id}");
                Data.Instance.cacheData.LoadImage(BoardItems.BoardData.MetadataTypes.so.ToString(), pMD.id, (tex) => {
                    downloading.Remove(index);
                    isb.SetSprite(tex);
                    imageCache[index] = tex;
                    Debug.Log($"ImageCache: {imageCache.Count}");
                    if (!firstImageCache && imageCache.Count >= (cacheSize - cacheExtraItemsCount)) {
                        firstImageCache = true;
                        Events.OnLoading(false);
                    }
                }, pMD.timestamp, pMD.userID);
            } else {
                Debug.LogError("Couldn�t find Film Metadata with ID " + isb.Id);
            }
        }
    }
}
