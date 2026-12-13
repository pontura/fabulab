using BoardItems;
using Firebase.Analytics;
using System;
using System.Collections.Generic;
using UnityEngine;
using Yaguar.StoryMaker.DB;
using Yaguar.StoryMaker.Editor;

namespace UI.MainApp.Home.User
{
    public class UserStoriesScreen : ThumbsScreen
    {

        protected override void Start() {
            base.Start();
            Events.OnFilmMetadataUpdated += OnFilmMetadataUpdated;
            Events.OnFilmMetadataAdded += OnFilmMetadataAdded;
            Events.OnFilmMetadataRemoved += OnFilmMetadataRemoved;
        }
        protected override void OnDestroy() {
            base.OnDestroy();
            Events.OnFilmMetadataUpdated -= OnFilmMetadataUpdated;
            Events.OnFilmMetadataAdded -= OnFilmMetadataAdded;
            Events.OnFilmMetadataRemoved -= OnFilmMetadataRemoved;
        }        

        protected virtual void OnFilmMetadataAdded(FilmData fd) {
            Debug.Log("% UserStoriesScreen OnFilmMetadataAdded");
            AddFilmMetadata(fd);
            worksContainer.GetChild(worksContainer.childCount - 1).SetAsFirstSibling();
            RefreshThumbs();
        }

        protected virtual void OnFilmMetadataUpdated(FilmData fd) {
            Debug.Log("% UserStoriesScreen OnFilmMetadataUpdated "+gameObject.name);
            ItemSelectorBtn[] itemBtns = worksContainer.GetComponentsInChildren<ItemSelectorBtn>();
            ItemSelectorBtn btn = Array.Find(itemBtns, x => x.Id == fd.id);
            if (btn != null) {
                btn.SetThumb(fd); // a newer timestamp loads the new thumb
                btn.UpdatePublicState();
                RefreshThumbs();
            }
        }

        void OnFilmMetadataRemoved(string id) {
            Debug.Log("% UserStoriesScreen OnFilmMetadataRemoved");
            ItemSelectorBtn[] itemBtns = worksContainer.GetComponentsInChildren<ItemSelectorBtn>();
            ItemSelectorBtn btn = Array.Find(itemBtns, x => x.Id == id);
            if (btn != null) {
                Debug.Log("% UserStoriesScreen OnFilmMetadataUpdated destroy");
                Destroy(btn.gameObject);
                RefreshThumbs();
            }
        }
        
        protected override void LoadNext()
        {
            //Debug.Log("$ LoadNext ");
            foreach (FilmData cd in Data.Instance.scenesData.userFilmsData)
            {
                if(Data.Instance.userData.isAdmin || (
                    (cd.tags != null && !cd.tags.Contains("games"))|| cd.tags == null)
                )
                    AddFilmMetadata(cd);                
            }

            Invoke(nameof(OnLoadedDone), Time.deltaTime * 3);

        }

        protected virtual void AddFilmMetadata(FilmData fd) {
            ItemSelectorBtn go = Instantiate(workBtn_prefab, worksContainer);
            go.Init(fd.id, null);
            go.GetComponent<ItemSelectorStory>().SetContent(fd, this, true);
            go.SetThumb(fd);
        }
        string iD;
        public override void OpenWork(string id) {
            this.iD = id;
            Events.OnLoadingParent(null, LoadingWorkDone);
        }
        void LoadingWorkDone()
        {
            Events.OnLoading(true);
            UIManager.Instance.boardUI.SetEditingType(BoardUI.editingTypes.NONE);
            Events.ShowScreen(UIManager.screenType.StoryMaker);
            UIManager.Instance.AddBackTo(UIManager.screenType.StoryMaker, true);
            Data.Instance.scenesData.LoadUserFilm(iD);
            Invoke(nameof(SetUserStoryEditionState), Time.deltaTime * 2);
            FabulabAnalytics.LogEvent(
                "story_edit",
				new System.Collections.Generic.Dictionary<string, object> { { "story_id", iD } }
            );
        }

        void SetUserStoryEditionState() {
            StoryMakerEvents.EnableStoryEdition(true);
        }
        public void Duplicate(string id)
        {
            this.iD = id;
            print("Duplica ID: " + id);
        }
    }

}