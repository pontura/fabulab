using System;
using System.Collections;
using System.Collections.Generic;
using BoardItems.BoardData;
using MiniGames;
using MiniGames.Editing;
using Newtonsoft.Json;
using UI;
using UI.MainApp;
using UnityEngine;
using Yaguar.Auth;
using Yaguar.FirebaseRest;
using Yaguar.StoryMaker.Editor;

namespace WebEditor
{
    // Entry point of the scene Editor (Unity WebGL opened by web/client in /editor). Instead of the home of the
    // app it opens one editor, given by the page URL:
    //   ?type=story|character|object|background        what to edit. The story editor is in the page, this build shows
    //                                                    the story and its timeline (StoryWebEditor)
    //   &id=<id>                                         edit that work of the user; without id, create a new one
    //   ?type=minigame&id=<id>                           edit that minigame: the editor is in the page, this build shows
    //                                                    the preview (MiniGameWebEditor)
    //   ?type=storygame&id=<game id>                     play a story game (games/{id}, ex: como_termina)
    //   ?type=profilephoto&id=<character id>             make the profile photo from that character of the user (as
    //                                                    its picture button) and close: the page keeps it hidden
    //   ?type=characterview&id=<character id>            show any character alone (no UI), with its background,
    //                                                    playing random animations and expressions until the page
    //                                                    closes it
    //   ?game=<minigame id or mechanic>                  play a minigame: WebMiniGamesController takes over (the
    //                                                    minigames are played in this same build)
    // The user is the one signed in in the web page (FirebaseRestHostSession). When the app goes back to its home
    // (back button, or after saving) the editor is over and the page is told so.
    // Messages to the page (WebEditorBridge): loading, opened, closed, error
    public class WebEditorController : MonoBehaviour
    {
        // playminigame: only to test in the Unity editor (the web asks for it with ?game=)
        // profilephoto: makes the profile photo from a character of the user, with no one pressing anything, and closes
        // characterview: shows a character alone, with no UI, playing random animations and expressions
        public enum WorkType { story, character, @object, background, minigame, storygame, playminigame, profilephoto, characterview }

        [Tooltip("Used when the URL has no type (to test in the Unity editor). Play Minigame: plays Default Id " +
                 "(ex: shooter, or the id of a saved minigame) as the web does with ?game=")]
        [SerializeField] WorkType defaultType = WorkType.character;
        [Tooltip("Used when the URL has no type (to test in the Unity editor). Empty: create a new one")]
        [SerializeField] string defaultId;

        WorkType type;
        string id;
        bool opened;
        bool closed;

        void Awake() {
            Events.ShowScreen += OnShowScreen;
            MiniGamesData.OnError += OnDataError;
        }

        // The editor is shown: an error of its data (ex: a save that fails) no longer closes it, its changes would be
        // lost. The editor tells it
        bool editorShown;

        // Only while opening a minigame to edit (the minigame player has its own)
        void OnDataError(Exception e) {
            if (enabled && type == WorkType.minigame && !editorShown && !closed)
                Fail(e.GetType().Name + ": " + e.Message);
        }

        void Start() {
            string typeParam = GetUrlParameter("type");
            // The minigames are played in this build too
            string game = GetUrlParameter("game");
            if (game != null) {
                PlayMiniGame(game);
                return;
            }
#if UNITY_EDITOR
            // Only to test in the Unity editor: a build never plays a minigame unless the page asks for it
            if (string.IsNullOrEmpty(typeParam) && defaultType == WorkType.playminigame) {
                PlayMiniGame(defaultId ?? "");
                return;
            }
#endif
            Debug.Log("[WebEditor] Start type=" + (typeParam ?? "(none)") + " at " + Elapsed + " url=" + Application.absoluteURL);
            if (string.IsNullOrEmpty(typeParam)) {
                type = defaultType;
                id = defaultId;
            } else {
                if (!Enum.TryParse(typeParam, true, out type)) {
                    Fail("Unknown type: " + typeParam);
                    return;
                }
                id = GetUrlParameter("id");
                if (type == WorkType.playminigame) {
                    PlayMiniGame(id ?? "");
                    return;
                }
            }

            // Only the story editor, the story games and the minigame editor (its cutscenes are stories) use the
            // stories: the others do not wait for all of them to load before opening
            UIManager.HomeNeedsStories = type == WorkType.story || type == WorkType.storygame || type == WorkType.minigame;

            if (FirebaseAuthManager.Instance != null)
                FirebaseAuthManager.Instance.OnSignedOut += OnSignedOut;
            WebEditorBridge.Notify("loading", Payload());
        }

