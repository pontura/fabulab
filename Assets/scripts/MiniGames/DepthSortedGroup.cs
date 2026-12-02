using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MiniGames
{
    // Inside a SortingGroup Unity sorts the renderers only by their Sorting Layer and Order in Layer: their
    // distance to the camera is ignored. The characters and objects order their parts by Z (as in the stories),
    // so inside a group their parts would be drawn in any order. This gives each renderer an Order in Layer
    // that follows its Z (further away = drawn first). The items load later, so the order is refreshed
    public class DepthSortedGroup : MonoBehaviour
    {
        const float RefreshInterval = 0.25f;

        readonly List<Renderer> renderers = new List<Renderer>();
        readonly List<Entry> entries = new List<Entry>();
        float nextRefresh;

        // Adds the SortingGroup (if it has none) and keeps its renderers sorted by Z
        public static SortingGroup AddTo(GameObject go)
        {
            SortingGroup group = go.GetComponent<SortingGroup>();
            if (group == null)
                group = go.AddComponent<SortingGroup>();
            if (go.GetComponent<DepthSortedGroup>() == null)
                go.AddComponent<DepthSortedGroup>();
            return group;
        }

        void OnEnable()
        {
            nextRefresh = 0;
        }

        void LateUpdate()
        {
            if (Time.time < nextRefresh)
                return;
            nextRefresh = Time.time + RefreshInterval;
            Sort();
        }

        public void Sort()
        {
            GetComponentsInChildren(true, renderers);
            entries.Clear();
            for (int i = 0; i < renderers.Count; i++) {
                // Z in the space of the group (its scale may be flipped in X, never in Z)
                float z = transform.InverseTransformPoint(renderers[i].transform.position).z;
                entries.Add(new Entry { z = z, index = i, renderer = renderers[i] });
            }
            // Further away first. Stable: equal Z keeps the order of the hierarchy
            entries.Sort((a, b) => {
                int c = b.z.CompareTo(a.z);
                return c != 0 ? c : a.index.CompareTo(b.index);
            });
            for (int i = 0; i < entries.Count; i++)
                entries[i].renderer.sortingOrder = i;
        }

        struct Entry
        {
            public float z;
            public int index;
            public Renderer renderer;
        }
    }
}
