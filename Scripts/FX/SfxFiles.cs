using System.Collections.Generic;
using UnityEngine;

namespace Lampara.FX
{
    /// <summary>
    /// Real sound-effect files (Fix_EK): <c>Resources/Audio/SFX/Game/&lt;name&gt;.wav</c>. Every sound the game used to make in code
    /// (JuiceSfx, AchievementSfx, GlossarySfx, SplashFX) first asks for its file here; when the file is missing the old code-made
    /// sound is used, so nothing goes silent.
    /// </summary>
    public static class SfxFiles
    {
        private const string Folder = "Audio/SFX/Game/";
        private static readonly Dictionary<string, AudioClip> cache = new Dictionary<string, AudioClip>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => cache.Clear();

        /// <summary>The clip with this file name, or null when there is none.</summary>
        public static AudioClip Get(string name)
        {
            if (cache.TryGetValue(name, out var clip) && clip != null) return clip;
            clip = Resources.Load<AudioClip>(Folder + name);
            if (clip != null) cache[name] = clip;   // a missing file is asked for again next time (cheap), so a file added later is found
            return clip;
        }

        /// <summary>One of several variations at random (the ones that exist), or null when none exists.</summary>
        public static AudioClip Pick(params string[] names)
        {
            AudioClip first = null;
            int found = 0;
            AudioClip chosen = null;
            foreach (var n in names)
            {
                var c = Get(n);
                if (c == null) continue;
                found++;
                if (first == null) first = c;
                if (Random.Range(0, found) == 0) chosen = c;   // reservoir pick: each existing variation equally likely
            }
            return chosen != null ? chosen : first;
        }
    }
}
