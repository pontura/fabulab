using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UI;
namespace Yaguar.StoryMaker.Editor
{
    public class ShotButtons : MonoBehaviour
    {
        [SerializeField] GameObject panel;
        [SerializeField] Button addBtn;
        [SerializeField] Button deleteBtn;
        [SerializeField] Button camBtn;
        [SerializeField] Toggle moveBtn;
        [SerializeField] GameObject marker;
        [SerializeField] DurationBtn durationBtn;
        [SerializeField] ShotSubButtons shotSubButtons;
        [SerializeField, FormerlySerializedAs("filmMakerManagerFabulab")] FilmMakerManager filmMakerManager;


        Animation anim;
        bool opened;
        // Any frame can be deleted (the first one too) while the story has 2 or more
        void UpdateDeleteButton()
        {
            deleteBtn.gameObject.SetActive(ScenesManager.Instance.Scenes.Count >= 2);
        }

        public void Show(bool isOn)
        {
            if(isOn)
                UpdateDeleteButton();
            panel.SetActive(isOn);
        }
        public void OnMarkerUpdated(float timer_pos)
        {
            if(opened) return;
            UpdateDeleteButton();
            if(anim == null)
                anim = GetComponent<Animation>();
            anim.Play();
            marker.transform.localPosition = new Vector3(timer_pos, marker.transform.localPosition.y, marker.transform.localPosition.z);
        }
         public void AddShot()
        {
            filmMakerManager.New();
            shotSubButtons.Reset();
            UpdateDeleteButton();
        }
         public void DeleteShot()
        {
            filmMakerManager.Delete();
            shotSubButtons.Reset();
            UpdateDeleteButton();
        }
        public void DurationBtnClicked()
        {
            shotSubButtons.Init(ShotSubButtons.types.duration);
            durationBtn.Clicked();
            SetInteracions(false);
            durationBtn.GetComponent<Button>().interactable = true;
        }
        public void CamsClkicked()
        {
            SetInteracions(false);
            camBtn.GetComponent<Button>().interactable = true;
            shotSubButtons.Init(ShotSubButtons.types.camera);
        }
        public void Open()
        {
            opened = true;
            if(anim == null)
                anim = GetComponent<Animation>();
            anim.Play("open");
            
        }
        public void Close()
        {
            SetInteracions(true);
            opened = false;
            durationBtn.Close();
            if(anim == null)
                anim = GetComponent<Animation>();
            anim.Play("close");

        }
        void SetInteracions(bool interactable)
        {
            addBtn.interactable = interactable;
            deleteBtn.interactable = interactable;
            camBtn.interactable = interactable;
            moveBtn.interactable = interactable;
            durationBtn.GetComponent<Button>().interactable = interactable;
        }

    }
}
