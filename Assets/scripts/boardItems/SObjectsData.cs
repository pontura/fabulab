using BoardItems.BoardData;
using Firebase.Analytics;
using Firebase.Database;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UI;
using UnityEngine;
using Yaguar.Auth;
using Yaguar.StoryMaker.DB;
using Yaguar.StoryMaker.Editor;
using Yaguar.FirebaseRest;

namespace BoardItems
{
    public class SObjectsData : MonoBehaviour
    {
        [field: SerializeField] public Vector2Int ThumbSize { get; private set; }

        public List<SObjectData> data;
        public List<SObjectData> othersData;
        public List<PropMetaData> metaData;
        public List<PropMetaData> userMetaData;

        // The work the one being saved as new comes from (another user's, or a duplicate): its creators are kept
        // (WorkCreators). Empty: made from scratch. Cleared when a work is opened in the board (BoardUI.LoadWork)
        public string CopySourceId { get; set; } = "";

        string initTimeStamp;

        [SerializeField] SObjectData.types currentType;
        public SObjectData.types Type { 
            get { return this.currentType; }
            set
            {
                print("Type" + currentType);
                this.currentType = value;
            }
        }
        public string GetTypeByEnum(int id)
        {
            switch(id)
            {
                case 0: return "OBJETO";
                default: return "FONDO";
            }
        }
        public void SetType(SObjectData.types type) { this.currentType = type; }
        public List<SObjectData> GetDataByType(SObjectData.types type)
        {
            return data.FindAll(x => x.type == type);
        }
        public PropMetaData GetMeta(string id)
        {
            return metaData.Find(x => x.id == id);
        }
        public List<PropMetaData> GetMetadataByType(SObjectData.types type)
        {
            return metaData.FindAll(x => x.type == type);
        }

        public List<PropMetaData> GetUserMetadataByType(SObjectData.types type)
        {
            return userMetaData.FindAll(x => x.type == type);
        }

        [SerializeField] string currentID;

        SObjectData currentSO;
        Dictionary<string, ServerPartMetaData> serverPartsMetaData;


        private void Start()
        {
            FirebaseAuthManager.Instance.OnTokenUpdated += OnTokenUpdated;
            Events.OnPropReset += OnPropReset;
        }

        private void OnDestroy()
        {
            FirebaseAuthManager.Instance.OnTokenUpdated -= OnTokenUpdated;
            Events.OnPropReset -= OnPropReset;
        }

        void OnPropReset() {
            Debug.Log("# OnProp");
            currentID = "";
        }

        void OnTokenUpdated()
        {
            Debug.Log("#OnTokenUpdated");
            if (Data.Instance.userData.IsLogged())
            {
                CancelInvoke();
                LoadSOMetadataFromServer();
            }
            else
                Invoke("OnTokenUpdated", 0.1f); // the user is set at once after the token: checked again soon
        }
        // Others' objects can only be loaded once the metadata is here (it says who owns each object)
        public bool MetadataLoaded { get; private set; }
        System.Action onMetadataLoaded;

        void WhenMetadataLoaded(System.Action action)
        {
            if (MetadataLoaded)
                action();
            else
                onMetadataLoaded += action;
        }

        void LoadSOMetadataFromServer()
        {
            Debug.Log("#Load SO MetadataFromServer");
            MetadataLoaded = false;
            metaData = new List<PropMetaData>();
            FirebaseStoryMakerDBManager.Instance.LoadMetadataFromServer(MetadataTypes.so.ToString(), OnLoadSODataFromServer);
        }
        string lastID = "";
        System.Action<SObjectData> OnSoSaved;
        public void SaveSO(Texture2D tex, System.Action<SObjectData> OnSoSaved = null)
        {
            this.OnSoSaved = OnSoSaved;
            Events.OnLoading(true);
            lastID = currentID;
            SObjectData wd = GetSO(currentID);
            if (wd == null)
            {
                wd = new SObjectData();
                wd.id = "";
            }

            wd.bg = Data.Instance.palettesManager.bgColorName;
            wd.type = currentType;
            wd.thumb = TextureUtils.GPUScaleTexture(tex, ThumbSize.x, ThumbSize.y);
            wd.items = GetBoardItems();
            currentSO = wd;

            if (currentSO.id == "")
            {
                data.Add(wd);
                FirebaseStoryMakerDBManager.Instance.SaveToServer(MetadataTypes.so.ToString(), wd.GetServerData(), OnSavedToServer);
            }
            else
            {
                FirebaseStoryMakerDBManager.Instance.UpdateDataToServer(MetadataTypes.so.ToString(), wd.id, wd.GetServerData(), OnSavedToServer);
            }
        }

