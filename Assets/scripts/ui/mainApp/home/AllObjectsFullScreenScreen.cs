using BoardItems.BoardData;
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Yaguar.StoryMaker.Editor;

namespace UI.MainApp.Home.User
{
    public class AllObjectsFullScreenScreen : ThumbsScreen
    {
        [SerializeField] Scrollbar scrollbar;
        SObjectData.types type;

        protected override void Start() {
            base.Start();
            Events.OnPropMetadataUpdated += OnPropMetadataUpdated;
            Events.OnPropMetadataAdded += OnPropMetadataAdded;
            Events.OnPropMetadataRemoved += OnPropMetadataRemoved;
        }

        protected override void OnDestroy() {
            base.OnDestroy();
            Events.OnPropMetadataUpdated -= OnPropMetadataUpdated;
            Events.OnPropMetadataAdded -= OnPropMetadataAdded;
            Events.OnPropMetadataRemoved -= OnPropMetadataRemoved;
        }

        void OnPropMetadataAdded(PropMetaData fd) {
            if (fd.type == type) {
                AddPropMetadata(fd);
                if (fd.isPublic)
                    worksContainer.GetChild(worksContainer.childCount - 1).SetAsFirstSibling();
            }
        }

        protected void AddPropMetadata(PropMetaData fd) {
            if (!fd.isPublic)
                return;

            ItemSelectorBtn go = Instantiate(workBtn_prefab, worksContainer);
            go.Init(fd, MetadataTypes.so, OpenWork);            
        }

        void OnPropMetadataUpdated(PropMetaData fd) {
            if (fd.type == type) {
                ItemSelectorBtn[] itemBtns = worksContainer.GetComponentsInChildren<ItemSelectorBtn>();
                ItemSelectorBtn btn = Array.Find(itemBtns, x => x.Id == fd.id);
                if (btn != null) {
                    if (!fd.isPublic) {
                        Destroy(btn.gameObject);
                        RefreshThumbs();
                    } else {
                        btn.Init(fd, MetadataTypes.so, OpenWork);
                        RefreshThumbs();
                    }
                } else {
                    if (fd.isPublic) {
                        AddPropMetadata(fd);
                        RefreshThumbs();
                    }
                }
            }
        }

        void OnPropMetadataRemoved(string id) {
            ItemSelectorBtn[] itemBtns = worksContainer.GetComponentsInChildren<ItemSelectorBtn>();
            ItemSelectorBtn btn = Array.Find(itemBtns, x => x.Id == id);
            if (btn != null) {
                Destroy(btn.gameObject);
            }
        }
                
        public void Init(SObjectData.types type)
        {
            if (this.type == type && isActive)
                return;
            
            this.type = type;

            scrollbar.value = 1f;
            firstLoadDone = true; // a later Show does not list them again
            // Not the base Init: it would list (and ask the thumbs of) the buttons that are removed here
            Utils.RemoveAllChildsIn(worksContainer);

            List<PropMetaData> all;
            switch(type)
            {
                case SObjectData.types.generic:
                    Data.Instance.sObjectsData.Type = SObjectData.types.generic;
                    all = Data.Instance.sObjectsData.GetMetadataByType(SObjectData.types.generic);
                    break;
                case SObjectData.types.background:
                    Data.Instance.sObjectsData.Type = SObjectData.types.background;
                    all = Data.Instance.sObjectsData.GetMetadataByType(SObjectData.types.background);
                    break;
                default:
                    all = new List<PropMetaData>();
                    break;
            }
            foreach (PropMetaData cd in all)
            {
                if (cd.userID != Data.Instance.userData.userDataInDatabase.uid)
                    AddPropMetadata(cd);
            }

            isActive = true;
            OnLoadedDone();
        }
       
        public override void OpenWork(string id)
        {
            Debug.Log("OpenWork is_editing: " + StoryMakerEvents.isEditing);
            if(StoryMakerEvents.isEditing)
            {
                switch (type)
                {
                    case SObjectData.types.generic:
                        Events.OnBoardingStepDone(OnBoarding.OnBoardingManager.steps.objects);
                        Events.UseOthersSO(id);
                        break;
                    case SObjectData.types.background:
                        Events.OnBoardingStepDone(OnBoarding.OnBoardingManager.steps.background);
                        Events.UseOthersSOBG(id);
                        break;
                }
            }
            else
                UIManager.Instance.LoadWork(BoardUI.editingTypes.OBJECT, id);
        }
    }

}