using System;
using UnityEngine;
using UnityEngine.UI;

namespace AWWC.Painting
{
    /// <summary>
    /// The in-game HUD. Every element is a normal uGUI object in the HUD prefab, so layout,
    /// colours and fonts can be changed freely; this script only feeds them data and animates.
    ///
    /// Top: area card (name, m² painted, progress to the goal).
    /// Centre: crosshair tinted with the colour under it, prompts and first-time hints.
    /// Bottom: paint meter and tool hotbar. Esc shows the pause card with the controls.
    /// </summary>
    public class PaintHUD : MonoBehaviour
    {
        [Serializable]
        public class ToolSlot
        {
            public RectTransform root;
            public Image background;
            public Image icon;
            public Text keyLabel;
        }

        [Header("Sources")]
        public PaintArea area;
        public PainterController painter;
        public PaintTank tank;

        [Header("Area Card")]
        public Text areaNameText;
        public Text areaValueText;
        public Text areaPercentText;
        public Text areaGoalText;
        public RectTransform areaFill;
        public Image areaFillImage;
        public RectTransform goalMarker;
        public Gradient areaFillColours;
        public CanvasGroup objectsLeftGroup;
        public Text objectsLeftText;
        [Tooltip("Show the 'objects left' chip once this few objects remain.")]
        public int showObjectsLeftBelow = 12;

        [Header("Paint Meter")]
        public RectTransform paintFill;
        public Image paintFillImage;
        public Image paintIcon;
        public CanvasGroup lowPaintGroup;
        public Text lowPaintText;
        [Range(0f, 1f)] public float lowPaintFraction = 0.2f;
        public Color lowPaintColour = new Color(1f, 0.42f, 0.38f);

        [Header("Hotbar")]
        public ToolSlot[] toolSlots;
        public CanvasGroup toolNameGroup;
        public Text toolNameText;
        public Color slotColour = new Color(0.11f, 0.13f, 0.2f, 0.55f);
        public Color slotSelectedColour = new Color(1f, 0.79f, 0.29f, 0.95f);
        public Color iconColour = new Color(1f, 1f, 1f, 0.9f);
        public Color iconSelectedColour = new Color(0.13f, 0.14f, 0.2f, 1f);
        public float selectedSlotScale = 1.12f;

        [Header("Crosshair")]
        public RectTransform crosshair;
        public Image crosshairRing;
        public Color crosshairIdle = new Color(1f, 1f, 1f, 0.55f);
        public float crosshairIdleSize = 18f;
        public float crosshairTargetSize = 26f;

        [Header("Prompt")]
        public CanvasGroup promptGroup;
        public RectTransform promptKeyBadge;
        public Text promptKeyText;
        public Text promptLabel;

        [Header("Banner")]
        public CanvasGroup bannerGroup;
        public RectTransform bannerRoot;
        public Text bannerTitle;
        public Text bannerSubtitle;
        public float bannerSeconds = 4.5f;

        [Header("Pause")]
        public CanvasGroup pauseGroup;

        [Header("First-time Hints")]
        public bool showHints = true;
        [Tooltip("Seconds after the first strokes before suggesting the roller.")]
        public float rollerHintDelay = 3f;
        public float hintMaxSeconds = 9f;

        float displayedArea;
        float lastArea;
        float areaPop;
        float bannerTime = -1f;
        bool bannerShown;
        float toolNameTimer;
        float[] slotScales;

        enum Hint { Paint, Roller, Refill, Done }
        Hint hint = Hint.Paint;
        float hintTimer;
        bool refillHintGiven;

        void OnEnable()
        {
            if (painter != null) painter.ToolChanged += OnToolChanged;
            if (tank != null) tank.Refilled += OnRefilled;
        }

        void OnDisable()
        {
            if (painter != null) painter.ToolChanged -= OnToolChanged;
            if (tank != null) tank.Refilled -= OnRefilled;
        }

        void Start()
        {
            slotScales = new float[toolSlots.Length];
            for (int i = 0; i < slotScales.Length; i++) slotScales[i] = 1f;
            SetAlpha(bannerGroup, 0f);
            SetAlpha(toolNameGroup, 0f);
            SetAlpha(objectsLeftGroup, 0f);
            SetAlpha(lowPaintGroup, 0f);
            SetAlpha(promptGroup, 0f);

            if (area != null)
            {
                if (areaNameText != null) areaNameText.text = area.areaName.ToUpperInvariant();
                if (goalMarker != null)
                {
                    goalMarker.anchorMin = new Vector2(area.goal, goalMarker.anchorMin.y);
                    goalMarker.anchorMax = new Vector2(area.goal, goalMarker.anchorMax.y);
                }
                if (areaGoalText != null) areaGoalText.text = $"Goal {Mathf.RoundToInt(area.goal * 100f)}%";
            }

            if (painter != null && painter.tools != null)
                for (int i = 0; i < toolSlots.Length && i < painter.tools.Length; i++)
                    if (toolSlots[i].icon != null && painter.tools[i].tool.icon != null)
                        toolSlots[i].icon.sprite = painter.tools[i].tool.icon;
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            UpdateAreaCard(dt);
            UpdatePaintMeter(dt);
            UpdateHotbar(dt);
            UpdateCrosshair(dt);
            UpdatePrompt(dt);
            UpdateBanner(dt);
            Fade(pauseGroup, FirstPersonController.CursorCaptured ? 0f : 1f, dt, 10f);
        }