        // Seconds since Unity started, for the log of how long each step takes
        static string Elapsed => Time.realtimeSinceStartup.ToString("0.00") + "s";

        void NotifyOpened() {
            editorShown = true;
            Debug.Log("[WebEditor] Opened " + type + " at " + Elapsed);
            WebEditorBridge.Notify("opened", Payload());
            if (type == WorkType.character || type == WorkType.@object || type == WorkType.background)
                StartCoroutine(KeepLoadingOff());
        }

        // Seconds after opening a character, object or background in which a loading left on is turned off
        const float LoadingGuardTime = 15;

        // The loading of the app (LoadingPanel) is turned on and off by the loads of the app: on when signed in
        // (LoginManager.OnLogged), off when the home has its works (ThumbsScreen). In the web build they may come in
        // another order, and the last one to arrive is an "on" that nothing turns off: the loading covers the editor
        // for ever. A character, object or background already open shows no loading, except while it is saved
        IEnumerator KeepLoadingOff() {
            bool loadingOn = true; // as it may be now
            Action<bool> onLoading = isOn => loadingOn = isOn;
            Events.OnLoading += onLoading;
            float waited = 0;
            while (waited < LoadingGuardTime && !closed) {
                if (loadingOn && !FirebaseRestHttp.HasPendingWrites) {
                    Debug.Log("[WebEditor] Loading left on after opening: turned off");
                    Events.OnLoading(false);
                }
                yield return new WaitForSecondsRealtime(0.5f);
                waited += 0.5f;
            }
            Events.OnLoading -= onLoading;
        }

        // Not an editor: the minigames take over (their own messages to the page, WebMiniGamesBridge)
        void PlayMiniGame(string game) {
            Debug.Log("[WebEditor] Playing minigame: " + game);
            Events.ShowScreen -= OnShowScreen;
            WebMiniGames.WebMiniGamesController player = gameObject.AddComponent<WebMiniGames.WebMiniGamesController>();
            player.Asked = game;
            enabled = false;
        }

        void OnDestroy() {
            Events.ShowScreen -= OnShowScreen;
            MiniGamesData.OnError -= OnDataError;
            if (FirebaseAuthManager.Instance != null)
                FirebaseAuthManager.Instance.OnSignedOut -= OnSignedOut;
        }

        // The app shows its home once the user data is loaded (UIManager.Init), and again when an editor is left
        void OnShowScreen(UIManager.screenType screen) {
            if (screen != UIManager.screenType.Home || closed)
                return;
            // A story or background made from the minigame editor was left: it goes back to the minigame editor
            if (MiniGameCreation.IsActive)
                return;
            if (!opened) {
                opened = true;
                Debug.Log("[WebEditor] Home shown at " + Elapsed);
                // The other listeners of this event are still showing the home
                StartCoroutine(OpenNextFrame());
            } else {
                closed = true;
                StartCoroutine(NotifyClosedWhenSaved());
            }
        }

        // Seconds the saves still going are waited for, at most
        const float MaxSaveWait = 30;

        // The page removes this player once it is told "closed": the saves still going (the metadata, the copies and
        // the picture of a story are written after it says it is saved) would be lost. They are waited for first
        IEnumerator NotifyClosedWhenSaved() {
            float waited = 0;
            bool waiting = FirebaseRestHttp.HasPendingWrites;
            if (waiting)
                Events.OnLoading(true);
            while (FirebaseRestHttp.HasPendingWrites && waited < MaxSaveWait) {
                yield return null;
                waited += Time.unscaledDeltaTime;
            }
            if (FirebaseRestHttp.HasPendingWrites)
                Debug.LogWarning("[WebEditor] Closing with saves still going after " + MaxSaveWait + "s");
            if (waiting)
                Events.OnLoading(false);
            WebEditorBridge.Notify("closed", Payload());
        }

