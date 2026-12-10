using UnityEngine;
using UnityEngine.UI;

namespace AWWC.Painting
{
    /// <summary>
    /// On-screen readout: area name, m² painted, colour goal, paint tank, tool hotbar,
    /// interaction prompt and the "came alive" banner. All elements are plain uGUI objects
    /// in the HUD prefab, so their layout and style can be changed freely.
    /// </summary>
    public class PaintHUD : MonoBehaviour
    {
        [Header("Sources")]
        public PaintArea area;
        public PainterController painter;
        public PaintTank tank;

        [Header("Area")]
        public Text areaNameText;
        public Text areaSquareMetersText;
        public Text areaGoalText;
        [Tooltip("Bar fill: its right anchor is set to the coverage fraction.")]
        public RectTransform areaFill;
        [Tooltip("Marker positioned at the goal along the bar.")]
        public RectTransform goalMarker;

        [Header("Tank")]
        public Text tankText;
        public RectTransform tankFill;
        public Image tankFillImage;
        public Color tankColour = new Color(0.36f, 0.55f, 0.95f);
        public Color tankLowColour = new Color(0.93f, 0.33f, 0.27f);

        [Header("Tools")]
        public Image[] toolSlotBackgrounds;
        public Text[] toolSlotLabels;
        public Color slotColour = new Color(1f, 1f, 1f, 0.35f);
        public Color slotSelectedColour = new Color(1f, 1f, 1f, 0.95f);

        [Header("Prompts")]
        public Image crosshair;
        public Color crosshairIdle = new Color(1f, 1f, 1f, 0.6f);
        public Color crosshairTarget = new Color(1f, 0.85f, 0.3f, 1f);
        public Text promptText;
        public Text bannerText;
        public Text bannerSubText;
        public float bannerSeconds = 5f;

        [Tooltip("Shown at the bottom while the cursor is free.")]
        public GameObject pausedHint;

        float bannerTimer;
        bool shownBanner;

        void Start()
        {
            if (bannerText != null) bannerText.gameObject.SetActive(false);
            if (bannerSubText != null) bannerSubText.gameObject.SetActive(false);
            if (goalMarker != null && area != null)
            {
                goalMarker.anchorMin = new Vector2(area.goal, goalMarker.anchorMin.y);
                goalMarker.anchorMax = new Vector2(area.goal, goalMarker.anchorMax.y);
            }
        }

        void Update()
        {
            UpdateArea();
            UpdateTank();
            UpdateTools();
            UpdatePrompts();
        }

        void UpdateArea()
        {
            if (area == null) return;
            if (areaNameText != null) areaNameText.text = area.areaName;
            if (areaSquareMetersText != null) areaSquareMetersText.text = FormatArea(area.PaintedArea);
            if (areaGoalText != null)
            {
                string goal = $"{Mathf.FloorToInt(area.Coverage * 100f)}% colourful · goal {Mathf.RoundToInt(area.goal * 100f)}%";
                areaGoalText.text = area.Completed ? goal : $"{goal}   ·   {area.ObjectsLeft} objects left";
            }
            SetFill(areaFill, area.Coverage);

            if (area.Completed && !shownBanner)
            {
                shownBanner = true;
                bannerTimer = bannerSeconds;
                if (bannerText != null)
                {
                    bannerText.text = $"{area.areaName} came alive!";
                    bannerText.gameObject.SetActive(true);
                }
                if (bannerSubText != null) bannerSubText.gameObject.SetActive(true);
            }
            if (bannerTimer > 0f)
            {
                bannerTimer -= Time.deltaTime;
                if (bannerTimer <= 0f)
                {
                    if (bannerText != null) bannerText.gameObject.SetActive(false);
                    if (bannerSubText != null) bannerSubText.gameObject.SetActive(false);
                }
            }
        }

        void UpdateTank()
        {
            if (tank == null) return;
            if (tankText != null)
                tankText.text = tank.infinite ? "Paint  unlimited" : $"Paint  {tank.Current:0.0} / {tank.capacity:0} m²";
            SetFill(tankFill, tank.infinite ? 1f : tank.Fraction);
            if (tankFillImage != null)
                tankFillImage.color = tank.Fraction < 0.2f && !tank.infinite ? tankLowColour : tankColour;
        }

        void UpdateTools()
        {
            if (painter == null || painter.tools == null) return;
            for (int i = 0; i < toolSlotBackgrounds.Length; i++)
            {
                bool exists = i < painter.tools.Length;
                if (toolSlotBackgrounds[i] != null)
                {
                    toolSlotBackgrounds[i].gameObject.SetActive(exists);
                    toolSlotBackgrounds[i].color = i == painter.CurrentToolIndex ? slotSelectedColour : slotColour;
                }
                if (exists && i < toolSlotLabels.Length && toolSlotLabels[i] != null)
                    toolSlotLabels[i].text = $"{i + 1}  {painter.tools[i].tool.displayName}";
            }
        }

        void UpdatePrompts()
        {
            bool captured = FirstPersonController.CursorCaptured;
            if (pausedHint != null) pausedHint.SetActive(!captured);
            if (crosshair != null)
                crosshair.color = painter != null && painter.HasPaintTarget ? crosshairTarget : crosshairIdle;

            if (promptText == null || painter == null) return;
            string prompt = "";
            if (painter.LookedAtStation != null) prompt = $"[E]  {painter.LookedAtStation.prompt}";
            else if (tank != null && tank.IsEmpty) prompt = "Out of paint! Find a paint bucket to refill.";
            promptText.text = prompt;
        }

        static void SetFill(RectTransform fill, float fraction)
        {
            if (fill == null) return;
            fill.anchorMin = new Vector2(0f, fill.anchorMin.y);
            fill.anchorMax = new Vector2(Mathf.Clamp01(fraction), fill.anchorMax.y);
        }

        static string FormatArea(float m2) => m2 < 10f ? $"{m2:0.0} m²" : $"{Mathf.FloorToInt(m2)} m²";
    }
}
