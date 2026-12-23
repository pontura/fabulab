using BoardItems.BoardData;
using System.Collections.Generic;
using UI;
using UI.MainApp;
using UnityEngine;
using UnityEngine.UI;

namespace MiniGames
{
    // Screen that hosts a minigame. Flow:
    // 1. Poster: the splash story (a story of the user) plays in a loop + PLAY. Without one, the first frame of the intro
    //    story, paused + PLAY
    // 2. PLAY: the intro story plays (from its second frame if it was the poster) + SKIP INTRO. Without an intro,
    //    straight to the game
    // 3. The game
    // 4. After losing: game over cutscene (a story of the user) + GAME OVER. After reaching the end of the level:
    //    game win cutscene + YOU WIN. Both go back to the poster when the cutscene ends (or the button is clicked)
    // 5. Only with EndsOutside (the web page shows its own end screen): instead of the poster, it waits for Replay
    // The stories are shown in one RawImage (view) and the game in another one (gameview)
    public class MiniGameScreen : MainScreen
    {
        [SerializeField] MiniGameStage stage;
        [Tooltip("Shows the stories (poster, intro and final cutscene)")]
        [SerializeField] RawImage view;
        [Tooltip("Shows the game")]
        [SerializeField] RawImage gameview;
        [Tooltip("The game played when nothing asks for a mechanic (and the one played now, once one is selected)")]
        [SerializeField] MiniGame miniGame;
        [Tooltip("The other mechanics of the build (one MiniGame each): SelectGame plays the one of a minigame")]
        [SerializeField] List<MiniGame> otherGames = new List<MiniGame>();

        public MiniGame Game => miniGame;
        public MiniGameStage Stage => stage;

        // Every mechanic of the build
        public IEnumerable<MiniGame> Games
        {
            get
            {
                List<MiniGame> all = new List<MiniGame>();
                if (miniGame != null) all.Add(miniGame);
                foreach (MiniGame g in otherGames)
                    if (g != null && !all.Contains(g)) all.Add(g);
                return all;
            }
        }

        // The game of a mechanic (MiniGame.Id). Null: the build has none
        public MiniGame FindGame(string mechanic)
        {
            foreach (MiniGame g in Games)
                if (g.Id == mechanic) return g;
            return null;
        }

        // From now on Game is the one of this mechanic. Only while the screen is closed. False: the build has none
        public bool SelectGame(string mechanic)
        {
            MiniGame found = FindGame(mechanic);
            if (found == null) return false;
            if (found == miniGame) return true;
            if (step != Step.Closed) {
                Debug.LogError("MiniGameScreen: the mechanic cannot change while the screen is open");
                return false;
            }
            miniGame.Stop();
            miniGame = found;
            return true;
        }

        // A picture of what the screen shows now (the poster or a cutscene, or the game). Null when it is closed
        public Texture2D CaptureView()
        {
            if (step == Step.Closed) return null;
            RawImage shown = view.gameObject.activeSelf ? view : gameview;
            RenderTexture rt = shown.texture as RenderTexture;
            if (rt == null) return null;
            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = rt;
            Texture2D tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            RenderTexture.active = previous;
            return tex;
        }

        [Header("Generic action button")]
        [SerializeField] Button actionButton;
        [SerializeField] TMPro.TMP_Text actionLabel;
        [SerializeField] string playText = "PLAY";
        [SerializeField] string skipIntroText = "SKIP INTRO";
        [SerializeField] string gameOverText = "GAME OVER";
        [Tooltip("Shown instead of gameOverText after reaching the end of the level")]
        [SerializeField] string gameWinText = "YOU WIN";

        [Tooltip("Optional")]
        [SerializeField] MinigameUIContainer score;
        [Tooltip("Optional: shown over the game every time points are won (not the ones of the distance), ex: \"+50\"")]
        [SerializeField] MiniGamePointsPopup pointsPopupPrefab;
        [Tooltip("Seconds after losing before the final cutscene starts")]
        [SerializeField] float gameOverDelay = 1.5f;

        [Header("Hi-score")]
        [Tooltip("Optional: shown after each game, saying whether the score beat the best one of the user")]
        [SerializeField] MinigameUIContainer hiScore;
        [Tooltip("{0}: the new best score")]
        [SerializeField] string newHiScoreText = "NEW HI-SCORE! {0}";
        [Tooltip("{0}: the best score, not beaten")]
        [SerializeField] string hiScoreText = "HI-SCORE: {0}";

