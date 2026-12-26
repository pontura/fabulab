using System;
using System.Collections;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UI;
using UI.MainApp;
using UnityEngine;
using UnityEngine.Scripting;
using Yaguar.FirebaseRest;

namespace WebEditor
{
    // The story editor in the page (?type=story, and a story made or edited from the minigame editor: CreateForMiniGame):
    // the page shows the lists of works to add, the name, saving and
    // deleting, and this build the story with its timeline and the tools of what is selected. The rules stay here
    // (StoryEditorScreen and the StoryMaker): the page draws what it is told.
    // To the page (WebEditorBridge):
    //   storyOptions      { anims, expressions, fonts, colors, lightings, cameras, minDuration, maxDuration,
    //                       maxKeyframes }
    //                     once, before the first state: what the tools offer. anims / expressions: { id, label };
    //                     fonts: { id, label, file } (file: of public/fonts/story in the page); colors: { value,
    //                     label, color }; lightings: { id, steps } (steps: "#rrggbbaa" from darker to lighter);
    //                     cameras: the names of the zooms
    //   storyState        { protocol, id, name, isCopy, isPublic, canDelete, changed, hasBackground, ownBackground,
    //                       balloons, replacing, selected }
    //                     when it opens and after each change. replacing: "character" or "object" while the selected
    //                     one is replaced by the next one picked (null: none). selected: the one whose tools are shown
    //                     (null: none) { kind: "character" | "object" | "balloon", itemName, workId, flipped, anim,
    //                     expression, text, fontId, bgColor, fontColor, focusText }.
    //                     film: { keyframes (their seconds), active (1 based), playing, transition, lightingId,
    //                     lightingValue, camera (index of the zoom), cameraTween, cameraEditing }
    //   storyTime         { time }   while playing, a few times a second: the seconds played
    //   storyView         { full }   full: the editor of a work is open, it needs the whole page. Else, the story
    //   storyWorksChanged {}         back from the editor of a work, saved or not: the page reads the works again
    //   storySaved        { ok }     the answer of save. The state goes before it
    // From the page (the template sends them to Run as JSON):
    //   { type: "tab", tab: "backgrounds" | "characters" | "objects" | "balloons" }
    //   { type: "choose", kind: "character" | "object" | "background" | "balloon", id }
    //                                                       added to the active keyframe, or in place of the one replaced
    //   { type: "create", kind: "character" | "object" | "background" }
    //   { type: "cancelReplace" }
    //   { type: "save", name, isPublic }                    one of another artist is saved as a new story of the artist
    //   { type: "delete" }                                  asked in the page first. Then the editor closes
    //   { type: "leave" }                                   from the minigame editor: back to it (asked in the page first
    //                                                       if it has changes). Saving goes back to it too
    //   Tools of the selected one:
    //   { type: "anim" | "expression", id }                 a character
    //   { type: "flip" | "edit" | "replace" | "remove" | "deselect" }
    //   { type: "duplicate" }                               a copy beside it, selected (not a background)
    //   { type: "front" | "back" }                          in front of / behind every other character and object
    //   { type: "scale", up }  { type: "rotate", left }
    //   { type: "text", text }  { type: "font", id }  { type: "colors", bg, font }   a balloon
    //   The film:
    //   { type: "play", play, fromStart }  { type: "goto", keyframe }  { type: "addKeyframe" }  { type: "deleteKeyframe" }
    //   { type: "duration", seconds }  { type: "transition", on }  { type: "lighting", id }  { type: "lightingValue", value }
    //   { type: "camera", open }  { type: "cameraZoom", index }  { type: "cameraTween", on }  { type: "editBackground" }
    //   { type: "duplicateBackground" }                     a copy of an own background, used in the active keyframe
    public class StoryWebEditor : MonoBehaviour
    {
        // The web page and this build are published apart: it changes when the messages stop being compatible
        // (STORY_EDITOR_PROTOCOL in web/client/src/editor/storyEditor.ts)
        const int Protocol = 2;

        // The template of the build sends the commands to the GameObject with this name
        const string ObjectName = "WebEditorCommands";

        StoryEditorScreen editor;
        // The editor of a work is open
        bool full;
        // Opened from the minigame editor, that passes it the commands of its page (MiniGameWebEditor)
        bool forMiniGame;

        // Call it before opening the story
        public static StoryWebEditor Create(StoryEditorScreen editor) {
            return Create(editor, ObjectName, false);
        }

