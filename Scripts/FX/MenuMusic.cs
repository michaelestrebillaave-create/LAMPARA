using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using Lampara.Settings;

namespace Lampara.FX
{
    /// <summary>
    /// One music loop for the screens around the game (Auth Page and Lobby), carried from one to the other without
    /// a restart and faded out when a quest, the Tutorial, the story video or AR begins. The Main Menu keeps its
    /// video's own sound. Goes through the Music volume in Options.
    /// </summary>
    public class MenuMusic : MonoBehaviour
    {
        private const string ClipPath = "Audio/BGM/BGM_Menu";
        private const float Volume = 0.55f;
        private static readonly string[] MenuScenes = { "Auth Page", "LobbyScene", "Universal lobby" };

        private static MenuMusic instance;
        private AudioSource source;
        private Coroutine fade;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Init()
        {
            if (instance != null) return;
            var go = new GameObject("MenuMusic");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<MenuMusic>();
            instance.OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
        }

        private void Awake()
        {
            source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = true;
            source.spatialBlend = 0f;
            source.volume = 0f;
            source.ignoreListenerPause = false;
            GameAudio.Route(source, AudioCategory.Music);
        }

        private void OnEnable() => SceneManager.sceneLoaded += OnSceneLoaded;
        private void OnDisable() => SceneManager.sceneLoaded -= OnSceneLoaded;

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode != LoadSceneMode.Single) return;
            bool wanted = System.Array.IndexOf(MenuScenes, scene.name) >= 0;
            if (wanted)
            {
                if (source.clip == null) source.clip = Resources.Load<AudioClip>(ClipPath);
                if (source.clip == null) return;
                if (!source.isPlaying) source.Play();
                FadeTo(Volume, 1.6f);
            }
            else if (source.isPlaying)
            {
                FadeTo(0f, 0.8f);
            }
        }

        private void FadeTo(float target, float seconds)
        {
            if (fade != null) StopCoroutine(fade);
            fade = StartCoroutine(Fade(target, seconds));
        }

        private IEnumerator Fade(float target, float seconds)
        {
            float start = source.volume, t = 0f;
            while (t < seconds)
            {
                t += Mathf.Min(Time.unscaledDeltaTime, 0.1f);
                source.volume = Mathf.Lerp(start, target, t / seconds);
                yield return null;
            }
            source.volume = target;
            if (target <= 0f) source.Stop();
            fade = null;
        }
    }
}