        void OnSignedOut() {
            if (!opened)
                Fail("No signed in user");
        }

        IEnumerator OpenNextFrame() {
            yield return null;
            if (type == WorkType.minigame) {
                OpenMiniGame();
                yield break;
            }
            if (type == WorkType.storygame) {
                yield return OpenStoryGame();
                yield break;
            }
            if (type == WorkType.profilephoto) {
                yield return TakeProfilePhoto();
                yield break;
            }
            if (type == WorkType.characterview) {
                yield return ViewCharacter();
                yield break;
            }
            // The home does not wait for the objects of the users: an object or background to edit needs them
            if (!string.IsNullOrEmpty(id) && (type == WorkType.@object || type == WorkType.background))
                yield return new WaitUntil(() => Data.Instance.sObjectsData.MetadataLoaded);
            // A character of another user is found in the metadata of all the characters. One of the user also needs
            // its content, loaded after the metadata (the home may be shown before: it does not wait for the stories):
            // without it, it would open as of another user and be saved as a copy
            if (!string.IsNullOrEmpty(id) && type == WorkType.character && Data.Instance.charactersData.GetUserCharacter(id) == null) {
                yield return new WaitUntil(() => Data.Instance.charactersData.MetadataLoaded);
                if (Data.Instance.charactersData.IsMyCharacter(id))
                    yield return WaitForUserCharacter(id);
            }
            // The lists, the name and saving of the story are in the page
            StoryWebEditor storyWeb = null;
            if (type == WorkType.story) {
                StoryEditorScreen storyEditor = FindFirstObjectByType<StoryEditorScreen>(FindObjectsInactive.Include);
                if (storyEditor == null) {
                    Fail("The scene has no StoryEditorScreen");
                    yield break;
                }
                storyWeb = StoryWebEditor.Create(storyEditor);
            }
            if (string.IsNullOrEmpty(id))
                Create();
            else if (!Edit())
                yield break;
            NotifyOpened();
            if (storyWeb != null)
                storyWeb.SendState();
        }

        // Until the content of that character of the user is loaded (at most MaxDataWait seconds)
        IEnumerator WaitForUserCharacter(string characterId) {
            float waited = 0;
            while (Data.Instance.charactersData.GetUserCharacter(characterId) == null && waited < MaxDataWait) {
                yield return null;
                waited += Time.unscaledDeltaTime;
            }
        }

        // Same entry points as the buttons of the app (with the onboarding videos skipped)
        void Create() {
            switch (type) {
                case WorkType.story: UIManager.Instance.CreateSelected(1, true); break;
                case WorkType.character: UIManager.Instance.CreateSelected(2, true); break;
                case WorkType.@object: UIManager.Instance.CreateSelected(3, true); break;
                case WorkType.background: UIManager.Instance.CreateSelected(4, true); break;
            }
        }