        // The pieces of the work open in the board, as they are saved (also the objects placed in a background)
        public List<SavedIData> GetBoardItems()
        {
            List<SavedIData> items = new List<SavedIData>();
            List<ItemInScene> mirrors = new List<ItemInScene>();
            foreach (ItemInScene iInScene in UIManager.Instance.boardUI.items.all)
            {
                bool isMirror = false;
                foreach (ItemInScene m in mirrors)
                {
                    isMirror = (iInScene == m);
                }
                if (!isMirror)
                {
                    int newPartID = (int)iInScene.data.part;


                    SavedIData sd = new SavedIData();

                    if (iInScene.data.soID != "")
                        sd.soID = iInScene.data.soID;
                    else
                    {
                        sd.id = iInScene.data.id;
                        sd.galleryID = iInScene.data.galleryID;

                        ItemInScene mirror = iInScene.GetMirror();
                        if (mirror != null)
                            mirrors.Add(mirror);
                    }

                    sd.part = newPartID;
                    sd.position = iInScene.data.position;
                    sd.rotation = iInScene.data.rotation;
                    sd.scale = iInScene.data.scale;
                    sd.flipX = iInScene.data.flipX;
                    sd.anim = iInScene.data.anim;
                    sd.color = iInScene.data.colorName;
                    items.Add(sd);

                }
                // UIManager.Instance.boardUI.items.Delete(iInScene);
            }
            return items;
        }

        System.Action<bool, string> OnDuplicated;
        public void Duplicate(string id, System.Action<bool, string> OnDuplicated) {
            this.OnDuplicated = OnDuplicated;
            print("duplicate SO " + id);
            string otherUserID;
            PropMetaData pdata = metaData.Find(x => x.id == id);
            otherUserID = pdata.userID;
            if (data == null) {
                Debug.LogError("No se ha encontrado el character a duplicar");
                return;
            }
            FirebaseStoryMakerDBManager.Instance.LoadAssetFromServer(id, (success, key, d) => {
                if (success) {
                    currentID = "";
                    currentSO = new SObjectData();
                    currentSO.id = key;
                    currentSO.LoadServerData(d);
                    currentSO.type = pdata.type;
                    data.Add(currentSO);

                    Data.Instance.cacheData.LoadImage(MetadataTypes.so.ToString(), id, (tex) => {
                        currentSO.thumb = tex;
                        FirebaseStoryMakerDBManager.Instance.SaveToServer(MetadataTypes.so.ToString(), currentSO.GetServerData(), OnSavedToServer);
                    }, pdata.timestamp, otherUserID);
                    
                } else {
                    Debug.Log("Fail getting Character Data");
                }

            }, otherUserID);




        }
        
