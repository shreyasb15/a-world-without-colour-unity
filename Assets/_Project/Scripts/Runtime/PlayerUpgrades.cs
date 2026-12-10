using System;
using System.Collections.Generic;
using UnityEngine;

namespace AWWC.Painting
{
    public enum PurchaseResult { Bought, Maxed, CannotAfford, NeedsPrerequisite }

    /// <summary>
    /// What the player has bought, and the stats that follow from it. Other components read
    /// the multipliers from here; tank size and move speed are pushed to them on change.
    /// </summary>
    public class PlayerUpgrades : MonoBehaviour
    {
        public Wallet wallet;
        public PaintTank tank;
        public FirstPersonController mover;

        [Tooltip("Everything the shop sells, in display order.")]
        public List<UpgradeDefinition> catalogue = new List<UpgradeDefinition>();

        [Tooltip("Hotbar slots usable from the start (the brush).")]
        public int[] startingTools = { 0 };

        readonly Dictionary<UpgradeDefinition, int> levels = new Dictionary<UpgradeDefinition, int>();

        public event Action<UpgradeDefinition> Changed;

        public float ReachMultiplier => Stat(UpgradeKind.Reach, 1f);
        public float FootprintMultiplier => Stat(UpgradeKind.Footprint, 1f);
        public float CoinMultiplier => Stat(UpgradeKind.CoinMultiplier, 1f);
        public float MoveSpeedMultiplier => Stat(UpgradeKind.MoveSpeed, 1f);

        void Start() => Apply();

        public int LevelOf(UpgradeDefinition def) => def != null && levels.TryGetValue(def, out int l) ? l : 0;

        public bool IsOwned(UpgradeDefinition def) => LevelOf(def) > 0;

        public bool IsToolUnlocked(int index)
        {
            if (Array.IndexOf(startingTools, index) >= 0) return true;
            foreach (var def in catalogue)
                if (def != null && def.kind == UpgradeKind.UnlockTool && def.toolIndex == index && IsOwned(def))
                    return true;
            return false;
        }

        /// <summary>The shop item that unlocks a tool slot, if any.</summary>
        public UpgradeDefinition UnlockFor(int toolIndex)
        {
            foreach (var def in catalogue)
                if (def != null && def.kind == UpgradeKind.UnlockTool && def.toolIndex == toolIndex) return def;
            return null;
        }

        public PurchaseResult Check(UpgradeDefinition def)
        {
            int level = LevelOf(def);
            if (level >= def.MaxLevel) return PurchaseResult.Maxed;
            if (def.requires != null && !IsOwned(def.requires)) return PurchaseResult.NeedsPrerequisite;
            if (wallet == null || !wallet.CanAfford(def.CostOfNext(level))) return PurchaseResult.CannotAfford;
            return PurchaseResult.Bought;
        }

        public PurchaseResult Purchase(UpgradeDefinition def)
        {
            var check = Check(def);
            if (check != PurchaseResult.Bought) return check;
            wallet.TrySpend(def.CostOfNext(LevelOf(def)));
            SetLevel(def, LevelOf(def) + 1);
            return PurchaseResult.Bought;
        }

        /// <summary>Sets a level directly, without paying (for testing and save games).</summary>
        public void SetLevel(UpgradeDefinition def, int level)
        {
            levels[def] = Mathf.Clamp(level, 0, def.MaxLevel);
            Apply();
            Changed?.Invoke(def);
        }

        /// <summary>The cheapest next purchase that's currently allowed (ignoring price), or null.</summary>
        public UpgradeDefinition CheapestAvailable()
        {
            UpgradeDefinition best = null;
            foreach (var def in catalogue)
            {
                if (def == null) continue;
                var r = Check(def);
                if (r == PurchaseResult.Maxed || r == PurchaseResult.NeedsPrerequisite) continue;
                if (best == null || def.CostOfNext(LevelOf(def)) < best.CostOfNext(LevelOf(best))) best = def;
            }
            return best;
        }

        float Stat(UpgradeKind kind, float fallback)
        {
            foreach (var def in catalogue)
                if (def != null && def.kind == kind) return def.ValueAt(LevelOf(def));
            return fallback;
        }

        void Apply()
        {
            if (tank != null)
            {
                foreach (var def in catalogue)
                    if (def != null && def.kind == UpgradeKind.TankCapacity)
                        tank.SetCapacity(def.ValueAt(LevelOf(def)));
            }
            if (mover != null) mover.speedMultiplier = MoveSpeedMultiplier;
        }
    }
}
