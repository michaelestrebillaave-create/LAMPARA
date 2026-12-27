using UnityEngine;
using Lampara.Settings;
using Lampara.FX;

namespace Lampara.Quests
{
    /// <summary>Owned stereo patrol/gust cues, routed through the player's SFX settings.</summary>
    public sealed class ARHuntAmbience
    {
        readonly GameObject root;
        readonly AudioSource steps, wind;
        bool paused;
        bool SourcesAvailable => root != null && steps != null && wind != null;
        public ARHuntAmbience(Transform parent)
        {
            root = new GameObject("ARHuntAmbience"); root.transform.SetParent(parent, false);
            steps = Source("Sfx_ARPatrolSteps"); wind = Source("Sfx_ARGust");
        }
        AudioSource Source(string name)
        {
            var source = root.AddComponent<AudioSource>();
            source.clip = SfxFiles.Get(name); source.playOnAwake = false; source.loop = true;
            source.spatialBlend = 0f; source.volume = 0f; source.ignoreListenerPause = false;
            GameAudio.Route(source, AudioCategory.Sfx); return source;
        }
        // Fix_GJ: withSteps = false when the visible guard carries his own 3D footsteps
        public void Patrol(ARHuntGames.Patrol patrol, bool withSteps = true)
        {
            if (!SourcesAvailable) return;
            Resume();
            bool near = withSteps && (patrol.Phase == ARHuntGames.PatrolPhase.Approaching || patrol.Phase == ARHuntGames.PatrolPhase.Passing);
            Play(steps, near, patrol.Phase == ARHuntGames.PatrolPhase.Passing ? 0.35f : 0.17f);
            steps.panStereo = patrol.Phase == ARHuntGames.PatrolPhase.Passing ? Mathf.Lerp(-0.75f, 0.75f, patrol.PassFraction) : -0.6f;
        }
        public void Wick(ARHuntGames.Wick wick)
        {
            if (!SourcesAvailable) return;
            Resume(); Play(wind, wick.Gust, wick.Shielded ? 0.1f : 0.22f);
            wind.panStereo = 0.4f;
        }
        static void Play(AudioSource source, bool on, float volume)
        {
            if (source == null) return;
            source.volume = on ? volume : 0f;
            if (on && source.clip != null && !source.isPlaying) source.Play();
            else if (!on && source.isPlaying) source.Stop();
        }
        void Resume() { if (!paused || !SourcesAvailable) return; paused = false; steps.UnPause(); wind.UnPause(); }
        public void Suspend() { if (paused || !SourcesAvailable) return; paused = true; steps.Pause(); wind.Pause(); }
        public void Dispose() { if (root != null) UnityEngine.Object.Destroy(root); }
    }
}
