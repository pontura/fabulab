using System;
using System.Collections;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UI;
using UI.MainApp;
using UnityEngine;
using UnityEngine.Scripting;
using Yaguar.FirebaseRest;

namespace WebEditor
{
    // The story editor in the page (?type=story): the page shows the lists of works to add, the name, saving and
    // deleting, and this build the story with its timeline and the tools of what is selected. The rules stay here
    // (StoryEditorScreen and the StoryMaker): the page draws what it is told.
    // To the page (WebEditorBridge):
    //   storyState        { protocol, id, name, isCopy, isPublic, canDelete, changed, hasBackground, usedCharacters,
    //                       balloons, replacing }
    //                     when it opens and after each change. replacing: "character" or "object" while the selected
    //                     one is replaced by the next one picked (null: none)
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
    public class StoryWebEditor : MonoBehaviour
    {
        // The web page and this build are published apart: it changes when the messages stop being compatible
        // (STORY_EDITOR_PROTOCOL in web/client/src/editor/storyEditor.ts)
        const int Protocol = 1;

        // The template of the build sends the commands to the GameObject with this name
        const string ObjectName = "WebEditorCommands";

        StoryEditorScreen editor;
        // The editor of a work is open
        bool full;

        // Call it before opening the story
        public static StoryWebEditor Create(StoryEditorScreen editor) {
            StoryWebEditor web = new GameObject(ObjectName).AddComponent<StoryWebEditor>();
            web.editor = editor;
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
        }

        // The story is shown again, or the editor of one of its works (a new character, the background...)
        void OnShowScreen(UIManager.screenType screen) {
            if (screen == UIManager.screenType.Home)
                return; // the editor closes (WebEditorController)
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
                        editor.WebTab(TabOf((string)command["tab"]));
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

        // The tabs of the story editor of the app (StoryEditorScreen.OnTabClicked)
        static int TabOf(string tab) {
            switch (tab) {
                case "backgrounds": return 0;
                case "characters": return 1;
                case "objects": return 2;
                case "balloons": return 3;
                default: return 4;
            }
        }

        // Also when it opens (WebEditorController)
        public void SendState() {
            WebEditorBridge.Notify("storyState", JsonConvert.SerializeObject(new {
                protocol = Protocol,
                id = editor.StoryId ?? "",
                name = editor.StoryName ?? "",
                isCopy = editor.IsCopy,
                isPublic = editor.IsPublic,
                canDelete = editor.CanDelete,
                changed = editor.HasChanges,
                hasBackground = editor.HasBackground,
                usedCharacters = editor.UsedCharacters(),
                balloons = StoryEditorScreen.BalloonTypes(),
                replacing = editor.WebReplacing
            }));
        }
    }
}
