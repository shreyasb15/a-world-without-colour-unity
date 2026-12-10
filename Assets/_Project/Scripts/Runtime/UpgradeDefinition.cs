using UnityEngine;

namespace AWWC.Painting
{
    public enum UpgradeKind
    {
        /// <summary>Unlocks the tool in hotbar slot <see cref="UpgradeDefinition.toolIndex"/>.</summary>
        UnlockTool,
        /// <summary>Paint tank size in m².</summary>
        TankCapacity,
        /// <summary>Multiplier on every tool's reach.</summary>
        Reach,
        /// <summary>Multiplier on every tool's footprint (stroke width).</summary>
        Footprint,
        /// <summary>Multiplier on coins earned.</summary>
        CoinMultiplier,
        /// <summary>Multiplier on walk and sprint speed.</summary>
        MoveSpeed,
    }

    public enum UpgradeDisplay
    {
        /// <summary>Shows the value with <see cref="UpgradeDefinition.unit"/>, e.g. "60 m²".</summary>
        Value,
        /// <summary>Shows a bonus percentage, e.g. "+15%".</summary>
        Percent,
        /// <summary>Shows a multiplier, e.g. "×1.25".</summary>
        Multiplier,
    }

    /// <summary>
    /// One item in the Paints &amp; Co. shop. <see cref="values"/>[0] is the starting value and
    /// <see cref="values"/>[n] the value after buying level n, which costs <see cref="costs"/>[n-1].
    /// Create via Assets > Create > AWWC > Upgrade.
    /// </summary>
    [CreateAssetMenu(fileName = "Upgrade_New", menuName = "AWWC/Upgrade")]
    public class UpgradeDefinition : ScriptableObject
    {
        public string displayName = "Upgrade";
        [TextArea] public string description;
        public Sprite icon;
        public UpgradeKind kind;

        [Tooltip("For Unlock Tool: the hotbar slot (0 = first) this unlocks.")]
        public int toolIndex;

        [Tooltip("Must own at least one level of this first (optional).")]
        public UpgradeDefinition requires;

        [Header("Levels")]
        [Tooltip("Value at each level. Element 0 is the value before buying anything.")]
        public float[] values = { 0f, 1f };
        [Tooltip("Price of each level, in coins. Needs one fewer entry than Values.")]
        public int[] costs = { 50 };

        [Header("Display")]
        public UpgradeDisplay display = UpgradeDisplay.Value;
        public string unit = "";

        public int MaxLevel => Mathf.Min(costs != null ? costs.Length : 0, values != null ? values.Length - 1 : 0);

        public float ValueAt(int level) => values == null || values.Length == 0 ? 0f : values[Mathf.Clamp(level, 0, values.Length - 1)];

        public int CostOfNext(int currentLevel) => currentLevel < MaxLevel ? costs[currentLevel] : 0;

        public string Format(int level)
        {
            float v = ValueAt(level);
            switch (display)
            {
                case UpgradeDisplay.Percent: return $"+{Mathf.RoundToInt((v - 1f) * 100f)}%";
                case UpgradeDisplay.Multiplier: return $"×{v:0.##}";
                default: return string.IsNullOrEmpty(unit) ? $"{v:0.##}" : $"{v:0.##} {unit}";
            }
        }
    }
}
