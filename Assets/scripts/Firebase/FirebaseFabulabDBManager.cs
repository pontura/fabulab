using BoardItems;
//using static BoardItems.AlbumData;
using BoardItems.BoardData;
using Firebase.Database;
using Firebase.Extensions;
using Firebase.Functions;
using Firebase.Storage;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using Yaguar.Auth;
using Yaguar.DB;
using Yaguar.StoryMaker.Editor;

namespace Yaguar.StoryMaker.DB
{
    public class FirebaseStoryMakerDBManager : FirebaseDBManager
    {
        public new static FirebaseStoryMakerDBManager Instance { get { return mInstance; } }
        static FirebaseStoryMakerDBManager mInstance = null;

        [SerializeField] bool getDownloadedData;
        [SerializeField] long downloadedData;

        [Serializable]
        public class PostResponse
        {
            public string name;
        }

        private void Awake() {
            if (Instance != null) {
                UnityEngine.Debug.LogError($"There should be only one {nameof(FirebaseStoryMakerDBManager)} in the Scene!. Destroying...");
                Destroy(gameObject);
                return;
            }
            mInstance = this;
            DontDestroyOnLoad(this.gameObject);
            _uid = PlayerPrefs.GetString("uid", "");

#if UNITY_EDITOR
            var db = FirebaseDatabase.DefaultInstance;
            db.SetPersistenceEnabled(false);
#endif
        }
        void Start() {
            FirebaseAuthManager.Instance.OnFirebaseAuthenticated += OnFirebaseAuthenticated;

            //var functions = FirebaseFunctions.DefaultInstance;
            //functions.UseFunctionsEmulator("http://127.0.0.1:5001");
        }

        private void OnDestroy() {
            if (FirebaseAuthManager.Instance != null)
                FirebaseAuthManager.Instance.OnFirebaseAuthenticated -= OnFirebaseAuthenticated;
        }

        void OnFirebaseAuthenticated(string username, string email, string uid) {
            Debug.Log("#OnFirebaseAuthenticated ");
            Firebase.Analytics.FirebaseAnalytics.SetUserProperty("platform", "mobile");
            _uid = uid;
        }

        public override IFirebaseDBManager GetInstance() {
            return FirebaseStoryMakerDBManager.Instance;
        }

        public void UpdateDataToServer(string type, string characterId, SOPartServerData soData, System.Action<bool, string> callback) {
            DatabaseReference reference = FirebaseDatabase.DefaultInstance.GetReference(type + "/" + _uid + "/" + characterId);
            string s = JsonConvert.SerializeObject(soData);
            reference.SetRawJsonValueAsync(s).ContinueWithOnMainThread(task => {
                if (task.IsFaulted || task.IsCanceled) {
                    Debug.Log("#UpdateCharacterToServer FAIL");
                    Debug.Log(task.Exception);
                } else {
                    try {
                        callback(true, characterId);
                    } catch (Exception ex) {
                        Debug.LogError($"Error en callback: {ex}");
                    }
                }
            });
            Debug.Log("Server: UpdateCharacterToServer");
            //print("UpdateCharacterToServer url : " + url);
        }

        // The user whose session signs the writes (to find out why one is refused)
        static string SignedInUid() {
#if UNITY_WEBGL && !UNITY_EDITOR
            // The WebGL player has no Firebase SDK: the database goes over REST with this session
            return Yaguar.FirebaseRest.FirebaseRestSession.Uid;
#else
            return Firebase.Auth.FirebaseAuth.DefaultInstance.CurrentUser?.UserId;
#endif
        }

        public void SaveToServer(string type, SOPartServerData soData, System.Action<bool, string> callback) {
            if (_uid == null || _uid.Length == 0) {
                Debug.LogError("Trying to save character without user id");
                return;
            }
            DatabaseReference reference = FirebaseDatabase.DefaultInstance.GetReference(type + "/" + _uid);
            string s = JsonConvert.SerializeObject(soData);
            string key = reference.Push().Key;
            reference.Child(key).SetRawJsonValueAsync(s).ContinueWithOnMainThread(task => {
                if (task.IsFaulted || task.IsCanceled) {
                    Exception error = task.Exception?.GetBaseException();
                    Debug.LogError("#Save" + type + "ToServer FAIL (" + type + "/" + _uid + "/" + key + ", auth: "
                        + SignedInUid() + "): "
                        + (error != null ? error.Message : "canceled") + "\nJSON: " + s);
                } else {
                    try {
                        callback(true, key);
                        Debug.Log("Response: " + key);
                    } catch (Exception ex) {
                        Debug.LogError($"Error en callback: {ex}");
                    }
                }
            });
            Debug.Log("SaveToServer:" + type + " ToServer");
        }

        public void DeletePart(string type, string id, System.Action<string> callback, string userId) {
            if (!Data.Instance.userData.isAdmin && userId != Data.Instance.userData.userDataInDatabase.uid)
                return;

            DatabaseReference reference = FirebaseDatabase.DefaultInstance.GetReference(type + "/" + userId + "/" + id);
            reference.RemoveValueAsync().ContinueWithOnMainThread(task => {
                if (task.IsFaulted || task.IsCanceled) {
                    Debug.Log("#DeleteCharacter FAIL");
                    Debug.Log(task.Exception);
                } else {
                    DeletePartMetadataFromServer(type, id);
                    DeleteImage(type, id, userId);
                    try {
                        callback(id);
                    } catch (Exception ex) {
                        Debug.LogError($"Error en callback: {ex}");
                    }
                }
            });
            Debug.Log("Server: DeletePart " + type + " " + id);
            //Debug.Log(url);
        }

