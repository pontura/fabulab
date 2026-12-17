using BoardItems.UI;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using BoardItems.BoardData;
using static PalettesManager;

namespace UI
{
    public class PresetButton : MonoBehaviour
    {
        [SerializeField] Image image;
        public SOPartData workData;
        public colorNames color;
        public int partToColorizeID = 0; //0 = amrs; 1 = legs
        System.Action<PresetButton> OnClicked;

        public void Init(System.Action<PresetButton> OnClicked, SOPartData workData)
        {
            Init(OnClicked, workData, workData.thumb != null ? workData.GetSprite() : null);
        }
        // The button works before its image arrives: until SetThumb the image is see-through (it still takes clicks)
        public void Init(System.Action<PresetButton> OnClicked, SOPartData workData, Sprite thumb)
        {
            this.workData = workData;
            this.OnClicked = OnClicked;
            SetThumb(thumb);
        }
        public void SetThumb(Sprite thumb)
        {
            image.sprite = thumb;
            Color c = image.color;
            c.a = thumb != null ? 1 : 0;
            image.color = c;
        }
        public void Init(System.Action<PresetButton> OnClicked, colorNames _color, int partToColorizeID)
        {
            this.partToColorizeID = partToColorizeID;

            if(partToColorizeID == 0)
                image.sprite = Data.Instance.palettesManager.arm;
            else if (partToColorizeID == 1)
                image.sprite = Data.Instance.palettesManager.leg;
             else
                image.sprite = Data.Instance.palettesManager.eyebrows;

            this.color = _color;
            this.OnClicked = OnClicked;
            List<Color> allColors = Data.Instance.palettesManager.GetColorsByName(_color);
            image.color = allColors[0];
        }
        public void Init(System.Action<PresetButton> OnClicked, colorNames _color)
        {
            this.color = _color;
            this.OnClicked = OnClicked;
            List<Color> allColors = Data.Instance.palettesManager.GetColorsByName(_color);
            image.color = allColors[0];
        }
        public void OnClick()
        {
            AudioManager.Instance.uiSfxManager.PlayNextScale("drop", new int[] { -4, -2, 0, 3});
            OnClicked(this);
        }
    }

}