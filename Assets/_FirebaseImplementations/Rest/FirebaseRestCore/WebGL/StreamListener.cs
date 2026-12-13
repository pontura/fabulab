using UnityEngine;
using UnityEngine.Networking;
using System;
using System.Collections;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Yaguar.FirebaseRest
{
    [Serializable]
    public class FirebaseEvent
    {
        public string path;
        public string data; // raw JSON string
    }

    public class StreamListener : MonoBehaviour
    {
        private Coroutine streamCoroutine;
        private UnityWebRequest www;
        private string url;
        private string buffer = "";
        private int lastPos = 0;

        public Action<string, string, bool> OnDataReceived;
        public Action<string> OnRemoved;

        // Umbral en caracteres (~bytes). Ajustá según tu caso.
        private const int MaxBufferSize = 10 * 1024 * 1024; // 10 MB

        public async void Init(string firebaseUrlWithAuth) {
            //Debug.Log("% Init StreamListener");
            string token = await FirebaseRestSession.GetIdTokenAsync();
            url = FirebaseRestConfig.DatabaseUrl + firebaseUrlWithAuth + "?auth="+token;
            streamCoroutine = StartCoroutine(OpenStream());
        }

        private IEnumerator OpenStream() {
            www = UnityWebRequest.Get(url);
            www.SetRequestHeader("Accept", "text/event-stream");

            var asyncOp = www.SendWebRequest();

            while (!asyncOp.isDone) {
                string text = www.downloadHandler.text;

                // Procesar solo lo nuevo
                if (text.Length > lastPos) {
                    string chunk = text.Substring(lastPos);
                    lastPos = text.Length;
                    ProcessIncoming(chunk);
                }

                // Si el buffer acumulado es demasiado grande, reiniciar
                if (text.Length > MaxBufferSize) {
                    Debug.LogWarning("Stream buffer demasiado grande, reiniciando conexión...");
                    RestartStream();
                    yield break;
                }

                yield return null;
            }
        }

        private void ProcessIncoming(string chunk) {
            buffer += chunk;
            //Debug.Log("# "+chunk);
            int index;
            while ((index = buffer.IndexOf("\n\n")) >= 0) {
                string message = buffer.Substring(0, index).Trim();
                buffer = buffer.Substring(index + 2);

                if (!string.IsNullOrEmpty(message)) {
                    ProcessMessage(message);
                }
            }
        }

        static readonly JsonSerializerSettings JsonSettings = new JsonSerializerSettings { DateParseHandling = DateParseHandling.None };

        // Firebase sends "put" (a value set at path) and "patch" (several children of path set). The path is relative
        // to the list listened: "/<id>" is a whole item, "/<id>/<field>" one field of it (ex: "/-Nabc/likes" when
        // somebody likes it). The listeners get the id of the item, and a field change comes as a patch of that item.
        private void ProcessMessage(string chunk) {
            var lines = chunk.Split('\n');
            string eventType = null;
            string json = null;

            foreach (var line in lines) {
                if (line.StartsWith("event:"))
                    eventType = line.Substring(6).Trim();
                else if (line.StartsWith("data:"))
                    json = line.Substring(5).Trim();
            }
            if (string.IsNullOrEmpty(json) || json == "{}" || json == "null") return;
            if (eventType != "put" && eventType != "patch") return; // keep-alive, cancel, auth_revoked

            // A bad event must not stop the stream: an exception here would end the coroutine that reads it
            try {
                JObject evt = JsonConvert.DeserializeObject<JObject>(json, JsonSettings);
                if (evt == null) return;
                string[] segments = SplitPath((string)evt["path"]);
                JToken data = evt["data"];

                var patches = new Dictionary<string, JObject>();
                var order = new List<string>();
                if (eventType == "patch") {
                    JObject children = data as JObject;
                    if (children == null) return;
                    foreach (JProperty prop in children.Properties())
                        Collect(Concat(segments, SplitPath(prop.Name)), prop.Value, patches, order);
                } else {
                    if (segments.Length == 0) return; // the whole list (first event): it is loaded apart
                    Collect(segments, data, patches, order);
                }

                foreach (string id in order)
                    Raise(() => OnDataReceived?.Invoke(id, patches[id].ToString(Formatting.None), true));
            } catch (Exception e) {
                Debug.LogWarning("StreamListener: could not process an event: " + e.Message + "\n" + chunk);
            }
        }

        // A whole item is raised at once; the fields of an item are gathered in one patch
        void Collect(string[] path, JToken value, Dictionary<string, JObject> patches, List<string> order) {
            if (path.Length == 0)
                return;
            string id = path[0];
            if (path.Length == 1) {
                if (value == null || value.Type == JTokenType.Null)
                    Raise(() => OnRemoved?.Invoke(id));
                else
                    Raise(() => OnDataReceived?.Invoke(id, value.ToString(Formatting.None), false));
                return;
            }
            if (path.Length > 2) {
                // Inside a field (ex: one tag of a list): its whole value is not known here
                Debug.Log("StreamListener: change inside a field skipped: " + string.Join("/", path));
                return;
            }
            if (!patches.TryGetValue(id, out JObject patch)) {
                patch = new JObject();
                patches[id] = patch;
                order.Add(id);
            }
            patch[path[1]] = value ?? JValue.CreateNull();
        }

        void Raise(Action action) {
            try {
                action();
            } catch (Exception e) {
                Debug.LogException(e);
            }
        }

        static string[] SplitPath(string path) {
            return string.IsNullOrEmpty(path) ? new string[0] : path.Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries);
        }

        static string[] Concat(string[] a, string[] b) {
            string[] all = new string[a.Length + b.Length];
            a.CopyTo(all, 0);
            b.CopyTo(all, a.Length);
            return all;
        }

        public void CloseStream() {
            OnDataReceived = null;
            OnRemoved = null;

            if (streamCoroutine != null) {
                StopCoroutine(streamCoroutine);
                streamCoroutine = null;
            }

            if (www != null) {
                www.Dispose();
                www = null;
            }
            buffer = "";
            lastPos = 0;
        }

        public void RestartStream() {
            CloseStream();
            streamCoroutine = StartCoroutine(OpenStream());
        }

        private void OnDestroy() {
            CloseStream();
        }

        private string ExtractDataBlock(string json) {
            // Buscar la posición del bloque "data"
            int dataIndex = json.IndexOf("\"data\":");
            if (dataIndex < 0) return null;

            // Cortar desde ahí hasta el final
            string dataPart = json.Substring(dataIndex + 7).Trim();

            int lastBrace = dataPart.LastIndexOf("}");
            if (lastBrace >= 0)
                return dataPart.Substring(0, lastBrace);

            return dataPart;
        }
    }
    
}