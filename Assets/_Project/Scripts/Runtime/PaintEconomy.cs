using System;
using UnityEngine;

namespace AWWC.Painting
{
    /// <summary>
    /// Turns painting into coins: a rate per m² of new colour, plus a bonus whenever an object
    /// is finished. Both are multiplied by the coin upgrade.
    /// </summary>
    public class PaintEconomy : MonoBehaviour
    {
        public Wallet wallet;
        public PlayerUpgrades upgrades;

        [Tooltip("Coins per m² of newly coloured surface.")]
        [Min(0f)] public float coinsPerSquareMeter = 1f;

        [Tooltip("Bonus for finishing an object: base + perSqrtArea × √(object area in m²).")]
        [Min(0f)] public float completionBonusBase = 2f;
        [Min(0f)] public float completionBonusPerSqrtArea = 1.5f;

        /// <summary>Raised for each completion bonus: the object and the coins it paid.</summary>
        public event Action<PaintableSurface, int> BonusEarned;

        float Multiplier => upgrades != null ? upgrades.CoinMultiplier : 1f;

        void OnEnable()
        {
            PaintableSurface.PaintedAreaChanged += OnPainted;
            PaintableSurface.SurfaceCompleted += OnCompleted;
        }

        void OnDisable()
        {
            PaintableSurface.PaintedAreaChanged -= OnPainted;
            PaintableSurface.SurfaceCompleted -= OnCompleted;
        }

        void OnPainted(PaintableSurface surface, float deltaSquareMeters)
        {
            if (wallet == null || deltaSquareMeters <= 0f) return;
            wallet.Add(deltaSquareMeters * coinsPerSquareMeter * Multiplier);
        }

        void OnCompleted(PaintableSurface surface)
        {
            if (wallet == null) return;
            int bonus = Mathf.RoundToInt((completionBonusBase + completionBonusPerSqrtArea * Mathf.Sqrt(surface.SurfaceArea)) * Multiplier);
            if (bonus <= 0) return;
            wallet.Add(bonus);
            BonusEarned?.Invoke(surface, bonus);
        }
    }
}
