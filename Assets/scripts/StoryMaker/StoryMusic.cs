using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Yaguar.MidiMusic;
using Yaguar.MidiMusic.Core;

namespace Yaguar.StoryMaker.Editor
{
    // Music of the story being played, following StoryPlayback: the music chosen in its keyframes (SceneData.musicId,
    // it keeps playing until another keyframe changes it) and their effects (SceneData.sfxId, played when the keyframe
    // starts). Shared by the story editor and the standalone player. Playing from the middle of the story starts the
    // music at the right second, inside its loop
    public class StoryMusic : MonoBehaviour
    {
        const int MusicSlot = MidiMusicPlayer.MusicSlot;
        const int FxSlot = MidiMusicPlayer.FxSlot;
        // Fades when pausing or changing keyframe, and when the story ends
        const float StopFade = 0.15f;
        const float EndFade = 1f;
        const float MusicVolume = 0.8f;
        // The story clock (Time.deltaTime, capped by Unity on a hitch) and the audio clock drift apart: past this,
        // the music jumps to where the story is
        const float DriftCheckInterval = 0.5f;
        const float MaxDrift = 0.3f;
        float nextDriftCheck;

        StoryPlayback playback;
        KeyframeMusicTimeline timeline;
        bool active;
        string playingCue;
        int playingStart = -1;
        // Cancels a music start waiting for its files
        int request;

        public static MidiMusicPlayer Player => AppMidiMusic.Player;

        public static StoryMusic AttachTo(StoryPlayback playback) {
            StoryMusic music = playback.GetComponent<StoryMusic>();
            if (music == null)
                music = playback.gameObject.AddComponent<StoryMusic>();
            music.Attach(playback);
            return music;
        }

        void Attach(StoryPlayback p) {
            if (playback == p)
                return;
            Detach();
            playback = p;
            playback.Started += OnStarted;
            playback.Stopped += OnStopped;
            playback.KeyframeShown += OnKeyframeShown;
            StoryMakerEvents.OnLoadFilm += PrepareInBackground;
        }

        void Detach() {
            if (playback == null)
                return;
            playback.Started -= OnStarted;
            playback.Stopped -= OnStopped;
            playback.KeyframeShown -= OnKeyframeShown;
            StoryMakerEvents.OnLoadFilm -= PrepareInBackground;
            playback = null;
        }

        void OnDestroy() {
            Detach();
        }

        // Leaving the editor or the player while it plays
        void OnDisable() {
            if (active)
                StopMusic(StopFade, stopFx: true);
        }

        // The music of the loaded story, with the keyframe durations StoryPlayback uses
        public KeyframeMusicTimeline BuildTimeline() {
            List<SceneData> scenes = ScenesManager.Instance != null ? ScenesManager.Instance.Scenes : null;
            List<KeyframeMusicTimeline.Keyframe> keyframes = new List<KeyframeMusicTimeline.Keyframe>();
            if (scenes != null && playback != null) {
                for (int k = 1; k <= scenes.Count; k++) {
                    SceneData scene = scenes[k - 1];
                    keyframes.Add(new KeyframeMusicTimeline.Keyframe(playback.GetKeyframeDuration(k), scene.musicId, scene.sfxId));
                }
            }
            return new KeyframeMusicTimeline(keyframes);
        }

        // Loads the music and effects of the loaded story, so they start on time
        public IEnumerator Prepare() {
            List<string> ids = BuildTimeline().CueIds();
            if (ids.Count == 0)
                yield break;
            yield return Player.PrepareAll(ids, (id, error) => Debug.LogWarning("[StoryMusic] " + id + ": " + error));
        }

        void PrepareInBackground() {
            if (isActiveAndEnabled)
                StartCoroutine(Prepare());
        }

        void OnStarted() {
            active = true;
            timeline = BuildTimeline();
            playingCue = null;
            playingStart = -1;
            SyncMusic();
            PlayFx(playback.CurrentKeyframe);
        }

