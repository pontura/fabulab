using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Yaguar.StoryMaker.Editor
{
    public class MovementManager : MonoBehaviour
    {
        [SerializeField] float minDistanceToMove = 1.5f;
        [SerializeField] float velocityThresh = 18f;

        // Tweens the avatars and props of a scene towards their position, size and rotation in the next one
        public void MoveElements(SceneData scene, SceneData nextScene, float timeToNextFrame) {
            if (!scene.transition || nextScene == null)
                return;

            foreach (SceneElement element in scene.GetScenesElements()) {
                if (element.type != SceneElementType.AVATAR && element.type != SceneElementType.PROP)
                    continue;

                SceneElement nextElement = nextScene.GetElement(element.data.itemName);
                if (nextElement == null || nextElement.type != element.type)
                    continue;

                SOData soData = element.GetSOData();
                SOData nextData = nextElement.GetSOData();
                if (!soData.pos.Equals(nextData.pos)) {
                    if (element.type == SceneElementType.AVATAR)
                        MoveCharacter(soData, nextData, timeToNextFrame);
                    else
                        MoveElement(soData, nextData.pos.ToVector3(), timeToNextFrame);
                }
                if (!soData.size.Equals(nextData.size))
                    ScaleElement(soData, nextData.size, timeToNextFrame);

                if (!soData.rot.Equals(nextData.rot))
                    RotateElement(soData, nextData.rot, timeToNextFrame);
            }
        }

        // An action that leaves the character to walk or run by itself while it moves: none, or the default idle
        public static bool IsAutomaticAnim(string anim) {
            return string.IsNullOrEmpty(anim) || anim == Data.Instance.characterAnimsManager.defaultIdle.name;
        }

        // The walk or run clip a character plays by itself moving from one keyframe to the next one in that time
        // (faster than velocityThresh: run). Null: it moves too little to walk (it is not tweened)
        public string AutoMoveAnim(SOData from, SOData to, float timeToNextFrame) {
            Transform container = Scenario.Instance.sceneObjectsManager.container;
            Vector3 delta = to.pos.ToVector3() - from.pos.ToVector3();
            delta.z = 0;
            float distance = container != null ? container.TransformVector(delta).magnitude : delta.magnitude;
            if (distance < minDistanceToMove)
                return null;
            CharacterAnimsManager anims = Data.Instance.characterAnimsManager;
            return distance / Mathf.Max(0.01f, timeToNextFrame) > velocityThresh ? anims.defaultRun.name : anims.defaultWalk.name;
        }

        // Without an action of its own it walks or runs; with one (chosen in the keyframe it leaves), it moves doing it
        public void MoveCharacter(SOData from, SOData toData, float timeToNextFrame) {
            Avatar avatar = Scenario.Instance.sceneObjectsManager.GetAvatarInSceneByItemName(from.itemName);

            if (avatar == null)
                return;

            string auto = AutoMoveAnim(from, toData, timeToNextFrame);
            if (auto == null)
                return;
            string anim = (from as SOAvatarData)?.anim;
            if (IsAutomaticAnim(anim))
                avatar.characterManager.SetAnim(auto);

            Vector3 to = toData.pos.ToVector3();

            if (to.x < avatar.transform.position.x) {
                avatar.FlipX(true);
            } else {
                avatar.FlipX(false);
            }


            iTween.MoveTo(avatar.gameObject, iTween.Hash(
                    "islocal", true,
                    "position", to,
                    "time", timeToNextFrame,
                    "easetype", "linear",
                    "oncomplete", "OnCompleteMoveing",
                    "oncompletetarget", this.gameObject
                    ));
            //print(distanceToMove + "   esta en: " + avatar.transform.position + "va a : " + to + "    id : " + avatar.GetData().id + " time " + timeToNextFrame);
        }

        public void MoveElement(SOData soData, Vector3 to, float timeToNextFrame) {
            SceneObject so = Scenario.Instance.sceneObjectsManager.GetSceneObjectInScene(soData);
            if (so == null) {
                return;
            }

            iTween.MoveTo(so.gameObject, iTween.Hash(
                    "islocal", true,
                    "position", to,
                    "time", timeToNextFrame,
                    "easetype", "linear",
                    "oncomplete", "OnCompleteMoveing",
                    "oncompletetarget", this.gameObject
                    ));

        }

        public void ScaleElement(SOData soData, float to, float timeToNextFrame) {
            SceneObject so = Scenario.Instance.sceneObjectsManager.GetSceneObjectInScene(soData);
            if (so == null)
                return;

            int signX = so.transform.localScale.x < 0 ? -1 : 1;

            Vector3 scale = new Vector3(to * signX, to, to);
            iTween.ScaleTo(so.gameObject, iTween.Hash(
                    "islocal", true,
                    "scale", scale,
                    "time", timeToNextFrame,
                    "easetype", "linear",
                    "oncomplete", "OnCompleteMoveing",
                    "oncompletetarget", this.gameObject
                    ));
        }

        public void RotateElement(SOData soData, float to, float timeToNextFrame) {
            SceneObject so = Scenario.Instance.sceneObjectsManager.GetSceneObjectInScene(soData);
            if (so == null)
                return;

            Vector3 rotation = new Vector3(0f, 0f, to);
            iTween.RotateTo(so.gameObject, iTween.Hash(
                    "islocal", true,
                    "rotation", rotation,
                    "time", timeToNextFrame,
                    "easetype", "linear",
                    "oncomplete", "OnCompleteMoveing",
                    "oncompletetarget", this.gameObject
                    ));
        }



    }
}