        public void DeletePartMetadataFromServer(string type, string id) {
            //Debug.Log("ACA");
            DatabaseReference reference = FirebaseDatabase.DefaultInstance.GetReference("metadata/" + type + "/" + id);
            reference.RemoveValueAsync().ContinueWithOnMainThread(task => {
                if (task.IsFaulted || task.IsCanceled) {
                    Debug.Log("#DeletePartMetadataFromServer FAIL");
                    Debug.Log(task.Exception);
                }
            });
            Debug.Log("Server: DeletePartMetadataFromServer");
            //Debug.Log(url);
        }
        public void LoadUserAssetsFromServer(string type, System.Action<Dictionary<string, CharacterServerData>> callback) {

            DatabaseReference reference = FirebaseDatabase.DefaultInstance.GetReference(type + "/" + _uid);
            reference.GetValueAsync().ContinueWithOnMainThread(task => {

                if (task.IsFaulted || task.IsCanceled) {
                    Debug.Log("#LoadUserCharactersFromServer FAIL");
                    Debug.Log(task.Exception);
                } else if (task.IsCompleted) {
                    try {
                        //SceneDataFabulabLyna[] sds = JsonConvert.DeserializeObject<SceneDataFabulabLyna[]>(task.Result.GetRawJsonValue());
                        //Debug.Log(task.Result.GetRawJsonValue());
                        if (getDownloadedData) {
                            long downloaded = task.Result.GetRawJsonValue().Length;
                            downloadedData += downloaded;
                            Debug.Log("! Downloaded: " + downloaded);
                        }
                        DataSnapshot snapshot = task.Result;
                        Dictionary<string, CharacterServerData> d = new Dictionary<string, CharacterServerData>();
                        foreach (var child in snapshot.Children) {
                            string json = JsonConvert.SerializeObject(child.Value);
                            //Debug.Log(json);
                            if (!json.Contains("#"))
                                d.Add(child.Key, JsonConvert.DeserializeObject<CharacterServerData>(json));
                        }
                        /*Dictionary<string, string> d = JsonConvert.DeserializeObject<Dictionary<string, string>>(task.Result.GetRawJsonValue());
                        Debug.Log("# " + d.Count);*/
                        callback(d);
                    } catch (Exception ex) {
                        Debug.LogError($"Error en callback: {ex}");
                    }

                }
            });
            Debug.Log("Server: LoadUserCharactersFromServer");
            //print("LoadCharacterFromServer url : " + url);
        }
        public void LoadUserAssetsFromServer(string type, System.Action<Dictionary<string, SObjectServerData>> callback) {

            DatabaseReference reference = FirebaseDatabase.DefaultInstance.GetReference(type + "/" + _uid);
            reference.GetValueAsync().ContinueWithOnMainThread(task => {

                if (task.IsFaulted || task.IsCanceled) {
                    Debug.Log("#LoadUserCharactersFromServer FAIL");
                    Debug.Log(task.Exception);
                } else if (task.IsCompleted) {
                    try {
                        if (getDownloadedData) {
                            long downloaded = task.Result.GetRawJsonValue().Length;
                            downloadedData += downloaded;
                            Debug.Log("! Downloaded: " + downloaded);
                        }
                        //SceneDataLyna[] sds = JsonConvert.DeserializeObject<SceneDataLyna[]>(task.Result.GetRawJsonValue());
                        //Debug.Log(task.Result.GetRawJsonValue());
                        DataSnapshot snapshot = task.Result;
                        Dictionary<string, SObjectServerData> d = new Dictionary<string, SObjectServerData>();
                        foreach (var child in snapshot.Children) {
                            string json = JsonConvert.SerializeObject(child.Value);
                            //Debug.Log(json);
                            if (!json.Contains("#"))
                                d.Add(child.Key, JsonConvert.DeserializeObject<SObjectServerData>(json));
                        }
                        /*Dictionary<string, string> d = JsonConvert.DeserializeObject<Dictionary<string, string>>(task.Result.GetRawJsonValue());
                        Debug.Log("# " + d.Count);*/
                        callback(d);
                    } catch (Exception ex) {
                        Debug.LogError($"Error en callback: {ex}");
                    }

                }
            });
            Debug.Log("Server: LoadUserCharactersFromServer");
            //print("LoadCharacterFromServer url : " + url);
        }


        public void LoadCharacterFromServer(string characterId, System.Action<bool, string, CharacterServerData> callback, string userId = null) {
            if (userId == null)
                userId = Data.Instance.userData.userDataInDatabase.uid;

            DatabaseReference reference = FirebaseDatabase.DefaultInstance.GetReference("characters/" + userId + "/" + characterId);
            reference.GetValueAsync().ContinueWithOnMainThread(task => {
                if (task.IsFaulted || task.IsCanceled) {
                    Debug.Log("#LoadCharacterFromServer FAIL");
                    callback(false, "", null);
                    Debug.Log(task.Exception);
                } else if (task.IsCompleted) {
                    try {

                        //SceneDataFabulabLyna[] sds = JsonConvert.DeserializeObject<SceneDataFabulabLyna[]>(task.Result.GetRawJsonValue());
                        string data = task.Result.GetRawJsonValue();
                        if (getDownloadedData) {
                            long downloaded = data.Length;
                            downloadedData += downloaded;
                            Debug.Log("! Downloaded: " + downloaded);
                        }
                        //Debug.Log("# "+data);
                        callback(true, task.Result.Key, JsonConvert.DeserializeObject<CharacterServerData>(data));
                    } catch (Exception ex) {
                        Debug.LogError($"Error en callback: {ex}");
                    }
                }
            });
            Debug.Log("Server: LoadCharacterFromServer");
            //print("LoadCharacterFromServer url : " + url);
        }

        public void LoadAssetFromServer(string assetId, System.Action<bool, string, SObjectServerData> callback, string userId = null) {

            if (userId == null)
                userId = Data.Instance.userData.userDataInDatabase.uid;

            DatabaseReference reference = FirebaseDatabase.DefaultInstance.GetReference("so/" + userId + "/" + assetId);
            reference.GetValueAsync().ContinueWithOnMainThread(task => {
                if (task.IsFaulted || task.IsCanceled) {
                    Debug.Log("#LoadCharacterFromServer FAIL");
                    callback(false, "", null);
                    Debug.Log(task.Exception);
                } else if (task.IsCompleted) {
                    try {
                        //SceneDataFabulabLyna[] sds = JsonConvert.DeserializeObject<SceneDataFabulabLyna[]>(task.Result.GetRawJsonValue());
                        
                        string data = task.Result.GetRawJsonValue();
                        if (getDownloadedData) {
                            long downloaded = data.Length;
                            downloadedData += downloaded;
                            Debug.Log("! Downloaded: " + downloaded);
                        }
                        //  Debug.Log("# " + data);
                        callback(true, task.Result.Key, JsonConvert.DeserializeObject<SObjectServerData>(data));
                    } catch (Exception ex) {
                        Debug.LogError($"Error en callback: {ex}");
                    }
                }
            });
            Debug.Log("Server: LoadCharacterFromServer");
            //print("LoadCharacterFromServer url : " + url);
        }


        public void UpdateMetadataToServer(string type, string id, ServerCharacterMetaData swmd, System.Action<bool, string> OnDone = null) {
            if (id == null || id.Length == 0) {
                Debug.LogError("Trying to save metadata without id");
                return;
            }

            Debug.Log("#Save Metadata To Server type: " + type + ", id: " + id);
            DatabaseReference reference = FirebaseDatabase.DefaultInstance.GetReference("metadata/" + type + "/" + id);
            var jObject = JObject.FromObject(swmd);
            //string s = JsonConvert.SerializeObject(swmd);
            if (type == "so")
                jObject = JObject.FromObject(swmd as ServerPropMetaData);
            //JsonConvert.SerializeObject(swmd as ServerPropMetaData);
            reference.UpdateChildrenAsync(NormalizeDictionary(jObject)).ContinueWithOnMainThread(task => {
                if (task.IsFaulted || task.IsCanceled) {
                    Debug.Log("#SaveMetadataToServer FAIL");
                    Debug.Log(task.Exception);
                } else {
                    try {
                        if (OnDone != null)
                            OnDone(true, "Datos Actualizados!");
                    } catch (Exception ex) {
                        Debug.LogError($"Error en callback: {ex}");
                    }
                }
            });

            Debug.Log("Server: SaveMetadataToServer " + id);

        }