        // A story made or edited from the minigame editor: destroyed when it goes back there. Not named as the object
        // the page sends its commands to: that one is the MiniGameWebEditor
        public static StoryWebEditor CreateForMiniGame(StoryEditorScreen editor) {
            StoryWebEditor web = Create(editor, "StoryWebEditor", true);
            // The story may be shown already (an existing one): the page is told at once. Once loaded, again
            web.OnChanged();
            return web;
        }

        static StoryWebEditor Create(StoryEditorScreen editor, string objectName, bool forMiniGame) {
            StoryWebEditor web = new GameObject(objectName).AddComponent<StoryWebEditor>();
            web.editor = editor;
            web.forMiniGame = forMiniGame;
            editor.UseWebEditor();
            editor.OnWebChanged += web.OnChanged;
            editor.OnWebSaved += web.OnSaved;
            Events.ShowScreen += web.OnShowScreen;
            // While the focus is in the page, the story goes on playing (else the browser pauses Unity)
            Application.runInBackground = true;
            return web;
        }

        void OnDestroy() {
            Events.ShowScreen -= OnShowScreen;
            if (editor == null) return;
            editor.OnWebChanged -= OnChanged;
            editor.OnWebSaved -= OnSaved;
        }

        // Several changes in one frame are sent once, at its end
        bool stateQueued;

        void OnChanged() {
            if (stateQueued || !isActiveAndEnabled)
                return;
            stateQueued = true;
            StartCoroutine(SendStateAtEndOfFrame());
        }

        IEnumerator SendStateAtEndOfFrame() {
            yield return new WaitForEndOfFrame();
            stateQueued = false;
            SendState();
        }

        void OnSaved(bool ok) {
            SendState();
            StartCoroutine(SendSaveDone(ok));
        }

        // The page may be closed as soon as it is told: every write has to be done
        IEnumerator SendSaveDone(bool ok) {
            if (ok)
                yield return WaitForWrites();
            WebEditorBridge.Notify("storySaved", JsonConvert.SerializeObject(new { ok }));
            // As the editors of the other works of a minigame: once saved, back to the minigame, that uses it
            if (ok && forMiniGame)
                editor.WebLeave();
        }

        // The story is shown again, or the editor of one of its works (a new character, the background...)
        void OnShowScreen(UIManager.screenType screen) {
            // The editor closes (WebEditorController), or goes back to the minigame (and this one is destroyed)
            if (screen == UIManager.screenType.Home || screen == UIManager.screenType.MiniGameEditor)
                return;
            // From the minigame editor nothing tells the page when the story opens: its first state does
            if (forMiniGame && screen == UIManager.screenType.StoryMaker)
                OnChanged();
            bool nowFull = screen != UIManager.screenType.StoryMaker;
            if (!nowFull)
                StartCoroutine(HideBackButton());
            if (nowFull == full)
                return;
            full = nowFull;
            WebEditorBridge.Notify("storyView", JsonConvert.SerializeObject(new { full }));
            if (!full)
                StartCoroutine(SendWorksChanged());
        }

        // The page closes the story: the back button of the app is left only for the editors of its works. After
        // the app shows it (UIManager.OnShowScreen, another listener of the same event)
        IEnumerator HideBackButton() {
            yield return null;
            if (!full && UIManager.Instance != null && UIManager.Instance.backBtn != null)
                UIManager.Instance.backBtn.SetActive(false);
        }

        // Seconds the saves still going are waited for, at most
        const float MaxSaveWait = 30;

        // The name and the picture of a work just saved are written after the app goes back: the page would not find
        // them yet
        static IEnumerator WaitForWrites() {
            float end = Time.realtimeSinceStartup + MaxSaveWait;
            while (FirebaseRestHttp.HasPendingWrites && Time.realtimeSinceStartup < end)
                yield return null;
        }

        IEnumerator SendWorksChanged() {
            yield return WaitForWrites();
            WebEditorBridge.Notify("storyWorksChanged", "{}");
        }

