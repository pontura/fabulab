using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Yaguar.MidiMusic;
using Yaguar.MidiMusic.Core;
using Yaguar.StoryMaker.Editor;

namespace UI.MainApp
{
    // Music and effect of the current keyframe in the story editor (SceneData.musicId, sfxId). Like LightBtn: a round
    // button that opens a panel. The panel is built by code (minimal UI) over panelArea: a section for the music
    // (keep / silence / the loops of the catalog) and one for the effect (none / the fx and stingers). Choosing one
    // previews it. The playback of the story is StoryMusic; this only edits the keyframes
    public class StoryMusicSelector : MonoBehaviour
    {
        [SerializeField] Button openButton;
        [Tooltip("Area covered by the panel. Empty: the parent of this object")]
        [SerializeField] RectTransform panelArea;
        [SerializeField] TMP_FontAsset font;
        [SerializeField] TMP_FontAsset titleFont;
        [Tooltip("Background of the options (sliced)")]
        [SerializeField] Sprite optionSprite;
        [Tooltip("Only the catalog items with this tag. Empty: all of them")]
        [SerializeField] string catalogTag = "historia";
        [SerializeField] Color panelColor = new Color(1, 1, 1, 0.97f);
        [SerializeField] Color titleColor = new Color(0.024f, 0.38f, 0.588f, 1);
        [SerializeField] Color normalColor = new Color(0.745f, 0.906f, 1f, 1);
        [SerializeField] Color normalTextColor = new Color(0.2f, 0.2f, 0.2f, 1);
        [SerializeField] Color selectedColor = new Color(0.024f, 0.38f, 0.588f, 1);
        [SerializeField] Color selectedTextColor = Color.white;
        [SerializeField] Vector2 optionSize = new Vector2(120, 32);
        [SerializeField] float fontSize = 14;

        const int MusicSlot = MidiMusicPlayer.MusicSlot;
        const int FxSlot = MidiMusicPlayer.FxSlot;

        readonly List<(string id, Button button)> musicButtons = new List<(string, Button)>();
        readonly List<(string id, Button button)> fxButtons = new List<(string, Button)>();
        GameObject panel;
        RectTransform content;
        TMP_Text status;
        bool built;
        int shownKeyframe = -1;
        int shownCount = -1;
        bool previewing;

        ScenesManager scenesManager => ScenesManager.Instance;
        static MidiMusicPlayer Player => AppMidiMusic.Player;
        public bool IsOpen => panel != null && panel.activeSelf;

        void Awake() {
            if (openButton != null)
                openButton.onClick.AddListener(Toggle);
        }

        void OnDisable() {
            Close();
        }

        public void Toggle() {
            if (IsOpen)
                Close();
            else
                Open();
        }

        public void Open() {
            if (panel == null)
                BuildPanel();
            panel.SetActive(true);
            panel.transform.SetAsLastSibling();
            shownKeyframe = -1;
        }

        public void Close() {
            StopPreview();
            if (panel != null)
                panel.SetActive(false);
        }

        void Update() {
            if (!IsOpen)
                return;
            if (!built) {
                // The catalog loads on first use of the player
                if (Player.IsReady)
                    BuildOptions();
                else if (Player.CatalogError != null)
                    ShowError(Player.CatalogError);
                return;
            }
            if (scenesManager != null && (scenesManager.currentSceneId != shownKeyframe || scenesManager.Scenes.Count != shownCount))
                Refresh();
        }

        // --- Logic ---

        // Music from the current keyframe on: an id of the catalog, KeyframeMusicTimeline.Keep or Silence
        public void SetMusic(string musicId) {
            SceneData scene = scenesManager != null ? scenesManager.GetActiveScene() : null;
            if (scene == null)
                return;
            if ((scene.musicId ?? "") != musicId) {
                scene.musicId = musicId;
                scenesManager.MarkChanged();
            }
            if (musicId == KeyframeMusicTimeline.Keep || musicId == KeyframeMusicTimeline.Silence)
                StopPreview();
            else
                Preview(MusicSlot, musicId, loop: true);
            Refresh();
        }

        // Effect when the current keyframe starts: an id of the catalog, or empty
        public void SetFx(string fxId) {
            SceneData scene = scenesManager != null ? scenesManager.GetActiveScene() : null;
            if (scene == null)
                return;
            if ((scene.sfxId ?? "") != fxId) {
                scene.sfxId = fxId;
                scenesManager.MarkChanged();
            }
            if (!string.IsNullOrEmpty(fxId))
                Preview(FxSlot, fxId, loop: false);
            Refresh();
        }