        public void LoadMetadataFromServer(string type, System.Action<List<CharacterMetaData>> callback) {
            DatabaseReference reference = FirebaseDatabase.DefaultInstance.GetReference("metadata/" + type);
            reference.GetValueAsync().ContinueWithOnMainThread(task => {

                if (task.IsFaulted || task.IsCanceled) {
                    Debug.LogError("Load " + type + " metadata failed: " + task.Exception);
                    // notifies anyway so whoever waits for the metadata doesn't hang
                    callback(new List<CharacterMetaData>());
                } else if (task.IsCompleted) {
                    //Debug.Log("#Load " + type + " MetadataFromServer IsCompleted");
                    try {
                        if (getDownloadedData) {
                            long downloaded = task.Result.GetRawJsonValue().Length;
                            downloadedData += downloaded;
                            Debug.Log("! Downloaded " + type + ": " + downloaded);
                        }
                        //Debug.Log(task.Result.GetRawJsonValue());
                        DataSnapshot snapshot = task.Result;

                        if (snapshot.Exists) {
                            //Debug.Log("#Load " + type + " MetadataFromServer exists");
                            List<CharacterMetaData> metas = new List<CharacterMetaData>();
                            //Debug.Log("#Load " + type + " MetadataFromServer snapshot Count: " + snapshot.Children.Count<DataSnapshot>());

                            foreach (var child in snapshot.Children) {
                                //Debug.Log(child.Key + ": " + child.Value.ToString());
                                CharacterMetaData fd = new CharacterMetaData();
                                if (type == "so") {
                                    fd = new PropMetaData();
                                    (fd as PropMetaData).type = (SObjectData.types)((int)(long)child.Child("type").Value);
                                }
                                fd.id = child.Key;
                                fd.userID = child.Child("userID").Value as string;
                                fd.name = child.Child("name").Value as string;
                                fd.likes = child.HasChild("likes") ? (int)(long)child.Child("likes").Value : 0;

                                fd.creators = new List<string>();
                                fd.tags = new List<string>();

                                //Debug.Log("______________isPublic " +child.HasChild("isPublic"));     
                                if (child.HasChild("isPublic")) {
                                    //Debug.Log("______________tiene isPublic " + (bool)child.Child("isPublic").Value );                      
                                    fd.isPublic = (bool)child.Child("isPublic").Value;
                                }

                                if (child.HasChild("timestamp"))
                                    fd.timestamp = child.Child("timestamp").Value as string;
                                else
                                    fd.timestamp = DateTime.MinValue.ToUniversalTime().ToString("o");

                                if (child.HasChild("creators")) {
                                    foreach (var uid in child.Child("creators").Children)
                                        fd.AddCreator(uid.Value as string);
                                }

                                if (child.HasChild("tags")) {
                                    foreach (var tagID in child.Child("tags").Children)
                                        fd.AddTag(tagID.Value as string);
                                }

                                if (child.HasChild("thumb")) {
                                    fd.thumb = new Texture2D(1, 1);
                                    fd.thumb.LoadImage(System.Convert.FromBase64String(child.Child("thumb").Value as string));
                                } /*else {
                                    DownloadTexture("characters", fd.id, (tex) => {
                                        fd.thumb = tex;
                                    }, fd.userID);
                                }*/

                                metas.Add(fd);
                            }
                            //Dictionary<string, ServerCharacterMetaData> d = JsonConvert.DeserializeObject<Dictionary<string, ServerCharacterMetaData>>(task.Result.GetRawJsonValue());
                            callback(metas);
                        } else {
                            Debug.LogWarning("snapshot not exist");
                            callback(new List<CharacterMetaData>());
                        }
                    } catch (Exception ex) {
                        Debug.LogError(type + " " + $"Error en callback: {ex}");
                    }
                }
            });

            Debug.Log("Server: LoadCharactersMetadataFromServer");
            //Debug.Log(url);
        }

        public void LoadBodypartPresetsFromServer(int partId, System.Action<int, Dictionary<string, SOPartServerData>> callback) {

            string pId = BoardItems.Characters.CharacterPartsHelper.GetServerUniquePartsId(partId);
            DatabaseReference reference = FirebaseDatabase.DefaultInstance.GetReference("presets/bodypart/" + pId);
            reference.GetValueAsync().ContinueWithOnMainThread(task => {

                if (task.IsFaulted || task.IsCanceled) {
                    Debug.Log("#LoadBodypartPresetsFromServer FAIL");
                    Debug.Log(task.Exception);
                } else if (task.IsCompleted) {
                    //SceneDataFabulabLyna[] sds = JsonConvert.DeserializeObject<SceneDataFabulabLyna[]>(task.Result.GetRawJsonValue());
                    //Debug.Log(task.Result.GetRawJsonValue());

                    try {
                        if (getDownloadedData) {
                            long downloaded = task.Result.GetRawJsonValue().Length;
                            downloadedData += downloaded;
                            Debug.Log("! Downloaded: " + downloaded);
                        }

                        DataSnapshot snapshot = task.Result;
                        Dictionary<string, SOPartServerData> d = new Dictionary<string, SOPartServerData>();
                        foreach (var child in snapshot.Children) {
                            string json = JsonConvert.SerializeObject(child.Value);
                            //Debug.Log(json);
                            if (!json.Contains("#"))
                                d.Add(child.Key, JsonConvert.DeserializeObject<SOPartServerData>(json));
                        }
                        //string data = task.Result.GetRawJsonValue();
                        //Debug.Log(data);
                        if (d.Count > 0) {
                            //Dictionary<string, string> d = JsonConvert.DeserializeObject<Dictionary<string, string>>(task.Result.GetRawJsonValue());
                            //Debug.Log("# " + d.Count);
                            callback(partId, d);
                        } else
                            callback(partId, null);

                    } catch (Exception ex) {
                        Debug.LogError($"Error en callback: {ex}");
                    }
                }
            });
            Debug.Log("Server: LoadBodypartPresetsFromServer " + pId);
            //print("LoadCharacterFromServer url : " + url);
        }

        public void UpdateBodypartPresetToServer(string presetId, string type, SOPartServerData presetData, string partId, System.Action<bool, string, string> callback) {

            if (presetId == null || presetId == "") {
                Debug.LogError("Preset Id cannot be null or empty");
                return;
            }

            DatabaseReference reference = FirebaseDatabase.DefaultInstance.GetReference("presets/" + type + "/" + partId + "/" + presetId);
            string s = JsonConvert.SerializeObject(presetData);
            reference.SetRawJsonValueAsync(s).ContinueWithOnMainThread(task => {
                if (task.IsFaulted || task.IsCanceled) {
                    Debug.Log("#UpdateBodypartPresetToServer FAIL");
                    Debug.Log(task.Exception);
                } else {
                    try {
                        callback(true, presetId, partId);
                    } catch (Exception ex) {
                        Debug.LogError($"Error en callback: {ex}");
                    }
                }
            });
            Debug.Log("Server: UpdateBodypartPresetToServer");
            //print("UpdateCharacterToServer url : " + url);
        }

        public void SaveBodypartPresetToServer(SOPartServerData presetData, string type, string partId, System.Action<bool, string, string> callback) {
            DatabaseReference reference = FirebaseDatabase.DefaultInstance.GetReference("presets/" + type + "/" + partId);
            string s = JsonConvert.SerializeObject(presetData);
            string key = reference.Push().Key;
            reference.Child(key).SetRawJsonValueAsync(s).ContinueWithOnMainThread(task => {
                if (task.IsFaulted || task.IsCanceled) {
                    Debug.Log("#SaveBodypartPresetToServer FAIL");
                    Debug.Log(task.Exception);
                } else {
                    try {
                        callback(true, key, partId);
                        Debug.Log("Response: " + key);
                    } catch (Exception ex) {
                        Debug.LogError($"Error en callback: {ex}");
                    }
                }
            });
            Debug.Log("Server: Save T oServer " + type);
        }

        public void DeleteBodypartPreset(string presetId, string partId, System.Action<string> callback) {
            if (presetId == null || presetId == "") {
                Debug.LogError("Preset Id cannot be null or empty");
                return;
            }
            DatabaseReference reference = FirebaseDatabase.DefaultInstance.GetReference("presets/bodypart/" + partId + "/" + presetId);
            Debug.Log("#DeleteBodypartPreset presets / bodypart / " + partId + " / " + presetId);
            reference.RemoveValueAsync().ContinueWithOnMainThread((Action<Task>)(task => {
                if (task.IsFaulted || task.IsCanceled) {
                    Debug.Log("#DeleteBodypartPreset FAIL");
                    Debug.Log(task.Exception);
                } else {
                    try {
                        DeleteBodypartPresetMetadataFromServer(presetId);
                        callback((string)presetId);
                    } catch (Exception ex) {
                        Debug.LogError($"Error en callback: {ex}");
                    }
                }
            }));
            Debug.Log("Server: DeleteBodypartPreset");
            //Debug.Log(url);
        }

