using BoardItems.Characters;
using BoardItems.SceneObjects;
using UnityEngine;
using System.Collections.Generic;

namespace Yaguar.StoryMaker.Editor
{
    public class SceneObjectsManager : MonoBehaviour
    {
        [field:SerializeField] public List<SceneObject> sceneObjects { private set; get; }
        [SerializeField] public Transform container;

        [SerializeField] Avatar avatar_to_instantiate;
        [SerializeField] Prop object_to_instantiate;
        [SerializeField] WordBalloon[] objectSignal_to_instantiate;
        [SerializeField] Background background_to_instantiate;

        [SerializeField] Transform bgContainer;
        public Transform BgContainer => bgContainer;
        [SerializeField] GameObject bgMask;
        [field:SerializeField] public BackgroundLighting BackgroundLighting {  get; private set; }
        [field: SerializeField] public FontAssets FontAssets{ get; private set; }
        [field: SerializeField] public InputsManager inputsManager { private set; get; }
        [field: SerializeField] public SOBGData bgData { private set; get; }

        public SceneObject selected;

        // True while the scenario is updated from the scenes, so that it is not taken as a user edit
        bool applyingScenes;

        ScenesManager scenesManager => ScenesManager.Instance;

        void Start()
        {
            StoryMakerEvents.OnMovieOver += OnMovieOver;
            StoryMakerEvents.OnMoviePaused += OnMovieOver;
            StoryMakerEvents.Restart += ShowBgMask;
            StoryMakerEvents.ClearScene += HideBgMask;
            Events.OnCharacterAnim += OnCharacterAnim;
            Events.OnCharacterExpression += OnCharacterExpression;
        }
        void OnDestroy()
        {
            StoryMakerEvents.OnMovieOver -= OnMovieOver;
            StoryMakerEvents.OnMoviePaused -= OnMovieOver;
            StoryMakerEvents.Restart -= ShowBgMask;
            StoryMakerEvents.ClearScene -= HideBgMask;
            Events.OnCharacterAnim -= OnCharacterAnim;
            Events.OnCharacterExpression -= OnCharacterExpression;
        }
        // Applies the lighting of the active scene
        public void SetBackgroundLights()
        {
            int value = ScenesManager.Instance.GetActiveScene().lightingValue;
            SpriteRenderer sr = bgMask.GetComponent<SpriteRenderer>();
            Color c = BackgroundLighting.GetStepColor(value);
            sr.color = c;
        }
        // Creates the scene objects of a whole story, hidden until a keyframe shows them
        public void AddAllSceneObjects(List<SOData> elementsToAdd) {
            foreach (SOData data in elementsToAdd)
                AddSceneObject(data);

            foreach(SceneObject so in sceneObjects)
                so.gameObject.SetActive(false);
        }

        // An object added by the user: it is shown and added to the active scene
        public void AddNewSceneObject(SOData data) {
            if (data is SOAvatarData && AddExistingAvatar(data.id))
                return;

            AddSceneObject(data);
            if (data is SOBGData)
                scenesManager.SetActiveBackground(data.id);
            else
                scenesManager.AddToActiveScene(data);
        }

        // A film has each character only once: adding one that is already in it brings that same one
        // to the active scene, as it is in the closest keyframe. Returns false when the film does not have it
        bool AddExistingAvatar(string characterID) {
            SceneElement element = scenesManager.FindClosestElement(characterID, SceneElementType.AVATAR);
            SceneData activeScene = scenesManager.GetActiveScene();
            if (element == null || activeScene == null)
                return false;

            SOData soData = element.GetSOData();
            if (activeScene.Contains(soData.itemName)) {
                Events.OnPopupTopSignalText("Ese personaje ya está en la escena");
                return true;
            }

            if (GetSceneObjectInScene(soData) == null)
                AddSceneObject(soData);
            scenesManager.AddToActiveScene(soData);
            SetSceneObject(soData);
            selected = GetSceneObjectInScene(soData);
            return true;
        }

        // Saves into the active scene the edits made to a scene object
        public void Commit(SceneObject so) {
            if (so != null)
                scenesManager.UpdateInActiveScene(so.GetData());
        }

