using BoardItems;
using BoardItems.BoardData;
using BoardItems.Characters;
using System;
using UnityEngine;
using UnityEngine.UI;
using Yaguar.StoryMaker.DB;
using Yaguar.StoryMaker.Editor;

namespace UI.MainApp.Home.User
{
    public class ItemSelectorBtn : SimpleButton
    {
        [SerializeField] CreatorsList creatorList;
        [SerializeField] protected Button deleteBtn;
        [SerializeField] protected GameObject loading;
        [SerializeField] protected ToggleButton infoBtn;
        [SerializeField] protected LikeToggle likeBtn;
        public string Id { get; private set; }

        protected MetadataTypes metadataType;
        string itemUserId;

        // The thumbnail, loaded by ThumbnailService while the list (ThumbsScreen) sees it
        ThumbBinding thumbBinding;
        ThumbBinding Binding => thumbBinding ??= new ThumbBinding(thumb, loading);

        protected virtual void Awake() {
            // Created before any Init changes the sprite: the one of the prefab is the placeholder
            _ = Binding;
        }

        protected virtual void OnDestroy() {
            thumbBinding?.Release();
        }

        public bool HasThumbSource => thumbBinding != null && thumbBinding.HasSource;

        public void SetThumb(string folder, string id, string timestamp, string userId) {
            Binding.SetSource(folder, id, timestamp, userId);
        }

        public void SetThumb(MetadataTypes type, CharacterMetaData meta) {
            if (meta == null)
                Binding.ClearSource();
            else
                SetThumb(type.ToString(), meta.id, meta.timestamp, meta.userID);
        }

        public void SetThumb(FilmData film) {
            if (film == null)
                Binding.ClearSource();
            else
                SetThumb(MetadataTypes.stories.ToString(), film.id, film.timestamp, film.userID);
        }

        public void SetThumbVisibility(ThumbVisibility visibility) {
            thumbBinding?.SetVisibility(visibility);
        }


        public void Init(Sprite sprite, System.Action<string> OnClicked) {
            base.Init(sprite);
            deleteBtn.gameObject.SetActive(Data.Instance.userData.isAdmin);
            loading.SetActive(false);
            infoBtn.gameObject.SetActive(false);
            likeBtn.gameObject.SetActive(false);            
            AddOnClick(OnClicked);
            SetLikeButton();
        }
        public void InitForStoryEdition(string id, System.Action<string> OnClicked)
        {
            Id = id;
            /*if(userView)
            {
                PropMetaData meta = Data.Instance.sObjectsData.GetMeta(cd.id);
                bool isPublic = meta.isPublic;
                print("ItemSelectorBtn id: " + cd.id + " isPublic: " + isPublic);   
                infoBtn.gameObject.SetActive(true);
                infoBtn.Init(OnInfoClicked, isPublic);
            }  else            */
            infoBtn.gameObject.SetActive(false);
           // likeBtn.gameObject.SetActive(true);
            //likeBtn.Init(OnLikeToggle, Data.Instance.userData.isLiked(Id));
            deleteBtn.gameObject.SetActive(Data.Instance.userData.isAdmin);
            AddOnClick(OnClicked);
            likeBtn.gameObject.SetActive(false);
            SetCreator(null);
        }

        // Shows the one that modified the item last, only when it is not the user's own
        public void SetCreator(CharacterMetaData meta) {
            bool isOwn = meta == null || meta.userID == Data.Instance.userData.userDataInDatabase?.uid;
            creatorList.gameObject.SetActive(!isOwn);
            if (isOwn)
                return;
            string creator = WorkCreators.Last(meta.creators, meta.userID);
            creatorList.Init(creator);
        }
        protected void OnInfoClicked(bool isPublic)
        {
            AudioManager.Instance.uiSfxManager.PlayTransp("click", 2);
            UIManager.Instance.infoDataScreen.Init(Id, metadataType, thumb.sprite);
            print($"Info clicked id: {Id} isPublic: " + isPublic);
        }
        protected void OnLikeToggle(bool addLike) {
            AudioManager.Instance.uiSfxManager.PlayTransp("click", 2);
            Data.Instance.userData.OnLikeUpdate(metadataType,Id,addLike);
            print($"Like clicked id: {Id} adding: " + addLike);
        }
        public void Init(CharacterMetaData cd, MetadataTypes type, System.Action<string> OnClicked, bool userView = false) {
            Init(cd, type);
            print("SHOW userView " + userView);
            if (userView) {
                UpdatePublicState();
            } else {
                infoBtn.gameObject.SetActive(false); 
                likeBtn.Init(OnLikeToggle, cd.likes, Data.Instance.userData.isLiked(Id));
            }    
            SetLikeButton(userView);
            AddOnClick(OnClicked);
        }

