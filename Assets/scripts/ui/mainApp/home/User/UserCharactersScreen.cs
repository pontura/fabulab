using BoardItems.BoardData;
using System;
using UnityEngine;
using UnityEngine.UI;

namespace UI.MainApp.Home.User
{
    public class UserCharactersScreen : ThumbsScreen
    {
        protected override void Start() {
            base.Start();
            Events.OnCharacterMetadataUpdated += OnCharacterMetadataUpdated;
            Events.OnCharacterMetadataAdded += OnCharacterMetadataAdded;
            Events.OnCharacterMetadataRemoved += OnCharacterMetadataRemoved;
        }
        protected override void OnDestroy() {
            base.OnDestroy();
            Events.OnCharacterMetadataUpdated -= OnCharacterMetadataUpdated;
            Events.OnCharacterMetadataAdded -= OnCharacterMetadataAdded;
            Events.OnCharacterMetadataRemoved -= OnCharacterMetadataRemoved;
        }
        
        void OnCharacterMetadataAdded(CharacterMetaData fd) {
            ItemSelectorBtn btn = AddCharacterMetadata(fd);
            if (btn == null)
                return;
            btn.transform.SetAsFirstSibling();
            RefreshThumbs();
        }

        // Adds the button of a character. Returns null when this list does not show it
        protected  virtual ItemSelectorBtn AddCharacterMetadata(CharacterMetaData fd) {
            ItemSelectorBtn go = Instantiate(workBtn_prefab, worksContainer);

            go.Init(fd, MetadataTypes.characters, OpenWork, true);
            return go;

            //pelu     go.Init(fd, MetadataTypes.characters);
            //pelu     go.GetComponent<Button>().onClick.AddListener(() => OpenWork(fd.id));

        }

        protected virtual void OnCharacterMetadataUpdated(CharacterMetaData fd) {
            ItemSelectorBtn[] itemBtns = worksContainer.GetComponentsInChildren<ItemSelectorBtn>();
            ItemSelectorBtn btn = Array.Find(itemBtns, x => x.Id == fd.id);
            if (btn != null) {
                btn.SetThumb(MetadataTypes.characters, fd); // a newer timestamp loads the new thumb
                btn.UpdatePublicState();
                RefreshThumbs();
            } else {
                OnCharacterMetadataAdded(fd);
            }
        }

        void OnCharacterMetadataRemoved(string id) {
            ItemSelectorBtn[] itemBtns = worksContainer.GetComponentsInChildren<ItemSelectorBtn>();
            ItemSelectorBtn btn = Array.Find(itemBtns, x => x.Id == id);
            if (btn != null) {
                Destroy(btn.gameObject);
                RefreshThumbs();
            }
        }

        /*public void Init()
        {
            Events.OnLoadingParent(transform, LoadingDone);
        }
        void LoadingDone()
        {
            Events.OnLoading(true);

            foreach (Transform child in worksContainer)
            {
                if (child.tag != "Persistent")
                    Destroy(child.gameObject);
            }

            LoadNext();
        }*/

        protected override void LoadNext()
        {
            foreach(CharacterMetaData chmd in Data.Instance.charactersData.userCharactersMetaData)
            {
                AddCharacterMetadata(chmd);                
            }

            Invoke(nameof(OnLoadedDone), Time.deltaTime * 3);
        }

        public override void OpenWork(string id) {
            Data.Instance.charactersData.Game = false;
            UIManager.Instance.LoadWork(BoardUI.editingTypes.CHARACTER, id);    
        }

        public virtual void New()
        {
            UIManager.Instance.CreateSelected(2);
        }
    }

}