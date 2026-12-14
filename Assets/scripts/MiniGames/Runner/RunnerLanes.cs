using System;
using UnityEngine;

namespace MiniGames.Runner
{
    // How the lanes look: one of the list of the runner (RunnerMiniGame.lanePresets, edited in the inspector), picked
    // by its name in the settings of each minigame (RunnerDesign.lanePreset)
    [Serializable]
    public class RunnerLanePreset
    {
        [Tooltip("Shown in the settings, and saved in the minigames that use it: renaming it leaves them with the first one")]
        public string name = "Nuevo";
        [Tooltip("Lanes 0 (the bottom one), 2, 4...")]
        public Color evenLaneColor = new Color(1, 1, 1, 0.35f);
        [Tooltip("Lanes 1, 3, 5...")]
        public Color oddLaneColor = new Color(1, 1, 1, 0.15f);
        [Tooltip("The space between two lanes (transparent: none)")]
        public Color separationColor = new Color(1, 1, 1, 0);
    }

    // Layout of the runner lanes. Lane 0 is the bottom one (closest to the camera):
    // lower lanes are drawn bigger and in front, to give a sense of depth
    [Serializable]
    public class RunnerLanes
    {
        [SerializeField] int count = 4;
        [SerializeField] float bottomY = -3.5f;
        [SerializeField] float topY = 1.5f;
        [Tooltip("Scale of the character in the bottom lane")]
        [SerializeField] float nearScale = 1f;
        [Tooltip("Scale of the character in the top lane")]
        [SerializeField] float farScale = 0.8f;
        [SerializeField] int baseSortingOrder = 100;
        [SerializeField] int sortingOrderStep = 10;

        public const int MinCount = 2; // always a free lane in every wave
        public const int MaxCount = 8;

        public int Count {
            get => count;
            set => count = Mathf.Clamp(value, MinCount, MaxCount);
        }

        public int Clamp(int lane)
        {
            return Mathf.Clamp(lane, 0, count - 1);
        }

        float Normalized(int lane)
        {
            return count > 1 ? (float)lane / (count - 1) : 0;
        }

        public float GetY(int lane)
        {
            return Mathf.Lerp(bottomY, topY, Normalized(lane));
        }

        public float GetScale(int lane)
        {
            return Mathf.Lerp(nearScale, farScale, Normalized(lane));
        }

        // Lanes further away are drawn behind
        public int GetSortingOrder(int lane)
        {
            return baseSortingOrder + (count - 1 - lane) * sortingOrderStep;
        }

        public float LaneHeight => count > 1 ? (topY - bottomY) / (count - 1) : 1;
    }
}