        // Shows a scene object, without changing the scenes
        public void AddSceneObject(SOData data)
        {
            applyingScenes = true;
            selected = null;

            if (data is SOAvatarData avatarData) {
                Avatar avatar = Instantiate(avatar_to_instantiate);
                AddToContainer(avatar, avatarData);

                avatar.gameObject.name = "Avatar_" + avatarData.id + "_" + avatarData.itemName;
                avatar.Init(avatarData);
                inputsManager.ResetAll();
                CharacterManager characterManager = avatar.characterManager;
                characterManager.characterID = avatarData.id;
                Events.LoadBoardItemForStory(characterManager, avatarData.id);
                selected = avatar;

                Events.OnCharacterAnim(avatarData.id, avatarData.anim);
                Events.OnCharacterExpression(avatarData.id, avatarData.emoji);
            } else if (data is SOPropData soData) {
                Prop prop = Instantiate(object_to_instantiate);
                AddToContainer(prop, soData);

                prop.gameObject.name = "Prop_" + soData.id + "_" + soData.itemName;
                prop.Init(soData);
                inputsManager.ResetAll();
                SceneObjectManager objectManager = prop.objectManager;
                objectManager.id = soData.id;
                Events.LoadBoardItemForStory(objectManager, soData.id);
                selected = prop;
            } else if (data is SOBGData soBgData) {
                bgData = soBgData;
                Background bg = Instantiate(background_to_instantiate);
                SetBackground(bg);

                bg.gameObject.name = "BG_" + soBgData.id;
                bg.Init(soBgData);
                inputsManager.ResetAll();
                SceneObjectManager objectManager = bg.objectManager;
                objectManager.id = soBgData.id;
                bgContainer.localScale = new Vector3(2.4f, 2.4f, 2.4f);
                Events.LoadBgForStory(objectManager, soBgData.id, bgContainer, objectManager.GetContainer());
            } else if (data is SOWordBalloonData soWBD) {
                WordBalloon wordBalloon = Instantiate(objectSignal_to_instantiate[0]);
                AddToContainer(wordBalloon, soWBD);

                wordBalloon.gameObject.name = "WordBalloon_" + soWBD.id + "_" + soWBD.itemName;
                wordBalloon.Init(soWBD);
                inputsManager.ResetAll();
                selected = wordBalloon;
            }

            if (selected != null)
                sceneObjects.Add(selected);
            applyingScenes = false;
        }

        // Shows the objects of a scene. previousScene is the one shown until now (null to refresh all):
        // its objects missing in this scene are turned off, and the background is set only if it changes
        public void ShowScene(SceneData scene, SceneData previousScene) {
            if (previousScene != null && sceneObjects.Count > 0) {
                foreach (SceneElement element in previousScene.GetScenesElements()) {
                    if (!scene.Contains(element.data.itemName))
                        TurnOff(element.GetSOData());
                }
            }

            foreach (SceneElement element in scene.GetScenesElements())
                SetSceneObject(element.GetSOData());

            if (!string.IsNullOrEmpty(scene.bgID) && (previousScene == null || previousScene.bgID != scene.bgID))
                AddSceneObject(new SOBGData { id = scene.bgID });
        }

        // Shows a scene object as it is in the active scene
        public void SetSceneObject(SOData data) {

            SceneObject so = GetSceneObjectInScene(data);
            so.gameObject.SetActive(true);
            ApplyData(so, data);
            if (data is SOAvatarData avatarData) {
                applyingScenes = true;
                Events.OnCharacterAnim(so.GetData().id, avatarData.anim);
                Events.OnCharacterExpression(so.GetData().id, avatarData.emoji);
                applyingScenes = false;
            } else if (data is SOWordBalloonData soWBD) {
                WordBalloon wordBalloon = so as WordBalloon;
                wordBalloon.SetField(soWBD.inputValue);
                wordBalloon.SetDirection(soWBD.direction);
                wordBalloon.SetFont(soWBD.fontId);
                wordBalloon.SetColors(soWBD.bgColor, soWBD.fontColor);
            }
        }

