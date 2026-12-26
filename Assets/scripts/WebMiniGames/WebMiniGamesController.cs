using System;
using System.Collections;
using MiniGames;
using Newtonsoft.Json;
using UI;
using UnityEngine;
using Yaguar.Auth;

namespace WebMiniGames
{
    // Plays the minigames in the build of the editor (WebEditorController adds it when the URL has ?game=). Instead of the home of
    // the app it opens the minigame screen (MiniGameScreen), with the characters and stories of the user signed in
    // in the web page (FirebaseRestHostSession). When the app goes back to its home (back button) the minigames
    // are over and the page is told so.
    // Messages to the page (WebMiniGamesBridge): loading, opened ({ game }: the id its best scores are saved with),
    // hiscore (HiScoreResult, after each game), ended ({ won, score }: the final cutscene ended, the page shows its
    // end screen over the game), closed, error
    // From the page (the template sends them to WebMiniGamesCommands.Run as JSON): { type: "replay" } after ended
    public class WebMiniGamesController : MonoBehaviour
    {
        [Tooltip("Unity editor only (there is no URL there): what ?game=<id> would ask, ex: shooter, or the id of a saved " +
                 "minigame. Empty: the default game of the MiniGameScreen")]
        [SerializeField] string gameInEditor;

        // What to play, when whoever adds this component already knows it (WebEditorController: the build of the
        // editor also plays the minigames). Null: the ?game= of the URL
        public string Asked { get; set; }

        bool opened;
        bool closed;
        MiniGameScreen screen;

        void Awake() {
            Events.ShowScreen += OnShowScreen;
            MiniGamesData.OnError += OnDataError;
        }

        void OnDataError(Exception e) {
            if (!closed)
                Fail(e.GetType().Name + ": " + e.Message);
        }

        void Start() {
            if (FirebaseAuthManager.Instance != null)
                FirebaseAuthManager.Instance.OnSignedOut += OnSignedOut;
            Step("Cargando el juego…");
        }

        // Tells the page what the loading is doing now (shown under its spinner)
        static void Step(string message) {
            WebMiniGamesBridge.Notify("loading", JsonConvert.SerializeObject(new { message }));
        }

        void OnDestroy() {
            Events.ShowScreen -= OnShowScreen;
            MiniGamesData.OnError -= OnDataError;
            if (FirebaseAuthManager.Instance != null)
                FirebaseAuthManager.Instance.OnSignedOut -= OnSignedOut;
            if (screen != null) {
                screen.OnHiScoreChecked -= OnHiScoreChecked;
                screen.OnEnded -= OnEnded;
            }
            if (UIManager.Instance != null && UIManager.Instance.BackOverride == CloseFromBack)
                UIManager.Instance.BackOverride = null;
        }

        // The back button while the game is played (also in its stories): the page closes it at once. Going back
        // in the app first would show its home for a moment (from the stories, the back history of the app has
        // several steps), until the page got "closed"
        bool CloseFromBack() {
            if (!closed) {
                closed = true;
                WebMiniGamesBridge.Notify("closed");
            }
            return true;
        }

        static void OnEnded(bool won, int score) {
            WebMiniGamesBridge.Notify("ended", JsonConvert.SerializeObject(new { won, score }));
        }

        static void OnHiScoreChecked(HiScoreResult result) {
            WebMiniGamesBridge.Notify("hiscore", JsonConvert.SerializeObject(result));
        }

        // The app shows its home once the user data is loaded (UIManager.Init), and again when the minigames are left
        void OnShowScreen(UIManager.screenType screen) {
            if (screen != UIManager.screenType.Home || closed)
                return;
            if (!opened) {
                opened = true;
                // The other listeners of this event are still showing the home
                StartCoroutine(OpenNextFrame());
            } else {
                closed = true;
                WebMiniGamesBridge.Notify("closed");
            }
        }

        void OnSignedOut() {
            if (!opened)
                Fail("No signed in user");
        }

        // The game asked by the page (?game=<id>): a minigame saved by a user (MiniGamesData), or the id of a mechanic
        // (MiniGame.Id, ex: runner) to play its original of Fabulab. Without it, the default game of the screen.
        // The build has every mechanic: the screen plays the one of the minigame
        IEnumerator OpenNextFrame() {
            yield return null;
            screen = FindFirstObjectByType<MiniGameScreen>(FindObjectsInactive.Include);
            if (screen == null || screen.Game == null) {
                Fail("The scene has no minigame");
                yield break;
            }
            string asked = Asked ?? GetUrlParameter("game");
#if UNITY_EDITOR
            if (string.IsNullOrEmpty(asked))
                asked = gameInEditor;
#endif
            Step("Cargando el juego…");
            string mechanic = string.IsNullOrEmpty(asked) ? screen.Game.Id : asked;
            if (screen.SelectGame(mechanic)) {
                // The id of a mechanic: its original of Fabulab. Until there is one, what the inspector sets
                MiniGamesData.FindOfficial(mechanic, official => {
                    if (official == null) {
                        Play(mechanic);
                        return;
                    }
                    LoadAndPlay(official.id);
                });
                yield break;
            }
            LoadAndPlay(asked);
        }

        void LoadAndPlay(string asked) {
            MiniGamesData.Load(asked, (meta, config) => {
                if (meta == null || config == null) {
                    Fail("Minigame not found: " + asked);
                    return;
                }
                // Saved before there were several mechanics: the default one
                string mechanic = string.IsNullOrEmpty(config.mechanic) ? screen.Game.Id : config.mechanic;
                if (!screen.SelectGame(mechanic)) {
                    Fail("The minigame " + asked + " is a " + mechanic + ", this build has no such mechanic");
                    return;
                }
                screen.Game.Apply(config);
                Play(asked);
            });
        }

        void Play(string gameId) {
            // The best scores are kept by the id played: the saved minigame (also the original of a mechanic), or the
            // mechanic while it has no original. A guest of the page plays without saving them (the ranking would
            // show users without a name); the page still gets the id, to show the ranking
            bool guest = FirebaseAuthManager.Instance != null && FirebaseAuthManager.Instance.IsAnonymousUser();
            screen.ScoreId = guest ? null : gameId;
            screen.OnHiScoreChecked -= OnHiScoreChecked;
            screen.OnHiScoreChecked += OnHiScoreChecked;
            // The page shows what to play next and the replay button
            screen.EndsOutside = true;
            screen.OnEnded -= OnEnded;
            screen.OnEnded += OnEnded;
            WebMiniGamesCommands.Create(screen);
            // Same as the minigames button of the app
            UIManager.Instance.MiniGames();
            UIManager.Instance.BackOverride = CloseFromBack;
            WebMiniGamesBridge.Notify("opened", JsonConvert.SerializeObject(new { game = gameId }));
        }

        void Fail(string message) {
            Debug.LogError("[WebMiniGames] " + message);
            WebMiniGamesBridge.Notify("error", JsonConvert.SerializeObject(new { message }));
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
