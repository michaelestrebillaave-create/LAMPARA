using System;
using UnityEngine;

namespace Lampara.Settings
{
    /// <summary>
    /// Player options, saved on this phone (PlayerPrefs). Everything that reads an option asks here, so a
    /// change in the Options screen applies at once.
    /// </summary>
    public static class GameSettings
    {
        private const string MusicKey = "Lampara_MusicVolume";
        private const string VoiceKey = "Lampara_VoiceVolume";
        private const string SfxKey = "Lampara_SfxVolume";
        private const string TextSpeedKey = "Lampara_TextSpeed";
        private const string TextSizeKey = "Lampara_TextSize";
        private const string PopupsKey = "Lampara_AchievementPopups";
        private const string BatteryKey = "Lampara_BatterySaver";
        private const string SpinKey = "Lampara_SpinSensitivity";
        private const string VoiceLanguageKey = "Lampara_VoiceLanguage";
        private const string ShakeKey = "Lampara_ScreenShake";

        /// <summary>Raised after any option changes.</summary>
        public static event Action Changed;

        // ── audio (0..1) ──
        public static float MusicVolume { get => PlayerPrefs.GetFloat(MusicKey, 1f); set => SetFloat(MusicKey, value); }
        public static float VoiceVolume { get => PlayerPrefs.GetFloat(VoiceKey, 1f); set => SetFloat(VoiceKey, value); }
        public static float SfxVolume { get => PlayerPrefs.GetFloat(SfxKey, 1f); set => SetFloat(SfxKey, value); }

        // ── voice language ──
        // 0 Español (Resources/Audio/Voice/...), 1 English (Voice/EN/...), 2 Filipino (Voice/FIL/..., Fix_HB): the same
        // folders and file names in each language. A clip missing in Filipino falls back to the English one.
        // The on-screen dialogue text follows Text Language, not this.
        public const int VoiceSpanish = 0, VoiceEnglish = 1, VoiceFilipino = 2;
        public static readonly string[] VoiceLanguageNames = { "Español", "English", "Filipino" };
        public static int VoiceLanguage { get => Mathf.Clamp(PlayerPrefs.GetInt(VoiceLanguageKey, DemoMode.Active ? 1 : 0), 0, 2); set => SetInt(VoiceLanguageKey, Mathf.Clamp(value, 0, 2)); }
        /// <summary>Folder under Resources/Audio/Voice (and the Tutorial's voice folders) for the chosen language: "" for Spanish, "EN/" for English, "FIL/" for Filipino.</summary>
        public static string VoiceFolderPrefix => VoiceLanguage == VoiceEnglish ? "EN/" : VoiceLanguage == VoiceFilipino ? "FIL/" : "";

        // ── text language (Fix_FM): 0 English, 1 Filipino, 2 Español; every on-screen text, separate from the voice ──
        private const string TextLanguageKey = "Lampara_TextLanguage";
        public static readonly string[] TextLanguageNames = { "English", "Filipino", "Español" };
        /// <summary>English for new and existing players (Mico, 16 Oct); never set by the voice choice.</summary>
        public static int TextLanguage { get => Mathf.Clamp(PlayerPrefs.GetInt(TextLanguageKey, 0), 0, 2); set => SetInt(TextLanguageKey, Mathf.Clamp(value, 0, 2)); }

        // ── text speed: 0 Slow, 1 Normal, 2 Fast ──
        public static readonly string[] TextSpeedNames = { "Slow", "Normal", "Fast" };
        public static int TextSpeed { get => Mathf.Clamp(PlayerPrefs.GetInt(TextSpeedKey, 1), 0, 2); set => SetInt(TextSpeedKey, Mathf.Clamp(value, 0, 2)); }

        // ── text size (Fix_CD): 0 Normal, 1 Large, 2 Largest; for the dialogue line, the answers and the Book's pages ──
        public static readonly string[] TextSizeNames = { "Normal", "Large", "Largest" };
        public static int TextSize { get => Mathf.Clamp(PlayerPrefs.GetInt(TextSizeKey, 0), 0, 2); set => SetInt(TextSizeKey, Mathf.Clamp(value, 0, 2)); }
        /// <summary>Multiplier on the authored size of the reading texts.</summary>
        public static float TextScale => TextSize == 1 ? 1.15f : TextSize == 2 ? 1.3f : 1f;

        /// <summary>Multiplier on how long dialogue text takes to appear.</summary>
        public static float RevealDurationScale => TextSpeed == 0 ? 1.7f : TextSpeed == 2 ? 0.45f : 1f;

        // ── feedback ──
        public static bool Vibration { get => Haptics.Enabled; set { Haptics.Enabled = value; Changed?.Invoke(); } }
        public static bool AchievementPopups { get => PlayerPrefs.GetInt(PopupsKey, 1) == 1; set => SetInt(PopupsKey, value ? 1 : 0); }
        /// <summary>Screen shake on wrong answers and rising suspicion (off for players who find motion uncomfortable).</summary>
        public static bool ScreenShake { get => PlayerPrefs.GetInt(ShakeKey, 1) == 1; set => SetInt(ShakeKey, value ? 1 : 0); }