        // Same as opening a work from the user screens of the app (UserStoriesScreen, UserCharactersScreen...).
        // A work of another user ("Modificar" in the web) opens in edition too: saving it makes a new work of the user,
        // that keeps its creators (CharacterEdition / ObjectsEdition SaveNew, StoryEditorScreen.InitSaving)
        bool Edit() {
            switch (type) {
                case WorkType.story:
                    bool ownStory = Data.Instance.scenesData.userFilmsData.Exists(x => x.id == id);
                    if (!ownStory && !Data.Instance.scenesData.filmsData.Exists(x => x.id == id))
                        return Fail("Story not found: " + id);
                    StartCoroutine(EditStory(ownStory));
                    return true;

                case WorkType.character:
                    bool ownCharacter = Data.Instance.charactersData.GetUserCharacter(id) != null;
                    if (!ownCharacter && Data.Instance.charactersData.GetMeta(id) == null)
                        return Fail("Character not found: " + id);
                    Data.Instance.charactersData.Game = false;
                    // One of another user opens ready to edit, not in preview
                    UIManager.Instance.OpenOthersInEdition = !ownCharacter;
                    UIManager.Instance.LoadWork(BoardUI.editingTypes.CHARACTER, id);
                    return true;

                default:
                    // From the metadata, as UserObjectsScreen: the content of the objects of the user (sObjectsData.data)
                    // is loaded later and may not be there yet. LoadWork loads it from the server when it is missing
                    PropMetaData so = Data.Instance.sObjectsData.userMetaData.Find(x => x.id == id)
                        ?? Data.Instance.sObjectsData.GetMeta(id);
                    if (so == null)
                        return Fail("Object not found: " + id);
                    Data.Instance.sObjectsData.SetType(so.type);
                    UIManager.Instance.LoadWork(BoardUI.editingTypes.OBJECT, id);
                    return true;
            }
        }

        // ?type=minigame&id=<id>: edits that minigame (if it is of another user, saving makes a copy). Always from an
        // existing one: the originals of Fabulab are uploaded from the Unity editor (MiniGame: Subir como minijuego oficial)
        void OpenMiniGame() {
            MiniGameEditorScreen editor = FindFirstObjectByType<MiniGameEditorScreen>(FindObjectsInactive.Include);
            if (editor == null) {
                Fail("The scene has no MiniGameEditorScreen");
                return;
            }
            if (string.IsNullOrEmpty(id)) {
                Fail("A minigame is made from an existing one: the id is missing");
                return;
            }
            MiniGameWebEditor.Create(editor);
            editor.Open(id, found => {
                if (found) {
                    NotifyOpened();
                    return;
                }
                // The id of a mechanic (ex: fallingassets): its original of Fabulab
                MiniGamesData.FindOfficial(id, official => {
                    if (official == null) {
                        Fail("Minigame not found: " + id + ". If it is a mechanic, it has no official minigame yet: play it"
                            + " (Default Type = Play Minigame) and upload it (click derecho > Subir como minijuego oficial)");
                        return;
                    }
                    editor.Open(official.id, foundOfficial => {
                        if (foundOfficial)
                            NotifyOpened();
                        else
                            Fail("Minigame not found: " + official.id);
                    });
                });
            });
        }

        // Seconds the games and the stories are waited for, at most
        const float MaxDataWait = 30;

        // ?type=storygame&id=<game id>: the same as pressing the game in the home of the app
        // (AllStoriesScreen.OnGameClicked): the game is set as the active one and its first template story is opened.
        // The StoryMaker then shows the game (GameSelector) and its flow goes on as in the app
        IEnumerator OpenStoryGame() {
            GamesManager games = Data.Instance.gamesManager;
            float waited = 0;
            while (!games.done && waited < MaxDataWait) {
                yield return null;
                waited += Time.unscaledDeltaTime;
            }
            GameData game = games.GetGame(id);
            if (game == null || game.ids == null || game.ids.Count == 0) {
                Fail("Story game not found: " + id);
                yield break;
            }
            string storyId = game.ids[0].id;
            // The template stories are public stories: their metadata may still be loading
            while (!Data.Instance.scenesData.filmsData.Exists(x => x.id == storyId) && waited < MaxDataWait) {
                yield return null;
                waited += Time.unscaledDeltaTime;
            }
            if (!Data.Instance.scenesData.filmsData.Exists(x => x.id == storyId)) {
                Fail("Story of the game not found: " + storyId);
                yield break;
            }

            games.OnSetActiveGame(game.id);
            // As AllStoriesScreen.LoadingDone
            Events.OnLoading(true);
            UIManager.Instance.boardUI.SetEditingType(BoardUI.editingTypes.NONE);
            Events.ShowScreen(UIManager.screenType.StoryMaker);
            UIManager.Instance.AddBackTo(UIManager.screenType.StoryMaker, true);
            Data.Instance.scenesData.LoadFilm(storyId);
            yield return null;
            yield return null;
            StoryMakerEvents.EnableStoryEdition(games.IsEditing());
            StoryMakerEvents.EnableInputManager(games.IsEditing());
            NotifyOpened();
        }

