using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MiniGames.Editing
{
    // One value of the minigame (background, main character, intro story, final story): shows it, and its button
    // opens the picker. Its second button either leaves it empty (ex: the main character) or, with UseCreate, makes a
    // new work for it (the stories and the background). The delete button (optional) leaves it empty in any slot.
    // Part of the minigame editor (MiniGameEditorScreen), to be assembled in a prefab
    public class MiniGameEditorSlot : MonoBehaviour
    {
        [SerializeField] MiniGameOptionView view = new MiniGameOptionView();
        [Tooltip("Required: opens the picker")]
        [SerializeField] Button pickButton;
        [Tooltip("Leaves it empty (ex: no main character). With UseCreate it is the button to create a new one")]
        [SerializeField] Button clearButton;
        [Tooltip("Opens the work in its editor (shown when there is one)")]
        [SerializeField] Button editButton;
        [Tooltip("Optional: edits a copy of the work (saved as a new work of the user, the original is kept). Shown " +
                 "when there is one and the slot can duplicate it")]
        [SerializeField] Button duplicateButton;
        [Tooltip("Optional: \"Borrar\", leaves it empty (OnClear). Shown when there is one and it can be left empty. " +
                 "With it, the second button no longer clears: it is only the one to create (UseCreate)")]
        [SerializeField] Button deleteButton;
        [SerializeField] string emptyText = "Elegir";
        [SerializeField] string createText = "CREAR";

        bool createMode;
        bool createOnlyWhenEmpty;
        bool noClear;
        // Shown in the label instead of the name of the work (ex: "Nave", "Enemigo")
        string title;

        public event Action OnPick;
        public event Action OnClear;
        public event Action OnCreate;
        public event Action OnEdit;
        // Without listeners the duplicate button is not shown
        public event Action OnDuplicate;

        void Awake() {
            if (pickButton != null) pickButton.onClick.AddListener(() => OnPick?.Invoke());
            if (editButton != null) editButton.onClick.AddListener(() => OnEdit?.Invoke());
            if (duplicateButton != null) duplicateButton.onClick.AddListener(() => OnDuplicate?.Invoke());
            if (deleteButton != null) deleteButton.onClick.AddListener(() => OnClear?.Invoke());
            if (clearButton != null) clearButton.onClick.AddListener(() => {
                if (createMode) OnCreate?.Invoke();
                else OnClear?.Invoke();
            });
        }

        // The second button creates a new work instead of leaving it empty, and is always shown
        public void UseCreate() {
            createMode = true;
            if (clearButton == null) return;
            TMP_Text label = clearButton.GetComponentInChildren<TMP_Text>(true);
            if (label != null) label.text = createText;
            clearButton.gameObject.SetActive(true);
        }

        // Like UseCreate, but the second button is only shown while it is empty: once it has one, it is changed for
        // another one or edited (ex: the backgrounds of the minigame)
        public void UseCreateWhenEmpty() {
            UseCreate();
            createOnlyWhenEmpty = true;
        }

        // Without the second button: it can only be changed for another one
        public void UseNoClear() {
            noClear = true;
            if (clearButton != null) clearButton.gameObject.SetActive(false);
        }

        // Whether the second button can leave it empty (it changes with the mechanic: ex: the ship of the shooter is
        // the main one, it can't be left empty). Applied on the next Show
        public void SetClearable(bool clearable) {
            noClear = !clearable;
        }

        // The label shows this title instead of the name of the work
        public void SetTitle(string text) {
            title = text;
            if (view.label != null && !string.IsNullOrEmpty(title)) view.label.text = title;
        }

        public void Show(MiniGameOption option) {
            view.Show(option, emptyText);
            if (view.label != null && !string.IsNullOrEmpty(title)) view.label.text = title;
            bool canClear = !noClear && option != null;
            if (clearButton != null)
                clearButton.gameObject.SetActive(createMode
                    ? !createOnlyWhenEmpty || option == null
                    : canClear && deleteButton == null);
            if (deleteButton != null)
                deleteButton.gameObject.SetActive(canClear && OnClear != null);
            if (editButton != null)
                editButton.gameObject.SetActive(option != null);
            if (duplicateButton != null)
                duplicateButton.gameObject.SetActive(option != null && OnDuplicate != null);
        }
    }
}