        public void Init(CharacterMetaData cd, MetadataTypes type) {
            SetCreator(cd);
            Id = cd.id;
            metadataType = type;
            itemUserId = cd.userID;
            deleteBtn.gameObject.SetActive(Data.Instance.userData.isAdmin);
            likeBtn.gameObject.SetActive(false);
            SetThumb(type, cd);
        }
        virtual public void Init(string id, Sprite sprite) {
            thumb.sprite = sprite;
            Id = id;
            deleteBtn.gameObject.SetActive(Data.Instance.userData.isAdmin);
            infoBtn.gameObject.SetActive(false);            
            loading.SetActive(false);
        }
        public void SetLikeButton(bool storyEditing = false)
        {        
            print("SetLikeButton " + storyEditing);    
            likeBtn.gameObject.SetActive(!storyEditing);            
        }

        public void AddOnClick(System.Action<string> OnClicked)
        {
            transform.GetComponentInChildren<Button>().onClick.AddListener(() => {
                AudioManager.Instance.uiSfxManager.PlayTransp("click", 5);
                OnClicked?.Invoke(Id);
            });            
        }
      
        public void UpdatePublicState() {
            bool isPublic = false;
            if (metadataType == MetadataTypes.so)
                isPublic = Data.Instance.sObjectsData.GetMeta(Id).isPublic;
            else if (metadataType == MetadataTypes.characters)
                isPublic = Data.Instance.charactersData.GetMeta(Id).isPublic;
            else if (metadataType == MetadataTypes.stories)
                isPublic = Data.Instance.scenesData.GetMeta(Id).isPublic;

            print("ItemSelectorBtn id: " + Id + " isPublic: " + isPublic);
            infoBtn.gameObject.SetActive(true);
            infoBtn.Init(OnInfoClicked, isPublic);
        }


        // Greys out the thumb of an item already used (it can still be clicked)
        public void SetUsed(bool used) {
            thumb.color = used ? new Color(0.5f, 0.5f, 0.5f, 0.6f) : Color.white;
        }

        public virtual void Delete() {
            if (Id != null && Id != "") {
                print("Delete ID: " + Id);
                Events.OnConfirm($"¿Confirmás que querés borrar id: {Id}?", "SI", "NO", OnConfirm);
            }
        }
        protected virtual void OnConfirm(bool ok) {
            if (ok) {
                //FirebaseStoryMakerDBManager.Instance.DeleteFilm(Data.Instance.scenesData.userFilmsData.Find(x => x.id == iD), OnDeleted);
                FirebaseStoryMakerDBManager.Instance.DeletePart(metadataType.ToString(),Id, OnDeleted, itemUserId);
            }
        }
        protected virtual void OnDeleted(string id) {
            if (metadataType == MetadataTypes.characters) {
                Data.Instance.charactersData.RemoveCharacter(id);
                Events.OnCharacterMetadataRemoved(id);
            }else if (metadataType == MetadataTypes.so) {
                Data.Instance.sObjectsData.RemoveSO(id);
                Events.OnPropMetadataRemoved(id);
            }
            Destroy(gameObject);
        }

        void OnLikeClicked() {
            AudioManager.Instance.uiSfxManager.PlayTransp("click", 2);
            
        }       
    }
}
