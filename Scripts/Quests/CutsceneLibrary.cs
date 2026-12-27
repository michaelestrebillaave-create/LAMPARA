using UnityEngine;
using UnityEngine.Video;

namespace Lampara.Quests
{
    /// <summary>
    /// The main-quest cutscenes: an Opening (when a main quest starts at its first sub-quest, before the title
    /// card) and an Ending (after its last sub-quest, before the completion panel) for MQ1–MQ7, plus the gold
    /// screen border drawn over them. Lives at Resources/Cutscenes/CutsceneLibrary; the files are in
    /// Game Assets/Cutscenes. LAMPARA > Cutscenes > Refresh Library fills the slots from the file names
    /// (MQ3_Opening.mp4, Sound/MQ3_Opening_Sound.wav, Voice/MQ3_Opening_EN.wav and _ES, Subtitles/MQ3_Opening_EN.txt
    /// and Subtitles/MQ3_Opening_EN (Spanish VO).txt).
    /// An empty video plays nothing; any other empty field is simply left out.
    /// </summary>
    [CreateAssetMenu(menuName = "LAMPARA/Cutscene Library", fileName = "CutsceneLibrary")]
    public class CutsceneLibrary : ScriptableObject
    {
        [System.Serializable]
        public class Slot
        {
            public VideoClip video;
            [Tooltip("The video's own sound, levelled. Empty = the sound inside the video, as it is.")]
            public AudioClip sound;
            [Tooltip("Voice-over, starting at 0 s like the video. Empty = none.")]
            public AudioClip voiceEnglish;
            public AudioClip voiceSpanish;
            [Tooltip("Fix_HB: the Filipino voice-over. Empty = the English one is used for Filipino.")]
            public AudioClip voiceFilipino;
            [Tooltip("English subtitles (.srt saved as .txt), timed to the English voice, shown while a voice-over plays.")]
            public TextAsset subtitles;
            [Tooltip("The same English subtitles timed to the Spanish voice. Empty = the English-voice timing.")]
            public TextAsset subtitlesSpanishVoice;
            [Tooltip("Fix_HB: the same English subtitles timed to the Filipino voice.")]
            public TextAsset subtitlesFilipinoVoice;
            [Tooltip("Music under the cutscene. Empty = none.")]
            public AudioClip music;
            [Tooltip("Where in the music track this cutscene starts, in seconds. All cutscenes share one theme " +
                     "('Vesper in Manila'); each starts at the part that fits its mood.")]
            public float musicStart;
            [Tooltip("Vibrations at key moments (seconds into the video).")]
            public Beat[] beats = new Beat[0];
        }

        [System.Serializable]
        public struct Beat
        {
            public float time;
            public Haptics.Pattern pattern;
        }

        [Tooltip("Element 0 = MQ1 … element 6 = MQ7.")]
        public Slot[] openings = new Slot[7];
        [Tooltip("Element 0 = MQ1 … element 6 = MQ7 (MQ7's is the ending of the game).")]
        public Slot[] endings = new Slot[7];
        [Tooltip("Gold frame drawn over the video (the scenes' UniversalBG border).")]
        public Sprite border;

        private static CutsceneLibrary instance;

        public static CutsceneLibrary Instance =>
            instance != null ? instance : (instance = Resources.Load<CutsceneLibrary>("Cutscenes/CutsceneLibrary"));

        public Slot Opening(int mainQuest) => Pick(openings, mainQuest);
        public Slot Ending(int mainQuest) => Pick(endings, mainQuest);

        private static Slot Pick(Slot[] list, int mainQuest) =>
            list != null && mainQuest >= 1 && mainQuest <= list.Length ? list[mainQuest - 1] : null;
    }
}
