using System;
using System.Collections;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using MeltySynth;
using UnityEngine.Networking;

namespace Yaguar.MidiMusic.Native
{
    public static class SoundFontLoader
    {
        public struct Timings
        {
            public float downloadSeconds;
            public float parseSeconds;
            public long bytes;
        }

        /// <summary>
        /// Descarga (UnityWebRequest, sirve también para StreamingAssets en Android) y parsea una SF2.
        /// El parseo corre en un hilo aparte salvo en WebGL, que no tiene hilos.
        /// </summary>
        public static IEnumerator Load(string url, Action<SoundFont, Timings> onLoaded, Action<string> onError)
        {
            var timings = new Timings();
            var sw = Stopwatch.StartNew();

            byte[] bytes;
            using (var request = UnityWebRequest.Get(url))
            {
                yield return request.SendWebRequest();
                if (request.result != UnityWebRequest.Result.Success)
                {
                    onError?.Invoke($"No se pudo leer la SoundFont ({url}): {request.error}");
                    yield break;
                }
                bytes = request.downloadHandler.data;
            }
            timings.downloadSeconds = (float)sw.Elapsed.TotalSeconds;
            timings.bytes = bytes.Length;
            sw.Restart();

            SoundFont soundFont = null;
            string error = null;
#if UNITY_WEBGL && !UNITY_EDITOR
            try { soundFont = new SoundFont(new MemoryStream(bytes)); }
            catch (Exception e) { error = e.Message; }
#else
            var task = Task.Run(() => new SoundFont(new MemoryStream(bytes)));
            while (!task.IsCompleted)
                yield return null;
            if (task.IsFaulted)
                error = task.Exception?.GetBaseException().Message;
            else
                soundFont = task.Result;
#endif
            timings.parseSeconds = (float)sw.Elapsed.TotalSeconds;

            if (error != null)
                onError?.Invoke("Error al parsear la SoundFont: " + error);
            else
                onLoaded?.Invoke(soundFont, timings);
        }
    }
}