        void OnSavedToServer(bool success, string id)
        {
            Debug.Log("% OnSavedToServer " + success + " id: " + id);
            if (!success) {
                
                OnDuplicated?.Invoke(success, id);
                OnDuplicated = null;
                return;
            }

            string tstamp = DateTime.UtcNow.ToString("o");
            PropMetaData md = null;
            Debug.Log("% currentID: " + currentID);
            if (currentID == "") // is new character
            {
                md = new PropMetaData() { id = id, type = currentSO.type, userID = Data.Instance.userData.userDataInDatabase.uid, timestamp = tstamp };
                // Made from another one: its creators, plus the user
                PropMetaData source = string.IsNullOrEmpty(CopySourceId) ? null : GetMeta(CopySourceId);
                md.creators = WorkCreators.ModifiedBy(source?.creators, md.userID, source?.userID);
                userMetaData.Add(md);
                metaData.Add(md);
            } else {
                md = userMetaData.Find(x => x.id == currentID);
                md.timestamp = tstamp;
                md.creators = WorkCreators.ModifiedBy(md.creators, Data.Instance.userData.userDataInDatabase.uid, md.userID);
            }
            CopySourceId = "";

            metaData = metaData.OrderByDescending(x => x.likes).ToList();
            userMetaData = userMetaData.OrderByDescending(x => x.timestamp).ToList();

            currentSO.id = id;

            // A background or object made or edited from the minigame editor: it gets the tag "minigame" (only the
            // backgrounds with it are offered there), and the editor uses it once back there
            bool forMiniGame = OnDuplicated == null && MiniGames.Editing.MiniGameCreation.IsCreating(
                md.type == SObjectData.types.background ? MiniGames.Editing.MiniGameOptionKind.Background : MiniGames.Editing.MiniGameOptionKind.Object);
            if (forMiniGame) {
                md.AddTag(MiniGames.Editing.MiniGameCreation.TagId);
                // Without a name: the title of its part of the minigame
                MiniGames.Editing.MiniGameCreation.ApplyDefaultName(md);
                MiniGames.Editing.MiniGameCreation.OnCreated(id);
            }

            print("OnSavedToServer " + md + "   new id: " + id + " lastID:" + lastID);

            FirebaseStoryMakerDBManager.Instance.UploadTexture(currentSO.thumb, MetadataTypes.so.ToString(), currentSO.id, Data.Instance.userData.userDataInDatabase.uid, onDone: () => {
                SaveMetadata(md);
                Events.OnLoading(false);
                if (OnDuplicated != null) {
                    OnDuplicated?.Invoke(success, id);
                    OnDuplicated = null;
                } else {
                    print("OnSavedToServer StoryMakerEvents.isEditing:" + StoryMakerEvents.isEditing);
                    if(StoryMakerEvents.isEditing || global::UI.BackgroundObjectCreation.IsActive)
                    {
                        // Back to the story, or to the background the object was made for: OnSoSaved (ObjectsEdition)
                    } else if (forMiniGame)
                    {
                        // Back to the minigame editor (MiniGameEditorScreen), that assigns it
                        UIManager.Instance.Home();
                    } else
                    {
                        UIManager.Instance.ShowWorkDetail(currentSO);
                        if (FirebaseAuthManager.Instance.IsAnonymousUser()) {
                            Events.ShowRegisterPopup();
                        }
                    }
                    if(OnSoSaved != null)
                    {                                
                        OnSoSaved(currentSO);
                        OnSoSaved = null;
                    }       
                }
            });

            
        }

        void SaveMetadata(PropMetaData md, System.Action<bool, string> OnDone = null) {
            ServerPropMetaData swmd = new ServerPropMetaData();
            swmd.userID = md.userID;
            swmd.type = md.type;
            swmd.timestamp = md.timestamp;
            swmd.isPublic = md.isPublic;    
            swmd.name = md.name;            
            swmd.tags = md.tags;
            swmd.creators = md.creators;
            FirebaseStoryMakerDBManager.Instance.UpdateMetadataToServer(MetadataTypes.so.ToString(), md.id, swmd, OnDone);
        }

