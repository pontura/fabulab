using System.Globalization;
using BoardItems.BoardData;
using UnityEngine;

namespace UI.MainApp.Home
{
    // Filters a list of items by tag and by name
    public class SearchBar : MonoBehaviour
    {
        public TMPro.TMP_InputField searchField;
        public TagsSelector tagsSelector;

        // Called every time the filter changes. Several lists can share the same search bar
        public event System.Action OnChanged;

        bool initialized;

        public void Init()
        {
            if (initialized)
                return;
            initialized = true;
            tagsSelector.Init(tag => OnChanged?.Invoke());
        }

        public void OnSearch()
        {
            OnChanged?.Invoke();
        }

        // True when the item has the selected tag (or none is selected) and its name contains the searched text,
        // ignoring case and accents
        public bool Matches(CharacterMetaData meta)
        {
            return Matches(meta?.name, meta?.tags);
        }

        // The same for anything with a name and tags (ex: the options of the minigame editor, the stories)
        public bool Matches(string name, System.Collections.Generic.List<string> tags)
        {
            string tag = tagsSelector.SelectedTag();
            if (tag != Data.Instance.tagsManager.GetNoTagName() && (tags == null || !tags.Contains(tag)))
                return false;

            string search = searchField.text.Trim();
            if (search == "")
                return true;
            return name != null
                && CultureInfo.InvariantCulture.CompareInfo.IndexOf(name, search, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0;
        }

        // No text and no tag (without calling OnChanged)
        public void Clear()
        {
            searchField.SetTextWithoutNotify("");
            if (tagsSelector != null && tagsSelector.dropdown != null)
                tagsSelector.dropdown.SetValueWithoutNotify(0);
        }

        public void Maximize()
        {

        }
        public void Minimize()
        {

        }
    }
}
