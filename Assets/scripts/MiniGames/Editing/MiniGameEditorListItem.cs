using System;
using UnityEngine;
using UnityEngine.UI;

namespace MiniGames.Editing
{
    // An item of a list of the minigame (an obstacle, an object of the parallax)
    public class MiniGameEditorListItem : MonoBehaviour
    {
        [SerializeField] MiniGameOptionView view = new MiniGameOptionView();
        [SerializeField] Button removeButton;
        [Tooltip("Parallax only: moves it one place before")]
        [SerializeField] Button moveUpButton;
        [Tooltip("Opens the work in its editor")]
        [SerializeField] Button editButton;

        public event Action OnRemove;
        public event Action OnMoveUp;
        public event Action OnEdit;

        void Awake() {
            if (removeButton != null) removeButton.onClick.AddListener(() => OnRemove?.Invoke());
            if (editButton != null) editButton.onClick.AddListener(() => OnEdit?.Invoke());
            if (moveUpButton != null) moveUpButton.onClick.AddListener(() => OnMoveUp?.Invoke());
        }

        public void Show(MiniGameOption option) {
            view.Show(option);
        }
    }
}