        // Waiting for a character to be drawn: at least MinSettle (CharacterEdition sets its preview 0.1 s after it is
        // shown), until its parts stop changing for StableSettle, and at most MaxSettle
        const float MinSettle = 0.2f, StableSettle = 0.25f, MaxSettle = 4f;

        // Until the character of the board shows all its parts (they arrive one by one: the same count for a while)
        IEnumerator WaitForCharacterParts() {
            float waited = 0, stable = 0;
            int last = -1;
            while (waited < MaxSettle) {
                int parts = CountCharacterParts();
                stable = parts > 0 && parts == last ? stable + Time.unscaledDeltaTime : 0;
                last = parts;
                if (waited >= MinSettle && stable >= StableSettle)
                    break;
                yield return null;
                waited += Time.unscaledDeltaTime;
            }
            Debug.Log("[WebEditor] Character drawn (" + last + " parts) in " + waited.ToString("0.00") + "s, at " + Elapsed);
        }

        // Waiting for the animation that puts the parts together (Items.Cascade: one after the other they come up and
        // turn to their place): until no part moved for StableSettle, at most AssembleMax
        const float AssembleMax = 6f;
        // Seconds the face takes to show a new expression before the photo
        const float ExpressionSettle = 0.4f;

        IEnumerator WaitForCharacterAssembled() {
            float waited = 0, still = 0;
            Dictionary<BoardItems.ItemInScene, Vector3> last = new Dictionary<BoardItems.ItemInScene, Vector3>();
            while (waited < AssembleMax) {
                bool moved = false;
                BoardItems.Characters.CharacterManager character = UIManager.Instance.boardUI.characterManager;
                BoardItems.ItemInScene[] items = character != null
                    ? character.GetComponentsInChildren<BoardItems.ItemInScene>()
                    : new BoardItems.ItemInScene[0];
                if (items.Length != last.Count)
                    moved = true;
                foreach (BoardItems.ItemInScene item in items) {
                    // Position and turn (z) of the part in its body part
                    Transform t = item.transform;
                    Vector3 pose = new Vector3(t.localPosition.x, t.localPosition.y, t.localEulerAngles.z);
                    if (!last.TryGetValue(item, out Vector3 before) || (pose - before).sqrMagnitude > 0.000001f)
                        moved = true;
                    last[item] = pose;
                }
                still = moved || items.Length == 0 ? 0 : still + Time.unscaledDeltaTime;
                if (still >= StableSettle)
                    break;
                yield return null;
                waited += Time.unscaledDeltaTime;
            }
            Debug.Log("[WebEditor] Character assembled in " + waited.ToString("0.00") + "s, at " + Elapsed);
        }

        // The parts of the board character with their picture
        static int CountCharacterParts() {
            BoardItems.Characters.CharacterManager character = UIManager.Instance.boardUI.characterManager;
            if (character == null)
                return 0;
            int count = 0;
            foreach (BoardItems.ItemInScene item in character.GetComponentsInChildren<BoardItems.ItemInScene>()) {
                SpriteRenderer r = item.GetComponentInChildren<SpriteRenderer>();
                if (r != null && r.sprite != null)
                    count++;
            }
            return count;
        }

