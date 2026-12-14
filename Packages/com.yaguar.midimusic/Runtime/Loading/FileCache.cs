using System;
using System.Collections;
using System.IO;
using System.Security.Cryptography;
using UnityEngine;
using UnityEngine.Networking;

namespace Yaguar.MidiMusic
{
    /// <summary>
    /// Lee archivos del catálogo (MIDI y SoundFonts).
    ///
    /// - Origen local (StreamingAssets, file://, jar: en Android): se lee directo, sin copiar.
    /// - Origen remoto (http/https): se guarda en persistentDataPath/MidiMusic/cache/ y las
    ///   próximas veces se lee de ahí. Como los nombres de archivo están versionados, un archivo
    ///   cacheado nunca queda desactualizado.
    /// - WebGL: los paquetes no pasan por acá (los descarga y cachea yaguar_midimusic.js en
    ///   Cache Storage). Los MIDI usan el caché HTTP del navegador.
    /// </summary>
    public static class FileCache
    {
        public static string CacheFolder => Path.Combine(Application.persistentDataPath, "MidiMusic", "cache");

        public static bool IsRemote(string url) =>
            url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
            url.StartsWith("https://", StringComparison.OrdinalIgnoreCase);

        /// <summary>Une la URL base del catálogo con una ruta relativa (o devuelve la ruta si ya es absoluta).</summary>
        public static string Combine(string baseUrl, string relativePath)
        {
            if (relativePath.Contains("://")) return relativePath;
            return baseUrl.TrimEnd('/') + "/" + relativePath.TrimStart('/');
        }

        /// <summary>Convierte una ruta relativa a StreamingAssets, una ruta local o una URL en URL para UnityWebRequest.</summary>
        public static string ToUrl(string pathOrUrl)
        {
            if (pathOrUrl.Contains("://")) return pathOrUrl;
            if (Path.IsPathRooted(pathOrUrl)) return new Uri(pathOrUrl).AbsoluteUri;
            return MidiMusicPaths.StreamingAssetUrl(pathOrUrl);
        }

        public static string BaseOf(string url)
        {
            int i = url.LastIndexOf('/');
            return i >= 0 ? url.Substring(0, i) : url;
        }

        /// <param name="sha256">Hash esperado en hex (opcional). Si no coincide, es error.</param>
        public static IEnumerator Load(string url, string sha256, Action<byte[]> onLoaded, Action<string> onError)
        {
            string cachePath = null;
#if !UNITY_WEBGL || UNITY_EDITOR
            if (IsRemote(url))
            {
                cachePath = Path.Combine(CacheFolder, CacheKey(url));
                if (File.Exists(cachePath))
                {
                    byte[] cached = null;
                    try { cached = File.ReadAllBytes(cachePath); }
                    catch (Exception e) { Debug.LogWarning($"[MidiMusic] No se pudo leer el caché {cachePath}: {e.Message}"); }
                    if (cached != null && HashMatches(cached, sha256))
                    {
                        onLoaded(cached);
                        yield break;
                    }
                }
            }
#endif
            byte[] bytes;
            using (var request = UnityWebRequest.Get(url))
            {
                yield return request.SendWebRequest();
                if (request.result != UnityWebRequest.Result.Success)
                {
                    onError($"No se pudo leer {url}: {request.error}");
                    yield break;
                }
                bytes = request.downloadHandler.data;
            }

            if (!HashMatches(bytes, sha256))
            {
                onError($"El archivo descargado no coincide con su hash: {url}");
                yield break;
            }

            if (cachePath != null)
            {
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(cachePath));
                    string tmp = cachePath + ".tmp";
                    File.WriteAllBytes(tmp, bytes);
                    if (File.Exists(cachePath)) File.Delete(cachePath);
                    File.Move(tmp, cachePath);
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"[MidiMusic] No se pudo guardar en caché {url}: {e.Message}");
                }
            }
            onLoaded(bytes);
        }

        /// <summary>Borra archivos del caché que no estén en la lista de URLs vigentes.</summary>
        public static int Prune(System.Collections.Generic.IEnumerable<string> keepUrls)
        {
            if (!Directory.Exists(CacheFolder)) return 0;
            var keep = new System.Collections.Generic.HashSet<string>();
            foreach (var u in keepUrls) keep.Add(CacheKey(u));
            int removed = 0;
            foreach (var file in Directory.GetFiles(CacheFolder))
            {
                if (keep.Contains(Path.GetFileName(file))) continue;
                try { File.Delete(file); removed++; } catch { /* en uso: se borra la próxima vez */ }
            }
            return removed;
        }

        static bool HashMatches(byte[] bytes, string sha256)
        {
            if (string.IsNullOrEmpty(sha256)) return true;
            using (var sha = SHA256.Create())
            {
                var hash = sha.ComputeHash(bytes);
                return string.Equals(BitConverter.ToString(hash).Replace("-", ""), sha256.Trim(), StringComparison.OrdinalIgnoreCase);
            }
        }

        /// <summary>Nombre de archivo seguro y único para una URL (nombre legible + hash corto de la URL).</summary>
        static string CacheKey(string url)
        {
            string name = Path.GetFileName(new Uri(url).AbsolutePath);
            using (var sha = SHA256.Create())
            {
                var h = sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(url));
                return BitConverter.ToString(h, 0, 6).Replace("-", "").ToLowerInvariant() + "_" + name;
            }
        }
    }
}
