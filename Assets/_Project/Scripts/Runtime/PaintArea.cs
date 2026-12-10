using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace AWWC.Painting
{
    /// <summary>
    /// A zone of the world (e.g. "Your Street"). Tracks how colourful its paintable objects
    /// are and fires <see cref="onCompleted"/> once the goal is reached.
    /// Every PaintableSurface below this object in the hierarchy belongs to it.
    /// </summary>
    public class PaintArea : MonoBehaviour
    {
        public string areaName = "Your Street";

        [Tooltip("Share of the area's surface that must be painted to bring it alive.")]
        [Range(0.05f, 1f)] public float goal = 0.8f;

        [Tooltip("An object counts as 'done' for the objects-left hint once this much of it is painted.")]
        [Range(0.1f, 1f)] public float objectDoneThreshold = 0.6f;

        [Tooltip("Turned off when the goal is reached (e.g. the barrier to the next area).")]
        public GameObject[] disableOnComplete;

        [Tooltip("Turned on when the goal is reached.")]
        public GameObject[] enableOnComplete;

        public UnityEvent onCompleted;

        /// <summary>Raised when any area reaches its goal.</summary>
        public static event System.Action<PaintArea> AreaCompleted;

        readonly List<PaintableSurface> surfaces = new List<PaintableSurface>();

        public float TotalArea { get; private set; }
        public float PaintedArea { get; private set; }
        public float Coverage => TotalArea > 0f ? PaintedArea / TotalArea : 0f;
        public int ObjectsLeft { get; private set; }
        public bool Completed { get; private set; }
        public IReadOnlyList<PaintableSurface> Surfaces => surfaces;

        void Awake() => CollectSurfaces();

        [ContextMenu("Collect Surfaces")]
        public void CollectSurfaces()
        {
            surfaces.Clear();
            foreach (var s in GetComponentsInChildren<PaintableSurface>(true))
                if (s.countsTowardsArea) surfaces.Add(s);
        }

        void Update()
        {
            float total = 0f, painted = 0f;
            int left = 0;
            foreach (var s in surfaces)
            {
                if (s == null) continue;
                total += s.SurfaceArea;
                painted += s.PaintedArea;
                if (s.Coverage < objectDoneThreshold) left++;
            }
            TotalArea = total;
            PaintedArea = painted;
            ObjectsLeft = left;

            if (!Completed && total > 0f && Coverage >= goal)
                Complete();
        }

        /// <summary>Marks the area as already completed (from a save): opens gates, no celebration.</summary>
        public void RestoreCompleted()
        {
            if (Completed) return;
            Completed = true;
            foreach (var go in disableOnComplete) if (go != null) go.SetActive(false);
            foreach (var go in enableOnComplete) if (go != null) go.SetActive(true);
        }

        [ContextMenu("Complete Now")]
        public void Complete()
        {
            if (Completed) return;
            Completed = true;
            foreach (var go in disableOnComplete) if (go != null) go.SetActive(false);
            foreach (var go in enableOnComplete) if (go != null) go.SetActive(true);
            onCompleted?.Invoke();
            AreaCompleted?.Invoke(this);
        }
    }
}