        void Preview(int slot, string cueId, bool loop) {
            previewing = true;
            AppMidiMusic.StopAppMusic();
            Player.Play(slot, new MidiCue(cueId, loop, volume: 0.8f));
        }

        void StopPreview() {
            if (!previewing)
                return;
            previewing = false;
            Player.Stop(MusicSlot, 0.15f);
            Player.Stop(FxSlot, 0.15f);
        }

        // "Suena: Aventura (desde el cuadro 2)" for the current keyframe
        string StatusText() {
            if (scenesManager.GetActiveScene() == null)
                return "";
            List<KeyframeMusicTimeline.Keyframe> keyframes = new List<KeyframeMusicTimeline.Keyframe>();
            foreach (SceneData s in scenesManager.Scenes)
                keyframes.Add(new KeyframeMusicTimeline.Keyframe(s.duration, s.musicId, s.sfxId));
            KeyframeMusicTimeline timeline = new KeyframeMusicTimeline(keyframes);
            int index = scenesManager.currentSceneId - 1;
            string cue = timeline.MusicOf(index);
            if (cue == null)
                return "Sin música en este cuadro";
            int from = timeline.MusicStartOf(index) + 1;
            return "Suena: " + Title(cue) + (from == index + 1 ? "" : " (desde el cuadro " + from + ")");
        }

        static string Title(string cueId) {
            MusicItem item = Player.Catalog?.GetItem(cueId);
            return item != null && !string.IsNullOrEmpty(item.title) ? item.title : cueId;
        }

        void Refresh() {
            if (!built || scenesManager == null)
                return;
            shownKeyframe = scenesManager.currentSceneId;
            shownCount = scenesManager.Scenes.Count;
            SceneData scene = scenesManager.GetActiveScene();
            string music = scene?.musicId ?? "";
            string fx = scene?.sfxId ?? "";
            foreach ((string id, Button button) in musicButtons)
                SetSelected(button, id == music);
            foreach ((string id, Button button) in fxButtons)
                SetSelected(button, id == fx);
            if (status != null)
                status.text = StatusText();
        }

        void SetSelected(Button button, bool selected) {
            if (button.targetGraphic != null)
                button.targetGraphic.color = selected ? selectedColor : normalColor;
            TMP_Text label = button.GetComponentInChildren<TMP_Text>(true);
            if (label != null)
                label.color = selected ? selectedTextColor : normalTextColor;
        }

        bool HasTag(MusicItem item) {
            return string.IsNullOrEmpty(catalogTag) || (item.tags != null && item.tags.Contains(catalogTag));
        }

        // --- View ---

        // Panel over the area, with a close button and a vertical scroll for the options
        void BuildPanel() {
            RectTransform area = panelArea != null ? panelArea : (RectTransform)transform.parent;
            panel = NewChild("MusicPanel", area);
            Stretch((RectTransform)panel.transform, Vector2.zero, Vector2.zero);
            panel.AddComponent<Image>().color = panelColor;

            GameObject close = NewChild("Close", panel.transform);
            RectTransform closeRect = (RectTransform)close.transform;
            closeRect.anchorMin = closeRect.anchorMax = new Vector2(1, 1);
            closeRect.pivot = new Vector2(1, 1);
            closeRect.anchoredPosition = new Vector2(-8, -8);
            closeRect.sizeDelta = new Vector2(optionSize.y, optionSize.y);
            Image closeImage = close.AddComponent<Image>();
            closeImage.sprite = optionSprite;
            closeImage.type = Image.Type.Sliced;
            closeImage.color = selectedColor;
            Button closeButton = close.AddComponent<Button>();
            closeButton.targetGraphic = closeImage;
            closeButton.onClick.AddListener(Close);
            TMP_Text x = AddText(close.transform, "X", fontSize, FontStyles.Bold, selectedTextColor, font);
            Stretch(x.rectTransform, Vector2.zero, Vector2.zero);
            x.alignment = TextAlignmentOptions.Center;

            GameObject scroll = NewChild("Scroll", panel.transform);
            Stretch((RectTransform)scroll.transform, new Vector2(12, 8), new Vector2(-(optionSize.y + 16), -8));
            ScrollRect scrollRect = scroll.AddComponent<ScrollRect>();
            scrollRect.horizontal = false;
            scroll.AddComponent<RectMask2D>();

            GameObject contentGo = NewChild("Content", scroll.transform);
            content = (RectTransform)contentGo.transform;
            content.anchorMin = new Vector2(0, 1);
            content.anchorMax = new Vector2(1, 1);
            content.pivot = new Vector2(0.5f, 1);
            content.sizeDelta = Vector2.zero;
            VerticalLayoutGroup layout = contentGo.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 6;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            contentGo.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scrollRect.content = content;
            scrollRect.viewport = (RectTransform)scroll.transform;

            status = AddLabel("Cargando música...", fontSize, FontStyles.Italic, normalTextColor, font);
        }

