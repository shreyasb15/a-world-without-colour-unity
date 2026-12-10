using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace AWWC.Painting
{
    /// <summary>One upgrade in the shop list. The look is the ShopRow prefab; this fills it in.</summary>
    public class ShopRow : MonoBehaviour
    {
        public Image icon;
        public Text title;
        public Text description;
        public Text stat;
        [Tooltip("Level pips are cloned from this (kept inactive).")]
        public Image pipTemplate;
        public Button buyButton;
        public Image buyBackground;
        public Text buyLabel;
        public Image buyCoinIcon;

        [Header("Colours")]
        public Color affordable = new Color(1f, 0.79f, 0.29f);
        public Color unaffordable = new Color(1f, 1f, 1f, 0.1f);
        public Color owned = new Color(0.43f, 0.9f, 0.72f, 0.22f);
        public Color inkDark = new Color(0.13f, 0.14f, 0.2f);
        public Color inkLight = Color.white;
        public Color inkWarning = new Color(1f, 0.6f, 0.55f);
        public Color pipOn = new Color(1f, 0.79f, 0.29f);
        public Color pipOff = new Color(1f, 1f, 1f, 0.18f);

        public UpgradeDefinition Definition { get; private set; }

        readonly List<Image> pips = new List<Image>();
        float flash;

        public void Bind(UpgradeDefinition def, ShopUI shop)
        {
            Definition = def;
            if (icon != null) icon.sprite = def.icon;
            if (title != null) title.text = def.displayName;
            if (description != null) description.text = def.description;
            if (buyButton != null) buyButton.onClick.AddListener(() => shop.Buy(def));

            if (pipTemplate != null)
            {
                pipTemplate.gameObject.SetActive(false);
                if (def.MaxLevel > 1)
                    for (int i = 0; i < def.MaxLevel; i++)
                    {
                        var pip = Instantiate(pipTemplate, pipTemplate.transform.parent);
                        pip.gameObject.SetActive(true);
                        pips.Add(pip);
                    }
            }
        }

        public void Refresh(PlayerUpgrades upgrades, Wallet wallet)
        {
            var def = Definition;
            int level = upgrades.LevelOf(def);
            var state = upgrades.Check(def);

            if (stat != null)
            {
                if (def.kind == UpgradeKind.UnlockTool) stat.text = "";
                else stat.text = level < def.MaxLevel ? $"{def.Format(level)}  →  {def.Format(level + 1)}" : def.Format(level);
            }

            for (int i = 0; i < pips.Count; i++) pips[i].color = i < level ? pipOn : pipOff;

            bool showCoin = false;
            switch (state)
            {
                case PurchaseResult.Maxed:
                    SetButton(def.kind == UpgradeKind.UnlockTool ? "Owned" : "Maxed", owned, inkLight, false);
                    break;
                case PurchaseResult.NeedsPrerequisite:
                    SetButton($"Needs {def.requires.displayName}", unaffordable, inkWarning, false);
                    break;
                case PurchaseResult.CannotAfford:
                    SetButton(def.CostOfNext(level).ToString("N0"), unaffordable, inkWarning, true);
                    showCoin = true;
                    break;
                default:
                    SetButton(def.CostOfNext(level).ToString("N0"), affordable, inkDark, true);
                    showCoin = true;
                    break;
            }
            if (buyCoinIcon != null) buyCoinIcon.gameObject.SetActive(showCoin);
        }

        void SetButton(string label, Color background, Color ink, bool interactable)
        {
            if (buyLabel != null) { buyLabel.text = label; buyLabel.color = ink; }
            if (buyBackground != null) buyBackground.color = background;
            if (buyButton != null) buyButton.interactable = interactable;
        }

        /// <summary>A little bounce after buying.</summary>
        public void Flash() => flash = 1f;

        void Update()
        {
            if (flash <= 0f) return;
            flash = Mathf.MoveTowards(flash, 0f, Time.unscaledDeltaTime * 4f);
            float s = 1f + Mathf.Sin(flash * Mathf.PI) * 0.04f;
            transform.localScale = new Vector3(s, s, 1f);
        }
    }
}
