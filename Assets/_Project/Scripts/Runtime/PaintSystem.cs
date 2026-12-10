using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace AWWC.Painting
{
    /// <summary>
    /// Scene singleton that owns the GPU side of painting. Stamps are queued into one
    /// command buffer during the frame and executed in LateUpdate, after which painted
    /// surfaces get their coverage re-measured.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class PaintSystem : MonoBehaviour
    {
        public PaintSettings settings;

        public static PaintSystem Instance { get; private set; }

        static readonly int StampAId = Shader.PropertyToID("_AWWC_StampA");
        static readonly int StampBId = Shader.PropertyToID("_AWWC_StampB");
        static readonly int StampAxisId = Shader.PropertyToID("_AWWC_StampAxis");
        static readonly int StampShapeId = Shader.PropertyToID("_AWWC_StampShape");
        static readonly int StampFacingId = Shader.PropertyToID("_AWWC_StampFacing");

        const int StampPass = 0;
        const int FillPass = 1;

        Material stampMaterial;
        CommandBuffer cmd;
        bool hasQueuedWork;
        readonly HashSet<PaintableSurface> dirty = new HashSet<PaintableSurface>();
        readonly List<PaintableSurface> toMeasure = new List<PaintableSurface>();

        public bool IsReady => stampMaterial != null;

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogWarning("Only one PaintSystem should exist in a scene.", this);
                enabled = false;
                return;
            }
            Instance = this;

            if (settings == null || settings.stampShader == null)
            {
                Debug.LogError("PaintSystem needs a PaintSettings asset with the stamp shader assigned.", this);
                enabled = false;
                return;
            }

            stampMaterial = new Material(settings.stampShader) { hideFlags = HideFlags.HideAndDontSave };
            cmd = new CommandBuffer { name = "AWWC Paint" };
            ResetBuffer();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (stampMaterial != null) Destroy(stampMaterial);
            cmd?.Release();
        }

        /// <summary>Picks a power-of-two mask size for a surface of the given area (m²).</summary>
        public int ResolutionFor(float surfaceArea)
        {
            float ideal = Mathf.Sqrt(Mathf.Max(surfaceArea, 0.0001f)) * settings.texelsPerMeter;
            int res = Mathf.NextPowerOfTwo(Mathf.CeilToInt(ideal));
            return Mathf.Clamp(res, Mathf.NextPowerOfTwo(settings.minResolution), Mathf.NextPowerOfTwo(settings.maxResolution));
        }

        /// <summary>Queues one brush stamp onto a surface.</summary>
        public void Stamp(PaintableSurface surface, in PaintStroke s)
        {
            if (!IsReady || surface == null || !surface.IsInitialised) return;

            cmd.SetGlobalVector(StampAId, s.from);
            cmd.SetGlobalVector(StampBId, s.to);
            cmd.SetGlobalVector(StampAxisId, new Vector4(s.axis.x, s.axis.y, s.axis.z, s.halfWidth));
            cmd.SetGlobalVector(StampShapeId, new Vector4(s.radius, s.softness, s.noiseAmount, s.noiseFrequency));
            cmd.SetGlobalVector(StampFacingId, new Vector4(s.towardsPainter.x, s.towardsPainter.y, s.towardsPainter.z, s.seed));
            DrawUnwrapped(surface, surface.Mask, StampPass);
            surface.HasPaint = true;
            MarkDirty(surface);
        }

        /// <summary>Paints the whole surface instantly.</summary>
        public void Fill(PaintableSurface surface)
        {
            if (!IsReady || surface == null || !surface.IsInitialised) return;
            DrawUnwrapped(surface, surface.Mask, FillPass);
            surface.HasPaint = true;
            MarkDirty(surface);
        }

        /// <summary>Removes all paint from the surface.</summary>
        public void Clear(PaintableSurface surface)
        {
            if (!IsReady || surface == null || !surface.IsInitialised) return;
            cmd.SetRenderTarget(surface.Mask);
            cmd.ClearRenderTarget(false, true, Color.clear);
            hasQueuedWork = true;
            surface.HasPaint = false;
            MarkDirty(surface);
        }

        /// <summary>
        /// Clears a new mask and measures how much of UV space the mesh covers, which is the
        /// reference "100%" for this surface's coverage.
        /// </summary>
        internal void InitialiseSurface(PaintableSurface surface)
        {
            var mask = surface.Mask;
            var reference = new RenderTexture(mask.descriptor) { name = surface.name + " (UV reference)" };
            reference.Create();

            cmd.SetRenderTarget(mask);
            cmd.ClearRenderTarget(false, true, Color.clear);
            cmd.SetRenderTarget(reference);
            cmd.ClearRenderTarget(false, true, Color.clear);
            DrawUnwrapped(surface, reference, FillPass);
            cmd.GenerateMips(reference);
            Flush();

            int mip = MeasureMip(mask.width);
            AsyncGPUReadback.Request(reference, mip, TextureFormat.R8, request =>
            {
                if (surface != null)
                    surface.OnReferenceMeasured(request.hasError ? 0f : SumR8(request));
                reference.Release();
                Destroy(reference);
            });
        }

        void DrawUnwrapped(PaintableSurface surface, RenderTexture target, int pass)
        {
            cmd.SetRenderTarget(target);
            var mesh = surface.Mesh;
            var matrix = surface.transform.localToWorldMatrix;
            for (int i = 0; i < mesh.subMeshCount; i++)
                cmd.DrawMesh(mesh, matrix, stampMaterial, i, pass);
            hasQueuedWork = true;
        }

        /// <summary>Re-measures a surface's coverage from its mask (soon, asynchronously).</summary>
        public void RequestMeasure(PaintableSurface surface) => MarkDirty(surface);

        /// <summary>Runs any queued paint commands now (e.g. before reading masks back).</summary>
        public void FlushNow() => Flush();

        // Surfaces stay in the set until a measurement starts, so paint added while a
        // measurement is in flight is picked up by the next one.
        void MarkDirty(PaintableSurface surface) => dirty.Add(surface);

        void LateUpdate()
        {
            // Pick surfaces whose coverage is due for a re-measure.
            toMeasure.Clear();
            float now = Time.unscaledTime;
            foreach (var s in dirty)
            {
                if (s == null) continue;
                if (s.ReadbackInFlight || now - s.LastMeasureTime < settings.coverageInterval) continue;
                toMeasure.Add(s);
            }

            foreach (var s in toMeasure)
            {
                cmd.GenerateMips(s.Mask);
                hasQueuedWork = true;
            }

            Flush();

            foreach (var s in toMeasure)
            {
                dirty.Remove(s);
                RequestCoverage(s);
            }
            dirty.RemoveWhere(s => s == null);
        }

        void Flush()
        {
            if (!hasQueuedWork) return;
#if UNITY_EDITOR
            UnityEditor.ShaderUtil.RestoreAsyncCompilation(cmd);
#endif
            Graphics.ExecuteCommandBuffer(cmd);
            ResetBuffer();
        }

        void ResetBuffer()
        {
            cmd.Clear();
            hasQueuedWork = false;
#if UNITY_EDITOR
            // The editor compiles shaders lazily and skips draws while they compile; paint strokes
            // must never be dropped, so compile the stamp shader synchronously instead.
            UnityEditor.ShaderUtil.SetAsyncCompilation(cmd, false);
#endif
        }

        void RequestCoverage(PaintableSurface surface)
        {
            surface.BeginMeasure(Time.unscaledTime);
            int mip = MeasureMip(surface.Mask.width);
            AsyncGPUReadback.Request(surface.Mask, mip, TextureFormat.R8, request =>
            {
                if (surface == null) return;
                if (!surface.EndMeasure(request.hasError ? -1f : SumR8(request)))
                    dirty.Add(surface); // try again next interval
            });
        }

        int MeasureMip(int resolution)
        {
            int target = Mathf.Max(1, settings.coverageSampleSize);
            int mip = 0;
            while ((resolution >> (mip + 1)) >= target) mip++;
            return mip;
        }

        static float SumR8(AsyncGPUReadbackRequest request)
        {
            var data = request.GetData<byte>();
            long sum = 0;
            for (int i = 0; i < data.Length; i++) sum += data[i];
            return sum / 255f;
        }
    }
}