        // The id the best scores of this minigame are saved with (the saved minigame, or the mechanic). Null: the
        // scores are not saved (ex: the app, the minigame editor)
        public string ScoreId { get; set; }

        // Called after each game once the best score was checked (and saved, if it was beaten)
        public event System.Action<HiScoreResult> OnHiScoreChecked;

        [Tooltip("EndsOutside only: seconds GAME OVER (or YOU WIN) stays when the game has no final story")]
        [SerializeField] float endWithoutStoryDelay = 2f;

        // Set by whoever shows its own screen after the game (the web page): when the final cutscene ends the screen
        // calls OnEnded and waits for Replay, instead of going back to the poster
        public bool EndsOutside { get; set; }

        // EndsOutside only: the final cutscene ended. won: the end of the level was reached; score: of the game
        public event System.Action<bool, int> OnEnded;

        // The score of the last game
        int lastScore;

        string hiScoreMessage;
        // Each check: an answer of an older one is ignored
        int hiScoreRequest;

        // Used when the user has no characters (same template used to create a new character)
        [SerializeField] string defaultCharacterId = "-On3wQ6Vy9jnpMtTTgWb";

        enum Step { Closed, Poster, Intro, Playing, Outro, Ended }
        Step step = Step.Closed;

        MiniGameCutscene cutscene;
        bool initialized;

        void Init()
        {
            if (initialized) return;
            initialized = true;
            cutscene = GetComponent<MiniGameCutscene>();
            if (cutscene == null)
                cutscene = gameObject.AddComponent<MiniGameCutscene>();
            actionButton.onClick.AddListener(OnActionClicked);
            KeepSquare(view);
            KeepSquare(gameview);
        }

        // The textures are square: shown always square, as big as they fit in their place, whatever the resolution
        // (stretched to the place they would change with the aspect of the screen)
        public static void KeepSquare(RawImage image)
        {
            if (image == null) return;
            AspectRatioFitter fitter = image.GetComponent<AspectRatioFitter>();
            if (fitter == null)
                fitter = image.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fitter.aspectRatio = 1;
            image.uvRect = new Rect(0, 0, 1, 1);
        }

        protected override void ShowScreen(UIManager.screenType type)
        {
            if (type == UIManager.screenType.MiniGame) {
                if (step == Step.Closed)
                    Open();
                // else: coming back from a cutscene, the flow already handles it
            } else if (type == UIManager.screenType.StoryMaker && cutscene != null && cutscene.IsActive) {
                // A cutscene is playing in the story player, behind this screen
            } else if (step != Step.Closed) {
                Close();
            }
        }

        void Open()
        {
            Init();
            Show(true);
            // The UI with the colors of the minigame
            MinigameUIContainer.ApplyAll(this, miniGame.UIBackgroundColor, miniGame.UIFontColor, miniGame.UIFont);
            stage.Open(gameview);
            ShowMovieView(false);
            miniGame.OnScoreChanged += OnScoreChanged;
            miniGame.OnFinished += OnFinished;
            miniGame.OnPointsWon += OnPointsWon;
            // The poster changes to the StoryMaker screen: it waits until every listener got this screen change
            step = Step.Poster;
            actionButton.gameObject.SetActive(false);
            StartCoroutine(ShowPosterNextFrame());
        }

        System.Collections.IEnumerator ShowPosterNextFrame()
        {
            yield return null;
            if (step == Step.Poster)
                ShowPoster();
        }

        void Close()
        {
            step = Step.Closed;
            hiScoreRequest++;
            hiScoreMessage = null;
            CancelInvoke();
            StopAllCoroutines();
            miniGame.OnScoreChanged -= OnScoreChanged;
            miniGame.OnFinished -= OnFinished;
            miniGame.OnPointsWon -= OnPointsWon;
            miniGame.Stop();
            cutscene.Release();
            stage.Close();
            Show(false);
        }

        // SPACE does the same as the button (to play with the keyboard), only while the button is shown
        void Update()
        {
            if (step != Step.Closed && actionButton.gameObject.activeInHierarchy && Input.GetKeyDown(KeyCode.Space))
                OnActionClicked();
        }

        int lastActionFrame = -1;

