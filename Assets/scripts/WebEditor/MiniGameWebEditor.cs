using System;
using System.Collections;
using System.Collections.Generic;
using MiniGames.Editing;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Scripting;
using Yaguar.FirebaseRest;

namespace WebEditor
{
    // The minigame editor is in the page (?type=minigame): it shows the parts, the backgrounds, the stories and the
    // settings, and this build only the preview. The works are made here: their editors take the whole page. The
    // rules stay here (MiniGameEditorScreen and the mechanics): the page draws what it is told, and every change comes
    // back as it was kept.
    // To the page (WebEditorBridge):
    //   minigameDescription  { protocol, id, name, isCopy, isPublic, ownerId, changed, settings, parts, backgrounds,
    //                          parallax, stories }
    //                        when it opens, when the values of the original of Fabulab arrive, and when it was saved
    //   minigameValues       { values: { <setting id>: <value> }, works: { <part id>: { kind, id } or null }, parallax,
    //                          changed }
    //                        after each change. changed: there is something not saved
    //   minigameThumb        { image }   the thumbnail just taken, as a data URL (null: it could not be taken)
    //   minigameSaved        { ok }      the answer of save. The description of what was saved goes before it
    //   minigameView         { full }   full: the editor of a work is open, it needs the whole page. Else, the preview
    //   minigameWorkSaved    { id }     a work made there is completely saved: the page has to read the works again
    //   minigameWorkRefreshed { changed }  the answer of a refresh: the work had changed (the minigame shows the new
    //                          one, not saved yet), or its copy was already the same
    // From the page (the template sends them to Run as JSON):
    //   { type: "set", id: <setting id>, value }
    //   { type: "setPart", id: <part id>, kind: "character" | "object" | "background" | "story", work: <its id> }
    //                                                                    without work: the part is left empty
    //   { type: "openPart", id: <part id>, action: "create" | "edit" | "duplicate" | "refresh", kind }
    //                                                                    opens the editor of its work. kind: to create.
    //                                                                    refresh: its copy is replaced by the work as
    //                                                                    it is now (not a story), then
    //                                                                    minigameWorkRefreshed
    //   { type: "addParallax", work }
    //   { type: "removeParallax", index, work }
    //   { type: "openParallax", index, work, action }
    //   { type: "takeThumbnail" }                                        from what the preview shows now
    //   { type: "useSplashThumbnail" }                                   the picture of its splash story
    //   { type: "save", name, isPublic }                                 one of another artist is saved as a copy
    //   { type: "restart" }                                              plays the preview from the start
    //   { story: true, ... }   while a story of the minigame is made or edited: a command of the story editor
    //                          (StoryWebEditor). Meanwhile its messages (storyState...) come too
    public class MiniGameWebEditor : MonoBehaviour
    {
        // The web page and this build are published apart: it changes when the messages stop being compatible
        // (MINIGAME_EDITOR_PROTOCOL in web/client/src/editor/minigameEditor.ts)
        const int Protocol = 2;

        // The template of the build sends the commands to the GameObject with this name
        const string ObjectName = "WebEditorCommands";

        MiniGameEditorScreen editor;
        // The story of the minigame being made or edited. null: none
        StoryWebEditor story;

        // Call it before opening the minigame
        public static void Create(MiniGameEditorScreen editor) {
            MiniGameWebEditor web = new GameObject(ObjectName).AddComponent<MiniGameWebEditor>();
            web.editor = editor;
            editor.OnDescribed += web.SendDescription;
            editor.OnWorkEditorOpened += web.OnWorkEditorOpened;
            editor.OnWorkEditorClosed += web.OnWorkEditorClosed;
            editor.OnWorkRefreshed += web.OnWorkRefreshed;
            editor.OnThumbnailTaken += web.SendThumbnail;
            editor.OnSaved += web.OnSaved;
            editor.OnFailed += web.OnSaveFailed;
            // While the focus is in the settings of the page, the preview goes on (else the browser pauses Unity)
            Application.runInBackground = true;
        }

        void OnDestroy() {
            if (editor == null) return;
            editor.OnDescribed -= SendDescription;
            editor.OnWorkEditorOpened -= OnWorkEditorOpened;
            editor.OnWorkEditorClosed -= OnWorkEditorClosed;
            editor.OnWorkRefreshed -= OnWorkRefreshed;
            editor.OnThumbnailTaken -= SendThumbnail;
            editor.OnSaved -= OnSaved;
            editor.OnFailed -= OnSaveFailed;
        }

        void SendThumbnail(Texture2D thumb) {
            string image = thumb != null ? "data:image/jpeg;base64," + Convert.ToBase64String(thumb.EncodeToJPG()) : null;
            WebEditorBridge.Notify("minigameThumb", JsonConvert.SerializeObject(new { image }));
        }

        void OnSaved(MiniGames.MiniGameMetaData saved) {
            // It may have changed: a copy has its own id, and its stories may be new ones
            SendDescription();
            StartCoroutine(SendSaveDone());
        }

        // The page may be closed as soon as it is told: every write has to be done
        IEnumerator SendSaveDone() {
            yield return WaitForWrites();
            SendSaveResult(true);
        }

        void OnSaveFailed(string message) => SendSaveResult(false);

        static void SendSaveResult(bool ok) {
            WebEditorBridge.Notify("minigameSaved", JsonConvert.SerializeObject(new { ok }));
        }