        void BuildOptions() {
            built = true;
            for (int i = content.childCount - 1; i >= 0; i--)
                Destroy(content.GetChild(i).gameObject);
            musicButtons.Clear();
            fxButtons.Clear();

            MusicCatalog catalog = Player.Catalog;
            AddLabel("Música desde este cuadro", fontSize * 1.25f, FontStyles.Normal, titleColor, titleFont != null ? titleFont : font);
            status = AddLabel("", fontSize, FontStyles.Italic, normalTextColor, font);
            RectTransform musicGrid = AddGrid();
            AddOption(musicGrid, musicButtons, KeyframeMusicTimeline.Keep, "Sigue igual", SetMusic);
            AddOption(musicGrid, musicButtons, KeyframeMusicTimeline.Silence, "Silencio", SetMusic);
            foreach (MusicItem item in catalog.items) {
                if (item.IsLoop && HasTag(item))
                    AddOption(musicGrid, musicButtons, item.id, Title(item.id), SetMusic);
            }

            AddLabel("Efecto al empezar el cuadro", fontSize * 1.25f, FontStyles.Normal, titleColor, titleFont != null ? titleFont : font);
            RectTransform fxGrid = AddGrid();
            AddOption(fxGrid, fxButtons, "", "Ninguno", SetFx);
            foreach (MusicItem item in catalog.items) {
                if (!item.IsLoop && HasTag(item))
                    AddOption(fxGrid, fxButtons, item.id, Title(item.id), SetFx);
            }
            Refresh();
        }

        void ShowError(string error) {
            built = true;
            Debug.LogWarning("[StoryMusicSelector] " + error);
            if (status != null)
                status.text = "No se pudo cargar la música";
        }

        TMP_Text AddLabel(string text, float size, FontStyles style, Color color, TMP_FontAsset labelFont) {
            TMP_Text label = AddText(content, text, size, style, color, labelFont);
            label.gameObject.AddComponent<LayoutElement>().minHeight = size * 1.5f;
            return label;
        }

        TMP_Text AddText(Transform parent, string text, float size, FontStyles style, Color color, TMP_FontAsset textFont) {
            GameObject go = NewChild("Text", parent);
            TextMeshProUGUI label = go.AddComponent<TextMeshProUGUI>();
            if (textFont != null)
                label.font = textFont;
            label.text = text;
            label.fontSize = size;
            label.fontStyle = style;
            label.color = color;
            label.raycastTarget = false;
            return label;
        }

        RectTransform AddGrid() {
            GameObject go = NewChild("Options", content);
            GridLayoutGroup grid = go.AddComponent<GridLayoutGroup>();
            grid.cellSize = optionSize;
            grid.spacing = new Vector2(8, 8);
            return (RectTransform)go.transform;
        }

        void AddOption(RectTransform parent, List<(string, Button)> list, string id, string text, System.Action<string> onClick) {
            GameObject go = NewChild("Option " + (string.IsNullOrEmpty(id) ? "none" : id), parent);
            Image image = go.AddComponent<Image>();
            image.sprite = optionSprite;
            image.type = Image.Type.Sliced;
            Button button = go.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(() => onClick(id));

            TMP_Text label = AddText(go.transform, text, fontSize, FontStyles.Normal, normalTextColor, font);
            Stretch(label.rectTransform, new Vector2(6, 2), new Vector2(-6, -2));
            label.alignment = TextAlignmentOptions.Center;
            label.enableAutoSizing = true;
            label.fontSizeMin = fontSize * 0.6f;
            label.fontSizeMax = fontSize;
            list.Add((id, button));
        }

        static GameObject NewChild(string name, Transform parent) {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go;
        }

        static void Stretch(RectTransform rect, Vector2 offsetMin, Vector2 offsetMax) {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;
        }
    }
}