        // Called by the page (SendMessage): only by its name, so it is kept in the build
        [Preserve]
        public void Run(string json) {
            try {
                JObject command = JObject.Parse(json);
                string type = (string)command["type"];
                string kind = (string)command["kind"];
                bool done = true;
                switch (type) {
                    case "tab":
                        editor.WebTab();
                        break;
                    case "choose":
                        done = editor.WebChoose(kind, (string)command["id"]);
                        break;
                    case "create":
                        done = editor.WebCreate(kind);
                        break;
                    case "cancelReplace":
                        editor.WebCancelReplace();
                        break;
                    case "save":
                        editor.WebSave((string)command["name"], (bool?)command["isPublic"] ?? false);
                        return;
                    case "delete":
                        editor.WebDelete();
                        return;
                    case "leave":
                        if (forMiniGame)
                            editor.WebLeave();
                        return;
                    case "anim":
                    case "expression":
                    case "font":
                        done = editor.WebSelectionCommand(type, (string)command["id"], false);
                        break;
                    case "flip":
                    case "duplicate":
                    case "front":
                    case "back":
                    case "edit":
                    case "replace":
                    case "remove":
                    case "deselect":
                        done = editor.WebSelectionCommand(type, null, false);
                        break;
                    case "scale":
                        done = editor.WebSelectionCommand(type, null, (bool?)command["up"] ?? true);
                        break;
                    case "rotate":
                        done = editor.WebSelectionCommand(type, null, (bool?)command["left"] ?? true);
                        break;
                    case "text":
                        done = editor.WebSelectionCommand(type, (string)command["text"] ?? "", false);
                        break;
                    case "colors":
                        done = editor.WebBalloonColors((string)command["bg"], (string)command["font"]);
                        break;
                    case "play":
                        editor.WebPlay((bool?)command["play"] ?? false, (bool?)command["fromStart"] ?? false);
                        break;
                    case "goto":
                        done = editor.WebGoTo((int?)command["keyframe"] ?? 0);
                        break;
                    case "addKeyframe":
                        done = editor.WebAddKeyframe();
                        break;
                    case "deleteKeyframe":
                        done = editor.WebDeleteKeyframe();
                        break;
                    case "duration":
                        done = editor.WebSetDuration((float?)command["seconds"] ?? 0);
                        break;
                    case "transition":
                        done = editor.WebSetTransition((bool?)command["on"] ?? false);
                        break;
                    case "lighting":
                        done = editor.WebSetLighting((string)command["id"]);
                        break;
                    case "lightingValue":
                        done = editor.WebSetLightingValue((int?)command["value"] ?? 0);
                        break;
                    case "camera":
                        if ((bool?)command["open"] ?? false)
                            done = editor.WebCameraOpen();
                        else
                            editor.WebCameraClose();
                        break;
                    case "cameraZoom":
                        done = editor.WebCameraZoom((int?)command["index"] ?? -1);
                        break;
                    case "cameraTween":
                        done = editor.WebCameraTween((bool?)command["on"] ?? false);
                        break;
                    case "editBackground":
                        editor.EditBackground();
                        break;
                    case "duplicateBackground":
                        editor.DuplicateBackground();
                        break;
                    default:
                        Debug.LogWarning("[StoryWebEditor] Unknown command: " + type);
                        return;
                }
                if (!done)
                    Debug.LogWarning("[StoryWebEditor] Nothing done: " + json);
                // Also when nothing changed: the page shows everything as it is
                OnChanged();
            } catch (Exception e) {
                Debug.LogError("[StoryWebEditor] Command failed: " + json + " " + e);
            }
        }

        bool optionsSent;

        // Also when it opens (WebEditorController)
        public void SendState() {
            if (!optionsSent) {
                optionsSent = true;
                SendOptions();
            }
            WebEditorBridge.Notify("storyState", JsonConvert.SerializeObject(new {
                protocol = Protocol,
                id = editor.StoryId ?? "",
                name = editor.StoryName ?? "",
                isCopy = editor.IsCopy,
                isPublic = editor.IsPublic,
                canDelete = editor.CanDelete,
                changed = editor.HasChanges,
                hasBackground = editor.HasBackground,
                ownBackground = editor.OwnBackground,
                balloons = StoryEditorScreen.BalloonTypes(),
                replacing = editor.WebReplacing,
                selected = DescribeSelected(),
                film = DescribeFilm()
            }));
        }

        object DescribeFilm() {
            return new {
                keyframes = editor.KeyframeDurations(),
                active = editor.ActiveKeyframe,
                playing = editor.IsPlaying,
                transition = editor.Transition,
                lightingId = editor.LightingId,
                lightingValue = editor.LightingValue,
                camera = editor.CameraIndex,
                cameraTween = editor.CameraTween,
                cameraEditing = editor.WebCameraEditing
            };
        }