        // ------------------------------------------------------------------ area

        void UpdateAreaCard(float dt)
        {
            if (area == null) return;
            float actual = area.PaintedArea;
            if (actual > lastArea + 0.01f) areaPop = 1f;
            lastArea = actual;
            displayedArea = Mathf.Lerp(displayedArea, actual, 1f - Mathf.Exp(-12f * dt));
            if (Mathf.Abs(displayedArea - actual) < 0.05f) displayedArea = actual;
            areaPop = Mathf.MoveTowards(areaPop, 0f, dt * 4f);

            if (areaValueText != null)
            {
                areaValueText.text = displayedArea < 10f ? $"{displayedArea:0.0} m²" : $"{Mathf.FloorToInt(displayedArea):N0} m²";
                areaValueText.rectTransform.localScale = Vector3.one * (1f + 0.07f * Ease(areaPop));
            }

            float coverage = area.Coverage;
            SetFill(areaFill, coverage);
            if (areaFillImage != null && areaFillColours != null)
                areaFillImage.color = areaFillColours.Evaluate(Mathf.Clamp01(coverage / Mathf.Max(area.goal, 0.01f)));
            if (areaPercentText != null) areaPercentText.text = $"{Mathf.FloorToInt(coverage * 100f)}% colourful";

            int left = area.ObjectsLeft;
            bool showLeft = !area.Completed && left > 0 && left <= showObjectsLeftBelow;
            if (showLeft && objectsLeftText != null) objectsLeftText.text = left == 1 ? "1 object left" : $"{left} objects left";
            Fade(objectsLeftGroup, showLeft ? 1f : 0f, dt, 6f);

            if (area.Completed && !bannerShown)
            {
                bannerShown = true;
                bannerTime = 0f;
                if (bannerTitle != null) bannerTitle.text = $"{area.areaName} came alive!";
            }
        }

        // ------------------------------------------------------------------ paint

