using BoardItems.BoardData;
using System;
using UnityEngine;
using UnityEngine.UI;
using Yaguar.StoryMaker.Editor;

namespace UI.MainApp.Home.User
{
    public class TextSelectionScreen : ItemSelectionScreen
    {
        [SerializeField] WordBalloon wballon_prefab;
        [Tooltip("Text of every new balloon")]
        [SerializeField] string newBalloonText = "Hola";

        public override void Show(bool isOn) {
            Init();
        }

        protected override void Init() {
           // Events.OnLoadingParent(transform, LoadNext);
            foreach (Transform child in worksContainer) {
                if (child.tag != "Persistent")
                    Destroy(child.gameObject);
            }
            LoadNext();
        }

        protected override void LoadNext()
        {
            foreach (WordBalloon.balloonTypes balloonType in Enum.GetValues(typeof(WordBalloon.balloonTypes)))
            {
                ItemSelectorBtn go = Instantiate(workBtn_prefab, worksContainer);
                print(balloonType + " go " + go);
                int a = (int)balloonType;
                Sprite s = wballon_prefab.balloonIcons[a];
                go.Init(balloonType.ToString(), s);
                go.AddOnClick(OpenWordBalloon);
                go.SetLikeButton(true);
                go.SetCreator(null);
            }
            Events.OnLoading(false);
        }        

        // Picked in the page (StoryEditorScreen.WebChoose): one of WordBalloon.balloonTypes
        public void AddBalloon(string type) {
            if (Enum.IsDefined(typeof(WordBalloon.balloonTypes), type))
                OpenWordBalloon(type);
        }

        void OpenWordBalloon(string id)
        {
            SOWordBalloonData data = new SOWordBalloonData();
            data.id = id;
            data.itemName = Utils.GetUniqueDateTimeId();
            data.inputValue = newBalloonText; // never empty
            Scenario.Instance.sceneObjectsManager.AddNewSceneObject(data);
            Invoke(nameof(OpenTextInput), 2 * Time.deltaTime);
        }

        void OpenTextInput() {
            StoryMakerEvents.OnInputField((WordBalloon)Scenario.Instance.sceneObjectsManager.selected);
        }
    }
}