        void OnCharacterAnim(string characterID, string anim) {
            CommitAvatars(characterID, data => data.anim = anim);
        }

        void OnCharacterExpression(string characterID, string emoji) {
            CommitAvatars(characterID, data => data.emoji = emoji);
        }

        // An action or expression chosen for a character is saved for its avatars in the scenario
        void CommitAvatars(string characterID, System.Action<SOAvatarData> apply) {
            if (applyingScenes)
                return;
            foreach (SceneObject so in sceneObjects) {
                if (so is Avatar && so.gameObject.activeInHierarchy && so.GetData().id == characterID) {
                    apply((SOAvatarData)so.GetData());
                    Commit(so);
                }
            }
        }

        void AddToContainer(SceneObject newSO, SOData data)
        {
            newSO.transform.SetParent(container);
            ApplyData(newSO, data);
        }

        public void ApplyData(SceneObject so, SOData data = null) {
            if (data == null)
                data = so.GetData();
            else {
                SOData sod = so.GetData();
                sod.pos = data.pos;
                sod.rot = data.rot;
                sod.size = data.size;
                sod.goLeft = data.goLeft;
                sod.force_z = data.force_z;
            }

            so.transform.localPosition = data.pos.ToVector3();
            so.transform.localEulerAngles = new Vector3(0, 0, data.rot);
            if (data.size == 0)
                data.size = 1;
            so.transform.localScale = new Vector3(data.size, data.size, data.size);
            so.FlipX(data.goLeft);
        }

        public void ChangeFont(int id)
        {
            WordBalloon wordBaloon = selected as WordBalloon;
            if(wordBaloon != null) {
                wordBaloon.SetFont(id);
                Commit(wordBaloon);
            }
        }

        // Colors of the selected balloon: names of UIPaletteColors (empty: the color of the prefab)
        public void ChangeBalloonColors(string bgColor, string fontColor)
        {
            WordBalloon wordBaloon = selected as WordBalloon;
            if (wordBaloon != null) {
                wordBaloon.SetColors(bgColor, fontColor);
                Commit(wordBaloon);
            }
        }
        public void ForceZ(float value)
        {
            selected.ForceZ(value);
            Commit(selected);
        }

        // Removes the selected object from the active scene
        public void RemoveSelected()
        {
            scenesManager.RemoveFromActiveScene(selected.GetData());
            if (scenesManager.StillExistInOtherScenes(selected.GetData()))
                selected.gameObject.SetActive(false);
            else
                DestroySelected();
        }
        void DestroySelected()
        {
            StoryMakerEvents.HideSoButtons();
            sceneObjects.Remove(selected);
            Destroy(selected.gameObject);
            selected = null;
        }

        // Replaces the character or object "original" with "replacement"
        public void Replace(string original, string replacement)
        {
            selected = sceneObjects.Find(so => so.GetData().id == original);
            ReplaceSelected(replacement);
        }
        // Replaces the selected character or object with another one. Every instance of it is replaced,
        // in all the keyframes, also the ones added again in other keyframes
        public void ReplaceSelected(string id) {
            if (!(selected is Avatar || selected is Prop))
                return;

            bool isAvatar = selected is Avatar;
            string oldId = selected.GetData().id;
            if (oldId == id)
                return;
            // A film has each character only once
            if (isAvatar && scenesManager.FindClosestElement(id, SceneElementType.AVATAR) != null) {
                Events.OnPopupTopSignalText("Ese personaje ya está en la película");
                return;
            }
            List<SceneObject> instances = sceneObjects.FindAll(so => so != null && (isAvatar ? so is Avatar : so is Prop) && so.GetData().id == oldId);
            string itemNamePrefix = Utils.GetUniqueDateTimeId();

            StoryMakerEvents.HideSoButtons();
            SceneObject selectedInstance = selected;
            SceneObject newSelected = null;
            for (int i = 0; i < instances.Count; i++) {
                SceneObject instance = instances[i];
                SOData data = isAvatar ? new SOAvatarData() : new SOPropData();
                data.id = id;
                data.itemName = instances.Count == 1 ? itemNamePrefix : itemNamePrefix + "_" + i;
                scenesManager.ReplaceItem(oldId, instance.GetData().itemName, id, data.itemName);

                sceneObjects.Remove(instance);
                Destroy(instance.gameObject);
                AddSceneObject(data);
                // Hidden until a keyframe that has it is shown
                selected.gameObject.SetActive(false);
                if (instance == selectedInstance)
                    newSelected = selected;
            }
            selected = newSelected;
            StoryMakerEvents.RewindStory();
        }

