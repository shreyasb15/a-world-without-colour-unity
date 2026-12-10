using UnityEngine;

namespace AWWC.Painting
{
    /// <summary>
    /// Project-wide painting settings: mask resolution and how often coverage is measured.
    /// Create via Assets > Create > AWWC > Paint Settings.
    /// </summary>
    [CreateAssetMenu(fileName = "PaintSettings", menuName = "AWWC/Paint Settings")]
    public class PaintSettings : ScriptableObject
    {
        [Tooltip("Internal shader that draws brush strokes into paint masks (Hidden/AWWC/Paint Stamp).")]
        public Shader stampShader;

        [Header("Mask Resolution")]
        [Tooltip("Paint-mask texels per metre of surface. Higher = crisper paint edges, more memory.")]
        [Min(4f)] public float texelsPerMeter = 40f;

        [Tooltip("Smallest paint mask any object gets (rounded to a power of two).")]
        public int minResolution = 64;

        [Tooltip("Largest paint mask any object gets (rounded to a power of two).")]
        public int maxResolution = 2048;

        [Header("Coverage Measurement")]
        [Tooltip("Coverage is measured on a downsampled mip of the mask about this many texels wide.")]
        public int coverageSampleSize = 32;

        [Tooltip("Seconds between coverage measurements of an object that is being painted.")]
        [Min(0.02f)] public float coverageInterval = 0.12f;
    }
}
