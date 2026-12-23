using BoardItems;
using BoardItems.Characters;
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace UI
{
    public class DragAndDropUI : MonoBehaviour
    {
        [SerializeField] Transform container;
        [SerializeField] ItemButton itemButton;
        [SerializeField] Dictionary<ItemData, ItemButton> all;
        [SerializeField] Items items;
        [SerializeField] InputManager inputManager;
        [Tooltip("A piece added with a click lands this far from the center of its part, at random (times the " +
                 "smaller half size of the part)")]
        [SerializeField] float randomPlacement = 0.35f;
        CanvasGroup canvasGroup;

        private void Awake()
        {
            Events.OnStopDrag += OnStopDrag;
        }
        public void Init()
        {
            GetComponent<RectTransform>().anchorMin = Vector2.zero;
            GetComponent<RectTransform>().anchorMax = Vector2.one;
            GetComponent<RectTransform>().offsetMin = Vector2.zero;
            GetComponent<RectTransform>().offsetMax = Vector2.zero;
        }
        public void SetOn(bool isOn)
        {
            gameObject.SetActive(isOn);
            if (isOn)
            {
                string anim = Data.Instance.characterAnimsManager.defaultEdit.name;
                Events.OnCharacterAnim("", anim);
            }
        }
        public void Reset()
        {
            print("__________ResetResetResetReset");
            all = new Dictionary<ItemData, ItemButton>();
            Utils.RemoveAllChildsIn(container);
            canvasGroup = GetComponent<CanvasGroup>();
        }
        private void OnDestroy()
        {
            Events.OnStopDrag -= OnStopDrag;
        }
       
        private void OnStopDrag(ItemInScene scene, Vector3 vector)
        {
            canvasGroup.alpha = 1;
        }
        public void Add(ItemData itemData, Sprite s)
        {
            //print("AddItem " + itemData.id);
            if (all == null) Reset();
            ItemButton i = Instantiate(itemButton, container);
            i.Init(this, itemData, s);
            all.Add(itemData, i);
            //print("AddItem done " + itemData.id + " count: " + all.Count);
        }
        public void OnClicked(ItemButton b)
        {
            ItemInScene i = b.itemData.GetComponent<ItemInScene>();
            ItemInScene newItem = items.AddNewItemFromMenu(i);
            CharacterPartsHelper.parts part = UIManager.Instance.part;
            BoardItems.BodyPart bp = UIManager.Instance.boardUI.activeBoardItem.GetBodyPart(part);
            Vector3 dest = bp.transform.position + RandomOffset(bp);
            newItem.transform.position = dest;
            newItem.data.part = (CharacterPartsHelper.parts)(int)UIManager.Instance.part;
            newItem.InitItemInPart(bp);
            Events.OnStopDrag(newItem, dest);
            StartCoroutine(Cascade(newItem));
        }
        // Somewhere near the center of the part, so the pieces added one after the other don't pile up
        Vector3 RandomOffset(BoardItems.BodyPart bp)
        {
            Collider2D area = bp.GetComponentInChildren<Collider2D>();
            float radius = area != null ? Mathf.Min(area.bounds.extents.x, area.bounds.extents.y) * randomPlacement : 0;
            return (Vector3)(UnityEngine.Random.insideUnitCircle * radius);
        }

        IEnumerator Cascade(ItemInScene i)
        {
            if (i == null) yield break; // dropped out of its part: deleted
            // It comes in building itself (with its mirror, for a hand or a foot)
            items.AppearPieces(i.transform, sound: false);
            ItemInScene mirror = i.GetMirror();
            if (mirror != null)
                items.AppearPieces(mirror.transform, sound: false);
            yield return new WaitForSeconds(6 * Time.deltaTime);
            if (i == null) yield break;
            i.SetCollider(true);
            yield return new WaitForSeconds(24 * Time.deltaTime);
            AudioManager.Instance.uiSfxManager.PlayNextScale("drop", new int[] { -4, -2, 0, 3, 5, 8});
        }
    }
}