        void OnActionClicked()
        {
            // Once per frame: SPACE could also reach the button through the event system
            if (lastActionFrame == Time.frameCount) return;
            lastActionFrame = Time.frameCount;
            // A clicked button stays selected and SPACE would "submit" it again: nothing selected
            if (UnityEngine.EventSystems.EventSystem.current != null)
                UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);
            switch (step) {
                case Step.Poster: StartIntro(); break;
                case Step.Intro: EndIntro(); break;
                case Step.Outro: EndOutro(); break;
            }
        }

        // The poster is the splash story (else the first frame of the intro, already loaded for PLAY)
        bool posterIsSplash;

        // 1. Poster: the splash story playing. Without one, the first frame of the intro story, paused
        void ShowPoster()
        {
            SetStep(Step.Poster);
            CancelInvoke();
            miniGame.Stop();
            stage.Clear();
            stage.ResetBackgroundColor();

            string splashId = miniGame.SplashStoryId;
            posterIsSplash = MiniGameCutscene.Exists(splashId);
            if (posterIsSplash) {
                // It loops until PLAY
                cutscene.Play(splashId, view, LoopSplash, ShowCutsceneView, assemble: true);
                return;
            }
            if (!string.IsNullOrEmpty(splashId))
                Debug.LogWarning("MiniGameScreen: splash story not found: " + splashId);

            string storyId = miniGame.IntroStoryId;
            if (MiniGameCutscene.Exists(storyId)) {
                // What was shown stays until the story is ready (no loading panel between the steps)
                cutscene.Load(storyId, view, ShowCutsceneView);
            } else {
                // Without an intro story, PLAY is shown over the empty stage and starts the game
                if (!string.IsNullOrEmpty(storyId))
                    Debug.LogWarning("MiniGameScreen: intro story not found: " + storyId);
                stage.SetRendering(true);
                ShowMovieView(false);
            }
        }

        // The splash reached its end: again from its start, while the poster is shown
        void LoopSplash()
        {
            if (step == Step.Poster && posterIsSplash)
                cutscene.Restart(LoopSplash);
        }

        // 2. Intro. After the splash: the intro story from its start, or the game if there is none. Else it plays the
        // intro loaded in the poster, from its second keyframe (the first one is the poster, already seen). A story of
        // one keyframe has nothing more: straight to the game
        void StartIntro()
        {
            if (posterIsSplash) {
                posterIsSplash = false;
                string introId = miniGame.IntroStoryId;
                if (!MiniGameCutscene.Exists(introId)) {
                    if (!string.IsNullOrEmpty(introId))
                        Debug.LogWarning("MiniGameScreen: intro story not found: " + introId);
                    StopCutscene();
                    StartGame();
                    return;
                }
                SetStep(Step.Intro);
                // The splash stays shown until the intro is ready
                cutscene.Play(introId, view, EndIntro, ShowCutsceneView);
                return;
            }
            if (!cutscene.IsActive) {
                StartGame();
                return;
            }
            SetStep(Step.Intro);
            if (cutscene.KeyframesCount == 1) {
                EndIntro();
                return;
            }
            cutscene.PlayLoaded(EndIntro, fromKeyframe: 2);
        }

        void EndIntro()
        {
            if (step != Step.Intro) return;
            StopCutscene();
            StartGame();
        }

        // 3. Game
        void StartGame()
        {
            hiScoreRequest++;
            hiScoreMessage = null;
            SetStep(Step.Playing);
            stage.Clear();
            stage.ResetBackgroundColor();
            stage.SetRendering(true);
            ShowMovieView(false);
            miniGame.Init(stage, GetCharacterId());
            miniGame.Play();
        }

        void OnFinished(int _score)
        {
            lastScore = _score;
            // Lost: the score is hidden at once (reaching the end of the level keeps it)
            if (!miniGame.Won && score != null)
                score.gameObject.SetActive(false);
            CheckHiScore(_score);
            // A game that already showed its end goes on at once
            Invoke(nameof(StartOutro), miniGame.FinishedAtOnce ? 0 : gameOverDelay);
        }

