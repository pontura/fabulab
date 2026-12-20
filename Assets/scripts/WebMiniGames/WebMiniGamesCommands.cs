using MiniGames;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Scripting;

namespace WebMiniGames
{
    // Receives the commands of the page while a minigame is played (see WebMiniGamesController). The template of the
    // build sends them to the GameObject named WebEditorCommands, as it does for the editors: only one of them exists
    // in a session, since the build either edits or plays
    public class WebMiniGamesCommands : MonoBehaviour
    {
        const string ObjectName = "WebEditorCommands";

        MiniGameScreen screen;

        public static void Create(MiniGameScreen screen) {
            GameObject existing = GameObject.Find(ObjectName);
            WebMiniGamesCommands commands = existing != null ? existing.GetComponent<WebMiniGamesCommands>() : null;
            if (commands == null)
                commands = new GameObject(ObjectName).AddComponent<WebMiniGamesCommands>();
            commands.screen = screen;
        }

        // Called by the page (SendMessage): only by its name, so it is kept in the build
        [Preserve]
        public void Run(string json) {
            try {
                string type = (string)JObject.Parse(json)["type"];
                switch (type) {
                    case "replay":
                        if (screen == null || !screen.Replay())
                            Debug.LogWarning("[WebMiniGames] Replay asked while the game has not ended");
                        break;
                    default:
                        Debug.LogWarning("[WebMiniGames] Unknown command: " + json);
                        break;
                }
            } catch (System.Exception e) {
                Debug.LogError("[WebMiniGames] Bad command " + json + ": " + e.Message);
            }
        }
    }
}
