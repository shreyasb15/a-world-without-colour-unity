using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace AWWC.Painting
{
    /// <summary>
    /// The player's painting hands: aims from the camera, stamps paint onto whatever is in
    /// reach, switches tools, uses up the tank and refills at refill stations.
    /// </summary>
    public class PainterController : MonoBehaviour
    {
        public InputActionAsset actions;
        public Camera viewCamera;
        public PaintTank tank;
        public FirstPersonController mover;

        [Tooltip("Tools in hotbar order. Each one is a model under the camera with its tool data.")]
        public ToolViewModel[] tools;
        public int startToolIndex;

        [Tooltip("Layers that can be painted and that block the paint ray.")]
        public LayerMask paintLayers = ~0;

        [Tooltip("How far away refill stations can be used from (m).")]
        public float interactReach = 3.5f;

        public int CurrentToolIndex { get; private set; } = -1;
        public PaintToolDefinition CurrentTool => tools != null && CurrentToolIndex >= 0 ? tools[CurrentToolIndex].tool : null;
        public bool IsPainting { get; private set; }
        /// <summary>True when the aim is on something paintable within reach.</summary>
        public bool HasPaintTarget { get; private set; }
        /// <summary>The refill station currently under the crosshair, if any.</summary>
        public RefillStation LookedAtStation { get; private set; }
        /// <summary>True colour of the paintable object under the crosshair.</summary>
        public Color TargetColour { get; private set; } = Color.white;
        /// <summary>The colour of the paint on the tool: the last thing painted.</summary>
        public Color PaintColour { get; private set; } = new Color(0.36f, 0.55f, 0.95f);
        /// <summary>Where the last paint stamp landed, and the surface normal there.</summary>
        public Vector3 LastHitPoint { get; private set; }
        public Vector3 LastHitNormal { get; private set; } = Vector3.up;

        /// <summary>Raised when the player switches tool (not for the starting tool).</summary>
        public event System.Action<int> ToolChanged;

        InputAction paint, interact, tool1, tool2, tool3, toolScroll;
        readonly Collider[] overlapBuffer = new Collider[32];
        readonly HashSet<PaintableSurface> stampTargets = new HashSet<PaintableSurface>();
        Vector3 lastPoint;
        bool hasLastPoint;
        float strokeSeed;
        float lastPaintTime = -999f;

        void Awake()
        {
            var map = actions.FindActionMap("Player", true);
            paint = map.FindAction("Paint", true);
            interact = map.FindAction("Interact", true);
            tool1 = map.FindAction("Tool1", true);
            tool2 = map.FindAction("Tool2", true);
            tool3 = map.FindAction("Tool3", true);
            toolScroll = map.FindAction("ToolScroll", true);
        }

        void OnEnable() => PaintableSurface.PaintedAreaChanged += OnPaintedAreaChanged;
        void OnDisable() => PaintableSurface.PaintedAreaChanged -= OnPaintedAreaChanged;

        void Start()
        {
            if (CurrentToolIndex < 0) SetTool(Mathf.Clamp(startToolIndex, 0, tools.Length - 1), notify: false);
        }

        void Update()
        {
            bool inControl = FirstPersonController.CursorCaptured;
            if (inControl) HandleToolSwitching();

            UpdateInteraction(inControl);

            bool wantsPaint = inControl && paint.IsPressed() && (tank == null || !tank.IsEmpty);
            Ray ray = viewCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            HasPaintTarget = FindPaintTarget(ray, out var aimHit);
            if (HasPaintTarget) TargetColour = aimHit.collider.GetComponentInParent<PaintableSurface>().TrueColour;
            IsPainting = wantsPaint && TryPaint(ray);
            if (!IsPainting) hasLastPoint = false;

            var held = tools[CurrentToolIndex];
            float speed = mover != null ? new Vector3(mover.Velocity.x, 0f, mover.Velocity.z).magnitude : 0f;
            held.Animate(speed, mover != null ? mover.LookDelta : Vector2.zero, IsPainting, Time.deltaTime);
        }

        void HandleToolSwitching()
        {
            if (tool1.WasPressedThisFrame()) SelectTool(0);
            if (tool2.WasPressedThisFrame()) SelectTool(1);
            if (tool3.WasPressedThisFrame()) SelectTool(2);
            float scroll = toolScroll.ReadValue<float>();
            if (scroll > 0.1f) SelectTool((CurrentToolIndex + tools.Length - 1) % tools.Length);
            else if (scroll < -0.1f) SelectTool((CurrentToolIndex + 1) % tools.Length);
        }

        public void SelectTool(int index) => SetTool(index, notify: true);

        void SetTool(int index, bool notify)
        {
            if (tools == null || index < 0 || index >= tools.Length || index == CurrentToolIndex) return;
            CurrentToolIndex = index;
            for (int i = 0; i < tools.Length; i++)
                tools[i].gameObject.SetActive(i == index);
            tools[index].SetPaintColour(PaintColour);
            hasLastPoint = false;
            if (notify) ToolChanged?.Invoke(index);
        }

        void UpdateInteraction(bool inControl)
        {
            LookedAtStation = null;
            Ray ray = viewCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            if (Physics.Raycast(ray, out var hit, interactReach, ~0, QueryTriggerInteraction.Collide))
                LookedAtStation = hit.collider.GetComponentInParent<RefillStation>();

            if (inControl && LookedAtStation != null && interact.WasPressedThisFrame())
                LookedAtStation.Refill(tank);
        }

        bool FindPaintTarget(Ray ray, out RaycastHit hit)
        {
            var tool = CurrentTool;
            if (tool == null) { hit = default; return false; }
            return Physics.Raycast(ray, out hit, tool.reach, paintLayers, QueryTriggerInteraction.Ignore)
                   && hit.collider.GetComponentInParent<PaintableSurface>() != null;
        }

        /// <summary>
        /// Paints along <paramref name="ray"/> with the current tool. Returns true if paint was
        /// applied. Public so tests and other systems (e.g. drones) can paint too.
        /// </summary>
        public bool TryPaint(Ray ray)
        {
            var system = PaintSystem.Instance;
            var tool = CurrentTool;
            if (system == null || tool == null) return false;
            if (!FindPaintTarget(ray, out var hit)) return false;

            Vector3 point = hit.point;
            Vector3 from = hasLastPoint && Vector3.Distance(lastPoint, point) <= tool.maxStrokeJoin ? lastPoint : point;
            if (!hasLastPoint) strokeSeed = Random.value * 100f;

            // A roller lies across the view, flat against the surface.
            Vector3 axis = Vector3.ProjectOnPlane(viewCamera.transform.right, hit.normal);
            if (axis.sqrMagnitude < 1e-4f) axis = Vector3.ProjectOnPlane(viewCamera.transform.up, hit.normal);
            axis.Normalize();

            var stroke = new PaintStroke
            {
                from = from,
                to = point,
                axis = axis,
                halfWidth = tool.halfWidth,
                radius = tool.radius,
                softness = tool.edgeSoftness,
                noiseAmount = tool.edgeNoise,
                noiseFrequency = tool.edgeNoiseFrequency,
                towardsPainter = -ray.direction,
                seed = strokeSeed,
            };

            // Paint every surface the footprint touches, so strokes flow across neighbouring objects.
            stampTargets.Clear();
            var primary = hit.collider.GetComponentInParent<PaintableSurface>();
            if (primary != null) stampTargets.Add(primary);
            float influence = tool.InfluenceRadius + Vector3.Distance(from, point) * 0.5f;
            Vector3 centre = (from + point) * 0.5f;
            int count = Physics.OverlapSphereNonAlloc(centre, influence, overlapBuffer, paintLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var s = overlapBuffer[i].GetComponentInParent<PaintableSurface>();
                if (s != null) stampTargets.Add(s);
            }
            foreach (var s in stampTargets) system.Stamp(s, stroke);

            lastPoint = point;
            hasLastPoint = true;
            lastPaintTime = Time.time;
            LastHitPoint = point;
            LastHitNormal = hit.normal;
            if (primary != null)
            {
                PaintColour = primary.TrueColour;
                tools[CurrentToolIndex].SetPaintColour(PaintColour);
            }
            return true;
        }

        void OnPaintedAreaChanged(PaintableSurface surface, float deltaSquareMeters)
        {
            if (tank == null || deltaSquareMeters <= 0f) return;
            // Only paint this player applied uses up their tank (coverage arrives a few frames late).
            if (Time.time - lastPaintTime > 1f) return;
            float usage = CurrentTool != null ? CurrentTool.paintPerSquareMeter : 1f;
            tank.Consume(deltaSquareMeters * usage);
        }
    }
}