        // Compares the score with the best one saved of the user (read again: it could have changed elsewhere),
        // saves it if it is better and says so
        void CheckHiScore(int newScore)
        {
            string gameId = ScoreId;
            if (string.IsNullOrEmpty(gameId)) return;
            int request = ++hiScoreRequest;
            MiniGamesData.LoadHiScore(gameId, (ok, previous) => {
                if (request != hiScoreRequest) return;
                if (!ok) {
                    Debug.LogWarning("MiniGameScreen: the best score could not be read, the new one is not saved");
                    return;
                }
                if (previous.HasValue && newScore <= previous.Value) {
                    ShowHiScore(new HiScoreResult(gameId, newScore, previous, false));
                    return;
                }
                MiniGamesData.SaveHiScore(gameId, newScore, saved => {
                    if (request != hiScoreRequest) return;
                    if (!saved) {
                        // Not saved: the best one is still the previous one (if any)
                        if (previous.HasValue)
                            ShowHiScore(new HiScoreResult(gameId, newScore, previous, false));
                        return;
                    }
                    ShowHiScore(new HiScoreResult(gameId, newScore, previous, true));
                });
            });
        }

        void ShowHiScore(HiScoreResult result)
        {
            hiScoreMessage = string.Format(result.improved ? newHiScoreText : hiScoreText, result.best);
            UpdateHiScoreView();
            OnHiScoreChecked?.Invoke(result);
        }

        // Shown at the end of the game and in its final cutscene
        void UpdateHiScoreView()
        {
            if (hiScore == null) return;
            bool show = hiScoreMessage != null && (step == Step.Playing || step == Step.Outro);
            hiScore.gameObject.SetActive(show);
            if (show && hiScore.fieldTitle != null)
                hiScore.fieldTitle.text = hiScoreMessage;
        }

        // 4. Final cutscene
        void StartOutro()
        {
            if (step != Step.Playing) return;
            SetStep(Step.Outro);

            // Lost: the game over story. Reached the end of the level: the game win story
            string storyId = miniGame.Won ? miniGame.WinStoryId : miniGame.OutroStoryId;
            if (!MiniGameCutscene.Exists(storyId)) {
                // Without a final story, GAME OVER (or YOU WIN) is shown over the game
                if (!string.IsNullOrEmpty(storyId))
                    Debug.LogWarning("MiniGameScreen: final story not found: " + storyId);
                // The end screen comes on its own after a while (the button also skips it)
                if (EndsOutside)
                    Invoke(nameof(EndOutro), endWithoutStoryDelay);
                return;
            }
            // The game stays shown until the story is ready. When it ends, back to the poster with PLAY
            // (GAME OVER skips it)
            cutscene.Play(storyId, view, EndOutro, ShowCutsceneView);
        }

        void EndOutro()
        {
            if (step != Step.Outro) return;
            CancelInvoke(nameof(EndOutro));
            StopCutscene();
            if (EndsOutside) {
                // Nothing shown over the game: the page covers it with its end screen until Replay
                SetStep(Step.Ended);
                OnEnded?.Invoke(miniGame.Won, lastScore);
                return;
            }
            ShowPoster();
        }

        // 5. EndsOutside only, after the final cutscene: plays again at once (without the poster or the intro).
        // False: the game has not ended
        public bool Replay()
        {
            if (step != Step.Ended) return false;
            miniGame.Stop();
            StartGame();
            return true;
        }

        void StopCutscene()
        {
            if (!cutscene.IsActive) return;
            cutscene.Stop();
            // The cutscenes add the StoryMaker screen to the back history: back from here goes home
            UIManager.Instance.AddBackTo(UIManager.screenType.Home, true);
            UIManager.Instance.AddBackTo(UIManager.screenType.MiniGame);
        }

        // The loaded cutscene has its first frame ready: it replaces the game
        void ShowCutsceneView()
        {
            if (step == Step.Closed) return;
            stage.SetRendering(false);
            ShowMovieView(true);
        }

        // Shows the stories RawImage or the game RawImage
        void ShowMovieView(bool isOn)
        {
            view.gameObject.SetActive(isOn);
            gameview.gameObject.SetActive(!isOn);
        }

        void SetStep(Step newStep)
        {
            step = newStep;
            string text = null;
            switch (step) {
                case Step.Poster: text = playText; break;
                case Step.Intro: text = skipIntroText; break;
                case Step.Outro: text = miniGame.Won ? gameWinText : gameOverText; break;
            }
            actionButton.gameObject.SetActive(text != null);
            if (actionLabel != null && text != null)
                actionLabel.text = text;
            if (score != null)
                score.gameObject.SetActive(step == Step.Playing || (step == Step.Outro && miniGame.Won));
            UpdateHiScoreView();
        }