        public void SaveInfo(string id, bool isPublic, string name, List<string> selectedTagsID, System.Action<bool, string> OnDone)
        { 
            PropMetaData md = metaData.Find(x => x.id == id);
            md.isPublic = isPublic;
            md.name = name;
            if(selectedTagsID.Count>0)
            {
                md.tags = new List<string>();
                foreach(string t in selectedTagsID)
                {
                    md.AddTag(t);
                    print("AddTag " + t);
                }
            }
            SaveMetadata(md, OnDone);
        }
       
        
        public void OnLoadSODataFromServer(List<CharacterMetaData> sfds)
        {
            //Debug.Log("% OnLoadSODataFromServer !!");
            foreach (CharacterMetaData sfd in sfds.OrderByDescending(x => x.likes).ToList()) {
                PropMetaData pmd = sfd as PropMetaData;
                metaData.Add(pmd);
                /*
                FirebaseStoryMakerDBManager.Instance.DownloadTexture(MetadataTypes.so.ToString(), pmd.id, (tex) => {
                    pmd.thumb = tex;
                    if (pmd.userID == Data.Instance.userData.userDataInDatabase.uid) {
                        SObjectData od = data.Find(x => x.id == pmd.id);
                        if (od != null)
                            od.thumb = pmd.thumb;
                    }
                }, pmd.userID);*/

                /* FirebaseStoryMakerDBManager.Instance.UploadTexture(sfd.thumb, MetadataTypes.so.ToString(), sfd.id, sfd.userID, () => {
                     DatabaseReference reference = FirebaseDatabase.DefaultInstance.GetReference("metadata/so/" + sfd.id + "/thumb");
                     reference.RemoveValueAsync().ContinueWithOnMainThread(task => {
                         if (task.IsFaulted || task.IsCanceled) {
                             Debug.Log("#Delete SO thumb FAIL");
                             Debug.Log(task.Exception);
                         } else {
                             Debug.Log("#Delete SO thumb metadata/characters/" + sfd.id);
                         }
                     });
                 });*/

            }
            userMetaData = metaData.FindAll(x => x.userID == Data.Instance.userData.userDataInDatabase.uid);
            data = new();
            FirebaseStoryMakerDBManager.Instance.LoadUserAssetsFromServer(MetadataTypes.so.ToString(), LoadAssetsFromServer);

            initTimeStamp = DateTime.UtcNow.ToString("o");
#if UNITY_WEBGL && !UNITY_EDITOR
            //Debug.Log("# AKA " + gameObject.name);
            var listener = gameObject.AddComponent<StreamListener>();
            listener.OnDataReceived += (id, data, isPatch) => {
                PropMetaData cmd = metaData.Find(x => x.id == id);
                if (cmd != null) {
                    // Updated in place: the list (and whoever holds it) keeps the same object
                    if (isPatch)
                        StreamPatch.ApplyTo(cmd, data);
                    else
                        StreamPatch.Replace(cmd, data, typeof(ServerPropMetaData));

                    FirebaseStoryMakerDBManager.Instance.DownloadTexture(MetadataTypes.so.ToString(), cmd.id, (tex) => {
                        cmd.thumb = tex;
                        Events.OnPropMetadataUpdated(cmd);
                    }, userId: cmd.userID);

                    metaData = metaData.OrderByDescending(x => x.timestamp).ToList();
                    userMetaData = userMetaData.OrderByDescending(x => x.timestamp).ToList();
                } else {
                    // Some fields of an item that is not in the list: they are not a whole item
                    if (isPatch)
                        return;
                    cmd = Newtonsoft.Json.JsonConvert.DeserializeObject<PropMetaData>(data);
                    cmd.id = id;
                    FirebaseStoryMakerDBManager.Instance.DownloadTexture(MetadataTypes.so.ToString(), cmd.id, (tex) => {
                        cmd.thumb = tex;
                        Events.OnPropMetadataAdded(cmd);
                    }, userId: cmd.userID);
                    metaData.Insert(0, cmd);

                    if (cmd.userID == Data.Instance.userData.userDataInDatabase.uid)
                        userMetaData.Insert(0, cmd);
                }
            };
            listener.OnRemoved += (id) => {
                PropMetaData cmd = metaData.Find(x => x.id == id);
                if (cmd != null) {
                    metaData.Remove(cmd);
                    userMetaData.Remove(cmd);
                    Events.OnPropMetadataRemoved(cmd.id);
                }
            };

            listener.Init("/metadata/so.json");
#else
            var partMetadata = FirebaseDatabase.DefaultInstance.GetReference("metadata/so/");
            partMetadata.ChildAdded += OnPropAdded;
            partMetadata.ChildChanged += OnPropChanged;
            partMetadata.ChildRemoved += OnPropRemoved;
#endif

            MetadataLoaded = true;
            System.Action pending = onMetadataLoaded;
            onMetadataLoaded = null;
            pending?.Invoke();
        }

