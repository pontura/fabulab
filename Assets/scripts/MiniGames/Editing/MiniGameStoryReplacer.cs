using System;
using System.Collections;
using System.Collections.Generic;
using BoardItems;
using BoardItems.BoardData;
using UnityEngine;
using Yaguar.StoryMaker.DB;
using Yaguar.StoryMaker.Editor;

namespace MiniGames.Editing
{
    // When the main character or a background of a minigame changes, its stories that showed the one before show the
    // new one instead:
    // - the main character: in the splash, intro, game over and win stories
    // - the start background: in the intro story
    // - the end background: in the win story
    // Applied when the minigame is saved. An own story is updated; one of another user is saved as a new story of the
    // user (with the tag "minigame"), as when it is edited from the minigame editor, and the minigame uses the new one
    public static class MiniGameStoryReplacer
    {
        // Seconds to wait for each story to load and save (the server calls do not answer when they fail)
        const float StoryTimeoutSeconds = 20;

        // Ids to replace in a story: the one before -> the new one
        class Replacements
        {
            public readonly Dictionary<string, string> characters = new Dictionary<string, string>();
            public readonly Dictionary<string, string> backgrounds = new Dictionary<string, string>();
        }

        // before: the config as it was opened. The ids of the stories in config change to the new stories made.
        // onDone(false): some story could not be changed (the others are)
        public static void Apply(MonoBehaviour host, MiniGameConfig before, MiniGameConfig config, Action<bool> onDone) {
            Dictionary<string, Replacements> byStory = new Dictionary<string, Replacements>();
            void Add(string storyId, bool background, string from, string to) {
                if (string.IsNullOrEmpty(storyId) || string.IsNullOrEmpty(from) || string.IsNullOrEmpty(to) || from == to)
                    return;
                if (!byStory.TryGetValue(storyId, out Replacements r))
                    byStory[storyId] = r = new Replacements();
                (background ? r.backgrounds : r.characters)[from] = to;
            }
            if (before != null) {
                foreach (string storyId in new[] { config.splashStoryId, config.introStoryId, config.outroStoryId, config.winStoryId })
                    Add(storyId, false, before.playerCharacterId, config.playerCharacterId);
                Add(config.introStoryId, true, before.startBackgroundId, config.startBackgroundId);
                Add(config.winStoryId, true, before.endBackgroundId, config.endBackgroundId);
            }
            if (byStory.Count == 0) {
                onDone(true);
                return;
            }
            host.StartCoroutine(ApplyAll(byStory, config, onDone));
        }

        static IEnumerator ApplyAll(Dictionary<string, Replacements> byStory, MiniGameConfig config, Action<bool> onDone) {
            bool allDone = true;
            Dictionary<string, string> newIds = new Dictionary<string, string>();
            foreach (KeyValuePair<string, Replacements> story in byStory) {
                bool finished = false;
                string newId = null;
                ApplyToStory(story.Key, story.Value, id => {
                    if (finished) return;
                    finished = true;
                    newId = id;
                });
                float timeout = Time.realtimeSinceStartup + StoryTimeoutSeconds;
                while (!finished && Time.realtimeSinceStartup < timeout)
                    yield return null;
                if (!finished) {
                    finished = true; // a late answer is ignored
                    Debug.LogWarning("[MiniGameStoryReplacer] The story " + story.Key + " did not answer in " + StoryTimeoutSeconds + "s");
                }
                if (string.IsNullOrEmpty(newId))
                    allDone = false;
                else if (newId != story.Key)
                    newIds[story.Key] = newId;
            }
            config.splashStoryId = NewId(newIds, config.splashStoryId);
            config.introStoryId = NewId(newIds, config.introStoryId);
            config.outroStoryId = NewId(newIds, config.outroStoryId);
            config.winStoryId = NewId(newIds, config.winStoryId);
            onDone(allDone);
        }

        static string NewId(Dictionary<string, string> newIds, string id) {
            return id != null && newIds.TryGetValue(id, out string newId) ? newId : id;
        }

        // onDone: the id of the story the minigame uses now (the same one if nothing changed), null if it failed
        static void ApplyToStory(string storyId, Replacements r, Action<string> onDone) {
            ScenesData scenesData = Data.Instance.scenesData;
            FilmData fd = scenesData.GetMeta(storyId);
            if (fd == null) {
                Debug.LogWarning("[MiniGameStoryReplacer] Story not found: " + storyId);
                onDone(storyId);
                return;
            }
            FirebaseStoryMakerDBManager.Instance.LoadFilmFromServer(fd, (ok, scenes) => {
                if (!ok || scenes == null) {
                    onDone(null);
                    return;
                }
                if (!Replace(scenes, r)) {
                    onDone(storyId);
                    return;
                }
                string uid = Data.Instance.userData.userDataInDatabase.uid;
                string json = ScenesManager.Serialize(scenes);
                // Its copies: kept, plus the ones of the new works
                FirebaseStoryMakerDBManager.Instance.LoadStoryAssetsFromServer(string.IsNullOrEmpty(fd.userID) ? uid : fd.userID, fd.id, previous => {
                    if (fd.IsMyStory())
                        FirebaseStoryMakerDBManager.Instance.UpdateFilmToServer(fd.id, json, (saved, id) => {
                            if (!saved) { onDone(null); return; }
                            OnOwnStorySaved(fd, scenes, previous);
                            onDone(fd.id);
                        });
                    else
                        FirebaseStoryMakerDBManager.Instance.SaveFilmToServer(json, (saved, id) => {
                            if (!saved || string.IsNullOrEmpty(id)) { onDone(null); return; }
                            OnCopySaved(fd, id, scenes, previous);
                            onDone(id);
                        });
                });
            });
        }

