using UnityEngine;

namespace AWWC.Painting
{
    /// <summary>
    /// One brush stamp in world space. The footprint is a rounded rectangle:
    /// <see cref="halfWidth"/> along <see cref="axis"/> (0 for a round brush), padded by
    /// <see cref="radius"/>, swept from <see cref="from"/> to <see cref="to"/>.
    /// </summary>
    public struct PaintStroke
    {
        public Vector3 from;
        public Vector3 to;
        public Vector3 axis;
        public float halfWidth;
        public float radius;
        public float softness;
        public float noiseAmount;
        public float noiseFrequency;
        /// <summary>Unit direction from the surface towards the painter; back faces are not painted.</summary>
        public Vector3 towardsPainter;
        public float seed;
    }
}