        public void SaveBodypartPresetMetadataToServer(string presetId, ServerPartMetaData swmd) {
            Debug.Log("#SaveBodypartPresetMetadataToServer");
            DatabaseReference reference = FirebaseDatabase.DefaultInstance.GetReference("metadata/presets/bodypart/" + presetId);
            string s = JsonConvert.SerializeObject(swmd);
            reference.SetRawJsonValueAsync(s);
            Debug.Log("Server: SaveBodypartPresetMetadataToServer");
        }

        public void LoadBodypartPresetMetadataFromServer(System.Action<Dictionary<string, ServerPartMetaData>> callback) {
            DatabaseReference reference = FirebaseDatabase.DefaultInstance.GetReference("metadata/presets/bodypart");
            reference.GetValueAsync().ContinueWithOnMainThread(task => {

                if (task.IsFaulted || task.IsCanceled) {
                    Debug.Log("#LoadBodypartPresetMetadataFromServer FAIL");
                    Debug.Log(task.Exception);
                } else if (task.IsCompleted) {
                    try {
                        if (getDownloadedData) {
                            long downloaded = task.Result.GetRawJsonValue().Length;
                            downloadedData += downloaded;
                            Debug.Log(" " + downloaded);
                        }
                        DataSnapshot snapshot = task.Result;
                        Dictionary<string, ServerPartMetaData> d = new Dictionary<string, ServerPartMetaData>();
                        foreach (var child in snapshot.Children) {
                            //Debug.Log(child.Key + " => " + child.Child("name").Value);
                            ServerPartMetaData spmd = new ServerPartMetaData();
                            spmd.partID = child.Child("partID").Value as string;
                            if (child.HasChild("timestamp"))
                                spmd.timestamp = child.Child("timestamp").Value as string;
                            else
                                spmd.timestamp = DateTime.MinValue.ToUniversalTime().ToString("o");
                            d.Add(child.Key, spmd);
                        }

                        /*string result = task.Result.GetRawJsonValue();
                        Debug.Log(result);
                        Dictionary<string, ServerPartMetaData> d = JsonConvert.DeserializeObject<Dictionary<string, ServerPartMetaData>>(result);
                        Debug.Log(d == null);*/
                        callback(d);
                        // Do something with snapshot...
                    } catch (Exception ex) {
                        Debug.LogError($"Error en callback: {ex}");
                    }
                }
            });

            Debug.Log("Server: LoadBodypartPresetMetadataFromServer");
            //Debug.Log(url);
        }


        public void DeleteBodypartPresetMetadataFromServer(string presetId) {
            //Debug.Log("ACA");
            DatabaseReference reference = FirebaseDatabase.DefaultInstance.GetReference("metadata/presets/bodypart/" + presetId);
            reference.RemoveValueAsync().ContinueWithOnMainThread(task => {
                if (task.IsFaulted || task.IsCanceled) {
                    Debug.Log("#DeleteBodypartPresetMetadataFromServer FAIL");
                    Debug.Log(task.Exception);
                }
            });
            Debug.Log("Server: DeleteBodypartPresetMetadataFromServer");
            //Debug.Log(url);
        }

        public void UpdateFilmDataToServer(string filmId, ServerFilmData fd, System.Action<bool, string> OnDone = null) {
            Debug.Log("#UpdateFilmDataToServer filmId:" + filmId);
            DatabaseReference reference = FirebaseDatabase.DefaultInstance.GetReference("metadata/stories/" + filmId);

            if(Data.Instance.gamesManager.playing)
            {
                Debug.Log("#UpdateFilmDataToServer GAME!: " + filmId);
                if(fd.tags == null || fd.tags.Count == 0)
                    fd.tags = new List<string> {  "games"  };
                    
                Debug.Log("#UpdateFilmDataToServer GAME!: total tags: " + fd.tags.Count);
            }

            string s = JsonConvert.SerializeObject(fd);
            var jObject = JObject.FromObject(fd);
            Dictionary<string, object> data = NormalizeDictionary(jObject);
            data.Remove("likes");
            if (data.TryGetValue("creators", out object creators) && creators == null)
                data.Remove("creators");
            reference.UpdateChildrenAsync(data).ContinueWithOnMainThread(task => {
                //reference.SetRawJsonValueAsync(s).ContinueWithOnMainThread(task => {
                if (task.IsFaulted || task.IsCanceled) {
                    Debug.Log("#UpdateFilmDataToServer FAIL");
                    Debug.Log(task.Exception);
                } else {
                    try {
                        if (OnDone != null)
                            OnDone(true, "Datos Actualizados!");
                    } catch (Exception ex) {
                        Debug.LogError($"Error en callback: {ex}");
                    }
                }
            });
            Debug.Log("Server: UpdateFilmDataToServer: " + s);
        }

        public void LoadUserFilmDataFromServer(List<FilmData> filmsData, System.Action<List<FilmData>, Dictionary<string, ServerFilmData>> callback) {
            DatabaseReference reference = FirebaseDatabase.DefaultInstance.GetReference("metadata/stories/");
            reference.OrderByChild("userID").EqualTo(_uid).GetValueAsync().ContinueWithOnMainThread(task => {
                if (task.IsFaulted || task.IsCanceled) {
                    Debug.Log("#LoadUserFilmDataFromServer FAIL");
                    Debug.Log(task.Exception);
                } else if (task.IsCompleted) {
                    try {
                        string data = task.Result.GetRawJsonValue();
                        if (getDownloadedData) {
                            long downloaded = data.Length;
                            downloadedData += downloaded;
                            Debug.Log("! Downloaded: " + downloaded);
                        }
                        if (data != null) {
                            Dictionary<string, ServerFilmData> d = JsonConvert.DeserializeObject<Dictionary<string, ServerFilmData>>(task.Result.GetRawJsonValue());
                            callback(filmsData, d);
                        } else {
                            callback(filmsData, null);
                        }
                    } catch (Exception ex) {
                        Debug.LogError($"Error en callback: {ex}");
                    }
                }
            });

            Debug.Log("Server: LoadUserFilmDataFromServer ");
            //Debug.Log(url);
        }

        public void LoadAllFilmDataFromServer(List<FilmData> filmsData, System.Action<List<FilmData>, Dictionary<string, ServerFilmData>> callback) {
            DatabaseReference reference = FirebaseDatabase.DefaultInstance.GetReference("metadata/stories/");
            reference.GetValueAsync().ContinueWithOnMainThread(task => {
                if (task.IsFaulted || task.IsCanceled) {
                    Debug.Log("#LoadAllFilmDataFromServer FAIL");
                    Debug.Log(task.Exception);
                } else if (task.IsCompleted) {
                    try {
                        string data = task.Result.GetRawJsonValue();
                        if (getDownloadedData) {
                            long downloaded = data.Length;
                            downloadedData += downloaded;
                            Debug.Log("! Downloaded: " + downloaded);
                        }
                        if (data != null) {
                            Dictionary<string, ServerFilmData> d = JsonConvert.DeserializeObject<Dictionary<string, ServerFilmData>>(task.Result.GetRawJsonValue());
                            callback(filmsData, d);
                        } else {
                            callback(filmsData, null);
                        }
                    } catch (Exception ex) {
                        Debug.LogError($"Error en callback: {ex}");
                    }
                }
            });

            Debug.Log("Server: LoadUserFilmDataFromServer ");
            //Debug.Log(url);
        }

        public void DeleteFilmData(string filmId) {
            //Debug.Log("ACA");
            DatabaseReference reference = FirebaseDatabase.DefaultInstance.GetReference("metadata/stories/" + filmId);
            reference.RemoveValueAsync().ContinueWith(task => {
                if (task.IsFaulted || task.IsCanceled) {
                    Debug.Log("#DeleteFilmData FAIL");
                    Debug.Log(task.Exception);
                }
            });
            Debug.Log("Server: DeleteFilmData");
            //Debug.Log(url);
        }