        // The page is told when the playback moves to another keyframe, starts or stops, and the time played
        int lastKeyframe;
        bool lastPlaying;
        float nextTime;
        // Seconds between the times sent while playing
        const float TimeInterval = 0.1f;

        void Update() {
            if (editor == null || full || !optionsSent)
                return;
            bool playing = editor.IsPlaying;
            if (editor.ActiveKeyframe != lastKeyframe || playing != lastPlaying) {
                lastKeyframe = editor.ActiveKeyframe;
                lastPlaying = playing;
                OnChanged();
            }
            if (playing && Time.unscaledTime >= nextTime) {
                nextTime = Time.unscaledTime + TimeInterval;
                WebEditorBridge.Notify("storyTime", JsonConvert.SerializeObject(new { time = editor.PlaybackTimer }));
            }
        }

        object DescribeSelected() {
            SOData data = editor.WebSelected;
            if (data == null)
                return null;
            SOAvatarData avatar = data as SOAvatarData;
            SOWordBalloonData balloon = data as SOWordBalloonData;
            return new {
                kind = avatar != null ? "character" : balloon != null ? "balloon" : "object",
                itemName = data.itemName ?? "",
                // The character or object (a balloon: its kind)
                workId = data.id ?? "",
                flipped = data.goLeft,
                // Without an action of its own, the walk or run it does by itself moving to the next keyframe
                anim = avatar != null ? editor.ShownAnim(avatar) : null,
                expression = avatar != null ? avatar.emoji : null,
                text = balloon != null ? balloon.inputValue ?? "" : null,
                fontId = balloon != null ? balloon.fontId : 0,
                bgColor = balloon != null ? balloon.bgColor ?? "" : null,
                fontColor = balloon != null ? balloon.fontColor ?? "" : null,
                focusText = editor.WebFocusText
            };
        }

        // What the tools of the selected one offer: they do not change while the editor is open
        void SendOptions() {
            List<object> anims = new List<object>();
            foreach (CharacterAnimsManager.AnimData anim in Data.Instance.characterAnimsManager.all)
                if (anim.clip != null)
                    anims.Add(new { id = anim.clip.name, label = anim.name });
            List<object> expressions = new List<object>();
            foreach (CharacterAnimsManager.EmojiData emoji in Data.Instance.characterAnimsManager.emojis)
                if (emoji.clip != null)
                    expressions.Add(new { id = emoji.clip.name, label = emoji.name });
            List<object> fonts = new List<object>();
            Yaguar.StoryMaker.Editor.FontAssets fontAssets = Yaguar.StoryMaker.Editor.Scenario.Instance != null
                ? Yaguar.StoryMaker.Editor.Scenario.Instance.sceneObjectsManager.FontAssets : null;
            if (fontAssets != null)
                foreach (Yaguar.StoryMaker.Editor.Fonts font in fontAssets.fonts)
                    if (font.fontAsset != null)
                        fonts.Add(new {
                            id = font.Id,
                            label = font.fontAsset.faceInfo.familyName,
                            // The asset is named as its file: "Boogaloo-Regular SDF" is Boogaloo-Regular.ttf
                            file = font.fontAsset.name.Replace(" SDF", "") + ".ttf"
                        });
            List<object> lightings = new List<object>();
            if (Yaguar.StoryMaker.Editor.Scenario.Instance != null)
                foreach (Yaguar.StoryMaker.Editor.BgLigthtingPalette palette in
                         Yaguar.StoryMaker.Editor.Scenario.Instance.sceneObjectsManager.BackgroundLighting.LightingPalettes) {
                    List<string> steps = new List<string>();
                    foreach (Color color in palette.StepColors)
                        steps.Add("#" + ColorUtility.ToHtmlStringRGBA(color));
                    lightings.Add(new { id = palette.Id, steps });
                }
            WebEditorBridge.Notify("storyOptions", JsonConvert.SerializeObject(new {
                anims,
                expressions,
                fonts,
                colors = MiniGames.Editing.MiniGameEditorScreen.ColorOptionsOf(UIPaletteColors.DefaultLabel),
                lightings,
                cameras = StoryEditorScreen.CameraNames(),
                minDuration = editor.MinDuration,
                maxDuration = editor.MaxDuration,
                maxKeyframes = editor.MaxKeyframes
            }));
        }
    }
}
