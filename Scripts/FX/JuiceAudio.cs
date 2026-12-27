using UnityEngine;
using Lampara.Settings;

namespace Lampara.FX
{
    /// <summary>
    /// Plays the feedback sounds (JuiceSfx and any clip) through the SFX volume, from anywhere, even while the
    /// game is paused (Game Over, the pause menu). One small pool of sources that lives across scenes.
    /// </summary>
    public class JuiceAudio : MonoBehaviour
    {
        private static JuiceAudio instance;
        private AudioSource[] sources;
        private int next;

        public static void Play(AudioClip clip, float volume = 1f, float pitch = 1f)
        {
            if (clip == null) return;
            if (instance == null)
            {
                var go = new GameObject("JuiceAudio");
                DontDestroyOnLoad(go);
                instance = go.AddComponent<JuiceAudio>();
            }
            var s = instance.sources[instance.next];
            instance.next = (instance.next + 1) % instance.sources.Length;
            s.pitch = pitch;
            s.PlayOneShot(clip, volume);
        }

        private void Awake()
        {
            sources = new AudioSource[4];
            for (int i = 0; i < sources.Length; i++)
            {
                var s = gameObject.AddComponent<AudioSource>();
                s.playOnAwake = false;
                s.spatialBlend = 0f;
                s.ignoreListenerPause = true;
                GameAudio.Route(s, AudioCategory.Sfx);
                sources[i] = s;
            }
        }
    }
}
