using System;
using System.Collections.Generic;
using UnityEngine;

namespace MiniGames
{
    // The particle effects of the minigames (the same for all of them). Each minigame may pick another prefab for each
    // one (MiniGameConfig, settings of the minigame editor)
    public enum MiniGameEffect
    {
        Crash,     // the main character hits something and loses a life (the game goes on)
        Grab,      // the main character collects a grabbable
        Explosion, // an enemy is destroyed (ex: shot in the shooter)
        Destroy,   // the main character dies: the hit that ends the game
        TileWin    // the card games (memotest, puzzle, simon): a pair found, a piece placed, a sequence repeated
    }

    // Particle effects shown in the stage (MiniGameStage.PlayEffect): prefabs with particle systems
    // (prefabs/eyecandy). Each one plays once and is destroyed when its particles are gone
    [Serializable]
    public class MiniGameEffects
    {
        // Every effect, in the order of the enum
        public static readonly MiniGameEffect[] All =
            (MiniGameEffect[])Enum.GetValues(typeof(MiniGameEffect));

        [Header("Defaults")]
        [Tooltip("Ex: prefabs/eyecandy/crashFX_1")]
        [SerializeField] GameObject crash;
        [Tooltip("Ex: prefabs/eyecandy/rewardItemFX_1")]
        [SerializeField] GameObject grab;
        [Tooltip("Ex: prefabs/eyecandy/explosionFX_1. Empty: the crash one")]
        [SerializeField] GameObject explosion;
        [Tooltip("The death of the main character, the hit that ends the game (the others are crash). " +
                 "Ex: prefabs/eyecandy/destroyFX_1. Empty: the crash one")]
        [SerializeField] GameObject destroy;
        [Tooltip("The reward of the card games. Ex: prefabs/eyecandy/tileWinFX_1. Empty: the grab one")]
        [SerializeField] GameObject tileWin;

        [Header("Variants a minigame can pick (right click on MiniGameStage > Cargar partículas)")]
        [SerializeField] GameObject[] crashVariants = new GameObject[0];
        [SerializeField] GameObject[] grabVariants = new GameObject[0];
        [SerializeField] GameObject[] explosionVariants = new GameObject[0];
        [SerializeField] GameObject[] destroyVariants = new GameObject[0];
        [SerializeField] GameObject[] tileWinVariants = new GameObject[0];

        [Header("Look")]
        [Tooltip("Size of every effect (1 = the size of the prefab)")]
        [SerializeField] float size = 0.5f;
        [Tooltip("Added to the drawing order of the particles, so they are over the characters and objects")]
        [SerializeField] int sortingOrderOffset = 1000;

        // The variant picked by the minigame being played, by the name of its prefab. Missing or empty: the default
        readonly Dictionary<MiniGameEffect, string> chosen = new Dictionary<MiniGameEffect, string>();

        // The variants the minigame picked (MiniGameConfig.GetEffect). Null: the defaults
        public void SetChoices(Func<MiniGameEffect, string> choiceOf)
        {
            chosen.Clear();
            if (choiceOf == null) return;
            foreach (MiniGameEffect e in All) {
                string name = choiceOf(e);
                if (!string.IsNullOrEmpty(name)) chosen[e] = name;
            }
        }

        // The prefabs a minigame can pick for an effect, in their order
        public GameObject[] Variants(MiniGameEffect effect) => effect switch {
            MiniGameEffect.Grab => grabVariants,
            MiniGameEffect.Explosion => explosionVariants,
            MiniGameEffect.Destroy => destroyVariants,
            MiniGameEffect.TileWin => tileWinVariants,
            _ => crashVariants
        } ?? new GameObject[0];

        // The one used when the minigame picks none
        public GameObject Default(MiniGameEffect effect) => effect switch {
            MiniGameEffect.Grab => grab,
            MiniGameEffect.Explosion => explosion != null ? explosion : crash,
            MiniGameEffect.Destroy => destroy != null ? destroy : crash,
            MiniGameEffect.TileWin => tileWin != null ? tileWin : grab,
            _ => crash
        };

        // The picked variant, else the default (also when the picked one is not in this build any more)
        GameObject PrefabOf(MiniGameEffect effect)
        {
            if (chosen.TryGetValue(effect, out string name))
                foreach (GameObject variant in Variants(effect))
                    if (variant != null && variant.name == name)
                        return variant;
            return Default(effect);
        }

        // A burst of the effect at that world position, inside parent (cleared with the stage). scale: of the
        // effect (ex: the scale of the character)
        public void Play(MiniGameEffect effect, Transform parent, Vector3 worldPosition, float scale)
        {
            GameObject prefab = PrefabOf(effect);
            if (prefab == null) return;

            GameObject go = UnityEngine.Object.Instantiate(prefab, parent);
            go.name = "Effect_" + effect;
            go.transform.position = worldPosition;
            //go.transform.localScale = prefab.transform.localScale * Mathf.Max(scale * size, 0.01f);

            // Once only (some loop), scaled with the effect, and gone when the last particle dies
            float end = 0;
            foreach (ParticleSystem ps in go.GetComponentsInChildren<ParticleSystem>(true)) {
                ParticleSystem.MainModule main = ps.main;
                main.loop = false;
                main.scalingMode = ParticleSystemScalingMode.Hierarchy;
                end = Mathf.Max(end, main.startDelay.constantMax + main.duration + main.startLifetime.constantMax);
            }
            foreach (ParticleSystemRenderer r in go.GetComponentsInChildren<ParticleSystemRenderer>(true))
                r.sortingOrder += sortingOrderOffset;
            UnityEngine.Object.Destroy(go, end > 0 ? end : 3);
        }

#if UNITY_EDITOR
        // The folder of the prefabs, each family named <prefix>_<number> (ex: crashFX_3)
        const string Folder = "Assets/prefabs/eyecandy";

        // Fills the variants with every prefab of the folder, by the prefix of its family, sorted by their number.
        // The defaults left empty take the first of each family
        public void FillVariantsFromFolder()
        {
            crashVariants = Family("crashFX");
            grabVariants = Family("rewardItemFX");
            explosionVariants = Family("explosionFX");
            destroyVariants = Family("destroyFX");
            tileWinVariants = Family("tileWinFX");
            if (crash == null && crashVariants.Length > 0) crash = crashVariants[0];
            if (grab == null && grabVariants.Length > 0) grab = grabVariants[0];
            if (explosion == null && explosionVariants.Length > 0) explosion = explosionVariants[0];
            if (destroy == null && destroyVariants.Length > 0) destroy = destroyVariants[0];
            if (tileWin == null && tileWinVariants.Length > 0) tileWin = tileWinVariants[0];
        }

        static GameObject[] Family(string prefix)
        {
            List<(int number, GameObject prefab)> found = new List<(int, GameObject)>();
            foreach (string guid in UnityEditor.AssetDatabase.FindAssets(prefix + "_ t:Prefab", new[] { Folder })) {
                string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guid);
                string name = System.IO.Path.GetFileNameWithoutExtension(path);
                if (!name.StartsWith(prefix + "_") || !int.TryParse(name.Substring(prefix.Length + 1), out int number))
                    continue;
                GameObject prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab != null) found.Add((number, prefab));
            }
            found.Sort((a, b) => a.number.CompareTo(b.number));
            return found.ConvertAll(f => f.prefab).ToArray();
        }
#endif
    }
}
