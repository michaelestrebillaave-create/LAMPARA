using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;
using UnityEngine.Video;

namespace Lampara.Settings
{
    public enum AudioCategory { Music, Voice, Sfx }

    /// <summary>
    /// Sends every sound through Resources/Audio/LamparaMixer (groups Music, Voice, SFX) so the Options
    /// volume sliders reach all of it, including sources made at runtime.
    ///
    /// Routing: the dialogue managers' music and voice sources go to Music and Voice, cutscene videos to
    /// Voice (see RouteVideo), and everything else to SFX. Sources are picked up when a scene loads and
    /// by a light scan every second; code can also route a source directly with Route.
    /// </summary>
    public class GameAudio : MonoBehaviour
    {
        private const string MixerPath = "Audio/LamparaMixer";
        private static GameAudio instance;
        private static AudioMixer mixer;
        private static AudioMixerGroup musicGroup, voiceGroup, sfxGroup;

        private float scanTimer;

        public static void Ensure()
        {
            if (instance != null) return;
            if (!LoadMixer()) return;
            var go = new GameObject("GameAudio");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<GameAudio>();
            ApplyVolumes();
        }

        private static bool LoadMixer()
        {
            if (mixer != null) return true;
            mixer = Resources.Load<AudioMixer>(MixerPath);
            if (mixer == null)
            {
                Debug.LogWarning($"[GameAudio] Missing Resources/{MixerPath}; volume settings will not apply.");
                return false;
            }
            musicGroup = Find("Music");
            voiceGroup = Find("Voice");
            sfxGroup = Find("SFX");
            return true;
        }

        private static AudioMixerGroup Find(string name)
        {
            var groups = mixer.FindMatchingGroups("Master/" + name);
            return groups.Length > 0 ? groups[0] : null;
        }

        /// <summary>Pushes the saved volumes into the mixer (logarithmic, so the sliders feel even).</summary>
        public static void ApplyVolumes()
        {
            if (!LoadMixer()) return;
            mixer.SetFloat("MusicVolume", ToDecibels(GameSettings.MusicVolume));
            mixer.SetFloat("VoiceVolume", ToDecibels(GameSettings.VoiceVolume));
            mixer.SetFloat("SFXVolume", ToDecibels(GameSettings.SfxVolume * SfxMaster));
        }

        /// <summary>Fix_EO: every sound effect plays 25% quieter than the Options slider says (the slider keeps its own 0-100%),
        /// so the first sounds a new player hears are not harsh.</summary>
        public const float SfxMaster = 0.75f;

        private static float ToDecibels(float volume) => volume <= 0.0001f ? -80f : Mathf.Log10(volume) * 20f;

        public static void Route(AudioSource source, AudioCategory category)
        {
            if (source == null || !LoadMixer()) return;
            source.outputAudioMixerGroup = category == AudioCategory.Music ? musicGroup : category == AudioCategory.Voice ? voiceGroup : sfxGroup;
        }

        /// <summary>
        /// Plays a video's sound through an AudioSource on the Voice group instead of straight to the device,
        /// so the "Voice and Cutscenes" slider reaches it. Call before Prepare().
        /// </summary>
        public static void RouteVideo(VideoPlayer player, GameObject host)
        {
            if (player == null) return;
            var holder = host.transform.Find("CutsceneAudio");
            if (holder == null)
            {
                holder = new GameObject("CutsceneAudio").transform;
                holder.SetParent(host.transform, false);
            }
            var source = holder.GetComponent<AudioSource>();
            if (source == null) source = holder.gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            Route(source, AudioCategory.Voice);
            player.audioOutputMode = VideoAudioOutputMode.AudioSource;
            player.controlledAudioTrackCount = 1;
            player.EnableAudioTrack(0, true);
            player.SetTargetAudioSource(0, source);
        }

        private void OnEnable() => SceneManager.sceneLoaded += OnSceneLoaded;
        private void OnDisable() => SceneManager.sceneLoaded -= OnSceneLoaded;

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode) => scanTimer = 0f;

        private void Update()
        {
            scanTimer -= Time.unscaledDeltaTime;
            if (scanTimer > 0f) return;
            scanTimer = 1f;
            RouteUnassigned();
        }

        private static void RouteUnassigned()
        {
            if (!LoadMixer()) return;
            var sources = FindObjectsByType<AudioSource>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            bool any = false;
            foreach (var s in sources) if (s.outputAudioMixerGroup == null) { any = true; break; }
            if (!any) return;

            // the dialogue managers name their music and voice sources
            var music = new System.Collections.Generic.HashSet<AudioSource>();
            var voice = new System.Collections.Generic.HashSet<AudioSource>();
            foreach (var m in FindObjectsByType<MainQuestDialogueManager>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (m.bgmAudioSource != null) music.Add(m.bgmAudioSource);
                if (m.voiceAudioSource != null) voice.Add(m.voiceAudioSource);
            }
            foreach (var m in FindObjectsByType<DialogueManager>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (m.bgmAudioSource != null) music.Add(m.bgmAudioSource);
                if (m.voiceAudioSource != null) voice.Add(m.voiceAudioSource);
            }

            foreach (var s in sources)
            {
                if (s.outputAudioMixerGroup != null) continue;
                string n = s.gameObject.name.ToLowerInvariant();
                if (music.Contains(s) || n.Contains("music") || n.Contains("bgm") || n.Contains("ambience")) Route(s, AudioCategory.Music);
                else if (voice.Contains(s) || n.Contains("voice") || n.Contains("cutsceneaudio")) Route(s, AudioCategory.Voice);
                else Route(s, AudioCategory.Sfx);
            }
        }
    }
}
