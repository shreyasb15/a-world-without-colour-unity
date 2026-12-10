using UnityEngine;

namespace AWWC.Painting
{
    /// <summary>A paint bucket: Interact fills the player's tank.</summary>
    public class RefillStation : Interactable
    {
        [Tooltip("Plays when the player refills here (optional).")]
        public AudioSource refillSound;

        void Reset() => prompt = "Refill paint";

        public override void Interact(PainterController painter) => Refill(painter.tank);

        public void Refill(PaintTank tank)
        {
            if (tank == null) return;
            tank.RefillFull();
            if (refillSound != null) refillSound.Play();
        }
    }
}