        // ?type=profilephoto&id=<character id>: opens the character as the app does and presses its picture button
        // (CharacterEdition.SaveProfilePic). Once uploaded and saved, the page is told "closed"
        IEnumerator TakeProfilePhoto() {
            if (string.IsNullOrEmpty(id)) {
                Fail("The profile photo needs a character: the id is missing");
                yield break;
            }
            // The characters of the user are loaded after the home shows (first their metadata, then their content)
            BoardItems.CharactersData characters = Data.Instance.charactersData;
            float loading = 0;
            while (characters.GetUserCharacter(id) == null && loading < MaxDataWait) {
                // Once the metadata is there, a character that is not of the user will never be: no need to wait
                if (characters.MetadataLoaded && !characters.IsMyCharacter(id))
                    break;
                yield return null;
                loading += Time.unscaledDeltaTime;
            }
            if (characters.GetUserCharacter(id) == null) {
                Fail(characters.MetadataLoaded && !characters.IsMyCharacter(id)
                    ? "Not a character of the user: " + id
                    : "The characters of the user did not load in time");
                yield break;
            }
            CharacterEdition edition = FindFirstObjectByType<CharacterEdition>(FindObjectsInactive.Include);
            if (edition == null) {
                Fail("The scene has no CharacterEdition");
                yield break;
            }
            WebEditorBridge.Notify("loading", JsonConvert.SerializeObject(new { message = "Haciendo tu foto…" }));

            Data.Instance.charactersData.Game = false;
            UIManager.Instance.OpenOthersInEdition = false;
            UIManager.Instance.LoadWork(BoardUI.editingTypes.CHARACTER, id);
            yield return WaitForCharacterParts();
            // The photo once its parts are put together, with an expression at random: every photo is different
            yield return WaitForCharacterAssembled();
            PlayRandomExpression();
            yield return new WaitForSecondsRealtime(ExpressionSettle);

            bool done = false;
            bool saved = false;
            edition.TakeProfilePicture(success => {
                done = true;
                saved = success;
            });
            float waited = 0;
            while (!done && waited < MaxDataWait) {
                yield return null;
                waited += Time.unscaledDeltaTime;
            }
            if (!saved) {
                Fail(done ? "The profile photo could not be taken" : "The profile photo was not uploaded in time");
                yield break;
            }
            // The time of the photo (users/{uid}/thumb_timestamp) is still being written: waited for before closing
            closed = true;
            yield return NotifyClosedWhenSaved();
        }

        // Seconds each animation / expression of the character view lasts, at least and at most
        const float ViewAnimMin = 3f, ViewAnimMax = 6f;
        const float ViewExpressionMin = 2f, ViewExpressionMax = 4.5f;

        // ?type=characterview&id=<character id>: the character as its preview in the app, with the UI hidden (as
        // the screenshots do), changing its animation and its expression at random. The page closes it
        IEnumerator ViewCharacter() {
            if (string.IsNullOrEmpty(id)) {
                Fail("The character view needs a character: the id is missing");
                yield break;
            }
            // Of the user (loaded after the home) or of another one (in the metadata of all the characters)
            BoardItems.CharactersData characters = Data.Instance.charactersData;
            float loading = 0;
            while (characters.GetUserCharacter(id) == null && !(characters.MetadataLoaded && characters.GetMeta(id) != null)
                   && loading < MaxDataWait) {
                yield return null;
                loading += Time.unscaledDeltaTime;
            }
            if (characters.GetUserCharacter(id) == null && characters.GetMeta(id) == null) {
                Fail("Character not found: " + id);
                yield break;
            }
            CharacterEdition edition = FindFirstObjectByType<CharacterEdition>(FindObjectsInactive.Include);

            characters.Game = false;
            UIManager.Instance.OpenOthersInEdition = false;
            UIManager.Instance.LoadWork(BoardUI.editingTypes.CHARACTER, id);
            // Its parts are shown, and CharacterEdition sets its preview
            yield return WaitForCharacterParts();
            // One of the user opens in edition: the view is its preview
            if (edition != null && !edition.isPreview)
                edition.TogglePreview();
            yield return null;

            // Only the character and its background: the UI is hidden as when its picture is taken
            Canvas ui = UIManager.Instance.boardUI.screenshot.canvas;
            if (ui != null)
                ui.enabled = false;
            Events.EditMode(false);
            NotifyOpened();

            viewFrame = CharacterBounds();
            Debug.Log("[WebEditor] Character view frame: " + (viewFrame.HasValue ? viewFrame.Value.ToString() : "none"));
            viewEffects = FindFirstObjectByType<MiniGameStage>(FindObjectsInactive.Include)?.Effects;
            if (viewEffects == null)
                Debug.LogWarning("[WebEditor] No MiniGameStage in the scene: the taps of the character view have no particles");
            viewing = true;
            ChangeAnimAndExpression();
        }