        public void UpdateFilmToServer(string filmId, string jsonScenes, System.Action<bool, string> callback) {
            DatabaseReference reference = FirebaseDatabase.DefaultInstance.GetReference("stories/" + _uid + "/" + filmId);
            //string s = JsonConvert.SerializeObject(sd);
            reference.SetRawJsonValueAsync(jsonScenes).ContinueWithOnMainThread(task => {
                if (task.IsFaulted || task.IsCanceled) {
                    Debug.Log("#UpdateFilmToServer FAIL");
                    Debug.Log(task.Exception);
                } else {
                    try {
                        callback(true, filmId);
                    } catch (Exception ex) {
                        Debug.LogError($"Error en callback: {ex}");
                    }
                }
            });
            Debug.Log("Server: UpdateFilmToServer");
            //print("UpdateFilmToServer url : " + url);
        }

        public void SaveFilmToServer(string jsonScenes, System.Action<bool, string> callback) {
            DatabaseReference reference = FirebaseDatabase.DefaultInstance.GetReference("stories/" + _uid);
            //string s = JsonConvert.SerializeObject(sd);
            Debug.Log("& SaveFilmToServer: " + jsonScenes);
            string key = reference.Push().Key;
            reference.Child(key).SetRawJsonValueAsync(jsonScenes).ContinueWithOnMainThread(task => {
                if (task.IsFaulted || task.IsCanceled) {
                    Debug.Log("#SaveFilmToServer FAIL");
                    Debug.Log(task.Exception);
                } else {
                    try {
                        callback(true, key);
                        Debug.Log("Response: " + key);
                    } catch (Exception ex) {
                        Debug.LogError($"Error en callback: {ex}");
                    }
                }
            });
            Debug.Log("Server: SaveFilmToServer");
            //print("SaveFilmToServer url : " + url);
        }

        // Copies of the works shown by a story of the user (see StoryAssetsData)
        public void SaveStoryAssetsToServer(string filmId, StoryAssetsData assets, System.Action<bool> callback = null) {
            DatabaseReference reference = FirebaseDatabase.DefaultInstance.GetReference("storyAssets/" + _uid + "/" + filmId);
            string json = JsonConvert.SerializeObject(assets);
            reference.SetRawJsonValueAsync(json).ContinueWithOnMainThread(task => {
                bool ok = !(task.IsFaulted || task.IsCanceled);
                if (!ok) {
                    Debug.Log("#SaveStoryAssetsToServer FAIL");
                    Debug.Log(task.Exception);
                }
                try {
                    callback?.Invoke(ok);
                } catch (Exception ex) {
                    Debug.LogError($"Error en callback: {ex}");
                }
            });
            Debug.Log("Server: SaveStoryAssetsToServer " + filmId + " (" + json.Length + " chars)");
        }

        // Calls back with null when the story has no copies (stories saved before they existed) or it fails
        public void LoadStoryAssetsFromServer(string userId, string filmId, System.Action<StoryAssetsData> callback) {
            DatabaseReference reference = FirebaseDatabase.DefaultInstance.GetReference("storyAssets/" + userId + "/" + filmId);
            reference.GetValueAsync().ContinueWithOnMainThread(task => {
                StoryAssetsData assets = null;
                if (task.IsFaulted || task.IsCanceled) {
                    Debug.Log("#LoadStoryAssetsFromServer FAIL");
                    Debug.Log(task.Exception);
                } else {
                    try {
                        string json = task.Result.GetRawJsonValue();
                        if (!string.IsNullOrEmpty(json) && json != "null")
                            assets = JsonConvert.DeserializeObject<StoryAssetsData>(json);
                    } catch (Exception ex) {
                        Debug.LogError("#LoadStoryAssetsFromServer invalid data: " + ex);
                    }
                }
                try {
                    callback(assets);
                } catch (Exception ex) {
                    Debug.LogError($"Error en callback: {ex}");
                }
            });
        }

        void DeleteStoryAssets(FilmData fd) {
            FirebaseDatabase.DefaultInstance.GetReference("storyAssets/" + fd.userID + "/" + fd.id).RemoveValueAsync().ContinueWithOnMainThread(task => {
                if (task.IsFaulted || task.IsCanceled) {
                    Debug.Log("#DeleteStoryAssets FAIL");
                    Debug.Log(task.Exception);
                }
            });
        }

        public void DeleteFilm(FilmData fd, System.Action<string> callback) {
            if (fd.userID != _uid && !Data.Instance.userData.isAdmin)
                return;

            DatabaseReference reference = FirebaseDatabase.DefaultInstance.GetReference("stories/" + fd.userID + "/" + fd.id);
            reference.RemoveValueAsync().ContinueWithOnMainThread(task => {
                if (task.IsFaulted || task.IsCanceled) {
                    Debug.Log("#DeleteFilm FAIL");
                    Debug.Log(task.Exception);
                } else {
                    try {
                        DeleteFilmData(fd.id);
                        DeleteStoryAssets(fd);
                        DeleteImage("stories", fd.id, fd.userID);
                        callback(fd.id);
                    } catch (Exception ex) {
                        Debug.LogError($"Error en callback: {ex}");
                    }
                }
            });
            Debug.Log("Server: DeleteFilm");
            //Debug.Log(url);
        }

        public void LoadFilmFromServer(FilmData fd, System.Action<bool, List<SceneData>> callback) {

            string uid = _uid;
            if (fd.userID != null) {
                uid = fd.userID;
            }

            DatabaseReference reference = FirebaseDatabase.DefaultInstance.GetReference("stories/" + uid + "/" + fd.id);
            reference.GetValueAsync().ContinueWithOnMainThread(task => {
                if (task.IsFaulted || task.IsCanceled) {
                    Debug.Log("#LoadFilmFromServer FAIL");
                    callback(false, null);
                    Debug.Log(task.Exception);
                } else if (task.IsCompleted) {
                    try {
                        if (getDownloadedData) {
                            long downloaded = task.Result.GetRawJsonValue().Length;
                            downloadedData += downloaded;
                            Debug.Log("! Downloaded: " + downloaded);
                        }

                        var children = task.Result.Children.OrderBy(c => int.Parse(c.Key)); //Ordena los key evitando el orden lexigráfico (10 antes que 2)
                        List<SceneData> scene = new List<SceneData>();

                        foreach (var child in children) {
                            //Debug.Log(child.Key + " => " + child.Child("name").Value);
                            //SceneData sdf = JsonUtility.FromJson<SceneData>(child.GetRawJsonValue());
                            SceneData sdf = new SceneData();
                            sdf.bgID = child.Child("bgID").Value as string;
                            sdf.camData = new CamData();
                            if (child.HasChild("transition"))
                                sdf.transition = bool.Parse(child.Child("transition").Value as string);
                            if (child.HasChild("duration"))
                                sdf.duration = float.Parse(child.Child("duration").Value as string, System.Globalization.CultureInfo.InvariantCulture);
                            else
                                sdf.duration = ScenesManager.Instance.Keyframe_default_duration;
                            if (child.HasChild("lightingId"))
                                sdf.lightingId = child.Child("lightingId").Value as string;
                            if (child.HasChild("lightingValue"))
                                sdf.lightingValue = int.Parse(child.Child("lightingValue").Value as string);
                            if (child.HasChild("musicId"))
                                sdf.musicId = child.Child("musicId").Value as string;
                            if (child.HasChild("sfxId"))
                                sdf.sfxId = child.Child("sfxId").Value as string;
                            if (child.HasChild("camData_pos_x"))
                                sdf.camData.pos.x = float.Parse(child.Child("camData_pos_x").Value as string, System.Globalization.CultureInfo.InvariantCulture);
                            if (child.HasChild("camData_pos_y"))
                                sdf.camData.pos.y = float.Parse(child.Child("camData_pos_y").Value as string, System.Globalization.CultureInfo.InvariantCulture);
                            if (child.HasChild("camData_zoom"))
                                sdf.camData.zoom = int.Parse(child.Child("camData_zoom").Value as string);
                            if (child.HasChild("camData_tween")) {
                                sdf.camData.tween = bool.Parse(child.Child("camData_tween").Value as string);
                            }

                            List<SceneElement> elements = new List<SceneElement>();
                            foreach (var se in child.Child("scenesElements").Children) {
                                SceneElementType type = (SceneElementType)(long)se.Child("type").Value;
                                elements.Add(SceneElement.FromJson(se.GetRawJsonValue(), type));
                            }
                            sdf.CopyScenesElements(elements);
                            scene.Add(sdf);
                        }
                        //SceneData[] sdf = JsonConvert.DeserializeObject<SceneData[]>(task.Result.GetRawJsonValue());
                        Debug.Log("# " + scene.Count);
                        callback(true, scene);
                    } catch (Exception ex) {
                        Debug.LogError($"Error en callback: {ex}");
                    }
                }
            });
            Debug.Log("Server: LoadFilmFromServer");
            //print("LoadFilmFromServer url : " + url);
        }