        // Replaces the ids in the scenes. Returns whether something changed
        static bool Replace(List<SceneData> scenes, Replacements r) {
            bool changed = false;
            foreach (SceneData scene in scenes) {
                if (!string.IsNullOrEmpty(scene.bgID) && r.backgrounds.TryGetValue(scene.bgID, out string bgId)) {
                    scene.bgID = bgId;
                    changed = true;
                }
                foreach (SceneElement element in scene.GetScenesElements()) {
                    if (element.type != SceneElementType.AVATAR || element.data == null || string.IsNullOrEmpty(element.data.id))
                        continue;
                    if (r.characters.TryGetValue(element.data.id, out string characterId)) {
                        element.data.id = characterId;
                        changed = true;
                    }
                }
            }
            return changed;
        }

        static void OnOwnStorySaved(FilmData fd, List<SceneData> scenes, StoryAssetsData previous) {
            string uid = Data.Instance.userData.userDataInDatabase.uid;
            fd.timestamp = DateTime.UtcNow.ToString("o"); // the version of the story
            fd.creators = WorkCreators.ModifiedBy(fd.creators, uid, fd.userID);
            SaveMetadata(fd);
            Data.Instance.cacheData.AddToFilmCache(fd.id, scenes);
            SaveAssets(fd.id, scenes, previous);
        }

        // A story of another user, saved as a new one of the user: same name, thumbnail, tags (plus "minigame")
        static void OnCopySaved(FilmData source, string id, List<SceneData> scenes, StoryAssetsData previous) {
            string uid = Data.Instance.userData.userDataInDatabase.uid;
            FilmData fd = new FilmData {
                id = id,
                name = source.name,
                speed = source.speed,
                isPublic = source.isPublic,
                userID = uid,
                framecount = scenes.Count,
                thumb = source.thumb,
                timestamp = DateTime.UtcNow.ToString("o"),
                tags = source.tags != null ? new List<string>(source.tags) : new List<string>(),
                creators = WorkCreators.ModifiedBy(WorkCreators.ModifiedBy(source.creators, null, source.userID), uid)
            };
            string tagId = MiniGameCreation.TagId ?? Data.Instance.tagsManager.GetTagID(MiniGameCreation.TagName);
            if (!string.IsNullOrEmpty(tagId))
                fd.AddTag(tagId);
            SaveMetadata(fd);
            Data.Instance.cacheData.AddToFilmCache(id, scenes);
            SaveAssets(id, scenes, previous);

            ScenesData scenesData = Data.Instance.scenesData;
            scenesData.userFilmsData.Insert(0, fd);
            if (scenesData.filmsData.Find(x => x.id == id) == null)
                scenesData.filmsData.Add(fd);
            Events.OnFilmMetadataAdded(fd);

            // The thumbnail of the original
            string folder = MetadataTypes.stories.ToString();
            void Upload(Texture2D tex) {
                if (tex == null) return;
                fd.thumb = tex;
                _ = FirebaseStoryMakerDBManager.Instance.UploadTexture(tex, folder, id, uid);
            }
            if (source.thumb != null)
                Upload(source.thumb);
            else
                FirebaseStoryMakerDBManager.Instance.DownloadTexture(folder, source.id, Upload, userId: source.userID);
        }

        static void SaveMetadata(FilmData fd) {
            ServerFilmData sfd = new ServerFilmData {
                name = fd.name,
                speed = fd.speed,
                userID = Data.Instance.userData.userDataInDatabase.uid,
                isPublic = fd.isPublic,
                timestamp = fd.timestamp,
                tags = fd.tags,
                creators = fd.creators
            };
            FirebaseStoryMakerDBManager.Instance.UpdateFilmDataToServer(fd.id, sfd);
        }

        // The copies the story had are kept (a copy does not change); the new works get theirs
        static void SaveAssets(string storyId, List<SceneData> scenes, StoryAssetsData previous) {
            HashSet<string> characterIds = new HashSet<string>();
            HashSet<string> objectIds = new HashSet<string>();
            StoryAssets.CollectIds(scenes, characterIds, objectIds);
            StoryAssets.LoadMissing(characterIds, objectIds, previous, () => {
                StoryAssetsData assets = StoryAssets.Build(characterIds, objectIds, previous, true);
                FirebaseStoryMakerDBManager.Instance.SaveStoryAssetsToServer(storyId, assets);
            });
        }
    }
}