        // The character view is shown: a tap shows the particles of the grab there and changes the animation and the
        // expression at once
        bool viewing;
        MiniGameEffects viewEffects;
        Coroutine animCycle, expressionCycle;

        void Update() {
            if (!viewing || !Input.GetMouseButtonDown(0))
                return;
            ShowTapEffect(Input.mousePosition);
            ChangeAnimAndExpression();
        }

        [Tooltip("Character view: the camera frames the character (centered, filling the screen). Off: the camera of " +
                 "the editor, and the page makes the character bigger (a bigger iframe, cut: --view-zoom in its CSS). " +
                 "Both at once make it too big")]
        [SerializeField] bool fitViewCamera = false;
        [Tooltip("Character view, with Fit View Camera: room around the character (1 = it touches the edges of the " +
                 "screen). The animations move it, so a little more than 1")]
        [SerializeField] float viewMargin = 1.3f;
        [Tooltip("Character view: the character moved up (fraction of the height of the screen; negative: down). " +
                 "0: centered")]
        [SerializeField] float viewRaise = 0;

        // The character, as it was when the view opened (null: no frame, the camera of the editor)
        Bounds? viewFrame;

        // After the animator of the zoom moves the camera every frame: the camera centered on the character, filling
        // the screen with it (again when the size of the page changes)
        void LateUpdate() {
            if (!fitViewCamera || !viewing || viewFrame == null)
                return;
            Camera cam = UIManager.Instance.boardUI.screenshot.targetCamera;
            if (cam == null || !cam.orthographic)
                return;
            Bounds b = viewFrame.Value;
            float aspect = Mathf.Max(cam.aspect, 0.01f);
            float size = Mathf.Max(b.extents.y, b.extents.x / aspect) * viewMargin;
            cam.orthographicSize = Mathf.Max(size, 0.01f);
            Vector3 center = b.center - Vector3.up * (viewRaise * 2 * cam.orthographicSize);
            cam.transform.position = new Vector3(center.x, center.y, cam.transform.position.z);
        }

        // The box of the parts of the board character (the items put on it: head, eyes, shoes...). Not every renderer
        // under it: the board has guides and helpers much bigger than the character. null: no part drawn
        Bounds? CharacterBounds() {
            BoardItems.Characters.CharacterManager character = UIManager.Instance.boardUI.characterManager;
            if (character == null)
                return null;
            Bounds? all = null;
            foreach (BoardItems.ItemInScene item in character.GetComponentsInChildren<BoardItems.ItemInScene>()) {
                SpriteRenderer r = item.GetComponentInChildren<SpriteRenderer>();
                if (r == null || !r.enabled || r.sprite == null || r.bounds.size == Vector3.zero)
                    continue;
                if (all == null) all = r.bounds;
                else {
                    Bounds grown = all.Value;
                    grown.Encapsulate(r.bounds);
                    all = grown;
                }
            }
            return all;
        }

        // Starts again the random animations and expressions, with a new one of each now
        void ChangeAnimAndExpression() {
            if (animCycle != null) StopCoroutine(animCycle);
            if (expressionCycle != null) StopCoroutine(expressionCycle);
            animCycle = StartCoroutine(PlayRandomly(Data.Instance.characterAnimsManager.all, a => a.clip,
                clip => Events.OnCharacterAnim("", clip), ViewAnimMin, ViewAnimMax, lastAnim));
            expressionCycle = StartCoroutine(PlayRandomly(Data.Instance.characterAnimsManager.emojis, e => e.clip,
                clip => Events.OnCharacterExpression("", clip), ViewExpressionMin, ViewExpressionMax, lastExpression));
        }

