using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace AWWC.Painting.Editor
{
    /// <summary>
    /// Builds the game-feel pieces: particle materials and systems, the player's audio sources,
    /// and the post-processing profile. Called by <see cref="PrototypeBuilder"/>.
    /// Materials and the volume profile are only created when missing, so tweaks survive rebuilds.
    /// </summary>
    public static class FeedbackBuilder
    {
        const string FxDir = "Assets/_Project/FX";
        const string FxTexturesDir = FxDir + "/Textures";
        const string AudioDir = "Assets/_Project/Audio";
        const string ParticleShader = "AWWC/Particle Unlit";

        public static void ConfigureTextures()
        {
            foreach (var file in new[] { "fx_splat.png", "fx_sparkle.png", "fx_soft_dot.png" })
            {
                var importer = AssetImporter.GetAtPath($"{FxTexturesDir}/{file}") as TextureImporter;
                if (importer == null) throw new System.IO.FileNotFoundException("Missing FX texture " + file + " (run Tools/generate_ui_assets.py)");
                if (importer.alphaIsTransparency && importer.wrapMode == TextureWrapMode.Clamp) continue;
                importer.alphaIsTransparency = true;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.SaveAndReimport();
            }
            var loop = AssetImporter.GetAtPath($"{AudioDir}/sfx_paint_loop.wav") as AudioImporter;
            if (loop != null && !loop.loadInBackground)
            {
                loop.loadInBackground = true;
                loop.SaveAndReimport();
            }
        }

        static Material GetOrCreateParticleMaterial(string name, string texture, bool additive)
        {
            string path = $"{FxDir}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat != null) return mat;
            mat = new Material(Shader.Find(ParticleShader));
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texture);
            mat.SetTexture("_BaseMap", tex);
            if (additive)
            {
                mat.SetFloat("_Additive", 1f);
                mat.EnableKeyword("_ADDITIVE");
                mat.SetFloat("_SrcBlend", (float)BlendMode.One);
                mat.SetFloat("_DstBlend", (float)BlendMode.One);
            }
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        /// <summary>Adds splatter, sparkles, confetti and audio to the player being built.</summary>
        public static void AddToPlayer(GameObject player, Transform cameraPivot, PainterController painter, PaintTank tank)
        {
            var splatMat = GetOrCreateParticleMaterial("M_FX_PaintDroplet", $"{FxTexturesDir}/fx_splat.png", false);
            var sparkleMat = GetOrCreateParticleMaterial("M_FX_Sparkle", $"{FxTexturesDir}/fx_sparkle.png", true);
            var confettiMat = GetOrCreateParticleMaterial("M_FX_Confetti", $"{HudBuilder.SpritesDir}/ui_rounded_16.png", false);

            var fxRoot = new GameObject("FX").transform;
            fxRoot.SetParent(player.transform, false);

            var feedback = player.AddComponent<PaintFeedback>();
            feedback.painter = painter;
            feedback.tank = tank;
            feedback.splatter = Splatter(fxRoot, splatMat);
            feedback.sparkles = Sparkles(fxRoot, sparkleMat);
            feedback.confetti = Confetti(cameraPivot, confettiMat);

            var loop = player.AddComponent<AudioSource>();
            loop.clip = Clip("sfx_paint_loop.wav");
            loop.loop = true;
            loop.playOnAwake = false;
            loop.volume = 0f;
            loop.spatialBlend = 0f;
            var sfx = player.AddComponent<AudioSource>();
            sfx.playOnAwake = false;
            sfx.spatialBlend = 0f;
            feedback.paintLoopSource = loop;
            feedback.sfxSource = sfx;
            feedback.toolSwitchClip = Clip("sfx_tool_switch.wav");
            feedback.refillClip = Clip("sfx_refill.wav");
            feedback.emptyClip = Clip("sfx_empty.wav");
            feedback.objectDoneClip = Clip("sfx_object_done.wav");
            feedback.areaCompleteClip = Clip("sfx_area_complete.wav");
        }

        static AudioClip Clip(string file) => AssetDatabase.LoadAssetAtPath<AudioClip>($"{AudioDir}/{file}");

        static ParticleSystem NewSystem(Transform parent, string name, Material material, int maxParticles)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = maxParticles;
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            var shape = ps.shape;
            shape.enabled = false;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return ps;
        }

        static ParticleSystem Splatter(Transform parent, Material mat)
        {
            var ps = NewSystem(parent, "PaintSplatter", mat, 600);
            var main = ps.main;
            main.duration = 1f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.7f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.08f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = 1.6f;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.3f)));
            var colour = ps.colorOverLifetime;
            colour.enabled = true;
            colour.color = FadeOut(0.7f);
            return ps;
        }

        static ParticleSystem Sparkles(Transform parent, Material mat)
        {
            var ps = NewSystem(parent, "CompletionSparkles", mat, 500);
            var main = ps.main;
            main.duration = 1f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 0.9f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.4f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = -0.05f;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.2f, 1f), new Keyframe(1f, 0f)));
            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-2f, 2f);
            return ps;
        }

        static ParticleSystem Confetti(Transform cameraPivot, Material mat)
        {
            var ps = NewSystem(cameraPivot, "Confetti", mat, 300);
            ps.transform.localPosition = new Vector3(0f, -0.6f, 2.2f);
            ps.transform.localRotation = Quaternion.Euler(-70f, 0f, 0f);
            var main = ps.main;
            main.duration = 0.2f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.2f, 3.4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(5f, 9f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.12f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = 0.55f;
            var palette = new Gradient();
            palette.SetKeys(new[]
            {
                new GradientColorKey(new Color(0.95f, 0.36f, 0.36f), 0f), new GradientColorKey(new Color(1f, 0.79f, 0.29f), 0.25f),
                new GradientColorKey(new Color(0.43f, 0.85f, 0.45f), 0.5f), new GradientColorKey(new Color(0.3f, 0.6f, 0.98f), 0.75f),
                new GradientColorKey(new Color(0.75f, 0.45f, 0.95f), 1f),
            }, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            main.startColor = new ParticleSystem.MinMaxGradient(palette) { mode = ParticleSystemGradientMode.RandomColor };
            var emission = ps.emission;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 160) });
            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 35f;
            shape.radius = 0.6f;
            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-6f, 6f);
            var drag = ps.limitVelocityOverLifetime;
            drag.enabled = true;
            drag.drag = 1.2f;
            var colour = ps.colorOverLifetime;
            colour.enabled = true;
            colour.color = FadeOut(0.85f);
            return ps;
        }

        static ParticleSystem.MinMaxGradient FadeOut(float holdUntil)
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, holdUntil), new GradientAlphaKey(0f, 1f) });
            return new ParticleSystem.MinMaxGradient(g);
        }

        /// <summary>Soft colour grading for the whole scene: gentle bloom, tone mapping and a vignette.</summary>
        public static VolumeProfile GetOrCreatePostProfile(string path)
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile != null) return profile;
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);

            var tone = profile.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.Neutral);
            var colour = profile.Add<ColorAdjustments>(true);
            colour.postExposure.Override(0.25f);
            colour.contrast.Override(10f);
            colour.saturation.Override(12f);
            var bloom = profile.Add<Bloom>(true);
            bloom.intensity.Override(0.35f);
            bloom.threshold.Override(1.05f);
            bloom.scatter.Override(0.6f);
            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(0.22f);
            vignette.smoothness.Override(0.45f);

            foreach (var component in profile.components)
            {
                component.name = component.GetType().Name;
                AssetDatabase.AddObjectToAsset(component, profile);
            }
            EditorUtility.SetDirty(profile);
            return profile;
        }
    }
}