        void OnWorkEditorOpened() {
            SendView(full: true);
            // The story editor is in the page too
            if (MiniGameCreation.IsCreating(MiniGameOptionKind.Story) && story == null) {
                UI.MainApp.StoryEditorScreen storyEditor = FindFirstObjectByType<UI.MainApp.StoryEditorScreen>(FindObjectsInactive.Include);
                if (storyEditor != null)
                    story = StoryWebEditor.CreateForMiniGame(storyEditor);
                else
                    Debug.LogError("[MiniGameWebEditor] The scene has no StoryEditorScreen");
            }
        }

        void OnWorkRefreshed(bool changed) {
            SendValues();
            WebEditorBridge.Notify("minigameWorkRefreshed", JsonConvert.SerializeObject(new { changed }));
        }

        void OnWorkEditorClosed(string savedId) {
            if (story != null) {
                Destroy(story.gameObject);
                story = null;
            }
            SendView(full: false);
            SendValues();
            if (!string.IsNullOrEmpty(savedId))
                StartCoroutine(SendWorkSaved(savedId));
        }

        static void SendView(bool full) {
            WebEditorBridge.Notify("minigameView", JsonConvert.SerializeObject(new { full }));
        }

        // Seconds the saves still going are waited for, at most
        const float MaxSaveWait = 30;

        // The app goes back before the name and the picture are written: the page would not find them yet
        static IEnumerator WaitForWrites() {
            float end = Time.realtimeSinceStartup + MaxSaveWait;
            while (FirebaseRestHttp.HasPendingWrites && Time.realtimeSinceStartup < end)
                yield return null;
        }

        IEnumerator SendWorkSaved(string id) {
            yield return WaitForWrites();
            WebEditorBridge.Notify("minigameWorkSaved", JsonConvert.SerializeObject(new { id }));
        }

        // Called by the page (SendMessage): only by its name, so it is kept in the build
        [Preserve]
        public void Run(string json) {
            try {
                JObject command = JObject.Parse(json);
                if ((bool?)command["story"] ?? false) {
                    if (story != null)
                        story.Run(json);
                    else
                        Debug.LogWarning("[MiniGameWebEditor] No story open: " + json);
                    return;
                }
                string type = (string)command["type"];
                string id = (string)command["id"];
                string work = (string)command["work"];
                bool done;
                switch (type) {
                    case "set":
                        done = editor.SetSetting(id, (string)command["value"] ?? "");
                        break;
                    case "setPart":
                        done = editor.SetPart(id, work, (string)command["kind"] == "object");
                        break;
                    case "openPart":
                        done = editor.OpenPartWork(id, ActionOf(command), (string)command["kind"] == "object");
                        break;
                    case "openParallax":
                        done = editor.OpenParallaxWork((int?)command["index"] ?? -1, work, ActionOf(command));
                        break;
                    case "addParallax":
                        done = editor.AddParallaxObject(work);
                        break;
                    case "removeParallax":
                        done = editor.RemoveParallaxObject((int)command["index"], work);
                        break;
                    case "takeThumbnail":
                        editor.TakeThumbnail();
                        return;
                    case "useSplashThumbnail":
                        editor.UseSplashThumbnail();
                        return;
                    case "save":
                        // Already being saved: that one answers
                        editor.Save((string)command["name"], (bool)command["isPublic"]);
                        return;
                    case "restart":
                        editor.RestartPreview();
                        return;
                    default:
                        Debug.LogWarning("[MiniGameWebEditor] Unknown command: " + type);
                        return;
                }
                if (!done)
                    Debug.LogWarning("[MiniGameWebEditor] Nothing to change: " + json);
                // Also when nothing changed: the page shows everything as it was kept
                SendValues();
            } catch (Exception e) {
                Debug.LogError("[MiniGameWebEditor] Command failed: " + json + " " + e);
            }
        }

        static MiniGameEditorScreen.WorkAction ActionOf(JObject command) {
            return (MiniGameEditorScreen.WorkAction)Enum.Parse(typeof(MiniGameEditorScreen.WorkAction), (string)command["action"]);
        }

        void SendDescription() {
            WebEditorBridge.Notify("minigameDescription", JsonConvert.SerializeObject(new {
                protocol = Protocol,
                id = editor.MiniGameId,
                name = editor.MiniGameName,
                isCopy = editor.IsCopy,
                isPublic = editor.IsPublic,
                ownerId = editor.OwnerId,
                changed = editor.HasChanges,
                settings = editor.DescribeSettings(),
                parts = editor.DescribeParts(MiniGameEditorScreen.PartGroup.part),
                backgrounds = editor.DescribeParts(MiniGameEditorScreen.PartGroup.background),
                parallax = editor.ParallaxObjects(),
                stories = editor.DescribeParts(MiniGameEditorScreen.PartGroup.story)
            }));
        }

        void SendValues() {
            Dictionary<string, MiniGameEditorScreen.WorkReference> works = new Dictionary<string, MiniGameEditorScreen.WorkReference>();
            foreach (MiniGameEditorScreen.PartGroup group in MiniGameEditorScreen.PartGroups)
                foreach (MiniGameEditorScreen.PartDescription part in editor.DescribeParts(group))
                    works[part.id] = part.work;
            WebEditorBridge.Notify("minigameValues", JsonConvert.SerializeObject(new {
                values = editor.SettingValues(),
                works,
                parallax = editor.ParallaxObjects(),
                changed = editor.HasChanges
            }));
        }
    }
}
