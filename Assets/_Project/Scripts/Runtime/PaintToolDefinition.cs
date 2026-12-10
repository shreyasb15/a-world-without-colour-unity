using UnityEngine;

namespace AWWC.Painting
{
    /// <summary>
    /// Data for one painting tool (brush, roller, wide roller...).
    /// Create via Assets > Create > AWWC > Paint Tool.
    /// </summary>
    [CreateAssetMenu(fileName = "Tool_New", menuName = "AWWC/Paint Tool")]
    public class PaintToolDefinition : ScriptableObject
    {
        public string displayName = "Brush";
        [TextArea] public string description = "Small and precise.";

        [Header("Reach")]
        [Tooltip("How far from the camera this tool can paint (m).")]
        [Min(0.5f)] public float reach = 3f;

        [Header("Footprint")]
        [Tooltip("Half the length of the roller along its axis (m). 0 = round brush.")]
        [Min(0f)] public float halfWidth = 0f;

        [Tooltip("Radius of the brush, or how far a roller's band reaches either side of its line (m).")]
        [Min(0.01f)] public float radius = 0.25f;

        [Tooltip("Width of the soft edge of a stamp (m). Small = crisp paint edges.")]
        [Min(0.001f)] public float edgeSoftness = 0.03f;

        [Tooltip("How ragged the paint edge is (0 = perfect shape).")]
        [Range(0f, 1f)] public float edgeNoise = 0.3f;

        [Tooltip("Size of the ragged-edge pattern: higher = finer, busier edges.")]
        [Min(0.1f)] public float edgeNoiseFrequency = 3f;

        [Tooltip("Strokes further apart than this between frames start a new stroke instead of joining (m).")]
        [Min(0.1f)] public float maxStrokeJoin = 1.5f;

        [Header("Presentation")]
        [Tooltip("Hotbar icon.")]
        public Sprite icon;

        [Tooltip("Pitch of the painting sound: lower for big rollers, higher for the brush.")]
        [Range(0.5f, 2f)] public float paintSoundPitch = 1f;

        [Tooltip("Paint droplets flicked off per second while painting.")]
        [Min(0f)] public float splatterPerSecond = 40f;

        [Header("Paint Use")]
        [Tooltip("Paint used per m² of new colour. 1 = one tank-m² per painted m².")]
        [Min(0f)] public float paintPerSquareMeter = 1f;

        /// <summary>How far around the hit point other objects can receive paint (m).</summary>
        public float InfluenceRadius => halfWidth + radius * (1f + edgeNoise) + 0.05f;
    }
}
