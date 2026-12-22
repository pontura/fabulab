using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace BoardItems.BoardData
{

    [Serializable]
    public class SObjectData : SOPartData
    {
        public types type;

        public enum types
        {
            generic,
            background
        }
        

        public new SObjectServerData GetServerData()
        {
            SObjectServerData csd = new SObjectServerData();
            List<ServerIData> csdItems = new List<ServerIData>();
            foreach (SavedIData sid in items)
            {
                csdItems.Add(sid.GetServerIData());
            }
            csd.type = type;
            csd.items = csdItems;
            csd.bg = bg;
            return csd;
        }

        public void LoadServerData(SObjectServerData serverData)
        {
            items = new List<SavedIData>();
            // An object saved without pieces has no items in the database: it loads empty
            foreach (ServerIData sid in serverData.items ?? new List<ServerIData>())
            {
                if (sid == null) continue;
                SavedIData savedData = new SavedIData();
                savedData.LoadServerData(sid);
                items.Add(savedData);
            }
            type = serverData.type;
            bg = serverData.bg;
        }

    }
}