        /// <summary>Artifact turning speed as a 0-1 slider; the middle (50%) is the original speed.</summary>
        public static float SpinSensitivity01 { get => PlayerPrefs.GetFloat(SpinKey, 0.5f); set => SetFloat(SpinKey, value); }

        /// <summary>What artifact rotation is multiplied by: 0.4x at the far left, 2.2x at the far right.</summary>
        public static float SpinSensitivity => Mathf.Lerp(0.4f, 2.2f, SpinSensitivity01);

        // ── graphics: 0 Low, 1 Medium, 2 High (the first launch picks one from the phone's memory) ──
        private const string GfxPresetKey = "Lampara_GraphicsPreset";
        private const string GfxResolutionKey = "Lampara_GraphicsResolution";
        private const string GfxShadowsKey = "Lampara_GraphicsShadows";
        public static readonly string[] GraphicsPresetNames = { "Low", "Medium", "High" };
        public static readonly string[] GraphicsResolutionNames = { "70%", "85%", "100%" };
        public static readonly string[] GraphicsShadowNames = { "Off", "Low", "High" };

        public static readonly string[] FrameRateNames = { "30 fps", "60 fps" };

        /// <summary>Quality level. Setting it also sets Resolution, Shadows and Frame Rate (Low = 30 fps).</summary>
        public static int GraphicsPreset
        {
            get => Mathf.Clamp(PlayerPrefs.GetInt(GfxPresetKey, GraphicsQuality.AutoPreset()), 0, 2);
            set
            {
                int v = Mathf.Clamp(value, 0, 2);
                PlayerPrefs.SetInt(GfxPresetKey, v);
                PlayerPrefs.SetInt(GfxResolutionKey, v);
                PlayerPrefs.SetInt(GfxShadowsKey, v);
                PlayerPrefs.SetInt(BatteryKey, v == 0 ? 1 : 0);
                PlayerPrefs.Save();
                ApplyFrameRate();
                GraphicsQuality.Apply();
                Changed?.Invoke();
            }
        }

        /// <summary>Options > Graphics > Frame Rate: 0 = 30 fps, 1 = 60 fps (the same saved value as the old
        /// Battery Saver switch, so earlier choices carry over).</summary>
        public static int FrameRate
        {
            get => BatterySaver ? 0 : 1;
            set => BatterySaver = value == 0;
        }

        // ── artifact view: 0 = in the room with the AR camera, 1 = on screen in the 3D inspection view ──
        private const string ArtifactViewKey = "Lampara_ArtifactView";
        public static readonly string[] ArtifactViewNames = { "AR Camera", "3D View" };

        /// <summary>1 = skip the AR room search and examine artifacts on screen (small rooms, limited mobility,
        /// phones without AR). Phones that cannot run AR use the 3D view whatever this says.</summary>
        public static int ArtifactView
        {
            get => Mathf.Clamp(PlayerPrefs.GetInt(ArtifactViewKey, 0), 0, 1);
            set => SetInt(ArtifactViewKey, Mathf.Clamp(value, 0, 1));
        }

        /// <summary>3D resolution: 0 = 70%, 1 = 85%, 2 = 100% (menus and text stay sharp).</summary>
        public static int GraphicsResolution
        {
            get => Mathf.Clamp(PlayerPrefs.GetInt(GfxResolutionKey, GraphicsPreset), 0, 2);
            set { SetInt(GfxResolutionKey, Mathf.Clamp(value, 0, 2)); GraphicsQuality.Apply(); }
        }

        /// <summary>Shadows: 0 = off, 1 = low (hard, short), 2 = high (soft).</summary>
        public static int GraphicsShadows
        {
            get => Mathf.Clamp(PlayerPrefs.GetInt(GfxShadowsKey, GraphicsPreset), 0, 2);
            set { SetInt(GfxShadowsKey, Mathf.Clamp(value, 0, 2)); GraphicsQuality.Apply(); }
        }

        // ── performance ──
        /// <summary>30 fps outside AR. Until the player sets it (Graphics > Frame Rate or a quality level), it
        /// follows the recommended level: a phone that starts on Low also starts at 30 fps.</summary>
        public static bool BatterySaver { get => PlayerPrefs.GetInt(BatteryKey, GraphicsPreset == 0 ? 1 : 0) == 1; set { SetInt(BatteryKey, value ? 1 : 0); ApplyFrameRate(); } }

        /// <summary>Frame rate for non-AR scenes (AR scenes keep the platform default).</summary>
        public static int MenuFrameRate => BatterySaver || GraphicsQuality.HeatStep > 0 ? 30 : 60;   // Fix_CX: 30 while the phone is hot

        /// <summary>Re-applies the frame rate to the current scene, keeping AR scenes on the platform default.</summary>
        public static void ApplyFrameRate()
        {
            if (Application.targetFrameRate == -1 || GameManager.InARScene) return;   // an AR scene (the AR session may have set 30)
            Application.targetFrameRate = MenuFrameRate;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Init()
        {
            GameAudio.Ensure();
        }

        private static void SetFloat(string key, float value)
        {
            PlayerPrefs.SetFloat(key, Mathf.Clamp01(value));
            PlayerPrefs.Save();
            GameAudio.ApplyVolumes();
            Changed?.Invoke();
        }

        private static void SetInt(string key, int value)
        {
            PlayerPrefs.SetInt(key, value);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }
    }
}
