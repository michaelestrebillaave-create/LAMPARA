using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Video;
using Lampara.Quests;

/// <summary>
/// LAMPARA > Cutscenes > Refresh Library: fills Resources/Cutscenes/CutsceneLibrary from the files in
/// Game Assets/Cutscenes, by name:
///   MQ3_Opening.mp4                     the video
///   Sound/MQ3_Opening_Sound.wav         its levelled sound
///   Voice/MQ3_Opening_EN.wav / _ES.wav  the voice-overs (.wav, .mp3 or .ogg), starting at 0 s like the video
///   Subtitles/MQ3_Opening_EN.txt        English subtitles (.srt saved as .txt), timed to the English voice
///   Subtitles/MQ3_Opening_EN (Spanish VO).txt  the same text timed to the Spanish voice
///                                       (both written by Narration/v2/split_cutscene_vo.py --go)
///   Music/Cutscene_Theme.wav            the one music track under every cutscene, with a start time per cutscene
///                                       (ThemeStart below); without it the older mood-by-mood music is used
/// Vibration beats are only filled in where a slot has none, so changes made in the Inspector stay.
/// Also sets the sound and voice files to compressed (Vorbis) so they stay small in the APK. Safe to run again.
/// </summary>
public static class CutsceneLibraryMenu
{
    private const string LibraryPath = "Assets/Resources/Cutscenes/CutsceneLibrary.asset";
    private const string Folder = "Assets/Game Assets/Cutscenes";
    private const string BorderPath = "Assets/Game UI/Boards/ChatGPT Image May 24, 2026, 09_43_32 AM (1).png";

    // ONE theme under every cutscene ("Vesper in Manila", Music/Cutscene_Theme.wav), each starting at the part that
    // fits its mood: mystery 0:00, tension 0:20, lament 0:44, hopeful finale 1:10 (the game's Ending starts at 0:40 so
    // the major key arrives with "Wakas"). Seconds into the track.
    private const string ThemePath = Folder + "/Music/Cutscene_Theme";
    private static readonly Dictionary<string, float> ThemeStart = new Dictionary<string, float>
    {
        { "MQ1_Opening", 0f },  { "MQ1_Ending", 44f },
        { "MQ2_Opening", 8f },  { "MQ2_Ending", 14f },
        { "MQ3_Opening", 10f }, { "MQ3_Ending", 20f },
        { "MQ4_Opening", 52f }, { "MQ4_Ending", 0f },
        { "MQ5_Opening", 35f }, { "MQ5_Ending", 26f },
        { "MQ6_Opening", 32f }, { "MQ6_Ending", 46f },
        { "MQ7_Opening", 42f }, { "MQ7_Ending", 40f },
    };

    // the older mood-by-mood music (Resources/Audio/BGM), used only while the shared theme file is missing
    private static readonly Dictionary<string, string> Music = new Dictionary<string, string>
    {
        { "MQ1_Opening", "Assets/Resources/Audio/BGM/BGM_MQ1_SteamerTabo.wav" },
        { "MQ1_Ending", "Assets/Resources/Audio/BGM/BGM_Tutorial.wav" },
        { "MQ2_Opening", "Assets/Resources/Audio/BGM/BGM_MQ1_ForestGrave.wav" },
        { "MQ2_Ending", "Assets/Resources/Audio/BGM/BGM_MQ1_SteamerTabo.wav" },
        { "MQ3_Opening", "Assets/Resources/Audio/BGM/BGM_MQ1_ForestGrave.wav" },
        { "MQ3_Ending", "Assets/Resources/Audio/BGM/BGM_Tutorial.wav" },
        { "MQ4_Opening", "Assets/Resources/Audio/BGM/BGM_MQ1_GrandMansion.wav" },
        { "MQ4_Ending", "Assets/Resources/Audio/BGM/BGM_MQ1_ForestGrave.wav" },
        { "MQ5_Opening", "Assets/Resources/Audio/BGM/BGM_MQ1_ForestGrave.wav" },
        { "MQ5_Ending", "Assets/Resources/Audio/BGM/BGM_MQ1_ForestGrave.wav" },
        { "MQ6_Opening", "Assets/Resources/Audio/BGM/BGM_MQ1_ForestGrave.wav" },
        { "MQ6_Ending", "Assets/Resources/Audio/BGM/BGM_MQ1_SteamerTabo.wav" },
        { "MQ7_Opening", "Assets/Resources/Audio/BGM/BGM_MQ1_SteamerTabo.wav" },
        { "MQ7_Ending", "Assets/Game Assets/Prologue/Prologue Background Music.wav" },
    };

    // a light vibration on key moments (seconds into the video)
    private static readonly Dictionary<string, (float, Haptics.Pattern)[]> Beats = new Dictionary<string, (float, Haptics.Pattern)[]>
    {
        { "MQ1_Ending", new[] { (15.4f, Haptics.Pattern.Light) } },                                   // the jewel chest opens
        { "MQ2_Opening", new[] { (2.0f, Haptics.Pattern.Light) } },                                   // the arms crate
        { "MQ3_Ending", new[] { (4.9f, Haptics.Pattern.Medium) } },                                   // the Guardia burst in
        { "MQ4_Ending", new[] { (0.6f, Haptics.Pattern.Light) } },                                    // the lamp
        { "MQ5_Opening", new[] { (8.5f, Haptics.Pattern.Medium), (10.2f, Haptics.Pattern.Heavy) } },  // the throw, the splash
        { "MQ5_Ending", new[] { (0.5f, Haptics.Pattern.Medium), (1.4f, Haptics.Pattern.Medium) } },   // fists on the door
        { "MQ6_Opening", new[] { (4.4f, Haptics.Pattern.Light), (7.4f, Haptics.Pattern.Medium) } },   // the blade, the lid
        { "MQ6_Ending", new[] { (13.6f, Haptics.Pattern.Light), (14.3f, Haptics.Pattern.Light), (15.0f, Haptics.Pattern.Light) } }, // three knocks
        { "MQ7_Ending", new[] { (9.6f, Haptics.Pattern.Medium), (15.8f, Haptics.Pattern.Heavy) } },   // the push, the splash
    };