        void OnKeyframeShown(int keyframe) {
            // Play shows its first keyframe before Started: OnStarted handles it
            if (!active || !playback.IsPlaying)
                return;
            SyncMusic();
            PlayFx(keyframe);
        }

        void OnStopped() {
            if (!active)
                return;
            // At the end the last effect (a "you win") plays to its end and the music fades out slower
            bool finished = playback.Timer >= playback.TotalDuration - 0.001f;
            StopMusic(finished ? EndFade : StopFade, stopFx: !finished);
        }

        void StopMusic(float fade, bool stopFx) {
            active = false;
            request++;
            if (playingCue != null)
                Player.Stop(MusicSlot, fade);
            if (stopFx)
                Player.Stop(FxSlot, StopFade);
            playingCue = null;
            playingStart = -1;
        }

        // Plays the music of the current keyframe, if it is not the one playing
        void SyncMusic() {
            int index = playback.CurrentKeyframe - 1;
            string cue = timeline.MusicOf(index);
            int start = timeline.MusicStartOf(index);
            if (cue == playingCue && start == playingStart)
                return;
            request++;
            if (cue == null) {
                if (playingCue != null)
                    Player.Stop(MusicSlot, StopFade);
                playingCue = null;
                playingStart = -1;
                return;
            }
            playingCue = cue;
            playingStart = start;
            StartCoroutine(StartMusic(cue, start, request));
        }

        IEnumerator StartMusic(string cueId, int startKeyframe, int token) {
            MidiMusicPlayer player = Player;
            if (!player.IsPrepared(cueId)) {
                string error = null;
                yield return player.Prepare(cueId, e => error = e);
                if (error != null) {
                    Debug.LogWarning("[StoryMusic] " + cueId + ": " + error);
                    yield break;
                }
            }
            if (token != request || !active)
                yield break;

            // Where the story is now: also right when it waited for the files
            float offset = Mathf.Max(0, playback.Timer - timeline.StartTime(startKeyframe));
            MusicItem item = player.Catalog?.GetItem(cueId);
            MidiCue cue = new MidiCue(cueId, loop: item == null || item.IsLoop, volume: MusicVolume) {
                startTime = offset,
                fadeIn = offset > 0.05f ? 0.2f : 0f
            };
            AppMidiMusic.StopAppMusic();
            player.Play(MusicSlot, cue);
            // Web starts it some milliseconds later: its position is not meaningful yet
            nextDriftCheck = Time.unscaledTime + 1f;
        }

        void Update() {
            if (!active || playingCue == null || !playback.IsPlaying || Time.unscaledTime < nextDriftCheck)
                return;
            nextDriftCheck = Time.unscaledTime + DriftCheckInterval;
            MidiMusicPlayer player = Player;
            MidiCue cue = player.IsPlaying(MusicSlot) ? player.GetCurrentCue(MusicSlot) : null;
            MidiSequence sequence = cue != null && cue.cueId == playingCue ? player.GetSequence(playingCue) : null;
            if (sequence == null)
                return;
            double expected = playback.Timer - timeline.StartTime(playingStart);
            if (cue.loop && expected >= sequence.LoopEnd) {
                double loopLength = sequence.LoopEnd - sequence.LoopStart;
                expected = loopLength > 0 ? sequence.LoopStart + (expected - sequence.LoopStart) % loopLength : sequence.LoopStart;
            } else if (!cue.loop && expected >= sequence.Length) {
                return;
            }
            double drift = System.Math.Abs(player.GetPosition(MusicSlot) - expected);
            if (cue.loop) {
                // Right after the loop point the positions are near opposite ends of the loop
                double loopLength = sequence.LoopEnd - sequence.LoopStart;
                if (loopLength > 0)
                    drift = System.Math.Min(drift, System.Math.Abs(loopLength - drift));
            }
            if (drift > MaxDrift)
                player.Seek(MusicSlot, expected);
        }

        void PlayFx(int keyframe) {
            string fx = timeline.FxOf(keyframe - 1);
            if (fx == null)
                return;
            AppMidiMusic.StopAppMusic();
            Player.Play(FxSlot, new MidiCue(fx, loop: false));
        }
    }
}
