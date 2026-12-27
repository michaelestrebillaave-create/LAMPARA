using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Lampara.Settings
{
    /// <summary>
    /// Applies Options > Graphics (<see cref="GameSettings.GraphicsPreset"/>, Resolution, Shadows) to the render
    /// pipeline. At startup the project's URP asset is copied once and the copy becomes the active pipeline, so
    /// the settings can change at runtime without ever touching the asset file.
    ///
    ///   Resolution  70% / 85% / 100% of the screen for the 3D scene (UI and text are always full resolution)
    ///   Shadows     Off / Low (hard, 1024, 25 m, 1 cascade) / High (soft, 2048, 40 m, 2 cascades)
    ///   Level       also limits lights per object: Low 2, Medium 4, High 8 (frame rate: GameSettings)
    ///
    /// The AR scene follows the level like every other scene (Fix_CW, Mico: "use the number 1 configuration"; it was
    /// forced to 100%). <see cref="SetARScene"/> is kept for the AR scene's own calls and the log.
    ///
    /// The recommended level comes from <see cref="DeviceTier"/> (memory, processor and graphics chip; the weakest
    /// wins) since Fix_CW; it was memory alone. <see cref="UpdateRateScale"/> slows the CPU-animated water, glints and
    /// flags on lower levels.
    ///
    /// In the Editor nothing is applied (the copy would end up in the project's Quality settings); Describe()
    /// reports what a phone would get.
    /// </summary>
    public static class GraphicsQuality
    {
        private static UniversalRenderPipelineAsset source, runtimeCopy;
        private static bool inARScene;

        private static readonly float[] Scales = { 0.7f, 0.85f, 1f };
        private static readonly int[] LightsPerObject = { 2, 4, 8 };

        private static readonly float[] UpdateRates = { 0.5f, 0.75f, 1f };

        /// <summary>First-launch level for this phone: the weakest of its memory, processor and graphics chip
        /// (<see cref="DeviceTier"/>, Fix_CW). Used until the player picks a level in Options > Graphics.</summary>
        public static int AutoPreset() => DeviceTier.Recommended;

        /// <summary>How often CPU-animated scenery (harbour water, glints, flags, the MQ1 river) is rewritten, as a
        /// share of its own rate: Low 0.5, Medium 0.75, High 1 (Fix_CW).</summary>
        public static float UpdateRateScale => UpdateRates[EffectiveLevel];

        // ── Fix_CX: the heat guard (Settings/ThermalGuard.cs) lowers the level for a while when the phone runs hot ──

        /// <summary>0 = normal, 1 = warm (one level lower, 30 fps), 2 = hot (two levels lower, 30 fps).</summary>
        public static int HeatStep { get; private set; }

        /// <summary>The level in use: the player's (or recommended) level, lowered by the heat guard. Options still shows
        /// and saves the player's own choice.</summary>
        public static int EffectiveLevel => Mathf.Clamp(GameSettings.GraphicsPreset - HeatStep, 0, 2);

        /// <summary>Raised when the level in use changes because of the heat guard.</summary>
        public static event System.Action EffectiveChanged;

        public static void SetHeatStep(int step)
        {
            step = Mathf.Clamp(step, 0, 2);
            if (step == HeatStep) return;
            HeatStep = step;
            Apply();
            GameSettings.ApplyFrameRate();
            EffectiveChanged?.Invoke();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void OnStartup() => Apply();

        public static void Apply()
        {
#if UNITY_EDITOR
            Debug.Log("[GraphicsQuality] Editor: not applied. " + Describe());
#else
            var copy = RuntimeCopy();
            if (copy == null) { Debug.LogWarning("[GraphicsQuality] No URP asset found; graphics options not applied."); return; }
            int level = EffectiveLevel;
            // while hot, resolution and shadows go no higher than the lowered level
            int res = HeatStep > 0 ? Mathf.Min(GameSettings.GraphicsResolution, level) : GameSettings.GraphicsResolution;
            int shadows = HeatStep > 0 ? Mathf.Min(GameSettings.GraphicsShadows, level) : GameSettings.GraphicsShadows;
            Configure(copy, level, res, shadows);
            Debug.Log("[GraphicsQuality] Applied: " + Describe() + (inARScene ? " (AR scene)" : "") + (HeatStep > 0 ? $" (phone hot: step {HeatStep})" : ""));
#endif
        }

        /// <summary>The AR scene calls this on entering (true) and leaving (false).</summary>
        public static void SetARScene(bool on)
        {
            if (inARScene == on) return;
            inARScene = on;
            Apply();
        }

        /// <summary>What the current options mean, for logs and tests.</summary>
        public static string Describe()
        {
            int level = GameSettings.GraphicsPreset, res = GameSettings.GraphicsResolution, sh = GameSettings.GraphicsShadows;
            return string.Format("level {0} (recommended {1}: {2}), resolution {3:P0}, shadows {4}, {5}, lights per object {6}",
                GameSettings.GraphicsPresetNames[level], GameSettings.GraphicsPresetNames[AutoPreset()], DeviceTier.Describe(),
                Scales[res], GameSettings.GraphicsShadowNames[sh], GameSettings.FrameRateNames[GameSettings.FrameRate], LightsPerObject[level]);
        }

        private static UniversalRenderPipelineAsset RuntimeCopy()
        {
            if (runtimeCopy != null) return runtimeCopy;
            source = (QualitySettings.renderPipeline ?? GraphicsSettings.defaultRenderPipeline) as UniversalRenderPipelineAsset;
            if (source == null) return null;
            runtimeCopy = Object.Instantiate(source);
            runtimeCopy.name = source.name + " (runtime)";
            QualitySettings.renderPipeline = runtimeCopy;
            return runtimeCopy;
        }

        /// <summary>Sets the pipeline values for a level, resolution and shadow setting. Public so a test can
        /// configure a throw-away copy and read it back.</summary>
        public static void Configure(UniversalRenderPipelineAsset a, int level, int resolution, int shadows)
        {
            a.renderScale = Scales[Mathf.Clamp(resolution, 0, 2)];
            a.maxAdditionalLightsCount = LightsPerObject[Mathf.Clamp(level, 0, 2)];

            // "supports" flags have no public setter; they are plain serialized fields on the (copied) asset
            SetPrivate(a, "m_MainLightShadowsSupported", shadows > 0);
            SetPrivate(a, "m_AdditionalLightShadowsSupported", shadows == 2);
            SetPrivate(a, "m_SoftShadowsSupported", shadows == 2);
            if (shadows == 1)
            {
                a.shadowDistance = 25f;
                a.shadowCascadeCount = 1;
                a.mainLightShadowmapResolution = 1024;
            }
            else if (shadows == 2)
            {
                a.shadowDistance = 40f;   // the rooms are 10-16 m across; farther shadows only cost detail
                a.shadowCascadeCount = 2;
                a.mainLightShadowmapResolution = 2048;
            }
            else
            {
                a.shadowDistance = 0f;
            }
        }

        private static void SetPrivate(object target, string field, bool value)
        {
            var f = target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic);
            if (f != null && f.FieldType == typeof(bool)) f.SetValue(target, value);
            else Debug.LogWarning("[GraphicsQuality] URP field not found: " + field);
        }
    }
}