    [MenuItem("LAMPARA/Cutscenes/Refresh Library")]
    public static void RefreshMenu() => Debug.Log("[Cutscenes] " + Refresh());

    public static string Refresh()
    {
        var report = new StringBuilder();
        Directory.CreateDirectory("Assets/Resources/Cutscenes");
        foreach (var sub in new[] { "Sound", "Voice", "Subtitles" }) Directory.CreateDirectory(Path.Combine(Folder, sub));
        AssetDatabase.Refresh();

        var lib = AssetDatabase.LoadAssetAtPath<CutsceneLibrary>(LibraryPath);
        if (lib == null) { lib = ScriptableObject.CreateInstance<CutsceneLibrary>(); AssetDatabase.CreateAsset(lib, LibraryPath); report.AppendLine("created the library"); }
        if (lib.openings == null || lib.openings.Length != 7) System.Array.Resize(ref lib.openings, 7);
        if (lib.endings == null || lib.endings.Length != 7) System.Array.Resize(ref lib.endings, 7);
        if (lib.border == null) lib.border = AssetDatabase.LoadAssetAtPath<Sprite>(BorderPath);

        for (int mq = 1; mq <= 7; mq++)
            foreach (var kind in new[] { "Opening", "Ending" })
            {
                var list = kind == "Opening" ? lib.openings : lib.endings;
                var slot = list[mq - 1] ?? new CutsceneLibrary.Slot();
                list[mq - 1] = slot;
                string id = $"MQ{mq}_{kind}";
                slot.video = AssetDatabase.LoadAssetAtPath<VideoClip>($"{Folder}/{id}.mp4");
                slot.sound = Audio($"{Folder}/Sound/{id}_Sound");
                slot.voiceEnglish = Audio($"{Folder}/Voice/{id}_EN");
                slot.voiceSpanish = Audio($"{Folder}/Voice/{id}_ES");
                slot.voiceFilipino = Audio($"{Folder}/Voice/{id}_FIL");   // Fix_HB
                slot.subtitles = AssetDatabase.LoadAssetAtPath<TextAsset>($"{Folder}/Subtitles/{id}_EN.txt");
                slot.subtitlesSpanishVoice = AssetDatabase.LoadAssetAtPath<TextAsset>($"{Folder}/Subtitles/{id}_EN (Spanish VO).txt");
                slot.subtitlesFilipinoVoice = AssetDatabase.LoadAssetAtPath<TextAsset>($"{Folder}/Subtitles/{id}_EN (Filipino VO).txt");   // Fix_HB
                var theme = Audio(ThemePath);
                if (theme != null)
                {
                    slot.music = theme;
                    slot.musicStart = ThemeStart.TryGetValue(id, out var start) ? start : 0f;
                }
                else if (slot.music == null && Music.TryGetValue(id, out var m)) slot.music = AssetDatabase.LoadAssetAtPath<AudioClip>(m);
                if ((slot.beats == null || slot.beats.Length == 0) && Beats.TryGetValue(id, out var b))
                {
                    slot.beats = new CutsceneLibrary.Beat[b.Length];
                    for (int i = 0; i < b.Length; i++) slot.beats[i] = new CutsceneLibrary.Beat { time = b[i].Item1, pattern = b[i].Item2 };
                }
                report.AppendLine($"{id}: video={(slot.video ? "ok" : "MISSING")} sound={(slot.sound ? "ok" : "-")} voice EN={(slot.voiceEnglish ? "ok" : "-")} ES={(slot.voiceSpanish ? "ok" : "-")} FIL={(slot.voiceFilipino ? "ok" : "-")}/{(slot.subtitlesFilipinoVoice ? "ok" : "-")} subs={(slot.subtitles ? "ok" : "-")}/{(slot.subtitlesSpanishVoice ? "ok" : "-")} music={(slot.music ? slot.music.name + " from " + slot.musicStart + " s" : "-")} beats={slot.beats?.Length ?? 0}");
            }

        EditorUtility.SetDirty(lib);
        AssetDatabase.SaveAssets();
        return report.ToString();
    }

    /// <summary>An audio file by path without extension (.wav, .mp3 or .ogg), set to compressed (Vorbis) on import.</summary>
    private static AudioClip Audio(string pathNoExtension)
    {
        foreach (var ext in new[] { ".wav", ".mp3", ".ogg" })
        {
            string path = pathNoExtension + ext;
            if (!File.Exists(path)) continue;
            var importer = AssetImporter.GetAtPath(path) as AudioImporter;
            if (importer != null)
            {
                var s = importer.defaultSampleSettings;
                if (s.compressionFormat != AudioCompressionFormat.Vorbis || s.loadType != AudioClipLoadType.CompressedInMemory)
                {
                    s.compressionFormat = AudioCompressionFormat.Vorbis;
                    s.quality = 0.6f;
                    s.loadType = AudioClipLoadType.CompressedInMemory;
                    s.preloadAudioData = false;
                    importer.defaultSampleSettings = s;
                    importer.loadInBackground = true;
                    importer.SaveAndReimport();
                }
            }
            return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        }
        return null;
    }
}
