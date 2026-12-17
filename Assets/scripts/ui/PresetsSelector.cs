using BoardItems;
using System.Collections.Generic;
using UnityEngine;
using BoardItems.BoardData;
using static PalettesManager;

namespace UI
{
    public class PresetsSelector : MonoBehaviour
    {
        [SerializeField] Transform container;
        [SerializeField] PresetButton itemButton;
        int partID;

        // The buttons shown now, by preset id. A thumbnail that arrives goes only to these,
        // so one part's images never end up in another part's list
        readonly Dictionary<string, PresetButton> shownButtons = new Dictionary<string, PresetButton>();

        // Preset thumbnails, by preset id. Loaded ones are kept (presets are few and shown again and again);
        // the ones still downloading are dropped when the list changes, so they do not delay the new part's images
        static readonly Dictionary<string, ThumbnailService.Request> thumbRequests = new Dictionary<string, ThumbnailService.Request>();

        bool subscribed;

        private void Awake()
        {
            Reset();
            Subscribe();
        }
        private void OnDestroy()
        {
            if (subscribed && Data.Instance != null && Data.Instance.charactersData != null)
                Data.Instance.charactersData.OnPresetsLoaded -= OnPresetsLoaded;
            DropPendingThumbs();
        }
        void Subscribe()
        {
            if (subscribed || Data.Instance == null || Data.Instance.charactersData == null)
                return;
            Data.Instance.charactersData.OnPresetsLoaded += OnPresetsLoaded;
            subscribed = true;
        }

        public void SetOn(bool isOn, int partID)
        {
            Subscribe();
            this.partID = partID;
            gameObject.SetActive(isOn);
            if (isOn)
            {
                string anim = Data.Instance.characterAnimsManager.defaultEdit.name;
                Events.OnCharacterAnim("", anim);
                Fill();
            }
            else
            {
                Clear();
            }
        }

        void Fill()
        {
            Clear();
            if (partID == 9)
                OpenColors();
            else
                OpenPresets();
        }

        void Clear()
        {
            shownButtons.Clear();
            DropPendingThumbs();
            Utils.RemoveAllChildsIn(container);
        }

        // All the buttons are made at once; each image is put in when it arrives
        void OpenPresets()
        {
            List<SOPartData> presets = Data.Instance.charactersData.GetPreset(partID);
            foreach (SOPartData wd in presets)
            {
                if (wd == null || string.IsNullOrEmpty(wd.id) || shownButtons.ContainsKey(wd.id))
                    continue;
                PresetButton b = Instantiate(itemButton, container);
                b.Init(OnClicked, wd, null);
                shownButtons[wd.id] = b;
                LoadThumb(wd, b);
            }
        }

        void LoadThumb(SOPartData wd, PresetButton button)
        {
            if (thumbRequests.TryGetValue(wd.id, out ThumbnailService.Request held) && held.Done && held.Texture != null)
            {
                button.SetThumb(held.Sprite);
                return;
            }
            if (wd.items == null || wd.items.Count == 0)
                return;

            string folder = MetadataTypes.presets.ToString() + "/bodypart/" + BoardItems.Characters.CharacterPartsHelper.GetServerUniquePartsId(wd.items[0].part);
            Data.Instance.charactersData.serverPartsMetaData.TryGetValue(wd.id, out var meta);
            string timestamp = meta != null ? meta.timestamp : null;
            string presetId = wd.id;

            if (held != null)
                ThumbnailService.Instance.Release(held);
            thumbRequests[presetId] = ThumbnailService.Instance.Load(folder, presetId, timestamp, Data.Instance.adminData.GetFabulabId(), r => {
                if (r.Texture == null)
                    return;
                wd.thumb = r.Texture;
                // Only if this preset is still on screen: the list may have changed meanwhile
                if (shownButtons.TryGetValue(presetId, out PresetButton b) && b != null)
                    b.SetThumb(r.Sprite);
            }, ThumbnailService.Priority.Visible);
        }

        // Thumbnails still waiting are not wanted anymore
        static void DropPendingThumbs()
        {
            if (thumbRequests.Count == 0)
                return;
            List<string> pending = new List<string>();
            foreach (var pair in thumbRequests)
                if (!pair.Value.Done)
                    pending.Add(pair.Key);
            foreach (string id in pending)
            {
                ThumbnailService.Instance.Release(thumbRequests[id]);
                thumbRequests.Remove(id);
            }
        }

        // A part's presets arrived from the server: shown if that part is open now
        void OnPresetsLoaded(int loadedPartID)
        {
            if (this == null || !gameObject.activeInHierarchy || loadedPartID != partID || partID == 9)
                return;
            Fill();
        }

        void OpenColors()
        {
            foreach (colorNames s in Data.Instance.palettesManager.arms)
            {
                PresetButton b = Instantiate(itemButton, container);
                b.Init(OnClicked, s, 0);
            }
            foreach (colorNames s in Data.Instance.palettesManager.legs)
            {
                PresetButton b = Instantiate(itemButton, container);
                b.Init(OnClicked, s, 1);
            }
            foreach (colorNames s in Data.Instance.palettesManager.eyebrow)
            {
                PresetButton b = Instantiate(itemButton, container);
                b.Init(OnClicked, s, 2);
            }
        }
        public void Reset()
        {
            shownButtons.Clear();
            Utils.RemoveAllChildsIn(container);
        }
        public void OnClicked(PresetButton pb)
        {
            Events.SetChangesMade(true);
            Events.ActivateUIButtons(true);
            if (partID == 9) //arms and legs colors:
            {
                if(pb.partToColorizeID == 0)
                    Events.ColorizeArms("", pb.color);
                else if (pb.partToColorizeID == 1)
                    Events.ColorizeLegs("", pb.color);
                  else
                    Events.ColorizeEyebrows("", pb.color);
            }
            else
            {
                Events.OnPresetLoaded(pb.workData.id);
                UIManager.Instance.boardUI.LoadPreset(pb.workData);
            }
        }
    }
}
