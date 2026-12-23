using System;
using System.Collections;
using BoardItems;
using UI;
using UnityEngine;
using UnityEngine.UI;
using Yaguar.StoryMaker.Editor;

namespace MiniGames
{
    // Plays a story as a cutscene of a minigame. It uses the real story player (StoryMaker screen),
    // like the onboarding does, but the Scenario camera renders into a texture shown in the minigame view.
    // The minigame screen stays open on top while the StoryMaker screen is active behind it
    public class MiniGameCutscene : MonoBehaviour
    {
        [SerializeField] int textureSize = 1024;
        [Tooltip("Frames to wait after the story loads before playing it (the story player UI initializes in its first frames)")]
        [SerializeField] int framesBeforePlay = 6;

        [Header("Framing (the same as the story player, StoryPlayer scene > CameraRegionRenderer)")]
        [Tooltip("Normalized region of the frame of the camera that is shown. Square: the texture is square")]
        [SerializeField] Rect region = new Rect(0.359375f, 0.25f, 0.28125f, 0.5f);
        [Tooltip("World units the region moves up")]
        [SerializeField] float offsetY = 11.35f;
        [Tooltip("Aspect of the full frame of the camera the region is taken from")]
        [SerializeField] float referenceAspect = 16f / 9f;
        [Tooltip("Size of the region (around its center): >1 shows more of the story. The story editor shows more " +
                 "than the region of the story player: ~1.17 frames it as the story editor does")]
        [SerializeField] float frameScale = 1.17f;

        RenderTexture renderTexture;
        Camera scenarioCam;
        // Frames the region of the story player into the texture. Added by this class (removed when released), or
        // one the camera already had (restored when released)
        StoryPlayer.CameraRegionRenderer regionRenderer;
        bool regionRendererAdded;
        RenderTexture previousTarget;
        Rect previousRegion;
        float previousOffsetY, previousAspect;
        Action onOver;
        Action onReady;
        Coroutine routine;
        bool isReady;
        bool playWhenReady;
        int playFrom = 1;
        // The scene builds itself piece by piece the first time the story is shown (null: it just appears)
        PiecesAssembly assembly;

        public bool IsActive { get; private set; }

        // Keyframes of the loaded story (0 until it is ready)
        public int KeyframesCount => isReady && ScenesManager.Instance != null ? ScenesManager.Instance.Scenes.Count : 0;

        public static bool Exists(string storyId)
        {
            if (string.IsNullOrEmpty(storyId))
                return false;
            ScenesData scenesData = Data.Instance.scenesData;
            return scenesData.userFilmsData.Exists(x => x.id == storyId) || scenesData.filmsData.Exists(x => x.id == storyId);
        }

        // Loads and plays a story. onOver is called when the story ends by itself, onReady when its first frame
        // is in the texture. assemble: its scene builds itself piece by piece (PiecesAssembly)
        public void Play(string storyId, RawImage view, Action onOver, Action onReady = null, bool assemble = false)
        {
            Load(storyId, view, onReady, assemble);
            PlayLoaded(onOver);
        }

        // Starts the loaded story (or as soon as it is ready). onOver is called when it ends by itself.
        // fromKeyframe: where it starts (1 based, ex: 2 skips the first one, the poster)
        public void PlayLoaded(Action onOver, int fromKeyframe = 1)
        {
            if (!IsActive)
                return;
            this.onOver = onOver;
            playFrom = Mathf.Max(1, fromKeyframe);
            if (isReady)
                StartPlayback();
            else
                playWhenReady = true;
        }

        // Plays the loaded story again from its first keyframe (ex: a story that loops, from its onOver)
        public void Restart(Action onOver)
        {
            if (!IsActive || !isReady)
                return;
            // Seen already: its texts don't play their entry animation again (until another story is loaded).
            // The building of its scene goes on: the pieces that came in stay (the objects are only shown and
            // hidden, never made again), and the ones still coming from the server come in as they arrive
            Yaguar.StoryMaker.Editor.WordBalloon.SkipEntryAnimation = true;
            StoryMakerEvents.RewindStory();
            PlayLoaded(onOver);
        }

        // Loads a story and shows its first frame, paused. No loading panel: the caller keeps showing what it
        // showed until onReady (the first frame is in the texture). assemble: its scene builds itself piece by
        // piece as its pieces arrive (PiecesAssembly)
        public void Load(string storyId, RawImage view, Action onReady = null, bool assemble = false)
        {
            if (IsActive)
                Release();

            // Active before showing the StoryMaker screen, so the minigame screen knows it must stay open
            IsActive = true;
            isReady = false;
            playWhenReady = false;
            playFrom = 1;
            assembly = assemble ? new PiecesAssembly() : null;
            Yaguar.StoryMaker.Editor.WordBalloon.SkipEntryAnimation = false;
            Yaguar.StoryMaker.Editor.WordBalloon.KeepEntryDone = true;
            onOver = null;
            this.onReady = onReady;

            if (renderTexture == null) {
                renderTexture = new RenderTexture(textureSize, textureSize, 24) { name = "MiniGameCutsceneRT" };
                renderTexture.Create();
            }
            view.texture = renderTexture;

            StoryMakerEvents.OnLoadFilm += OnLoadFilm;
            StoryMakerEvents.OnMovieOver += OnMovieOver;

            UIManager.Instance.boardUI.SetEditingType(BoardUI.editingTypes.NONE);
            Events.ShowScreen(UIManager.screenType.StoryMaker);

            ScenesData scenesData = Data.Instance.scenesData;
            if (scenesData.userFilmsData.Exists(x => x.id == storyId))
                scenesData.LoadUserFilm(storyId);
            else
                scenesData.LoadFilm(storyId);
        }