        public void InventoryItemToServer(string type, string data) {
            Dictionary<string, System.Object> childUpdates = new Dictionary<string, System.Object>();
            childUpdates[data] = "";

            DatabaseReference reference = FirebaseDatabase.DefaultInstance.GetReference("inventory/" + _uid + "/" + type);
            reference.UpdateChildrenAsync(childUpdates).ContinueWithOnMainThread(task => {
                if (task.IsFaulted || task.IsCanceled) {
                    Debug.Log("#InventoryItemToServer FAIL");
                    Debug.Log(task.Exception);
                }
            });
            Debug.Log("Server: InventoryItemToServer");
            //print("SaveInventoryItem url : " + url);
        }

        /*public void LoadInventoryItemFromServer(CataloguesData.ItemData.types type, System.Action<List<string>, CataloguesData.ItemData.types, bool> callback)
        {
            var taskScheduler = TaskScheduler.FromCurrentSynchronizationContext();

            DatabaseReference reference = FirebaseDatabase.DefaultInstance.GetReference("inventory/" + _uid + "/" + type.ToString());
            reference.GetValueAsync().ContinueWith(task => {
                if (task.IsFaulted || task.IsCanceled)
                {
                    Debug.Log("#LoadInventoryItemFromServer FAIL");
                    callback(null, type, false);
                    Debug.Log(task.Exception);
                }
                else if (task.IsCompleted)
                {
                    Dictionary<string, string> d = JsonConvert.DeserializeObject<Dictionary<string, string>>(task.Result.GetRawJsonValue());
                    callback(d.Keys.ToList<string>(), type, true);
                    // Do something with snapshot...
                }
            }, taskScheduler);
            Debug.Log("Server: LoadInventoryItemFromServer " + type.ToString());
            //Debug.Log(url);
        }

        public void LoadCataloguesFromServer(System.Action<Dictionary<string, CataloguesData.Categories>, bool> callback)
        {
            var taskScheduler = TaskScheduler.FromCurrentSynchronizationContext();

            DatabaseReference reference = FirebaseDatabase.DefaultInstance.GetReference("catalogs");
            reference.GetValueAsync().ContinueWith(task => {
                if (task.IsFaulted || task.IsCanceled)
                {
                    Debug.Log("#LoadCataloguesFromServer FAIL");
                    callback(null, false);
                    Debug.Log(task.Exception);
                }
                else if (task.IsCompleted)
                {
                    Dictionary<string, CataloguesData.Categories> d = JsonConvert.DeserializeObject<Dictionary<string, CataloguesData.Categories>>(task.Result.GetRawJsonValue());
                    callback(d, true);
                }
            }, taskScheduler);
            Debug.Log("Server: LoadCataloguesFromServer");
            //Debug.Log(url);
        }*/

        public void GetUser(string uid, System.Action<string, string> callback) {
            DatabaseReference reference = FirebaseDatabase.DefaultInstance.GetReference("users/" + uid);
            reference.GetValueAsync().ContinueWithOnMainThread(task => {
                if (task.IsFaulted || task.IsCanceled) {
                    Debug.Log("#GetUsernameFromServer FAIL");
                    Debug.Log(task.Exception);
                } else if (task.IsCompleted) {
                    try {
                        if (getDownloadedData) {
                            long downloaded = task.Result.GetRawJsonValue().Length;
                            downloadedData += downloaded;
                            Debug.Log("! Downloaded: " + downloaded);
                        }
                        callback(uid, task.Result.GetRawJsonValue());
                    } catch (Exception ex) {
                        Debug.LogError($"Error en callback: {ex}");
                    }
                }
            });
            Debug.Log("Server: GetUsernameFromServer " + uid);
        }
        public void SaveProfilePicture(Texture2D texture, System.Action<string> callback) {

            UploadTexture(texture, "profile", _uid, onDone: () => {
                Debug.Log("Imagen de perfil actualizada correctamente");
                Dictionary<string, System.Object> childUpdates = new Dictionary<string, System.Object>();
                childUpdates["thumb_timestamp"] = DateTime.Now.ToUniversalTime().ToString("o");
                callback(childUpdates["thumb_timestamp"].ToString());
                DatabaseReference reference = FirebaseDatabase.DefaultInstance.GetReference("users/" + _uid);
                reference.UpdateChildrenAsync(childUpdates).ContinueWithOnMainThread(task => {
                    if (task.IsFaulted || task.IsCanceled) {
                        Debug.Log("#SaveProfilePicture timestamp FAIL " + task.Exception);
                    }
                    Debug.Log("Server: SaveProfilePicture timestamp done!");
                });
            });

            /*Dictionary<string, System.Object> childUpdates = new Dictionary<string, System.Object>();
            childUpdates["thumb"] = thumb;

            DatabaseReference reference = FirebaseDatabase.DefaultInstance.GetReference("users/" + _uid);
            reference.UpdateChildrenAsync(childUpdates).ContinueWithOnMainThread(task =>
            {
                if (task.IsFaulted || task.IsCanceled)
                {
                    Debug.Log("#SaveProfilePicture FAIL " + task.Exception);
                }
                Debug.Log("Server: SaveProfilePicture done!");
            });
            Debug.Log("Server: SaveProfilePicture thumb: " + thumb);
            //print("SaveInventoryItem url : " + url);*/
        }

        public async Task DeleteImage(string folder, string fileName, string userId = null, System.Action onDone = null) {
            string uid = _uid;
            if (userId != null) {
                uid = userId;
            }

            // Ruta en Storage: userImages/{uid}/{fileName}.jpg
            StorageReference storageRef = FirebaseStorage.DefaultInstance.GetReference($"images/{uid}/{folder}/{fileName}.jpg");

            // Subir archivo
            await storageRef.DeleteAsync();/*.ContinueWithOnMainThread(task => {
                if (task.IsFaulted || task.IsCanceled) {
                    Debug.Log("#UploadTexture FAIL " + task.Exception);
                }
                Debug.Log("Imagen subida correctamente");
            });*/
            Debug.Log("Imagen eliminada correctamente: " + fileName);
            if (onDone != null)
                onDone();
        }

