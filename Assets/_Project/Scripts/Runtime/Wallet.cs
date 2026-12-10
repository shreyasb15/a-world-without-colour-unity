using System;
using UnityEngine;

namespace AWWC.Painting
{
    /// <summary>The player's coins. Earning is fractional internally; spending uses whole coins.</summary>
    public class Wallet : MonoBehaviour
    {
        [Tooltip("Coins at the start of the game.")]
        [Min(0)] public int startingCoins;

        float balance;

        /// <summary>Whole coins available to spend.</summary>
        public int Coins => Mathf.FloorToInt(balance + 1e-4f);
        /// <summary>Total coins earned this session (for stats and hints).</summary>
        public float TotalEarned { get; private set; }

        /// <summary>Raised whenever the balance changes. The int is the change in whole coins.</summary>
        public event Action<int> Changed;

        void Awake() => balance = startingCoins;

        public void Add(float amount)
        {
            if (amount <= 0f) return;
            int before = Coins;
            balance += amount;
            TotalEarned += amount;
            int delta = Coins - before;
            if (delta != 0) Changed?.Invoke(delta);
        }

        /// <summary>Exact balance including fractions (for saving).</summary>
        public float Balance => balance;

        /// <summary>Sets the balance from a save without raising <see cref="Changed"/>.</summary>
        public void Restore(float savedBalance, float savedTotalEarned)
        {
            balance = Mathf.Max(0f, savedBalance);
            TotalEarned = Mathf.Max(0f, savedTotalEarned);
        }

        public bool CanAfford(int cost) => Coins >= cost;

        public bool TrySpend(int cost)
        {
            if (cost < 0 || !CanAfford(cost)) return false;
            balance -= cost;
            Changed?.Invoke(-cost);
            return true;
        }

        [ContextMenu("Add 500 Coins")]
        void DebugAdd500() => Add(500f);
    }
}