        // One expression at random on the board character (not the one played last)
        void PlayRandomExpression() {
            var emojis = Data.Instance.characterAnimsManager.emojis;
            if (emojis == null || emojis.Length == 0)
                return;
            int next = UnityEngine.Random.Range(0, emojis.Length);
            if (emojis.Length > 1 && next == lastExpression[0])
                next = (next + 1 + UnityEngine.Random.Range(0, emojis.Length - 1)) % emojis.Length;
            lastExpression[0] = next;
            AnimationClip clip = emojis[next].clip;
            if (clip != null) {
                Events.OnCharacterExpression("", clip.name);
                Debug.Log("[WebEditor] Photo expression: " + clip.name);
            }
        }

        // The last ones played (in a box, kept by the cycles), so a tap never plays the same again
        readonly int[] lastAnim = { -1 }, lastExpression = { -1 };

        // The particles of the grab (as in the minigames) where the screen was touched, at the depth of the character
        void ShowTapEffect(Vector3 screenPosition) {
            if (viewEffects == null)
                return;
            BoardItems.Screenshot shot = UIManager.Instance.boardUI.screenshot;
            Camera cam = shot.targetCamera != null ? shot.targetCamera : Camera.main;
            if (cam == null)
                return;
            float depth = shot.targetRenderer != null
                ? cam.WorldToScreenPoint(shot.targetRenderer.bounds.center).z
                : -cam.transform.position.z;
            Vector3 world = cam.ScreenToWorldPoint(new Vector3(screenPosition.x, screenPosition.y, depth));
            viewEffects.Play(MiniGameEffect.Grab, null, world, 1);
        }

        // Plays one of the clips at random (never the same twice in a row, also between cycles: last keeps the one
        // played), again and again
        static IEnumerator PlayRandomly<T>(T[] all, Func<T, AnimationClip> clipOf, Action<string> play, float min, float max,
                                           int[] last) {
            if (all == null || all.Length == 0)
                yield break;
            while (true) {
                int next = UnityEngine.Random.Range(0, all.Length);
                if (all.Length > 1 && next == last[0])
                    next = (next + 1 + UnityEngine.Random.Range(0, all.Length - 1)) % all.Length;
                last[0] = next;
                AnimationClip clip = clipOf(all[next]);
                if (clip != null)
                    play(clip.name);
                yield return new WaitForSecondsRealtime(UnityEngine.Random.Range(min, max));
            }
        }

        IEnumerator EditStory(bool own) {
            Events.OnLoading(true);
            UIManager.Instance.boardUI.SetEditingType(BoardUI.editingTypes.NONE);
            Events.ShowScreen(UIManager.screenType.StoryMaker);
            UIManager.Instance.AddBackTo(UIManager.screenType.StoryMaker, true);
            if (own)
                Data.Instance.scenesData.LoadUserFilm(id);
            else
                Data.Instance.scenesData.LoadFilm(id);
            yield return null;
            yield return null;
            StoryMakerEvents.EnableStoryEdition(true);
        }

        bool Fail(string message) {
            Debug.LogError("[WebEditor] " + message);
            WebEditorBridge.Notify("error", JsonConvert.SerializeObject(new { message, type = type.ToString(), id }));
            return false;
        }

        string Payload() {
            return JsonConvert.SerializeObject(new { type = type.ToString(), id = id ?? "" });
        }

        // Reads a parameter of the page URL (WebGL). Empty outside the browser
        static string GetUrlParameter(string name) {
            string url = Application.absoluteURL;
            if (string.IsNullOrEmpty(url))
                return null;
            int queryStart = url.IndexOf('?');
            if (queryStart < 0)
                return null;
            string query = url.Substring(queryStart + 1);
            int hashStart = query.IndexOf('#');
            if (hashStart >= 0)
                query = query.Substring(0, hashStart);
            foreach (string pair in query.Split('&')) {
                string[] parts = pair.Split(new[] { '=' }, 2);
                if (parts.Length == 2 && Uri.UnescapeDataString(parts[0]) == name)
                    return Uri.UnescapeDataString(parts[1].Replace('+', ' '));
            }
            return null;
        }
    }
}
