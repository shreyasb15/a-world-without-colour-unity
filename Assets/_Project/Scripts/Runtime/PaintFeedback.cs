using UnityEngine;

namespace AWWC.Painting
{
    /// <summary>
    /// Game feel for painting: droplets flicking off the tool, sparkles when an object is
    /// finished, confetti when an area comes alive, and every painting sound.
    /// Lives on the Player; every effect and clip is assigned in the inspector.
    /// </summary>
    public class PaintFeedback : MonoBehaviour
    {
        public PainterController painter;
        public PaintTank tank;

        [Header("Particles")]
        [Tooltip("Droplets thrown off at the paint point (world space, emitted from script).")]
        public ParticleSystem splatter;
        [Tooltip("Sparkles that pop around an object when it is fully painted.")]
        public ParticleSystem sparkles;
        [Tooltip("Burst when an area reaches its goal.")]
        public ParticleSystem confetti;
        [Tooltip("Most sparkles one finished object can produce.")]
        public int maxSparklesPerObject = 24;

        [Header("Audio")]
        public AudioSource paintLoopSource;
        public AudioSource sfxSource;
        public AudioClip toolSwitchClip;
        public AudioClip refillClip;
        public AudioClip emptyClip;
        public AudioClip objectDoneClip;
        public AudioClip areaCompleteClip;
        [Range(0f, 1f)] public float paintLoopVolume = 0.35f;
        [Range(0f, 1f)] public float objectDoneVolume = 0.45f;
        [Tooltip("Minimum seconds between two 'object done' chimes.")]
        public float objectDoneCooldown = 0.12f;

        float splatterBudget;
        float lastChime = -10f;
        int chimeStreak;

        void OnEnable()
        {
            PaintableSurface.SurfaceCompleted += OnSurfaceCompleted;
            PaintArea.AreaCompleted += OnAreaCompleted;
            if (painter != null) painter.ToolChanged += OnToolChanged;
            if (tank != null)
            {
                tank.Refilled += OnRefilled;
                tank.Emptied += OnEmptied;
            }
        }

        void OnDisable()
        {
            PaintableSurface.SurfaceCompleted -= OnSurfaceCompleted;
            PaintArea.AreaCompleted -= OnAreaCompleted;
            if (painter != null) painter.ToolChanged -= OnToolChanged;
            if (tank != null)
            {
                tank.Refilled -= OnRefilled;
                tank.Emptied -= OnEmptied;
            }
        }

        void Update()
        {
            if (painter == null) return;
            var tool = painter.CurrentTool;
            bool painting = painter.IsPainting;

            if (paintLoopSource != null)
            {
                if (!paintLoopSource.isPlaying) paintLoopSource.Play();
                float target = painting ? paintLoopVolume : 0f;
                paintLoopSource.volume = Mathf.MoveTowards(paintLoopSource.volume, target, Time.deltaTime * (painting ? 3f : 2f));
                if (tool != null) paintLoopSource.pitch = Mathf.Lerp(paintLoopSource.pitch, tool.paintSoundPitch, Time.deltaTime * 8f);
            }

            if (painting && splatter != null && tool != null)
            {
                splatterBudget += tool.splatterPerSecond * Time.deltaTime;
                int count = Mathf.FloorToInt(splatterBudget);
                splatterBudget -= count;
                if (count > 0) EmitSplatter(count, tool);
            }
        }

        void EmitSplatter(int count, PaintToolDefinition tool)
        {
            var p = new ParticleSystem.EmitParams
            {
                startColor = painter.PaintColour,
                applyShapeToPosition = false,
            };
            Vector3 normal = painter.LastHitNormal;
            Vector3 tangent = Vector3.Cross(normal, Random.onUnitSphere).normalized;
            for (int i = 0; i < count; i++)
            {
                Vector2 r = Random.insideUnitCircle;
                Vector3 side = Quaternion.AngleAxis(Random.Range(0f, 360f), normal) * tangent;
                p.position = painter.LastHitPoint + normal * 0.03f + side * (tool.halfWidth * r.x + tool.radius * 0.5f * r.y);
                p.velocity = (normal * Random.Range(0.8f, 2.2f) + side * Random.Range(0.2f, 1.2f));
                splatter.Emit(p, 1);
            }
        }

        void OnSurfaceCompleted(PaintableSurface surface)
        {
            if (sparkles != null)
            {
                var bounds = surface.GetComponent<Renderer>().bounds;
                int count = Mathf.Clamp(Mathf.RoundToInt(Mathf.Sqrt(surface.SurfaceArea) * 4f), 6, maxSparklesPerObject);
                var colour = Color.Lerp(surface.TrueColour, Color.white, 0.35f);
                var p = new ParticleSystem.EmitParams { startColor = colour, applyShapeToPosition = false };
                for (int i = 0; i < count; i++)
                {
                    p.position = new Vector3(
                        Random.Range(bounds.min.x, bounds.max.x),
                        Random.Range(bounds.min.y, bounds.max.y) + 0.1f,
                        Random.Range(bounds.min.z, bounds.max.z));
                    p.velocity = Vector3.up * Random.Range(0.3f, 1.2f);
                    sparkles.Emit(p, 1);
                }
            }

            // Chimes rise in pitch when several objects finish in quick succession.
            if (sfxSource != null && objectDoneClip != null && Time.unscaledTime - lastChime > objectDoneCooldown)
            {
                chimeStreak = Time.unscaledTime - lastChime < 1.5f ? Mathf.Min(chimeStreak + 1, 6) : 0;
                lastChime = Time.unscaledTime;
                sfxSource.pitch = 1f + chimeStreak * 0.06f;
                sfxSource.PlayOneShot(objectDoneClip, objectDoneVolume);
            }
        }

        void OnAreaCompleted(PaintArea area)
        {
            if (confetti != null) confetti.Play(true);
            Play(areaCompleteClip, 0.8f);
        }

        void OnToolChanged(int index) => Play(toolSwitchClip, 0.5f);
        void OnRefilled() => Play(refillClip, 0.7f);
        void OnEmptied() => Play(emptyClip, 0.7f);

        void Play(AudioClip clip, float volume)
        {
            if (sfxSource == null || clip == null) return;
            sfxSource.pitch = 1f;
            sfxSource.PlayOneShot(clip, volume);
        }
    }
}