        // A character or object of the story was edited and saved as savedId: the same id (an own work, its new
        // content is loaded again) or a new one (a copy of another user's work). Every instance of it, in all the
        // keyframes, shows the saved one, keeping where it is
        public void ReplaceWork(string oldId, string savedId, bool isAvatar) {
            List<SceneObject> instances = sceneObjects.FindAll(so => so != null && (isAvatar ? so is Avatar : so is Prop) && so.GetData().id == oldId);
            StoryMakerEvents.HideSoButtons();
            foreach (SceneObject instance in instances) {
                string itemName = instance.GetData().itemName;
                if (oldId != savedId)
                    scenesManager.ReplaceItem(oldId, itemName, savedId, itemName);
                SOData data = isAvatar ? new SOAvatarData() : new SOPropData();
                data.id = savedId;
                data.itemName = itemName;

                sceneObjects.Remove(instance);
                Destroy(instance.gameObject);
                AddSceneObject(data);
                // Hidden until a keyframe that has it is shown
                selected.gameObject.SetActive(false);
            }
            selected = null;
            // Also with the same id: the story must be saved again to keep the new content in its copy (storyAssets)
            scenesManager.MarkChanged();
            StoryMakerEvents.RewindStory();
        }

        // The background oldId was edited and saved as savedId: the keyframes that had it show the saved one
        public void ReplaceBackground(string oldId, string savedId) {
            scenesManager.ReplaceBackground(oldId, savedId);
            SceneData active = scenesManager.GetActiveScene();
            if (active != null && active.bgID == savedId)
                AddSceneObject(new SOBGData { id = savedId });
        }

        public void TurnOff(SOData data)
        {
            SceneObject soToTurnOff = GetSceneObjectInScene(data);
            if (soToTurnOff != null)
                soToTurnOff.gameObject.SetActive(false);
        }

        public Avatar GetAvatarInSceneByItemName(string itemName) {
            foreach (SceneObject a in sceneObjects) {
                if (a is Avatar avatar && a.GetData().itemName == itemName)
                    return avatar;
            }
            return null;
        }

        public SceneObject GetSceneObjectInScene(SOData soData) {
            foreach (SceneObject so in sceneObjects) {
                if (so != null && so.GetData().itemName == soData.itemName)
                    return so;
            }
            return null;
        }

        void SetBackground(SceneObject newSO) {
            Utils.RemoveAllChildsIn(bgContainer);
            newSO.transform.SetParent(bgContainer);
            newSO.transform.localPosition = Vector3.zero;
            newSO.transform.localEulerAngles = Vector3.zero;
            newSO.transform.localScale = Vector3.one;
        }

        public void ResetScene() {
            foreach (SceneObject so in sceneObjects)
                so.gameObject.SetActive(false);
        }

        public void ClearScene() {
            foreach (Transform child in container)
                Destroy(child.gameObject);
            sceneObjects.Clear();

            if (StoryMakerEvents.isEditing)
                gameObject.SetActive(false);
            else
                Utils.RemoveAllChildsIn(bgContainer);
        }

        void OnMovieOver() {
            foreach(SceneObject so in sceneObjects) {
                if (so is Avatar avatar)
                    avatar.characterManager.StopAnims();
            }
        }

        void ShowBgMask() {
            bgMask.SetActive(true);
        }

        void HideBgMask() {
            bgMask.SetActive(false);
        }

        public void TurnOfAllTexts() {
            foreach (SceneObject so in sceneObjects) {
                if (so is WordBalloon)
                   so.gameObject.SetActive(false);
            }
        }
    }
}