        public async Task UploadTexture(Texture2D texture, string folder, string fileName, string userId = null, System.Action onDone = null) {
            string uid = _uid;
            if (userId != null) {
                uid = userId;
            }

            // Convertir Texture2D a JPG en bytes
            byte[] imageBytes = texture.EncodeToJPG();

            // Ruta en Storage: userImages/{uid}/{fileName}.jpg
            StorageReference storageRef = FirebaseStorage.DefaultInstance.GetReference($"images/{uid}/{folder}/{fileName}.jpg");

            // Subir archivo
            await storageRef.PutBytesAsync(imageBytes);/*.ContinueWithOnMainThread(task => {
                if (task.IsFaulted || task.IsCanceled) {
                    Debug.Log("#UploadTexture FAIL " + task.Exception);
                }
                Debug.Log("Imagen subida correctamente");
            });*/
            Debug.Log("Imagen subida correctamente: " + fileName);
            if (onDone != null)
                onDone();
        }

        public async void DownloadTexture(System.Action<Texture2D> onComplete, string folder, string fileName, string userId = null) {
            string uid = _uid;
            if (userId != null) {
                uid = userId;
            }
            // Referencia al archivo en Storage
            StorageReference storageRef = FirebaseStorage.DefaultInstance.GetReference($"images/{uid}/{folder}/{fileName}.jpg");

            // Descargar como bytes
            const long maxAllowedSize = 5 * 1024 * 1024; // 5 MB
            byte[] fileContents = await storageRef.GetBytesAsync(maxAllowedSize);

            // Convertir a Texture2D
            Texture2D texture = new Texture2D(2, 2);
            texture.LoadImage(fileContents);
            Debug.Log("Imagen descargada correctamente");

            onComplete(texture);
            //return texture;
        }

        public void DownloadTexture(string folder, string fileName, System.Action<Texture2D> onComplete, string serverTimestamp = null, string userId = null) {
            string uid = _uid;
            if (userId != null) {
                uid = userId;
            }
            // Referencia al archivo en Storage
            StorageReference storageRef = FirebaseStorage.DefaultInstance.GetReference($"images/{uid}/{folder}/{fileName}.jpg");

            // Descargar como bytes
            const long maxAllowedSize = 5 * 1024 * 1024; // 5 MB
            //byte[] fileContents = await storageRef.GetBytesAsync(maxAllowedSize);
            storageRef.GetBytesAsync(maxAllowedSize).ContinueWithOnMainThread(task =>
            {
                if (task.IsFaulted || task.IsCanceled) {
                    if(folder!="profile")
                        Debug.LogError($"Error al descargar la images/{uid}/{folder}/{fileName}.jpg : " + task.Exception);
                    onComplete?.Invoke(null);
                    return;
                } else if (task.IsCompleted) {
                    try {
                        // Convertir a Texture2D en el hilo principal
                        byte[] fileContents = task.Result;
                        Texture2D texture = new Texture2D(2, 2);
                        texture.LoadImage(fileContents);
                        Debug.Log("Imagen descargada correctamente");
                        // Saved first: a failing callback must not leave the image out of the cache. Without the
                        // server timestamp the version is unknown, and it is not saved (it would hide newer ones)
                        if (!string.IsNullOrEmpty(serverTimestamp))
                            Data.Instance.cacheData.SaveImageCache(folder, fileName, fileContents, serverTimestamp);
                        onComplete?.Invoke(texture);
                    } catch (Exception ex) {
                        Debug.LogError($"Error en callback: {ex}");
                    }
                }
                Debug.Log($"Server DownloadTexture: images/{uid}/{folder}/{fileName}.jpg");
            });
        }

        // Downloads the bytes of an image (for ThumbnailService, that decodes and caches them).
        // onDone gets null when it fails; missing tells that the file does not exist (retrying is useless)
        public void DownloadImageBytes(string folder, string fileName, string userId, System.Action<byte[], bool> onDone) {
            string uid = userId ?? _uid;
            string path = $"images/{uid}/{folder}/{fileName}.jpg";
            const long maxAllowedSize = 5 * 1024 * 1024; // 5 MB
            StorageReference storageRef = FirebaseStorage.DefaultInstance.GetReference(path);
            storageRef.GetBytesAsync(maxAllowedSize).ContinueWithOnMainThread(task => {
                if (task.IsFaulted || task.IsCanceled) {
                    bool missing = IsNotFound(task.Exception);
                    if (folder != "profile" && !missing)
                        Debug.LogWarning($"DownloadImageBytes {path} failed: {task.Exception?.GetBaseException().Message}");
                    onDone?.Invoke(null, missing);
                    return;
                }
                onDone?.Invoke(task.Result, false);
            });
        }

        static bool IsNotFound(Exception e) {
            if (e == null)
                return false;
            string message = e.GetBaseException().Message ?? "";
            if (e is AggregateException ae) {
                foreach (Exception inner in ae.Flatten().InnerExceptions)
                    message += " " + inner.Message;
            }
            message = message.ToLowerInvariant();
            return message.Contains("404") || message.Contains("not found") || message.Contains("does not exist");
        }

        public void LoadUserOnboardingsStates(System.Action<UserData.Onboardings> callback) {

            DatabaseReference reference = FirebaseDatabase.DefaultInstance.GetReference("users/" + _uid + "/onboardings");
            reference.GetValueAsync().ContinueWithOnMainThread(task => {
                if (task.IsFaulted || task.IsCanceled) {
                    Debug.Log("LoadUserOnboardingsStates FAIL");
                    Debug.Log(task.Exception);
                    callback(null);
                } else if (task.IsCompleted) {
                    if (string.IsNullOrEmpty(task.Result.GetRawJsonValue()))
                        callback(new UserData.Onboardings());
                    else {
                        if (getDownloadedData) {
                            long downloaded = task.Result.GetRawJsonValue().Length;
                            downloadedData += downloaded;
                            Debug.Log("! Downloaded: " + downloaded);
                        }

                        UserData.Onboardings onboardings = JsonUtility.FromJson<UserData.Onboardings>(task.Result.GetRawJsonValue());
                        callback(onboardings);
                    }
                }
            });
            Debug.Log("Server: LoadUserOnboardingsStates");
            //Debug.Log(url);
        }

        public void LoadUserLikeFromServer(System.Action<List<string>> callback, string userID = "") {

            if (userID == "")
                userID = _uid;
            DatabaseReference reference = FirebaseDatabase.DefaultInstance.GetReference("users/" + userID + "/likes");
            reference.GetValueAsync().ContinueWithOnMainThread(task => {
                if (task.IsFaulted || task.IsCanceled) {
                    Debug.Log("#LoadUserLikeFromServer FAIL");
                    Debug.Log(task.Exception);
                    callback(null);
                } else if (task.IsCompleted) {
                    if (getDownloadedData) {
                        long downloaded = task.Result.GetRawJsonValue().Length;
                        downloadedData += downloaded;
                        Debug.Log("! Downloaded: " + downloaded);
                    }

                    List<string> keys = new List<string>();
                    DataSnapshot snapshot = task.Result;
                    foreach (var child in snapshot.Children) {
                        keys.Add(child.Key);
                    }
                    callback(keys);
                    /*Debug.Log("#ACACA 1");
                    Debug.Log("#ACACA: "+task.Result.GetRawJsonValue());
                    string data = task.Result.GetRawJsonValue();
                    if (string.IsNullOrEmpty(data))
                        callback(null);
                    else {
                        Debug.Log("#ACACA 3");
                        Dictionary<string, string> d = JsonConvert.DeserializeObject<Dictionary<string, string>>(data);
                        callback(d.Keys.ToList<string>());
                    }*/
                }
            });
            Debug.Log("Server: LoadUserLikeFromServer");
            //Debug.Log(url);
        }

