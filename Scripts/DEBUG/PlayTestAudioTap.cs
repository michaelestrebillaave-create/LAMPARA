#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>
/// Editor-only play-test tool (LAMPARA > Testing): records what the game actually plays (the AudioListener's
/// mix: cutscene voice, sound, music, SFX) so a test can check the result, not just the settings. Sits on the
/// AudioListener's GameObject; <see cref="Save"/> writes a 16-bit WAV.
/// </summary>
public class PlayTestAudioTap : MonoBehaviour
{
    // static: the recording survives the scene change that destroys this listener (the Splash hands over to the menu)
    private static readonly List<float> samples = new List<float>();
    private static readonly object gate = new object();
    private static int channels = 2, rate;
    public static bool Recording = true;

    private void Awake() { rate = AudioSettings.outputSampleRate; }

    /// <summary>Starts a new recording (clears what was recorded before).</summary>
    public static void Begin() { lock (gate) samples.Clear(); Recording = true; }

    private void OnAudioFilterRead(float[] data, int ch)
    {
        if (!Recording) return;
        channels = ch;
        lock (gate) samples.AddRange(data);
    }

    public static void Save(string path)
    {
        float[] copy;
        lock (gate) copy = samples.ToArray();
        using (var w = new BinaryWriter(File.Create(path)))
        {
            int bytes = copy.Length * 2;
            w.Write("RIFF".ToCharArray()); w.Write(36 + bytes); w.Write("WAVE".ToCharArray());
            w.Write("fmt ".ToCharArray()); w.Write(16); w.Write((short)1); w.Write((short)channels);
            w.Write(rate); w.Write(rate * channels * 2); w.Write((short)(channels * 2)); w.Write((short)16);
            w.Write("data".ToCharArray()); w.Write(bytes);
            foreach (float s in copy) w.Write((short)Mathf.Clamp(Mathf.RoundToInt(s * 32767f), -32768, 32767));
        }
    }
}
#endif
