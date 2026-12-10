using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using static AWWC.Painting.Editor.HudBuilder;

namespace AWWC.Painting.Editor
{
    /// <summary>
    /// Builds the shop: upgrade assets (only when missing, so price tweaks survive rebuilds),
    /// the ShopRow prefab and the ShopUI prefab. Called by <see cref="PrototypeBuilder"/>.
    /// </summary>
    public static class ShopBuilder
    {
        const string UpgradesDir = "Assets/_Project/Upgrades";

        /// <summary>Creates any missing upgrade assets and returns the catalogue in shop order.</summary>
        public static List<UpgradeDefinition> CreateUpgrades()
        {
            System.IO.Directory.CreateDirectory(UpgradesDir);

            var roller = Upgrade("Upgrade_Roller", u =>
            {
                u.displayName = "Roller";
                u.description = "A wide stripe in one pass. Great on walls and floors.";
                u.kind = UpgradeKind.UnlockTool; u.toolIndex = 1;
                u.values = new[] { 0f, 1f }; u.costs = new[] { 40 };
                u.icon = LoadSprite("icon_roller.png");
            });
            var tank = Upgrade("Upgrade_Tank", u =>
            {
                u.displayName = "Bigger Tank";
                u.description = "Carry more paint between refills.";
                u.kind = UpgradeKind.TankCapacity;
                u.values = new[] { 40f, 60f, 90f, 130f, 180f }; u.costs = new[] { 30, 80, 160, 300 };
                u.display = UpgradeDisplay.Value; u.unit = "m²";
                u.icon = LoadSprite("icon_tank.png");
            });
            var shoes = Upgrade("Upgrade_Speed", u =>
            {
                u.displayName = "Quick Shoes";
                u.description = "Walk and sprint faster.";
                u.kind = UpgradeKind.MoveSpeed;
                u.values = new[] { 1f, 1.1f, 1.2f, 1.35f }; u.costs = new[] { 40, 100, 220 };
                u.display = UpgradeDisplay.Percent;
                u.icon = LoadSprite("icon_speed.png");
            });
            var reach = Upgrade("Upgrade_Reach", u =>
            {
                u.displayName = "Extension Pole";
                u.description = "Every tool reaches further.";
                u.kind = UpgradeKind.Reach;
                u.values = new[] { 1f, 1.15f, 1.3f, 1.5f }; u.costs = new[] { 60, 140, 280 };
                u.display = UpgradeDisplay.Percent;
                u.icon = LoadSprite("icon_reach.png");
            });
            var width = Upgrade("Upgrade_Width", u =>
            {
                u.displayName = "Wider Strokes";
                u.description = "Every tool paints a wider stripe.";
                u.kind = UpgradeKind.Footprint;
                u.values = new[] { 1f, 1.15f, 1.3f, 1.5f }; u.costs = new[] { 80, 180, 360 };
                u.display = UpgradeDisplay.Percent;
                u.icon = LoadSprite("icon_width.png");
            });
            var coins = Upgrade("Upgrade_Coins", u =>
            {
                u.displayName = "Coin Bonus";
                u.description = "Earn more coins for every m² you paint.";
                u.kind = UpgradeKind.CoinMultiplier;
                u.values = new[] { 1f, 1.1f, 1.25f, 1.4f, 1.6f }; u.costs = new[] { 100, 220, 450, 800 };
                u.display = UpgradeDisplay.Multiplier;
                u.icon = LoadSprite("icon_coins.png");
            });
            var wide = Upgrade("Upgrade_WideRoller", u =>
            {
                u.displayName = "Wide Roller";
                u.description = "A 2 m roller on a long pole. Reaches the second floor.";
                u.kind = UpgradeKind.UnlockTool; u.toolIndex = 2;
                u.values = new[] { 0f, 1f }; u.costs = new[] { 350 };
                u.icon = LoadSprite("icon_wide_roller.png");
            });
            if (wide.requires == null)
            {
                wide.requires = roller;
                EditorUtility.SetDirty(wide);
            }
            return new List<UpgradeDefinition> { roller, tank, shoes, reach, width, coins, wide };
        }

