using System;
using UnityEngine;

namespace MiniGames
{
    // The particle effects of the minigames (the same for all of them)
    public enum MiniGameEffect
    {
        Crash,     // the main character hits something and loses a life (the game goes on)
        Grab,      // the main character collects a grabbable
        Explosion, // an enemy is destroyed (ex: shot in the shooter)
        Destroy    // the main character dies: the hit that ends the game
    }

    // Particle effects shown in the stage (MiniGameStage.PlayEffect): prefabs with particle systems
    // (prefabs/eyecandy). Each one plays once and is destroyed when its particles are gone
    [Serializable]
    public class MiniGameEffects
    {
        [Tooltip("Ex: prefabs/eyecandy/crashFX_1")]
        [SerializeField] GameObject crash;
        [Tooltip("Ex: prefabs/eyecandy/rewardItemFX_1")]
        [SerializeField] GameObject grab;
        [Tooltip("Ex: prefabs/eyecandy/explosionFX_1. Empty: the crash one")]
        [SerializeField] GameObject explosion;
        [Tooltip("The death of the main character, the hit that ends the game (the others are crash). " +
                 "Ex: prefabs/eyecandy/destroyFX_1. Empty: the crash one")]
        [SerializeField] GameObject destroy;
        [Tooltip("Size of every effect (1 = the size of the prefab)")]
        [SerializeField] float size = 0.5f;
        [Tooltip("Added to the drawing order of the particles, so they are over the characters and objects")]
        [SerializeField] int sortingOrderOffset = 1000;

        // A burst of the effect at that world position, inside parent (cleared with the stage). scale: of the
        // effect (ex: the scale of the character)
        public void Play(MiniGameEffect effect, Transform parent, Vector3 worldPosition, float scale)
        {
            GameObject prefab = effect switch {
                MiniGameEffect.Grab => grab,
                MiniGameEffect.Explosion => explosion != null ? explosion : crash,
                MiniGameEffect.Destroy => destroy != null ? destroy : crash,
                _ => crash
            };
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
    }
}