        void OnPropAdded(object sender, ChildChangedEventArgs args) {
            if (args.DatabaseError != null) {
                Debug.LogError(args.DatabaseError.Message);
                return;
            }

            DataSnapshot snapshot = args.Snapshot;
            if (snapshot.Exists) {
                if (!snapshot.HasChild("timestamp"))
                    return;

                string timestamp = snapshot.Child("timestamp").Value as string;
                if (timestamp == null || timestamp == "" || String.Compare(timestamp, initTimeStamp) < 0)
                    return;

                Debug.Log("% OnPartAdded: " + timestamp + " > " + initTimeStamp);
                PropMetaData pmd = metaData.Find(x => x.id == snapshot.Key);
                if (pmd != null) {
                    SetPropChanged(pmd, snapshot);
                } else {

                    pmd = new PropMetaData();
                    pmd.type = (SObjectData.types)((int)(long)snapshot.Child("type").Value);
                    pmd.id = snapshot.Key;
                    pmd.userID = snapshot.Child("userID").Value as string;
                    pmd.name = snapshot.Child("name").Value as string;
                    pmd.isPublic = snapshot.HasChild("isPublic") ? (bool)snapshot.Child("isPublic").Value : false;
                    pmd.likes = snapshot.HasChild("likes") ? (int)(long)snapshot.Child("likes").Value : 0;
                    if (snapshot.HasChild("timestamp"))
                        pmd.timestamp = snapshot.Child("timestamp").Value as string;
                    else
                        pmd.timestamp = DateTime.MinValue.ToUniversalTime().ToString("o");

                    if (snapshot.HasChild("creators")) {
                        foreach (var uid in snapshot.Child("creators").Children)
                            pmd.AddCreator(uid.Value as string);
                    }
                    if (snapshot.HasChild("tags")) {
                        foreach (var tagID in snapshot.Child("tags").Children)
                            pmd.AddTag(tagID.Value as string);
                    }

                    FirebaseStoryMakerDBManager.Instance.DownloadTexture(MetadataTypes.so.ToString(), pmd.id, (tex) => {
                        pmd.thumb = tex;
                        Events.OnPropMetadataAdded(pmd);
                    }, userId:pmd.userID);
                    metaData.Insert(0, pmd);

                    if (pmd.userID == Data.Instance.userData.userDataInDatabase.uid)
                        userMetaData.Insert(0, pmd);                    
                }
            }
        }

        void OnPropChanged(object sender, ChildChangedEventArgs args) {
            if (args.DatabaseError != null) {
                Debug.LogError(args.DatabaseError.Message);
                return;
            }

            Debug.Log("% OnPartChanged: " + args.Snapshot.GetRawJsonValue());

            DataSnapshot snapshot = args.Snapshot;
            if (snapshot.Exists) {
                PropMetaData pmd = metaData.Find(x => x.id == snapshot.Key);
                if (pmd == null) {
                    return;
                }

                SetPropChanged(pmd, snapshot);
                /*if (sfd.userID == Data.Instance.userData.userDataInDatabase.uid)
                    userFilmsData.Insert(0, fd);*/
            }
        }

        void SetPropChanged(PropMetaData pmd, DataSnapshot child) {
            if (child.HasChild("timestamp"))
                pmd.timestamp = child.Child("timestamp").Value as string;
            else
                pmd.timestamp = DateTime.MinValue.ToUniversalTime().ToString("o");

            pmd.isPublic = child.HasChild("isPublic") ? (bool)child.Child("isPublic").Value : false;
            pmd.name = child.Child("name").Value as string;
            pmd.likes = child.HasChild("likes") ? (int)(long)child.Child("likes").Value : 0;

            // pmd.tags = new List<string>();
            // if(child.HasChild("tags"))
            // {
            //     pmd.tags.Add(child.Child("tags").Value as string);
            // } 

            FirebaseStoryMakerDBManager.Instance.DownloadTexture(MetadataTypes.so.ToString(), pmd.id, (tex) => {
                pmd.thumb = tex;
                Events.OnPropMetadataUpdated(pmd);
            }, userId:pmd.userID);

            metaData = metaData.OrderByDescending(x => x.likes).ToList();
            userMetaData = userMetaData.OrderByDescending(x => x.timestamp).ToList();            

        }

        void OnPropRemoved(object sender, ChildChangedEventArgs args) {
            if (args.DatabaseError != null) {
                Debug.LogError(args.DatabaseError.Message);
                return;
            }

            Debug.Log("% OnPartRemoved: " + args.Snapshot.GetRawJsonValue());

            DataSnapshot snapshot = args.Snapshot;
            if (snapshot.Exists) {
                PropMetaData pmd = metaData.Find(x => x.id == snapshot.Key);
                if (pmd != null) {
                    metaData.Remove(pmd);
                    userMetaData.Remove(pmd);
                    Events.OnPropMetadataRemoved(pmd.id);
                }
            }
        }