        static UpgradeDefinition Upgrade(string name, System.Action<UpgradeDefinition> setup)
        {
            string path = $"{UpgradesDir}/{name}.asset";
            var def = AssetDatabase.LoadAssetAtPath<UpgradeDefinition>(path);
            if (def != null) return def;
            def = ScriptableObject.CreateInstance<UpgradeDefinition>();
            setup(def);
            AssetDatabase.CreateAsset(def, path);
            return def;
        }

        // ------------------------------------------------------------------ UI

        const float RowWidth = 860f, RowHeight = 84f;

        public static ShopRow CreateRowPrefab(string path)
        {
            LoadStyle();
            var root = new GameObject("ShopRow", typeof(RectTransform));
            var rt = (RectTransform)root.transform;
            rt.sizeDelta = new Vector2(RowWidth, RowHeight);
            Rounded(rt, new Color(1f, 1f, 1f, 0.06f), 20f);
            var layout = root.AddComponent<LayoutElement>();
            layout.preferredWidth = RowWidth;
            layout.preferredHeight = RowHeight;
            var row = root.AddComponent<ShopRow>();

            float left = -RowWidth / 2f;
            var iconBox = Rect(rt, "IconBox", new Vector2(0.5f, 0.5f), new Vector2(left + 46f, 0f), new Vector2(60f, 60f));
            Rounded(iconBox, new Color(1f, 1f, 1f, 0.1f), 16f);
            var icon = Rect(iconBox, "Icon", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(40f, 40f));
            row.icon = icon.gameObject.AddComponent<Image>();
            row.icon.preserveAspect = true;
            row.icon.raycastTarget = false;

            float textLeft = left + 92f;
            row.title = Txt(rt, "Title", "Upgrade", 24, semiBold, TextMain, TextAnchor.MiddleLeft, new Vector2(textLeft + 170f, 14f), new Vector2(340f, 30f), shadow: false);
            row.description = Txt(rt, "Description", "What it does.", 17, regular, TextSoft, TextAnchor.MiddleLeft, new Vector2(textLeft + 180f, -15f), new Vector2(360f, 24f), shadow: false);

            // Level pips and the stat change, between the text and the button.
            var pips = Rect(rt, "Pips", new Vector2(0.5f, 0.5f), new Vector2(120f, 14f), new Vector2(140f, 10f));
            var pipLayout = pips.gameObject.AddComponent<HorizontalLayoutGroup>();
            pipLayout.spacing = 6f;
            pipLayout.childAlignment = TextAnchor.MiddleLeft;
            pipLayout.childControlWidth = false;
            pipLayout.childControlHeight = false;
            pipLayout.childForceExpandWidth = false;
            var pip = Rect(pips, "Pip", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(24f, 8f));
            row.pipTemplate = Rounded(pip, Color.white, 4f);
            row.stat = Txt(rt, "Stat", "40 m²  →  60 m²", 19, semiBold, TextMain, TextAnchor.MiddleLeft, new Vector2(150f, -14f), new Vector2(200f, 26f), shadow: false);

            // Buy button: [coin] cost
            var button = Rect(rt, "Buy", new Vector2(0.5f, 0.5f), new Vector2(RowWidth / 2f - 94f, 0f), new Vector2(160f, 52f));
            row.buyBackground = Rounded(button, Accent, 16f);
            row.buyBackground.raycastTarget = true;
            row.buyButton = button.gameObject.AddComponent<Button>();
            row.buyButton.targetGraphic = row.buyBackground;
            var colours = row.buyButton.colors;
            colours.highlightedColor = new Color(0.9f, 0.9f, 0.9f);
            colours.pressedColor = new Color(0.75f, 0.75f, 0.75f);
            colours.disabledColor = Color.white;
            row.buyButton.colors = colours;
            var coin = Rect(button, "Coin", new Vector2(0.5f, 0.5f), new Vector2(-42f, 0f), new Vector2(24f, 24f));
            row.buyCoinIcon = coin.gameObject.AddComponent<Image>();
            row.buyCoinIcon.sprite = LoadSprite("icon_coin.png");
            row.buyCoinIcon.color = Ink;
            row.buyCoinIcon.raycastTarget = false;
            row.buyLabel = Txt(button, "Label", "40", 22, semiBold, Ink, TextAnchor.MiddleCenter, new Vector2(10f, 0f), new Vector2(150f, 52f), shadow: false);

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return prefab.GetComponent<ShopRow>();
        }

