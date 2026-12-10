using UnityEngine;

namespace AWWC.Painting
{
    /// <summary>
    /// The tool model held in front of the camera. Pairs a model with its
    /// <see cref="PaintToolDefinition"/> and animates bob, sway and a push while painting.
    /// </summary>
    public class ToolViewModel : MonoBehaviour
    {
        public PaintToolDefinition tool;

        [Tooltip("Parts that take on the colour of whatever is being painted (bristles, roller sleeve).")]
        public Renderer[] paintTipRenderers;

        [Header("Animation")]
        public float bobAmount = 0.012f;
        public float bobSpeed = 9f;
        public float swayAmount = 0.0025f;
        [Tooltip("How far the tool pushes forward while painting (local units).")]
        public Vector3 paintPush = new Vector3(0f, 0.02f, 0.12f);
        [Tooltip("Extra rotation while painting, in degrees.")]
        public Vector3 paintTilt = new Vector3(-10f, 0f, 0f);
        public float paintWobble = 0.015f;

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        Vector3 restPosition;
        Quaternion restRotation;
        float bobPhase;
        float paintBlend;
        Vector2 sway;
        MaterialPropertyBlock block;

        void Awake()
        {
            restPosition = transform.localPosition;
            restRotation = transform.localRotation;
            block = new MaterialPropertyBlock();
        }

        public void SetPaintColour(Color colour)
        {
            if (paintTipRenderers == null) return;
            foreach (var r in paintTipRenderers)
            {
                if (r == null) continue;
                r.GetPropertyBlock(block);
                block.SetColor(BaseColorId, colour);
                r.SetPropertyBlock(block);
            }
        }

        /// <summary>Called by PainterController every frame while this tool is held.</summary>
        public void Animate(float moveSpeed, Vector2 lookDelta, bool painting, float dt)
        {
            bobPhase += dt * bobSpeed * Mathf.Clamp01(moveSpeed / 4.5f);
            float bobStrength = Mathf.Clamp01(moveSpeed / 4.5f);
            Vector3 bob = new Vector3(Mathf.Sin(bobPhase) * bobAmount, Mathf.Abs(Mathf.Cos(bobPhase)) * bobAmount, 0f) * bobStrength;

            sway = Vector2.Lerp(sway, -lookDelta * swayAmount, 1f - Mathf.Exp(-12f * dt));
            paintBlend = Mathf.MoveTowards(paintBlend, painting ? 1f : 0f, dt * 6f);

            Vector3 wobble = painting ? new Vector3(Mathf.Sin(Time.time * 23f), Mathf.Sin(Time.time * 17f), 0f) * paintWobble : Vector3.zero;
            transform.localPosition = restPosition + bob + new Vector3(sway.x, sway.y, 0f) + paintPush * paintBlend + wobble * paintBlend;
            transform.localRotation = restRotation * Quaternion.Euler(paintTilt * paintBlend);
        }
    }
}