        void UpdatePaintMeter(float dt)
        {
            if (tank == null) return;
            float fraction = tank.infinite ? 1f : tank.Fraction;
            SetFill(paintFill, fraction);
            bool low = !tank.infinite && fraction < lowPaintFraction;
            Color colour = painter != null ? painter.PaintColour : Color.white;
            if (low)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 8f);
                colour = Color.Lerp(colour, lowPaintColour, 0.5f + 0.5f * pulse);
            }
            if (paintFillImage != null) paintFillImage.color = colour;
            if (paintIcon != null) paintIcon.color = Color.Lerp(paintIcon.color, colour, 1f - Mathf.Exp(-8f * dt));
            if (lowPaintText != null) lowPaintText.text = tank.IsEmpty ? "Out of paint" : "Low paint";
            Fade(lowPaintGroup, low ? 1f : 0f, dt, 8f);
        }

        // ------------------------------------------------------------------ hotbar

        void OnToolChanged(int index)
        {
            toolNameTimer = 1.6f;
            if (toolNameText != null && painter != null) toolNameText.text = painter.tools[index].tool.displayName;
        }

        void UpdateHotbar(float dt)
        {
            if (painter == null || painter.tools == null) return;
            for (int i = 0; i < toolSlots.Length; i++)
            {
                var slot = toolSlots[i];
                bool exists = i < painter.tools.Length;
                if (slot.root != null) slot.root.gameObject.SetActive(exists);
                if (!exists) continue;
                bool selected = i == painter.CurrentToolIndex;
                slotScales[i] = Mathf.Lerp(slotScales[i], selected ? selectedSlotScale : 1f, 1f - Mathf.Exp(-14f * dt));
                if (slot.root != null) slot.root.localScale = Vector3.one * slotScales[i];
                if (slot.background != null) slot.background.color = Color.Lerp(slot.background.color, selected ? slotSelectedColour : slotColour, 1f - Mathf.Exp(-14f * dt));
                if (slot.icon != null) slot.icon.color = selected ? iconSelectedColour : iconColour;
                if (slot.keyLabel != null) slot.keyLabel.color = selected ? iconSelectedColour : iconColour;
            }
            toolNameTimer -= dt;
            Fade(toolNameGroup, toolNameTimer > 0f ? 1f : 0f, dt, 8f);
        }

        // ------------------------------------------------------------------ crosshair

        void UpdateCrosshair(float dt)
        {
            if (crosshair == null || painter == null) return;
            bool target = painter.HasPaintTarget;
            float size = target ? crosshairTargetSize : crosshairIdleSize;
            float k = 1f - Mathf.Exp(-16f * dt);
            crosshair.sizeDelta = Vector2.Lerp(crosshair.sizeDelta, new Vector2(size, size), k);
            if (crosshairRing != null)
            {
                Color c = target ? painter.TargetColour : crosshairIdle;
                c.a = target ? 0.95f : crosshairIdle.a;
                crosshairRing.color = Color.Lerp(crosshairRing.color, c, k);
            }
        }

        // ------------------------------------------------------------------ prompts and hints

        void OnRefilled()
        {
            if (hint == Hint.Refill) hint = Hint.Done;
        }

        void UpdatePrompt(float dt)
        {
            string key = null, label = null;

            if (painter != null && painter.LookedAtStation != null)
            {
                key = "E";
                label = painter.LookedAtStation.prompt;
            }
            else if (tank != null && tank.IsEmpty)
            {
                label = "Refill at a striped paint bucket";
            }
            else if (showHints && FirstPersonController.CursorCaptured)
            {
                (key, label) = CurrentHint(dt);
            }

            bool visible = label != null;
            if (visible)
            {
                if (promptLabel != null) promptLabel.text = label;
                if (promptKeyBadge != null) promptKeyBadge.gameObject.SetActive(key != null);
                if (key != null && promptKeyText != null)
                {
                    promptKeyText.text = key;
                    if (promptKeyBadge != null)
                        promptKeyBadge.sizeDelta = new Vector2(Mathf.Max(40f, promptKeyText.preferredWidth + 22f), promptKeyBadge.sizeDelta.y);
                }
            }
            Fade(promptGroup, visible ? 1f : 0f, dt, 10f);
        }

        (string key, string label) CurrentHint(float dt)
        {
            if (area == null || painter == null) return (null, null);

            if (!refillHintGiven && tank != null && !tank.infinite && tank.Fraction < 0.35f && hint != Hint.Refill)
            {
                refillHintGiven = true;
                hint = Hint.Refill;
                hintTimer = 0f;
            }

            switch (hint)
            {
                case Hint.Paint:
                    if (area.PaintedArea > 1.5f) { hint = Hint.Roller; hintTimer = 0f; return (null, null); }
                    return ("Hold LMB", "to paint");

                case Hint.Roller:
                    hintTimer += dt;
                    if (painter.CurrentToolIndex != 0 || hintTimer > rollerHintDelay + hintMaxSeconds) { hint = Hint.Done; return (null, null); }
                    return hintTimer < rollerHintDelay ? (null, null) : ("2", "Roller: big walls and floors, fast");

                case Hint.Refill:
                    hintTimer += dt;
                    if (hintTimer > hintMaxSeconds) { hint = Hint.Done; return (null, null); }
                    return ("E", "Refill at a striped paint bucket");
            }
            return (null, null);
        }

        // ------------------------------------------------------------------ banner

        void UpdateBanner(float dt)
        {
            if (bannerTime < 0f) return;
            bannerTime += dt;
            float t = bannerTime;
            float alpha = t < 0.25f ? t / 0.25f : t > bannerSeconds ? Mathf.Clamp01(1f - (t - bannerSeconds) / 0.6f) : 1f;
            SetAlpha(bannerGroup, alpha);
            if (bannerRoot != null)
            {
                // Overshoot pop-in, then a slow drift.
                float s = t < 0.45f ? Mathf.LerpUnclamped(0.6f, 1f, BackOut(t / 0.45f)) : 1f + (t - 0.45f) * 0.01f;
                bannerRoot.localScale = Vector3.one * s;
            }
            if (alpha <= 0f && t > bannerSeconds) bannerTime = -1f;
        }

        // ------------------------------------------------------------------ helpers

        static void SetFill(RectTransform fill, float fraction)
        {
            if (fill == null) return;
            fill.anchorMax = new Vector2(Mathf.Clamp01(fraction), fill.anchorMax.y);
        }

        static void SetAlpha(CanvasGroup g, float a)
        {
            if (g != null) g.alpha = a;
        }

        static void Fade(CanvasGroup g, float target, float dt, float speed)
        {
            if (g != null) g.alpha = Mathf.MoveTowards(g.alpha, target, dt * speed);
        }

        static float Ease(float x) => x * x * (3f - 2f * x);

        static float BackOut(float x)
        {
            const float c1 = 1.70158f, c3 = c1 + 1f;
            return 1f + c3 * Mathf.Pow(x - 1f, 3f) + c1 * Mathf.Pow(x - 1f, 2f);
        }
    }
}
