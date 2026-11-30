using System;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MiniGames.Editing
{
    // An item of a list of the minigame (an obstacle, an object of the parallax)
    public class MiniGameEditorListItem : MonoBehaviour
    {
        [SerializeField] MiniGameOptionView view = new MiniGameOptionView();
        [SerializeField] Button removeButton;
        [Tooltip("Opens the work in its editor")]
        [SerializeField] Button editButton;
        [Tooltip("Objects of the obstacles only: its scale. It shows the general one until it is changed; left empty, it goes back to the general one")]
        [SerializeField] TMP_InputField scaleField;
        [Tooltip("Optional: shown when the object has a scale of its own (not the general one)")]
        [SerializeField] GameObject ownScaleMark;

        public event Action OnRemove;
        public event Action OnEdit;
        // A scale of its own (greater than 0), or 0: back to the general one
        public event Action<float> OnScaleChanged;

        float shownScale = 1;
        bool hasOwnScale;

        void Awake() {
            if (removeButton != null) removeButton.onClick.AddListener(() => OnRemove?.Invoke());
            if (editButton != null) editButton.onClick.AddListener(() => OnEdit?.Invoke());
            if (scaleField != null) {
                scaleField.contentType = TMP_InputField.ContentType.DecimalNumber;
                scaleField.onEndEdit.AddListener(OnScaleEdited);
            }
        }

        // scale: shows the field of the scale (objects of the obstacles), with the scale it uses. Null: without it.
        // ownScale: it is a scale of its own, not the general one
        public void Show(MiniGameOption option, float? scale = null, bool ownScale = false) {
            view.Show(option);
            hasOwnScale = scale.HasValue && ownScale;
            if (ownScaleMark != null) ownScaleMark.SetActive(hasOwnScale);
            if (scaleField == null) return;
            scaleField.gameObject.SetActive(scale.HasValue);
            if (scale.HasValue)
                ShowScale(scale.Value);
        }

        void OnScaleEdited(string text) {
            if (string.IsNullOrWhiteSpace(text)) {
                // Empty: back to the general one
                if (hasOwnScale) OnScaleChanged?.Invoke(0);
            } else if (text.Trim() != Format(shownScale)
                && float.TryParse(text.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out float value)
                && value > 0) {
                // Typed by hand: a scale of its own (from now on it does not follow the general one)
                shownScale = value;
                OnScaleChanged?.Invoke(value);
            }
            // Not a number, or 0 or less: keeps the one it had
            ShowScale(shownScale);
        }

        void ShowScale(float scale) {
            shownScale = scale;
            scaleField.SetTextWithoutNotify(Format(scale));
        }

        static string Format(float scale) {
            return scale.ToString("0.##", CultureInfo.InvariantCulture);
        }
    }
}
