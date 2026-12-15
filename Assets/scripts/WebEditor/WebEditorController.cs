using System;
using System.Collections;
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
    //   ?type=story|character|object|background        what to edit
    //   &id=<id>                                         edit that work of the user; without id, create a new one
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

        // Only while opening a minigame to edit (the minigame player has its own)
        void OnDataError(Exception e) {
            if (enabled && type == WorkType.minigame && !closed)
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
            Debug.Log("[WebEditor] Start type=" + (typeParam ?? "(none)") + " url=" + Application.absoluteURL);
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

            if (FirebaseAuthManager.Instance != null)
                FirebaseAuthManager.Instance.OnSignedOut += OnSignedOut;
            WebEditorBridge.Notify("loading", Payload());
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
            // A character of another user is found in the metadata of all the characters
            if (!string.IsNullOrEmpty(id) && type == WorkType.character && Data.Instance.charactersData.GetUserCharacter(id) == null)
                yield return new WaitUntil(() => Data.Instance.charactersData.MetadataLoaded);
            if (string.IsNullOrEmpty(id))
                Create();
            else if (!Edit())
                yield break;
            WebEditorBridge.Notify("opened", Payload());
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
            editor.Open(id, found => {
                if (found) {
                    WebEditorBridge.Notify("opened", Payload());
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
                            WebEditorBridge.Notify("opened", Payload());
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
            WebEditorBridge.Notify("opened", Payload());
        }

        // Seconds the character is given to show its parts before the photo (CharacterEdition waits 1 more, zoomed to
        // the head)
        const float PhotoSettleSeconds = 1.5f;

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
            yield return new WaitForSecondsRealtime(PhotoSettleSeconds);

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
            yield return new WaitForSecondsRealtime(PhotoSettleSeconds);
            // One of the user opens in edition: the view is its preview
            if (edition != null && !edition.isPreview)
                edition.TogglePreview();
            yield return null;

            // Only the character and its background: the UI is hidden as when its picture is taken
            Canvas ui = UIManager.Instance.boardUI.screenshot.canvas;
            if (ui != null)
                ui.enabled = false;
            Events.EditMode(false);
            WebEditorBridge.Notify("opened", Payload());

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

        // Starts again the random animations and expressions, with a new one of each now
        void ChangeAnimAndExpression() {
            if (animCycle != null) StopCoroutine(animCycle);
            if (expressionCycle != null) StopCoroutine(expressionCycle);
            animCycle = StartCoroutine(PlayRandomly(Data.Instance.characterAnimsManager.all, a => a.clip,
                clip => Events.OnCharacterAnim("", clip), ViewAnimMin, ViewAnimMax, lastAnim));
            expressionCycle = StartCoroutine(PlayRandomly(Data.Instance.characterAnimsManager.emojis, e => e.clip,
                clip => Events.OnCharacterExpression("", clip), ViewExpressionMin, ViewExpressionMax, lastExpression));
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
