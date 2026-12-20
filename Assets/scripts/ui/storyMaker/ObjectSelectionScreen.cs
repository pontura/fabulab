using BoardItems.BoardData;
using Firebase.Analytics;
using UnityEngine;
using Yaguar.StoryMaker.Editor;

namespace UI.MainApp.Home.User
{
    public class ObjectSelectionScreen : ItemSelectionScreen
    {
        public AllObjectsFullScreenScreen allObjectsScreen;

        protected override void Start() {
            base.Start();
            Cancel();
            Events.UseOthersSO += UseOthersObject;
        }
        protected override void OnDestroy()
        {
            base.OnDestroy();
            Events.UseOthersSO -= UseOthersObject;
        }
        protected override void LoadNext()
        {
            AddBtn();
            // The user's own objects first, then the public ones of the community
            foreach (SObjectData cd in Data.Instance.sObjectsData.data)
            {
                if (cd.type != SObjectData.types.background) {
                    AddElement(cd);
                }
            }
            foreach (PropMetaData meta in Data.Instance.sObjectsData.metaData)
            {
                if (meta.isPublic && meta.type != SObjectData.types.background && !IsOwn(meta.id)
                    && meta.userID != Data.Instance.userData.userDataInDatabase.uid)
                    AddFilteredElement(meta.id);
            }
            Invoke(nameof(OnLoadedDone), Time.deltaTime * 3);
        }        

        protected override bool IsOwn(string id) {
            return Data.Instance.sObjectsData.data.Exists(x => x.id == id);
        }

        protected override CharacterMetaData GetMeta(string id) {
            return Data.Instance.sObjectsData.GetMeta(id);
        }

        protected override MetadataTypes? ThumbType => MetadataTypes.so;

        public override void OpenWork(string id)
        {
            SOPropData data = new SOPropData();
            data.id = id;
            data.itemName = Utils.GetUniqueDateTimeId();
            Scenario.Instance.sceneObjectsManager.AddNewSceneObject(data);
        }
        public override void New()
        {
            base.New();
            GetComponent<AddNew>().Show(true, Clicked);
        }
        public void Clicked(int id)
        {
            switch (id)
            {
                case 0:
                    UIManager.Instance.CreateSelected(3);
                    FabulabAnalytics.LogEvent(
                        "new_object_generic",
						new System.Collections.Generic.Dictionary<string, object> { { "origin", "story" } }
                    );
                    break;
                case 1:
                    allObjectsScreen.gameObject.SetActive(true);
                    allObjectsScreen.Init(SObjectData.types.generic);
                    break;
            }
        }
        public void Cancel()
        {
            allObjectsScreen.gameObject.SetActive(false);
        }
       
        // Chosen in the list of all the objects of the community
        void UseOthersObject(string id)
        {
            GetComponent<AddNew>().Show(false, null);
            Cancel();
            UseOthersWork(id);
        }
    }
}