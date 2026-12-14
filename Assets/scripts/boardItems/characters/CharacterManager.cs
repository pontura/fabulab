using System;
using System.Collections.Generic;
using UI;
using UI.MainApp;
using UnityEngine;

namespace BoardItems.Characters
{
    public class CharacterManager : BoardItemManager
    {
        public string characterID = "";
        CharacterAnims anims;
        CharacterExpressions expressions;
        [SerializeField] BodyPart[] bodyParts;
        [SerializeField] SpriteRenderer[] arms;
        [SerializeField] SpriteRenderer[] legs;
        [SerializeField] SpriteRenderer[] eyebrows;

        [SerializeField] PalettesManager.colorNames armsColor;
        [SerializeField] PalettesManager.colorNames legsColor;
        [SerializeField] PalettesManager.colorNames eyebrowsColor;

        public PalettesManager.colorNames GetArmsColor() { return armsColor; }
        public PalettesManager.colorNames GetLegsColor() { return legsColor; }
        public PalettesManager.colorNames GetEyebrowsColor() { return eyebrowsColor; }

        private void Awake()
        {
            Events.OnCharacterAnim += OnCharacterAnim;
            Events.OnCharacterPartAnim += OnCharacterPartAnim;
            Events.OnCharacterExpression += OnCharacterExpression;
            Events.ColorizeArms += ColorizeArms;
            Events.ColorizeLegs += ColorizeLegs;
            Events.ColorizeEyebrows += ColorizeEyebrows;
            Events.Zoom += Zoom;
            Events.SetCharacterIdle += SetCharacterIdle;
        }
        private void OnDestroy()
        {
            Events.OnCharacterAnim -= OnCharacterAnim;
            Events.OnCharacterPartAnim -= OnCharacterPartAnim;
            Events.OnCharacterExpression -= OnCharacterExpression;
            Events.ColorizeArms -= ColorizeArms;
            Events.ColorizeLegs -= ColorizeLegs;
            Events.ColorizeEyebrows -= ColorizeEyebrows;
            Events.Zoom -= Zoom;
            Events.SetCharacterIdle -= SetCharacterIdle;
        }
        void SetCharacterIdle(string _characterID)
        {
            if (characterID != _characterID) return;
            anims.Idle();
        }
        private void Zoom(ZoomStates pa , bool saving)
        {
            foreach (BodyPart p in bodyParts)
            {
                bool showBorders = (int)p.part == (int)pa;
                if (saving)
                    showBorders = false;

                p.SetSelection(showBorders);
                p.GetComponent<Collider2D>().enabled = (showBorders);
            }
        }

        private void ColorizeArms(string _characterID, PalettesManager.colorNames colorName)
        {
            if (characterID != _characterID) return;
            this.armsColor = colorName;
            foreach (SpriteRenderer sr in arms)
            {
                List<Color> allColors = Data.Instance.palettesManager.GetColorsByName(colorName);
                sr.color = allColors[0];
            }
        }
        private void ColorizeLegs(string _characterID, PalettesManager.colorNames colorName)
        {
            if (characterID != _characterID) return;
            this.legsColor = colorName;
            foreach (SpriteRenderer sr in legs)
            {
                List<Color> allColors = Data.Instance.palettesManager.GetColorsByName(colorName);
                sr.color = allColors[0];
            }
        }
        private void ColorizeEyebrows(string _characterID, PalettesManager.colorNames colorName)
        {
            if (characterID != _characterID) return;
            this.eyebrowsColor = colorName;
            foreach (SpriteRenderer sr in eyebrows)
            {
                List<Color> allColors = Data.Instance.palettesManager.GetColorsByName(colorName);
                sr.color = allColors[0];
            }
        }

        private void OnCharacterExpression(string _characterID, string exp)
        {
            if (characterID != _characterID) return;
            expressions.Play(exp);
        }

        void OnCharacterAnim(string _characterID, string anim)
        {
            if (_characterID != this.characterID) return;
            SetAnim(anim);
        }
        void OnCharacterPartAnim(string _characterID, CharacterPartsHelper.parts part)
        {
            if (_characterID != this.characterID) return;
            print("OnCharacter Part Anim " + part);
            anims.Play("edit_" + part.ToString().ToLower());
        }
        public override void Init()
        {
            anims = GetComponent<CharacterAnims>();
            expressions = GetComponent<CharacterExpressions>();
        }
        public void SetAnim(string anim)
        {
            anims.Play(anim);
        }

        // An expression of the face (clip of CharacterAnimsManager.emojis). Empty: the default one
        public void SetExpression(string expression)
        {
            if (expressions != null) expressions.Play(expression);
        }

        public void StopAnims() {
            anims.Stop();
            expressions.Stop();
        }
        
        public System.Action SetTemporalDefaultAnim() {
            return anims.SetTemporalDefaultAnim();
        }

        public override void AttachItem(ItemInScene item)
        {
            BodyPart bp = GetBodyPart(item.data.part);
            item.transform.SetParent(bp.transform);
            item.data.part = bp.part;
        }       
        public BodyPart GetBodyPart(CharacterPartsHelper.parts part)
        {
            foreach (BodyPart p in bodyParts)
            {
                if (p.part == part)
                    return p;
            }
            return null;
        }
        public override void OnStopDrag(ItemInScene item)
        {
            BodyPart bp = GetBodyPart(item.data.part);
            bp.SetArrengedItems();
        }
        public override void MoveBack(ItemInScene itemSelected)
        {
            CharacterPartsHelper.parts p = itemSelected.data.part;
            BodyPart bp = GetBodyPart(p);
            bp.SendToBack(itemSelected);
        }
        public override void MoveUp(ItemInScene itemSelected)
        {
            CharacterPartsHelper.parts p = itemSelected.data.part;
            BodyPart bp = GetBodyPart(p);
            bp.SendToTop(itemSelected);
        }        
    }
}
