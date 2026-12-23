using BoardItems.BoardData;
using UnityEngine;
using Yaguar.StoryMaker.Editor;

namespace UI.MainApp.Home.User
{
    public class AvatarSelectionScreen : ItemSelectionScreen
    {
        public AllCharactersScreen allCharactersScreen;


        protected override void Start()
        {
            base.Start();
            Cancel();
            Events.UseOthersCharacter += UseOthersCharacter;
        }
        protected override void OnDestroy() {
            base.OnDestroy();
            Events.UseOthersCharacter -= UseOthersCharacter;
        }

        protected override void LoadNext()
        {
            scrollbar.value = 0;
            AddBtn();
            // The user's own characters first, then the public ones of the community
            var charactersData = Data.Instance.charactersData;
            foreach (SOPartData part in charactersData.userCharacters)
            {
                AddElement(part);
            }
            foreach (CharacterMetaData meta in charactersData.charactersMetaData)
            {
                if (meta.isPublic && !charactersData.IsMyCharacter(meta.id) && charactersData.GetUserCharacter(meta.id) == null)
                    AddFilteredElement(meta.id);
            }
            Invoke(nameof(OnLoadedDone), Time.deltaTime * 3);
        }

        protected override bool IsOwn(string id) {
            return Data.Instance.charactersData.GetUserCharacter(id) != null;
        }

        protected override CharacterMetaData GetMeta(string id) {
            return Data.Instance.charactersData.GetMeta(id);
        }

        protected override MetadataTypes? ThumbType => MetadataTypes.characters;

        public override void OpenWork(string id)
        {
            SOAvatarData data = new SOAvatarData();
            data.id = id;
            data.itemName = Utils.GetUniqueDateTimeId();
            Scenario.Instance.sceneObjectsManager.AddNewSceneObject(data);
        }
        public override void New()
        {
            Debug.Log($"ReplaceEnabled {ReplaceEnabled}");
            base.New();
            GetComponent<AddNew>().Show(true, Clicked);
        }
        public void Clicked(int id)
        {
            switch (id)
            {
                case 0:
                    UIManager.Instance.CreateSelected(2);
                    FabulabAnalytics.LogEvent(
                        "new_character",
						new System.Collections.Generic.Dictionary<string, object> { { "origin", "story" } }
                    );
                    break;
                case 1:
                    allCharactersScreen.gameObject.SetActive(true);
                    allCharactersScreen.Show(true);
                    break;
            }
        }
        public void Cancel()
        {
            allCharactersScreen.gameObject.SetActive(false);
        }
        // Chosen in the list of all the characters of the community
        void UseOthersCharacter(string id)
        {
            GetComponent<AddNew>().Show(false, null);
            Cancel();
            UseOthersWork(id);
        }
    }

}