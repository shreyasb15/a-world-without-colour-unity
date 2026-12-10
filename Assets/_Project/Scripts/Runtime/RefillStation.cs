using UnityEngine;

namespace AWWC.Painting
{
    /// <summary>Something the player can look at and press Interact on to refill their paint tank.</summary>
    public class RefillStation : MonoBehaviour
    {
        public string prompt = "Refill paint";

        [Tooltip("Plays when the player refills here (optional).")]
        public AudioSource refillSound;

        public void Refill(PaintTank tank)
        {
            if (tank == null) return;
            tank.RefillFull();
            if (refillSound != null) refillSound.Play();
        }
    }
}