        public void AddUserLikeToServer(string itemId) {
            Dictionary<string, System.Object> childUpdates = new Dictionary<string, System.Object>();
            childUpdates[itemId] = "";
            DatabaseReference reference = FirebaseDatabase.DefaultInstance.GetReference("users/" + _uid + "/likes");
            reference.UpdateChildrenAsync(childUpdates).ContinueWithOnMainThread(task => {
                if (task.IsFaulted || task.IsCanceled) {
                    Debug.Log("#AddUserLikeToServer FAIL");
                    Debug.Log(task.Exception);
                }
            });
            Debug.Log("Server: AddUserLikeToServer " + itemId);
            //print("AddUserLikeToServer url : " + url);
        }

        public void RemoveUserLikeToServer(string itemId) {
            Dictionary<string, System.Object> childUpdates = new Dictionary<string, System.Object>();
            childUpdates[itemId] = "";
            DatabaseReference reference = FirebaseDatabase.DefaultInstance.GetReference("users/" + _uid + "/likes/" + itemId);
            reference.RemoveValueAsync().ContinueWithOnMainThread(task => {
                if (task.IsFaulted || task.IsCanceled) {
                    Debug.Log("#RemoveUserLikeToServer FAIL");
                    Debug.Log(task.Exception);
                }
            });

            Debug.Log("Server: RemoveUserLikeToServer " + itemId);
            //print("AddUserLikeToServer url : " + url);
        }

        public void AddLikeCountToFilm(string type, string id) {

            if (id == null || id.Length == 0) {
                Debug.LogError("Trying to update likes without id");
                return;
            }

            Debug.Log("#Save Metadata To Server type: " + type + ", id: " + id);
            DatabaseReference reference = FirebaseDatabase.DefaultInstance.GetReference("metadata/" + type + "/" + id + "/likes");
            IncrementNode(reference);
            Debug.Log("Server: AddLikeCountToFilm" + type + ", id: " + id);
        }

        public void RemoveLikeCountToFilm(string type, string id) {

            if (id == null || id.Length == 0) {
                Debug.LogError("Trying to update likes without id");
                return;
            }

            Debug.Log("#Save Metadata To Server type: " + type + ", id: " + id);
            DatabaseReference reference = FirebaseDatabase.DefaultInstance.GetReference("metadata/" + type + "/" + id + "/likes");
            DecrementNode(reference, 0);
            Debug.Log("Server: RemoveLikeCountToFilm" + type + ", id: " + id);
        }

        public void IncrementNode(DatabaseReference reference, int maxValue = int.MaxValue) {

            reference.RunTransaction(mutableData => {
                long currentValue = 0;
                if (mutableData.Value != null) {
                    if (mutableData.Value is long longVal) {
                        currentValue = longVal;
                    } else if (mutableData.Value is string strVal && long.TryParse(strVal, out long parsed)) {
                        currentValue = parsed;
                    } else {
                        Debug.LogWarning("Tipo inesperado en nodo: " + mutableData.Value.GetType());
                        return TransactionResult.Abort();
                    }
                }
                mutableData.Value = currentValue + 1 > maxValue ? maxValue : currentValue + 1;
                return TransactionResult.Success(mutableData);
            }).ContinueWithOnMainThread(task => {
                if (task.Exception != null) {
                    Debug.LogError("Error en la transacción: " + task.Exception);
                } else if (task.IsCompleted) {
                    Debug.Log("Valor incrementado correctamente");
                }
            });
        }

        public void DecrementNode(DatabaseReference reference, int minValue = int.MinValue) {

            reference.RunTransaction(mutableData => {
                long currentValue = 0;
                if (mutableData.Value != null) {
                    if (mutableData.Value is long longVal) {
                        currentValue = longVal;
                    } else if (mutableData.Value is string strVal && long.TryParse(strVal, out long parsed)) {
                        currentValue = parsed;
                    } else {
                        Debug.LogWarning("Tipo inesperado en nodo: " + mutableData.Value.GetType());
                        return TransactionResult.Abort();
                    }
                }
                mutableData.Value = currentValue - 1 < minValue ? minValue : currentValue - 1;
                return TransactionResult.Success(mutableData);
            }).ContinueWithOnMainThread(task => {
                if (task.Exception != null) {
                    Debug.LogError("Error en la transacción: " + task.Exception);
                } else if (task.IsCompleted) {
                    Debug.Log("Valor decrementado correctamente");
                }
            });
        }

        private static Dictionary<string, object> NormalizeDictionary(JObject jObject) {
            var dict = new Dictionary<string, object>();

            foreach (var property in jObject.Properties()) {
                dict[property.Name] = NormalizeToken(property.Value);
            }

            return dict;
        }

        private static object NormalizeToken(JToken token) {
            switch (token.Type) {
                case JTokenType.Integer:
                    return token.ToObject<long>(); // Firebase usa long para enteros
                case JTokenType.Float:
                    return token.ToObject<double>();
                case JTokenType.String:
                    return token.ToObject<string>();
                case JTokenType.Boolean:
                    return token.ToObject<bool>();
                case JTokenType.Object:
                    return NormalizeDictionary((JObject)token);
                case JTokenType.Array:
                    var list = new List<object>();
                    foreach (var item in (JArray)token) {
                        list.Add(NormalizeToken(item));
                    }
                    return list;
                case JTokenType.Null:
                    return null;
                default:
                    return token.ToString(); // fallback seguro
            }
        }

        public void ReportContent(string type, string id) {
            /*DatabaseReference reference = FirebaseDatabase.DefaultInstance.GetReference("reports/" + id);
            reference.OrderByChild("userID").EqualTo(_uid).GetValueAsync().ContinueWithOnMainThread(task =>
            {
                if (task.IsFaulted || task.IsCanceled) {
                    Debug.Log("#ReportContent FAIL");
                    Debug.Log(task.Exception);
                } else if (task.IsCompleted) {
                    DataSnapshot snapshot = task.Result;
                    // Si existe al menos un hijo con userID == uid
                    if (snapshot.Exists && snapshot.ChildrenCount > 0) {
                        Debug.Log("El usuario ya había reportado este contenido.");
                    } else {
                        Debug.Log("El usuario NO había reportado este contenido.");
                        SendReport(type, id);
                    }
                }
            });*/
            SendReport(type, id);
            Debug.Log("Server: ReportContent " + type + ", id: " + id);
        }

        async void SendReport(string type, string id) {
            var functions = FirebaseFunctions.DefaultInstance;
            var callable = functions.GetHttpsCallable("reportContent");
            try {
                var result = await callable.CallAsync(new Dictionary<string, object>
                    {{ "contentId", id },{ "contentType", type }
                });

                Debug.Log("Reporte enviado correctamente. ID: " + result.Data);
            } catch (System.Exception e) {
                Debug.LogError("Error enviando reporte: " + e);
            }
        }

        public async void DeleteAccount() {

            if (_uid == null) {
                Debug.LogWarning("No hay usuario autenticado.");
                return;
            }

            if (Data.Instance.userData.isAdmin) {
                Debug.LogWarning("Cuidado estás intentando borrar un usuario no permitido.");
                return;
            }


            var functions = FirebaseFunctions.DefaultInstance;
            var callable = functions.GetHttpsCallable("deleteUserDataCallable");

            Events.OnLoading(true);
            try {
                await callable.CallAsync(new Dictionary<string, object> { { "uid", _uid } });
                Debug.Log("Cuenta y datos eliminados correctamente.");
                Events.OnPopupTopSignalText("Cuenta eliminada");
                FirebaseAuthManager.Instance.SignOut();
            } catch (System.Exception e) {
                Debug.LogError("Error eliminando cuenta: " + e);
            }
            Events.OnLoading(false);
        }
    }
}
