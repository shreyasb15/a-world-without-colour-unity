using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace AWWC.Painting
{
    /// <summary>
    /// Makes a mesh paintable. At runtime it gets its own paint-mask texture (laid out on the
    /// mesh's UV2 channel) and reports how much of its surface is painted.
    ///
    /// Requirements: the mesh needs non-overlapping UV2s (use AWWC > Painting > Generate Paint UVs
    /// for Selected, or tick "Generate Lightmap UVs" on a model's import settings), and the
    /// renderer should use the "AWWC/Paintable Lit" shader so the paint shows up.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class PaintableSurface : MonoBehaviour
    {
        static readonly int PaintMaskId = Shader.PropertyToID("_PaintMask");
        static readonly int PaintMaskTexelId = Shader.PropertyToID("_PaintMaskTexel");
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        /// <summary>Every active paintable surface.</summary>
        public static readonly List<PaintableSurface> All = new List<PaintableSurface>();

        /// <summary>Raised when a surface's painted area changes. The float is the change in m².</summary>
        public static event Action<PaintableSurface, float> PaintedAreaChanged;

        /// <summary>Raised once, the first time a surface becomes (almost) fully painted.</summary>
        public static event Action<PaintableSurface> SurfaceCompleted;

        /// <summary>Coverage at which an object counts as finished (for sparkles and sounds).</summary>
        public const float CompleteThreshold = 0.97f;

        public bool IsComplete { get; private set; }

        [Tooltip("Force a mask size (power of two). 0 = pick from the object's surface area.")]
        public int resolutionOverride;

        [Tooltip("Count this object towards its Paint Area's colour goal.")]
        public bool countsTowardsArea = true;

        [Tooltip("Identifies this object in save files. Assigned automatically when the scene is saved.")]
        [SerializeField] string saveId;

        MeshRenderer meshRenderer;
        MaterialPropertyBlock block;
        float referenceSum = -1f;

        public Mesh Mesh { get; private set; }
        public RenderTexture Mask { get; private set; }
        public bool IsInitialised => Mask != null;
        /// <summary>World-space surface area in m².</summary>
        public float SurfaceArea { get; private set; }
        /// <summary>0..1 share of the surface that is painted.</summary>
        public float Coverage { get; private set; }
        public float PaintedArea => Coverage * SurfaceArea;
        public Color TrueColour =>
            meshRenderer != null && meshRenderer.sharedMaterial != null && meshRenderer.sharedMaterial.HasProperty(BaseColorId)
                ? meshRenderer.sharedMaterial.GetColor(BaseColorId)
                : Color.white;

        /// <summary>True once any paint has been applied (so saving knows to store the mask).</summary>
        public bool HasPaint { get; internal set; }

        /// <summary>Stable id for save files; falls back to the hierarchy path if none was assigned.</summary>
        public string SaveId => string.IsNullOrEmpty(saveId) ? HierarchyPath() : saveId;

        /// <summary>The raw assigned id (editor tooling uses this to fix missing or duplicate ids).</summary>
        public string AssignedSaveId { get => saveId; set => saveId = value; }

        internal bool ReadbackInFlight { get; private set; }
        internal float LastMeasureTime { get; private set; } = -999f;

        void Awake()
        {
            meshRenderer = GetComponent<MeshRenderer>();
            Mesh = GetComponent<MeshFilter>().sharedMesh;
            SurfaceArea = Mesh != null ? ComputeWorldArea(Mesh, transform) : 0f;
        }

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        void Start()
        {
            var system = PaintSystem.Instance;
            if (system == null || !system.IsReady)
            {
                Debug.LogWarning($"{name}: no PaintSystem in the scene, so it can't be painted.", this);
                return;
            }
            if (Mesh == null || !Mesh.HasVertexAttribute(VertexAttribute.TexCoord1))
            {
                Debug.LogWarning($"{name}: mesh has no UV2. Run AWWC > Painting > Generate Paint UVs for Selected.", this);
                return;
            }

            int res = resolutionOverride > 0 ? Mathf.NextPowerOfTwo(resolutionOverride) : system.ResolutionFor(SurfaceArea);
            var format = SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.R8) ? RenderTextureFormat.R8 : RenderTextureFormat.ARGB32;
            Mask = new RenderTexture(res, res, 0, format, RenderTextureReadWrite.Linear)
            {
                name = name + " (Paint Mask)",
                useMipMap = true,
                autoGenerateMips = false,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
            };
            Mask.Create();

            block = new MaterialPropertyBlock();
            meshRenderer.GetPropertyBlock(block);
            block.SetTexture(PaintMaskId, Mask);
            block.SetVector(PaintMaskTexelId, new Vector4(1f / res, 1f / res, res, res));
            meshRenderer.SetPropertyBlock(block);

            system.InitialiseSurface(this);
        }

        void OnDestroy()
        {
            if (Mask != null)
            {
                Mask.Release();
                Destroy(Mask);
            }
        }

        [ContextMenu("Paint Fully")]
        public void PaintFully() => PaintSystem.Instance?.Fill(this);

        [ContextMenu("Clear Paint")]
        public void ClearPaint() => PaintSystem.Instance?.Clear(this);

        internal void OnReferenceMeasured(float sum)
        {
            referenceSum = sum;
            if (sum <= 0f)
                Debug.LogWarning($"{name}: its UV2 layout covers no texels, so coverage can't be measured.", this);
        }

        internal void BeginMeasure(float time)
        {
            ReadbackInFlight = true;
            LastMeasureTime = time;
        }

        /// <summary>True once the UV reference has been measured, so coverage can be worked out.</summary>
        public bool IsReady => referenceSum > 0f;

        /// <summary>Returns false if the result couldn't be used yet and should be measured again.</summary>
        internal bool EndMeasure(float paintedSum)
        {
            ReadbackInFlight = false;
            if (paintedSum < 0f || referenceSum < 0f) return false; // error, or reference not back yet
            if (referenceSum == 0f) return true;                     // nothing to measure against

            float coverage = Mathf.Clamp01(paintedSum / referenceSum);
            // Treat "almost everything" as done, so the last few seam texels don't hold back 100%.
            if (coverage > 0.985f) coverage = 1f;
            float delta = (coverage - Coverage) * SurfaceArea;
            Coverage = coverage;
            if (Mathf.Abs(delta) > 1e-5f) PaintedAreaChanged?.Invoke(this, delta);
            if (!IsComplete && coverage >= CompleteThreshold)
            {
                IsComplete = true;
                SurfaceCompleted?.Invoke(this);
            }
            return true;
        }

        /// <summary>
        /// Puts saved paint back without any of the usual side effects: no coins, no completion
        /// sparkles, no tank use. <paramref name="mask"/> may be a different size from the current
        /// mask (it's resampled).
        /// </summary>
        public void RestorePaint(Texture2D mask, float coverage, bool complete)
        {
            if (!IsInitialised) return;
            if (mask != null)
            {
                mask.filterMode = mask.width == Mask.width ? FilterMode.Point : FilterMode.Bilinear;
                Graphics.Blit(mask, Mask);
                Mask.GenerateMips();
            }
            Coverage = Mathf.Clamp01(coverage);
            IsComplete = complete;
            HasPaint = coverage > 0f || mask != null;
        }

        string HierarchyPath()
        {
            var path = name;
            for (var t = transform.parent; t != null; t = t.parent) path = t.name + "/" + path;
            return path;
        }

        static float ComputeWorldArea(Mesh mesh, Transform t)
        {
            var verts = mesh.vertices;
            var tris = mesh.triangles;
            var m = t.localToWorldMatrix;
            float area = 0f;
            for (int i = 0; i < tris.Length; i += 3)
            {
                Vector3 a = m.MultiplyPoint3x4(verts[tris[i]]);
                Vector3 b = m.MultiplyPoint3x4(verts[tris[i + 1]]);
                Vector3 c = m.MultiplyPoint3x4(verts[tris[i + 2]]);
                area += Vector3.Cross(b - a, c - a).magnitude * 0.5f;
            }
            return area;
        }
    }
}
