using BoardItems;
using BoardItems.BoardData;
using BoardItems.Characters;
using MiniGames.Editing;
using System.Collections.Generic;

namespace UI
{
    // A new object made from the background being edited (the "+" of its objects tab, SOSelector). The background
    // is kept as it is in the board (saved or not) while the object is made in the same board; once the object is
    // saved, the background opens again with the object in it. Leaving the object without saving (back button) opens
    // the background again as it was
    public static class BackgroundObjectCreation
    {
        class Stash {
            public string id;
            public string copySourceId;
            public PalettesManager.colorNames bg;
            public List<SavedIData> items;
            public bool unsavedChanges;
        }
        static Stash stash;

        public static bool IsActive => stash != null;

        public static void Begin() {
            if (IsActive) return;
            SObjectsData so = Data.Instance.sObjectsData;
            stash = new Stash {
                id = so.GetCurrent(),
                copySourceId = so.CopySourceId,
                bg = Data.Instance.palettesManager.bgColorName,
                items = so.GetBoardItems(),
                unsavedChanges = UIManager.Instance.hasUnsavedChanges
            };
            // The object is not the work being made for a minigame (if the background is)
            MiniGameCreation.Suspend();
            UIManager.Instance.NewObjectForBackground();
        }

        // The object made was saved: the background gets it, in its middle
        public static void OnObjectSaved(SObjectData saved) {
            if (!IsActive) return;
            if (saved != null && !string.IsNullOrEmpty(saved.id)) {
                stash.items.Add(new SavedIData {
                    soID = saved.id,
                    part = (int)CharacterPartsHelper.parts.BODY,
                    position = UnityEngine.Vector3.zero,
                    rotation = UnityEngine.Vector3.zero,
                    scale = UnityEngine.Vector3.one
                });
                stash.unsavedChanges = true;
            }
            Restore();
        }

        // Left without saving it
        public static void Cancel() {
            if (IsActive)
                Restore();
        }

        static void Restore() {
            Stash s = stash;
            stash = null;
            MiniGameCreation.Resume();

            SObjectsData so = Data.Instance.sObjectsData;
            so.SetType(SObjectData.types.background);
            so.SetCurrentID(s.id);
            SObjectData background = new SObjectData {
                id = s.id,
                type = SObjectData.types.background,
                bg = s.bg,
                items = s.items
            };

            BoardUI board = UIManager.Instance.boardUI;
            board.SetEditingType(BoardUI.editingTypes.OBJECT);
            board.items.DeleteAll();
            board.OpenWork(background);
            // After opening it: a work opened is taken as made from nothing
            so.CopySourceId = s.copySourceId;
            Events.ShowScreen(UIManager.screenType.Creation_Objects);
            Events.SetChangesMade(s.unsavedChanges);
        }
    }
}
