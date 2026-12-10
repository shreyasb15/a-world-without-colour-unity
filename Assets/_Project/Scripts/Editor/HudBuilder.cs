using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace AWWC.Painting.Editor
{
    /// <summary>
    /// Builds the HUD prefab from uGUI objects using the sprites in UI/Sprites and the Fredoka
    /// font. Called by <see cref="PrototypeBuilder"/>. After building, edit the prefab directly.
    /// </summary>
    public static class HudBuilder
    {
        public const string SpritesDir = "Assets/_Project/UI/Sprites";
        public const string FontsDir = "Assets/_Project/UI/Fonts";

        // Palette
        static readonly Color Panel = new Color(0.10f, 0.12f, 0.19f, 0.8f);
        static readonly Color PanelSoft = new Color(0.10f, 0.12f, 0.19f, 0.65f);
        static readonly Color Track = new Color(1f, 1f, 1f, 0.16f);
        static readonly Color Accent = new Color(1f, 0.79f, 0.29f);
        static readonly Color TextMain = Color.white;
        static readonly Color TextSoft = new Color(0.86f, 0.88f, 0.94f, 0.9f);
        static readonly Color Ink = new Color(0.13f, 0.14f, 0.2f);

        static Font regular, semiBold;
        static Sprite rounded16, rounded40, circle, ring, glow, drop;

        /// <summary>Sets import settings on the UI sprites (sliced borders, no mipmaps).</summary>
        public static void ConfigureSprites()
        {
            ConfigureSprite("ui_rounded_16.png", new Vector4(20, 20, 20, 20));
            ConfigureSprite("ui_rounded_40.png", new Vector4(44, 44, 44, 44));
            foreach (var n in new[] { "ui_circle.png", "ui_ring.png", "ui_glow.png", "icon_brush.png", "icon_roller.png", "icon_wide_roller.png", "icon_paint_drop.png" })
                ConfigureSprite(n, Vector4.zero);
        }

        static void ConfigureSprite(string file, Vector4 border)
        {
            string path = $"{SpritesDir}/{file}";
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) throw new System.IO.FileNotFoundException("Missing UI sprite " + path + " (run Tools/generate_ui_assets.py)");
            bool changed = importer.textureType != TextureImporterType.Sprite || importer.spriteBorder != border || importer.mipmapEnabled;
            if (!changed) return;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spriteBorder = border;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.SaveAndReimport();
        }

        public static Sprite LoadSprite(string file) => AssetDatabase.LoadAssetAtPath<Sprite>($"{SpritesDir}/{file}");

        public static GameObject Create(string prefabPath)
        {
            regular = AssetDatabase.LoadAssetAtPath<Font>($"{FontsDir}/Fredoka-Regular.ttf");
            semiBold = AssetDatabase.LoadAssetAtPath<Font>($"{FontsDir}/Fredoka-SemiBold.ttf");
            rounded16 = LoadSprite("ui_rounded_16.png");
            rounded40 = LoadSprite("ui_rounded_40.png");
            circle = LoadSprite("ui_circle.png");
            ring = LoadSprite("ui_ring.png");
            glow = LoadSprite("ui_glow.png");
            drop = LoadSprite("icon_paint_drop.png");

            var root = new GameObject("HUD", typeof(RectTransform));
            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            var hud = root.AddComponent<PaintHUD>();
            var t = root.transform;

            BuildAreaCard(t, hud);
            BuildCentre(t, hud);
            BuildBottom(t, hud);
            BuildBanner(t, hud);
            BuildPause(t, hud);

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            Object.DestroyImmediate(root);
            return prefab;
        }

        // ------------------------------------------------------------------ sections

        static void BuildAreaCard(Transform parent, PaintHUD hud)
        {
            var card = Rect(parent, "AreaCard", new Vector2(0.5f, 1f), new Vector2(0f, -22f), new Vector2(500f, 132f), new Vector2(0.5f, 1f));
            Rounded(card, Panel, 28f, rounded40);

            hud.areaNameText = Txt(card, "AreaName", "YOUR STREET", 19, semiBold, Accent, TextAnchor.MiddleCenter, new Vector2(0f, -22f), new Vector2(460f, 26f), top: true);
            hud.areaValueText = Txt(card, "AreaValue", "0.0 m²", 50, semiBold, TextMain, TextAnchor.MiddleCenter, new Vector2(0f, -58f), new Vector2(460f, 56f), top: true);

            var track = Rect(card, "ProgressTrack", new Vector2(0.5f, 1f), new Vector2(0f, -96f), new Vector2(430f, 12f));
            Rounded(track, Track, 6f);
            var fill = Rect(track, "Fill", Vector2.zero, Vector2.zero, Vector2.zero);
            fill.anchorMin = Vector2.zero;
            fill.anchorMax = new Vector2(0f, 1f);
            fill.offsetMin = fill.offsetMax = Vector2.zero;
            hud.areaFill = fill;
            hud.areaFillImage = Rounded(fill, new Color(0.43f, 0.9f, 0.72f), 6f);
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(new Color(0.55f, 0.75f, 1f), 0f), new GradientColorKey(new Color(0.43f, 0.9f, 0.72f), 0.6f), new GradientColorKey(Accent, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            hud.areaFillColours = gradient;

            var marker = Rect(track, "GoalMarker", new Vector2(0.8f, 0.5f), Vector2.zero, new Vector2(4f, 22f));
            Rounded(marker, Color.white, 2f);
            hud.goalMarker = marker;

            hud.areaPercentText = Txt(card, "Percent", "0% colourful", 19, semiBold, TextSoft, TextAnchor.MiddleLeft, new Vector2(-107f, -116f), new Vector2(214f, 24f), top: true, shadow: false);
            hud.areaGoalText = Txt(card, "Goal", "Goal 80%", 19, semiBold, TextSoft, TextAnchor.MiddleRight, new Vector2(107f, -116f), new Vector2(214f, 24f), top: true, shadow: false);

            // "N objects left" chip under the card
            var chip = Rect(parent, "ObjectsLeft", new Vector2(0.5f, 1f), new Vector2(0f, -166f), new Vector2(190f, 34f), new Vector2(0.5f, 1f));
            Rounded(chip, PanelSoft, 17f);
            hud.objectsLeftGroup = chip.gameObject.AddComponent<CanvasGroup>();
            hud.objectsLeftText = Txt(chip, "Label", "3 objects left", 18, semiBold, TextMain, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(190f, 34f));
        }

        static void BuildCentre(Transform parent, PaintHUD hud)
        {
            var cross = Rect(parent, "Crosshair", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(18f, 18f));
            var ringImg = cross.gameObject.AddComponent<Image>();
            ringImg.sprite = ring;
            ringImg.raycastTarget = false;
            ringImg.color = new Color(1f, 1f, 1f, 0.55f);
            hud.crosshair = cross;
            hud.crosshairRing = ringImg;
            var dot = Rect(cross, "Dot", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(4f, 4f));
            var dotImg = dot.gameObject.AddComponent<Image>();
            dotImg.sprite = circle;
            dotImg.raycastTarget = false;
            dotImg.color = new Color(1f, 1f, 1f, 0.9f);

            // Prompt / hint: [KEY] label, in a pill under the crosshair.
            var prompt = Rect(parent, "Prompt", new Vector2(0.5f, 0.5f), new Vector2(0f, -110f), new Vector2(10f, 54f));
            hud.promptGroup = prompt.gameObject.AddComponent<CanvasGroup>();
            Rounded(prompt, Panel, 27f);
            var layout = prompt.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.padding = new RectOffset(9, 22, 7, 7);
            layout.spacing = 12f;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            prompt.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;

            var badge = Rect(prompt, "KeyBadge", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(40f, 40f));
            Rounded(badge, Color.white, 10f);
            var badgeLayout = badge.gameObject.AddComponent<LayoutElement>();
            badgeLayout.minWidth = 40f;
            badgeLayout.minHeight = 40f;
            var badgeFitter = badge.gameObject.AddComponent<HorizontalLayoutGroup>();
            badgeFitter.padding = new RectOffset(12, 12, 0, 0);
            badgeFitter.childAlignment = TextAnchor.MiddleCenter;
            badgeFitter.childControlWidth = true;
            badgeFitter.childControlHeight = true;
            hud.promptKeyBadge = badge;
            hud.promptKeyText = Txt(badge, "Key", "E", 22, semiBold, Ink, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(40f, 40f), shadow: false);
            hud.promptLabel = Txt(prompt, "Label", "Refill paint", 24, semiBold, TextMain, TextAnchor.MiddleLeft, Vector2.zero, new Vector2(200f, 40f));
        }

        static void BuildBottom(Transform parent, PaintHUD hud)
        {
            // Hotbar
            var bar = Rect(parent, "Hotbar", new Vector2(0.5f, 0f), new Vector2(0f, 34f), new Vector2(340f, 96f), new Vector2(0.5f, 0f));
            string[] icons = { "icon_brush.png", "icon_roller.png", "icon_wide_roller.png" };
            hud.toolSlots = new PaintHUD.ToolSlot[3];
            for (int i = 0; i < 3; i++)
            {
                var slot = Rect(bar, $"Slot_{i + 1}", new Vector2(0.5f, 0f), new Vector2((i - 1) * 112f, 0f), new Vector2(96f, 96f), new Vector2(0.5f, 0f));
                var bg = Rounded(slot, Panel, 22f);
                var icon = Rect(slot, "Icon", new Vector2(0.5f, 0.5f), new Vector2(2f, -2f), new Vector2(62f, 62f));
                var iconImg = icon.gameObject.AddComponent<Image>();
                iconImg.sprite = LoadSprite(icons[i]);
                iconImg.preserveAspect = true;
                iconImg.raycastTarget = false;
                var key = Txt(slot, "Key", (i + 1).ToString(), 19, semiBold, TextMain, TextAnchor.MiddleCenter, new Vector2(-31f, 31f), new Vector2(24f, 24f), shadow: false);
                hud.toolSlots[i] = new PaintHUD.ToolSlot { root = slot, background = bg, icon = iconImg, keyLabel = key };
            }

            var toolName = Rect(parent, "ToolName", new Vector2(0.5f, 0f), new Vector2(0f, 196f), new Vector2(300f, 34f), new Vector2(0.5f, 0f));
            hud.toolNameGroup = toolName.gameObject.AddComponent<CanvasGroup>();
            hud.toolNameText = Txt(toolName, "Label", "Roller", 26, semiBold, TextMain, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(300f, 34f));

            // Paint meter: drop icon + pill bar, above the hotbar
            var meter = Rect(parent, "PaintMeter", new Vector2(0.5f, 0f), new Vector2(0f, 150f), new Vector2(316f, 34f), new Vector2(0.5f, 0f));
            Rounded(meter, Panel, 17f);
            var iconRt = Rect(meter, "Drop", new Vector2(0f, 0.5f), new Vector2(22f, 0f), new Vector2(22f, 22f));
            hud.paintIcon = iconRt.gameObject.AddComponent<Image>();
            hud.paintIcon.sprite = drop;
            hud.paintIcon.preserveAspect = true;
            hud.paintIcon.raycastTarget = false;
            var track = Rect(meter, "Track", new Vector2(0f, 0.5f), new Vector2(172f, 0f), new Vector2(262f, 12f));
            Rounded(track, Track, 6f);
            var fill = Rect(track, "Fill", Vector2.zero, Vector2.zero, Vector2.zero);
            fill.anchorMin = Vector2.zero;
            fill.anchorMax = new Vector2(1f, 1f);
            fill.offsetMin = fill.offsetMax = Vector2.zero;
            hud.paintFill = fill;
            hud.paintFillImage = Rounded(fill, new Color(0.36f, 0.55f, 0.95f), 6f);

            var low = Rect(parent, "LowPaint", new Vector2(0.5f, 0f), new Vector2(0f, 192f), new Vector2(200f, 30f), new Vector2(0.5f, 0f));
            hud.lowPaintGroup = low.gameObject.AddComponent<CanvasGroup>();
            hud.lowPaintText = Txt(low, "Label", "Low paint", 22, semiBold, new Color(1f, 0.55f, 0.5f), TextAnchor.MiddleCenter, Vector2.zero, new Vector2(200f, 30f));
        }

        static void BuildBanner(Transform parent, PaintHUD hud)
        {
            var banner = Rect(parent, "Banner", new Vector2(0.5f, 0.5f), new Vector2(0f, 200f), new Vector2(1200f, 220f));
            hud.bannerGroup = banner.gameObject.AddComponent<CanvasGroup>();
            hud.bannerRoot = banner;
            var g = Rect(banner, "Glow", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1250f, 420f));
            var glowImg = g.gameObject.AddComponent<Image>();
            glowImg.sprite = glow;
            glowImg.color = new Color(1f, 0.8f, 0.35f, 0.55f);
            glowImg.raycastTarget = false;
            var card = Rect(banner, "Card", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(860f, 170f));
            Rounded(card, new Color(0.10f, 0.12f, 0.19f, 0.88f), 36f, rounded40);
            hud.bannerTitle = Txt(banner, "Title", "Your Street came alive!", 64, semiBold, TextMain, TextAnchor.MiddleCenter, new Vector2(0f, 20f), new Vector2(1200f, 80f), shadowStrength: 0.5f);
            hud.bannerSubtitle = Txt(banner, "Subtitle", "The gate to The Village is open", 28, semiBold, Accent, TextAnchor.MiddleCenter, new Vector2(0f, -40f), new Vector2(1200f, 40f), shadow: false);
        }

        static void BuildPause(Transform parent, PaintHUD hud)
        {
            var root = Rect(parent, "Pause", Vector2.zero, Vector2.zero, Vector2.zero);
            root.anchorMin = Vector2.zero;
            root.anchorMax = Vector2.one;
            root.offsetMin = root.offsetMax = Vector2.zero;
            hud.pauseGroup = root.gameObject.AddComponent<CanvasGroup>();
            hud.pauseGroup.blocksRaycasts = false;
            var dim = root.gameObject.AddComponent<Image>();
            dim.color = new Color(0.06f, 0.07f, 0.11f, 0.5f);
            dim.raycastTarget = false;

            var card = Rect(root, "Card", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(560f, 470f));
            Rounded(card, new Color(0.11f, 0.13f, 0.2f, 0.9f), 32f, rounded40);
            Txt(card, "Title", "Paused", 52, semiBold, TextMain, TextAnchor.MiddleCenter, new Vector2(0f, -52f), new Vector2(500f, 64f), top: true);
            Txt(card, "Resume", "Click to keep painting", 24, semiBold, Accent, TextAnchor.MiddleCenter, new Vector2(0f, -100f), new Vector2(500f, 32f), top: true);

            (string key, string action)[] rows =
            {
                ("WASD", "Move"), ("Mouse", "Look"), ("LMB", "Paint (hold)"), ("1  2  3", "Brush, roller, wide roller"),
                ("E", "Refill at a paint bucket"), ("Shift", "Sprint"), ("Space", "Jump"),
            };
            for (int i = 0; i < rows.Length; i++)
            {
                float y = -150f - i * 42f;
                var badge = Rect(card, $"Key_{i}", new Vector2(0.5f, 1f), new Vector2(-120f, y), new Vector2(110f, 34f));
                Rounded(badge, new Color(1f, 1f, 1f, 0.12f), 9f);
                Txt(badge, "Key", rows[i].key, 19, semiBold, TextMain, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(110f, 34f), shadow: false);
                Txt(card, $"Action_{i}", rows[i].action, 20, regular, TextSoft, TextAnchor.MiddleLeft, new Vector2(95f, y), new Vector2(300f, 34f), top: true, shadow: false);
            }
        }

        // ------------------------------------------------------------------ helpers

        static RectTransform Rect(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size, Vector2? pivot = null)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot ?? new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = position;
            rt.sizeDelta = size;
            return rt;
        }

        /// <summary>A rounded panel. <paramref name="radius"/> is the corner radius in canvas pixels.</summary>
        static Image Rounded(RectTransform rt, Color colour, float radius, Sprite sprite = null)
        {
            sprite = sprite != null ? sprite : rounded16;
            float spriteRadius = sprite == rounded40 ? 40f : 16f;
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = spriteRadius / Mathf.Max(radius, 1f);
            img.color = colour;
            img.raycastTarget = false;
            return img;
        }

        static Text Txt(Transform parent, string name, string text, int size, Font font, Color colour, TextAnchor align,
            Vector2 position, Vector2 dimensions, bool top = false, bool shadow = true, float shadowStrength = 0.3f)
        {
            var rt = Rect(parent, name, top ? new Vector2(0.5f, 1f) : new Vector2(0.5f, 0.5f), position, dimensions);
            var label = rt.gameObject.AddComponent<Text>();
            label.font = font;
            label.text = text;
            label.fontSize = size;
            label.alignment = align;
            label.color = colour;
            label.raycastTarget = false;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            if (shadow)
            {
                var s = rt.gameObject.AddComponent<Shadow>();
                s.effectColor = new Color(0.05f, 0.06f, 0.1f, shadowStrength);
                s.effectDistance = new Vector2(0f, -2f);
            }
            return label;
        }
    }
}
