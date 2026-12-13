using BoardItems.BoardData;
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace UI.MainApp.Home.User
{
    public class UserObjectsScreen : ThumbsScreen
    {
        [SerializeField] protected SObjectData.types type;
        [SerializeField] protected List<PropMetaData> all;
        [SerializeField] protected Scrollbar scrollbar;
        [SerializeField] protected ObjectsTypeSelect objectsTypeSelect;
        [SerializeField] protected TagsSelector tagsSelector;

        protected override void Start() {
            base.Start();
            Events.OnPropMetadataUpdated += OnPropMetadataUpdated;
            Events.OnPropMetadataAdded += OnPropMetadataAdded;
            Events.OnPropMetadataRemoved += OnPropMetadataRemoved;
            all = new List<PropMetaData>();
            InitTabs();

            type = SObjectData.types.generic;
            SetType();
            
            tagsSelector.Init(OnTagSelected);
            objectsTypeSelect.Init(OnTypeSelected);
            OnTypeSelected(type);
        }
        
        public void OnTypeSelected(SObjectData.types t)
        {
            type = t;
            ResetTab();
        }

        private void OnTagSelected(string obj)
        {
            print("Tag seleccionado: " + obj);
            ResetTab();
        }

        public virtual void InitTabs()
        {
            SetTabs();
        }
        protected override void OnDestroy() {
            base.OnDestroy();
            Events.OnPropMetadataUpdated -= OnPropMetadataUpdated;
            Events.OnPropMetadataAdded -= OnPropMetadataAdded;
            Events.OnPropMetadataRemoved -= OnPropMetadataRemoved;
        }

        protected override void OnSignedOut() {
            ResetTab();
        }

        void OnPropMetadataAdded(PropMetaData fd) {
            if (fd.type == type) {
                AddPropMetadata(fd);
                worksContainer.GetChild(worksContainer.childCount - 1).SetAsFirstSibling();
                RefreshThumbs();
            }
        }

        protected virtual void AddPropMetadata(PropMetaData fd) {
            if (fd!= null) {
                List<string> tags = fd.tags == null ? new() : fd.tags;
                if (tags.Contains(tagsSelector.SelectedTag()) || tagsSelector.SelectedTag() == Data.Instance.tagsManager.GetNoTagName()) {
                    ItemSelectorBtn go = Instantiate(workBtn_prefab, worksContainer);

                    go.Init(fd, MetadataTypes.so, OpenWork, true);
                    //go.Init(fd, MetadataTypes.so);
                }
            }
        }

        protected virtual void OnPropMetadataUpdated(PropMetaData fd) {
            if (fd.type == type) {
                ItemSelectorBtn[] itemBtns = worksContainer.GetComponentsInChildren<ItemSelectorBtn>();
                ItemSelectorBtn btn = Array.Find(itemBtns, x => x.Id == fd.id);
                if (btn != null) {
                    btn.Init(fd, MetadataTypes.so);
                    btn.UpdatePublicState();
                    RefreshThumbs();
                } else {
                    OnPropMetadataAdded(fd);
                }
            }
        }

        void OnPropMetadataRemoved(string id) {
            ItemSelectorBtn[] itemBtns = worksContainer.GetComponentsInChildren<ItemSelectorBtn>();
            ItemSelectorBtn btn = Array.Find(itemBtns, x => x.Id == id);
            if (btn != null) {
                Destroy(btn.gameObject);
                RefreshThumbs();
            }
        }

        protected override void LoadNext() {
            
            foreach (PropMetaData cd in all)
                AddPropMetadata(cd);

            Invoke(nameof(OnLoadedDone), Time.deltaTime * 3);
        }
        public virtual void SetType()
        {
            switch (type)
            {
                default:
                    Data.Instance.sObjectsData.Type = SObjectData.types.generic;
                    all = Data.Instance.sObjectsData.GetUserMetadataByType(SObjectData.types.generic);
                    break;
                case SObjectData.types.background:
                    Data.Instance.sObjectsData.Type = SObjectData.types.background;
                    all = Data.Instance.sObjectsData.GetUserMetadataByType(SObjectData.types.background);
                    break;
            }
        }
        public override void OpenWork(string id)
        {
            UIManager.Instance.LoadWork(BoardUI.editingTypes.OBJECT, id);
        }

        public virtual void New()
        {
            UIManager.Instance.CreateSelected(2);
        }

        void ResetTab() {
            firstLoadDone = false;
            SetType();
            SetTabs();
            scrollbar.value = 1f;
            Init();
        }

        void SetTabs()
        {            
            objectsTypeSelect.SetSelected(type);
        }
    }

}