        void OnPointsWon(int points, Vector3 worldPosition)
        {
            if (step == Step.Playing)
                MiniGamePointsPopup.Spawn(pointsPopupPrefab, gameview, stage.Cam, worldPosition, points,
                    miniGame.UIBackgroundColor, miniGame.UIFontColor, miniGame.UIFont);
        }

        void OnScoreChanged(int _score)
        {
            if (score != null)
                score.fieldTitle.text = _score.ToString();
        }

        // A copy of the UI of the game over another view of it (the preview of the minigame editor, as big as the
        // biggest square that fits in parent). It takes its colors with MinigameUIContainer.ApplyAll
        public MiniGameUICopy CopyUI(RectTransform parent)
        {
            return new MiniGameUICopy(parent, score, actionButton, gameOverText, gameWinText);
        }

        // The character set in the minigame. Otherwise, the first character of the logged user's list,
        // or the default one if there are none
        public string GetCharacterId()
        {
            BoardItems.CharactersData charactersData = Data.Instance.charactersData;

            string playerId = miniGame.PlayerCharacterId;
            if (!string.IsNullOrEmpty(playerId)) {
                if (miniGame.HasCopyOfCharacter(playerId) || charactersData.GetUserCharacter(playerId) != null || charactersData.GetMeta(playerId) != null)
                    return playerId;
                Debug.LogWarning("MiniGameScreen: player character not found: " + playerId);
            }

            foreach (CharacterMetaData md in charactersData.userCharactersMetaData) {
                if (charactersData.GetUserCharacter(md.id) != null)
                    return md.id;
            }
            return defaultCharacterId;
        }

        public override void OnDestroyed()
        {
            if (step != Step.Closed && stage != null)
                stage.Close();
        }
    }

    // The score and the GAME OVER / YOU WIN of MiniGameScreen, only to be seen: the clicks go through to the game
    public class MiniGameUICopy
    {
        readonly MinigameUIContainer score;
        readonly GameObject finished;
        readonly TMPro.TMP_Text finishedLabel;
        readonly string gameOverText;
        readonly string gameWinText;

        // Both are placed in a square as the one they have in MiniGameScreen, so they look the same in this one
        public MiniGameUICopy(RectTransform parent, MinigameUIContainer scoreModel, Button actionModel,
            string gameOverText, string gameWinText)
        {
            this.gameOverText = gameOverText;
            this.gameWinText = gameWinText;
            GameObject square = new GameObject("GameUI", typeof(RectTransform), typeof(AspectRatioFitter), typeof(CanvasGroup));
            square.layer = parent.gameObject.layer;
            square.transform.SetParent(parent, false);
            AspectRatioFitter fitter = square.GetComponent<AspectRatioFitter>();
            fitter.aspectRatio = 1;
            fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            CanvasGroup group = square.GetComponent<CanvasGroup>();
            group.blocksRaycasts = false;

            if (scoreModel != null)
                score = Object.Instantiate(scoreModel, square.transform);
            if (actionModel != null) {
                Button copy = Object.Instantiate(actionModel, square.transform);
                finished = copy.gameObject;
                finishedLabel = finished.GetComponentInChildren<TMPro.TMP_Text>(true);
                Object.Destroy(copy); // only its look
            }
            ShowPlaying();
        }

        public void ShowPlaying()
        {
            ShowScore(0);
            if (score != null) score.gameObject.SetActive(true);
            if (finished != null) finished.SetActive(false);
        }

        public void ShowScore(int value)
        {
            if (score != null && score.fieldTitle != null)
                score.fieldTitle.text = value.ToString();
        }

        // As MiniGameScreen: the score is hidden after losing
        public void ShowFinished(bool won)
        {
            if (score != null) score.gameObject.SetActive(won);
            if (finishedLabel != null) finishedLabel.text = won ? gameWinText : gameOverText;
            if (finished != null) finished.SetActive(true);
        }
    }

    // How a game went against the best score of the user
    public class HiScoreResult
    {
        public string game;
        public int score;
        // The best one before this game (null: there was none)
        public int? previous;
        // The score is the new best one (saved)
        public bool improved;
        // The best one now
        public int best;

        public HiScoreResult(string game, int score, int? previous, bool improved)
        {
            this.game = game;
            this.score = score;
            this.previous = previous;
            this.improved = improved;
            best = improved || !previous.HasValue ? score : previous.Value;
        }
    }
}