        // Leaves the story player and goes back to the minigame screen
        public void Stop()
        {
            if (!IsActive)
                return;
            Release();
            Events.ShowScreen(UIManager.screenType.MiniGame);
        }

        // Stops the story without changing the screen (ex: the minigame screen was closed with the back button)
        public void Release()
        {
            if (!IsActive)
                return;
            IsActive = false;
            isReady = false;
            playWhenReady = false;
            onOver = null;
            onReady = null;
            EndAssembly();
            Yaguar.StoryMaker.Editor.WordBalloon.SkipEntryAnimation = false;
            Yaguar.StoryMaker.Editor.WordBalloon.KeepEntryDone = false;
            StoryMakerEvents.OnLoadFilm -= OnLoadFilm;
            StoryMakerEvents.OnMovieOver -= OnMovieOver;
            if (routine != null) {
                StopCoroutine(routine);
                routine = null;
            }
            StoryMakerEvents.OnTimelinePlay(false);
            StoryMakerEvents.SetEditing(false);
            ReleaseCamera();
        }

        // The camera of the stories renders into the texture the same region the story player shows
        void TakeCamera(Camera cam)
        {
            scenarioCam = cam;
            regionRenderer = cam.GetComponent<StoryPlayer.CameraRegionRenderer>();
            regionRendererAdded = regionRenderer == null;
            if (regionRendererAdded) {
                regionRenderer = cam.gameObject.AddComponent<StoryPlayer.CameraRegionRenderer>();
            } else {
                previousTarget = regionRenderer.Target;
                previousRegion = regionRenderer.Region;
                previousOffsetY = regionRenderer.OffsetY;
                previousAspect = regionRenderer.ReferenceAspect;
            }
            regionRenderer.ReferenceAspect = referenceAspect;
            regionRenderer.Region = ScaledRegion();
            regionRenderer.OffsetY = offsetY;
            regionRenderer.Target = renderTexture;
        }

        // The region times frameScale, with the same center
        Rect ScaledRegion()
        {
            float s = Mathf.Max(0.1f, frameScale);
            Vector2 size = region.size * s;
            return new Rect(region.center - size * 0.5f, size);
        }

        void ReleaseCamera()
        {
            if (regionRenderer != null) {
                if (regionRendererAdded) {
                    // Disabled first: it gives the camera back its projection and its target
                    regionRenderer.enabled = false;
                    Destroy(regionRenderer);
                } else {
                    regionRenderer.ReferenceAspect = previousAspect;
                    regionRenderer.Region = previousRegion;
                    regionRenderer.OffsetY = previousOffsetY;
                    regionRenderer.Target = previousTarget;
                }
            } else if (scenarioCam != null)
                scenarioCam.targetTexture = null;
            regionRenderer = null;
            regionRendererAdded = false;
            scenarioCam = null;
        }

        void OnLoadFilm()
        {
            StoryMakerEvents.OnLoadFilm -= OnLoadFilm;
            routine = StartCoroutine(ReadyRoutine());
        }

        // Leaves the story in watch mode, paused on its first frame
        IEnumerator ReadyRoutine()
        {
            StoryMakerEvents.EnableStoryEdition(false);
            StoryMakerEvents.EnableInputManager(false);
            for (int i = 0; i < framesBeforePlay; i++)
                yield return null;

            TakeCamera(Scenario.Instance.Cam);
            StoryMakerEvents.RewindStory(); // shows the first keyframe, stopped
            routine = null;

            isReady = true;
            // On screen from now: its pieces start coming in
            assembly?.StartClock(Time.time);
            Action ready = onReady;
            onReady = null;
            ready?.Invoke();
            if (!IsActive)
                yield break;
            if (playWhenReady)
                StartPlayback();
        }

        // The pieces are hidden as soon as they are found, and moved after the story player placed them
        void LateUpdate()
        {
            if (!IsActive || assembly == null || Scenario.Instance == null)
                return;
            SceneObjectsManager objects = Scenario.Instance.sceneObjectsManager;
            assembly.Tick(objects != null ? objects.container : null, Scenario.Instance.Cam, Time.time);
        }

        // Every piece at its place, and no more building
        void EndAssembly()
        {
            assembly?.Finish();
            assembly = null;
        }

        void StartPlayback()
        {
            playWhenReady = false;
            ScenesManager.Instance.currentSceneId = Mathf.Clamp(playFrom, 1, Mathf.Max(1, ScenesManager.Instance.Scenes.Count));
            StoryMakerEvents.OnTimelinePlay(true);
        }

        void OnMovieOver()
        {
            if (!IsActive || onOver == null)
                return;
            // Called from inside the timeline update: the callback runs a bit later,
            // so the player finishes its own work before leaving the StoryMaker screen
            routine = StartCoroutine(MovieOverRoutine(onOver));
        }

        IEnumerator MovieOverRoutine(Action callback)
        {
            yield return null;
            yield return null;
            routine = null;
            if (IsActive)
                callback();
        }

        void OnDestroy()
        {
            StoryMakerEvents.OnLoadFilm -= OnLoadFilm;
            StoryMakerEvents.OnMovieOver -= OnMovieOver;
            if (renderTexture != null) {
                renderTexture.Release();
                Destroy(renderTexture);
            }
        }
    }
}
