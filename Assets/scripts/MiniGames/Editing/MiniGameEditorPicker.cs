using System;
using System.Collections.Generic;
using TMPro;
using UI.MainApp.Home;
using UnityEngine;
using UnityEngine.UI;

namespace MiniGames.Editing
{
    // Panel to choose a work: the own ones first, then the public ones of other users. With a search bar, only the
    // ones whose name has the text searched and that have the tag picked
    public class MiniGameEditorPicker : MonoBehaviour
    {
        [Tooltip("Required: shown while choosing")]
        [SerializeField] GameObject panel;
        [Tooltip("Required: where the options are placed")]
        [SerializeField] Transform content;
        [Tooltip("Required")]
        [SerializeField] MiniGameEditorOptionButton optionPrefab;
        [SerializeField] TMP_Text title;
        [SerializeField] Button closeButton;
        [Tooltip("Shown when there is nothing to choose")]
        [SerializeField] GameObject emptyMessage;
        [Tooltip("Optional: an instance of prefabs/ui/SearchBar inside the panel, to search by name and filter by tag. " +
                 "Empty each time the picker opens")]
        [SerializeField] SearchBar searchBar;

        readonly List<MiniGameEditorOptionButton> options = new List<MiniGameEditorOptionButton>();
        List<MiniGameOption> all = new List<MiniGameOption>();
        Action<MiniGameOption> onPick;

        void Awake() {
            if (closeButton != null) closeButton.onClick.AddListener(Close);
            if (optionPrefab != null) optionPrefab.gameObject.SetActive(false);
            if (searchBar != null) {
                searchBar.Init();
                searchBar.OnChanged += OnSearchChanged;
            }
            panel.SetActive(false);
        }

        void OnDestroy() {
            if (searchBar != null) searchBar.OnChanged -= OnSearchChanged;
        }

        public void Open(MiniGameOptionKind kind, string titleText, Action<MiniGameOption> onPick) {
            if (title != null) title.text = titleText;
            this.onPick = onPick;
            all = MiniGameEditorOptions.Get(kind);
            if (searchBar != null) searchBar.Clear();
            ShowOptions();
            panel.SetActive(true);
        }

        void OnSearchChanged() {
            if (IsOpen) ShowOptions();
        }

        // The options that pass the search bar (all of them without one)
        void ShowOptions() {
            foreach (MiniGameEditorOptionButton o in options)
                Destroy(o.gameObject);
            options.Clear();

            int shown = 0;
            foreach (MiniGameOption option in all) {
                if (searchBar != null && !searchBar.Matches(option.name, option.tags)) continue;
                MiniGameEditorOptionButton button = Instantiate(optionPrefab, content);
                button.gameObject.SetActive(true);
                button.Show(option, () => {
                    Close();
                    onPick?.Invoke(option);
                });
                options.Add(button);
                shown++;
            }
            if (emptyMessage != null) emptyMessage.SetActive(shown == 0);
        }

        public void Close() {
            panel.SetActive(false);
        }

        public bool IsOpen => panel.activeSelf;
    }
}