        public static GameObject CreateShopPrefab(string path, ShopRow rowPrefab, AudioClip purchase, AudioClip denied)
        {
            LoadStyle();
            var root = new GameObject("ShopUI", typeof(RectTransform));
            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 20;
            var scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            root.AddComponent<GraphicRaycaster>();
            var shop = root.AddComponent<ShopUI>();
            shop.group = root.AddComponent<CanvasGroup>();
            shop.rowPrefab = rowPrefab;
            var t = root.transform;

            var dim = Rect(t, "Dim", Vector2.zero, Vector2.zero, Vector2.zero);
            dim.anchorMin = Vector2.zero;
            dim.anchorMax = Vector2.one;
            dim.offsetMin = dim.offsetMax = Vector2.zero;
            var dimImg = dim.gameObject.AddComponent<Image>();
            dimImg.color = new Color(0.05f, 0.06f, 0.1f, 0.55f);

            const float panelH = 830f;
            var panel = Rect(t, "Panel", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(940f, panelH));
            Rounded(panel, new Color(0.10f, 0.12f, 0.19f, 0.96f), 36f, rounded40).raycastTarget = true;
            shop.panel = panel;

            Txt(panel, "Title", "Paints & Co.", 44, semiBold, TextMain, TextAnchor.MiddleLeft, new Vector2(-470f + 40f + 200f, -50f), new Vector2(400f, 54f), top: true);
            Txt(panel, "Subtitle", "Upgrades for a more colourful world", 19, regular, TextSoft, TextAnchor.MiddleLeft, new Vector2(-470f + 40f + 200f, -90f), new Vector2(400f, 26f), top: true, shadow: false);

            // Coin balance, top right
            var chip = Rect(panel, "Coins", new Vector2(0.5f, 1f), new Vector2(170f, -60f), new Vector2(180f, 54f));
            Rounded(chip, new Color(1f, 1f, 1f, 0.08f), 27f);
            var coin = Rect(chip, "CoinIcon", new Vector2(0f, 0.5f), new Vector2(30f, 0f), new Vector2(34f, 34f));
            var coinImg = coin.gameObject.AddComponent<Image>();
            coinImg.sprite = LoadSprite("icon_coin.png");
            coinImg.color = Accent;
            coinImg.raycastTarget = false;
            shop.coinsText = Txt(chip, "Amount", "0", 30, semiBold, TextMain, TextAnchor.MiddleLeft, new Vector2(20f, 0f), new Vector2(110f, 40f), shadow: false);

            // Close button, top right
            var close = Rect(panel, "Close", new Vector2(0.5f, 1f), new Vector2(375f, -60f), new Vector2(110f, 48f));
            var closeBg = Rounded(close, new Color(1f, 1f, 1f, 0.1f), 14f);
            closeBg.raycastTarget = true;
            shop.closeButton = close.gameObject.AddComponent<Button>();
            shop.closeButton.targetGraphic = closeBg;
            Txt(close, "Label", "Close", 21, semiBold, TextMain, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(110f, 48f), shadow: false);

            // Rows
            var list = Rect(panel, "Rows", new Vector2(0.5f, 1f), new Vector2(0f, -132f), new Vector2(RowWidth, panelH - 160f), new Vector2(0.5f, 1f));
            var vlg = list.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 10f;
            vlg.childAlignment = TextAnchor.UpperCenter;
            vlg.childControlWidth = false;
            vlg.childControlHeight = false;
            vlg.childForceExpandWidth = false;
            vlg.childForceExpandHeight = false;
            shop.rowContainer = list;

            Txt(panel, "Footer", "Esc or E to close", 17, regular, TextSoft, TextAnchor.MiddleCenter, new Vector2(0f, -panelH + 24f), new Vector2(400f, 24f), top: true, shadow: false);

            var audio = root.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            audio.spatialBlend = 0f;
            shop.audioSource = audio;
            shop.purchaseClip = purchase;
            shop.deniedClip = denied;

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return prefab;
        }
    }
}
