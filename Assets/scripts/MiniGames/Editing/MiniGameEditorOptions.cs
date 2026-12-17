using System;
using BoardItems;
using BoardItems.BoardData;
using UnityEngine;

namespace MiniGames.Editing
{
    // What each part of a minigame can be
    // Figure: a character or an object
    public enum MiniGameOptionKind { Background, Character, Object, Story, Figure }

    // The thumbnail saved with a story, for the thumbnail of the minigame that has it as its splash
    public static class MiniGameStoryThumb
    {
        // onDone(null): there is no such story, or it has no thumbnail
        public static void Load(string id, Action<Texture2D> onDone) {
            string uid = Data.Instance.userData.userDataInDatabase.uid;
            FilmData film = Data.Instance.scenesData.userFilmsData?.Find(f => f.id == id);
            string owner = uid;
            if (film == null) {
                film = Data.Instance.scenesData.filmsData?.Find(f => f.id == id);
                owner = film?.userID;
            }
            if (film == null || film.thumb != null || string.IsNullOrEmpty(owner)) {
                onDone(film?.thumb);
                return;
            }
            Data.Instance.cacheData.LoadImage(MetadataTypes.stories.ToString(), id, onDone, film.timestamp, owner);
        }
    }
}