        void LoadAssetsFromServer(Dictionary<string, SObjectServerData> d)
        {
            foreach (KeyValuePair<string, SObjectServerData> e in d)
            {
                //Debug.Log("#Load SO FromServer " + e.Key + ": " + e.Value);
                // A broken entry must not stop the load of the others (the user data would never finish loading)
                if (e.Value == null) {
                    Debug.LogWarning("SObjectsData: object without data, skipped: " + e.Key);
                    continue;
                }
                SObjectData wd = new SObjectData();
                wd.id = e.Key;
                wd.LoadServerData(e.Value);
                PropMetaData p = metaData.Find(x => x.id == wd.id);
                wd.thumb = p?.thumb;
                data.Add(wd);
            }
        }

        public string GetCurrent()
        {
            return currentID;
        }
        public bool IsMyObject()
        {
            PropMetaData d = metaData.Find(x => x.id == currentID);
            return d.userID == Data.Instance.userData.userDataInDatabase.uid;
        }
        public SObjectData GetSO(string id)
        {
            return data.Find(x => x.id == id);
        }

        public SObjectData GetOthersSO(string id) {
            return othersData.Find(x => x.id == id);
        }

        public SObjectData SetCurrentID(string id)
        {
            print("current id: " + id);
            currentID = id;
            SObjectData o = data.Find(x => x.id == id);
            return o;
        }

        public void LoadOthersObject(string id, System.Action<SObjectData> OnDone)
        {
            if (othersData == null)
                othersData = new List<SObjectData>();
            SObjectData chd = othersData.Find(x => x.id == id);
            if (chd != null)
            {
                OnDone(chd);
                FabulabAnalytics.LogEvent(
                    "open_others_object_" + chd.type,
                    new System.Collections.Generic.Dictionary<string, object> { { "item_id", id } }
                );
            }
            else if (!MetadataLoaded)
            {
                WhenMetadataLoaded(() => LoadOthersObject(id, OnDone));
            }
            else
            {
                PropMetaData chmd = metaData.Find(x => x.id == id);
                if (chmd == null)
                {
                    Debug.Log("Fail getting Prop Meta Data: "+id);
                    OnDone(null);
                    return;
                }

                FirebaseStoryMakerDBManager.Instance.LoadAssetFromServer(id, (success, key, data) =>
                {
                    if (success)
                    {
                        SObjectData chD = othersData.Find(x => x.id == key);
                        if (chD != null)
                        {
                            Debug.Log("& othersData != null");
                            OnDone(chD);
                            FabulabAnalytics.LogEvent(
                                "open_others_object_" + chD.type,
                                new System.Collections.Generic.Dictionary<string, object> { { "item_id", id } }
                            );
                            return;
                        }
                        chD = new SObjectData();
                        chD.id = key;
                        chD.LoadServerData(data);
                        chD.version = chmd.timestamp;
                        chD.thumb = chmd.thumb;
                        chD.type = chmd.type;
                        othersData.Add(chD);
                        OnDone(chD);
                        FabulabAnalytics.LogEvent(
                            "open_others_object_" + chD.type,
                            new System.Collections.Generic.Dictionary<string, object> { { "item_id", id } }
                        );
                    }
                    else
                    {
                        Debug.Log("Fail getting Character Data");
                        OnDone(null);
                    }

                }, chmd.userID);

                Debug.Log("& LoadOthersObject " + id);

            }

        }

        public void ResetCurrentID()
        {
            Debug.Log("ResetCurrentID ");
            currentID = "";
        }

        public void RemoveSO(string id) {
            data.RemoveAll(x => x.id == id);
            othersData.RemoveAll(x => x.id == id);
        }

        public bool HasAnims(string id)
        {
            return false;
        }


        void AddPart(SObjectData wd)
        {
            data.Add(wd);
        }
        public List<SObjectData> GetPreset()
        {
            return data;
        }
    }

}
