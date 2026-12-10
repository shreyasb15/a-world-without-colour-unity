using UnityEngine;

namespace AWWC.Painting
{
    /// <summary>
    /// Something the player can look at and press Interact (E) on. Needs a collider on this
    /// object or a child. The HUD shows <see cref="prompt"/> while it's under the crosshair.
    /// </summary>
    public abstract class Interactable : MonoBehaviour
    {
        public string prompt = "Use";

        public abstract void Interact(PainterController painter);
    }
}
