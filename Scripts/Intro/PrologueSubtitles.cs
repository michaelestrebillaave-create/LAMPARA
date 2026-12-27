using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

/// <summary>
/// Reads SRT subtitles (the usual "1 / 00:00:01,000 --> 00:00:03,500 / text" blocks) for the prologue and
/// says which line is on screen at a given time. The files live in Game Assets/Prologue as .txt so Unity
/// reads them as text; an .srt exported again can simply be renamed and dropped over them.
/// </summary>
public static class PrologueSubtitles
{
    public struct Cue
    {
        public float start, end;
        public string text;
    }

    private static readonly Regex Timing = new Regex(
        @"(\d+):(\d+):(\d+)[,.](\d+)\s*-->\s*(\d+):(\d+):(\d+)[,.](\d+)", RegexOptions.Compiled);

    /// <summary>All cues in time order (the file order does not matter). Empty or broken blocks are skipped.</summary>
    public static List<Cue> Parse(string srt)
    {
        var cues = new List<Cue>();
        if (string.IsNullOrEmpty(srt)) return cues;
        var blocks = srt.Replace("\r", "").TrimStart('﻿').Split(new[] { "\n\n" }, System.StringSplitOptions.RemoveEmptyEntries);
        foreach (var block in blocks)
        {
            var lines = block.Trim('\n').Split('\n');
            int timingLine = -1;
            Match m = null;
            for (int i = 0; i < lines.Length && i < 3; i++)
            {
                m = Timing.Match(lines[i]);
                if (m.Success) { timingLine = i; break; }
            }
            if (timingLine < 0) continue;
            var text = new List<string>();
            for (int i = timingLine + 1; i < lines.Length; i++)
                if (lines[i].Trim().Length > 0) text.Add(lines[i].Trim());
            if (text.Count == 0) continue;
            float start = Seconds(m, 1), end = Seconds(m, 5);
            if (end - start < 0.1f) continue;   // a flash nobody could read
            cues.Add(new Cue { start = start, end = end, text = string.Join(" ", text) });
        }
        cues.Sort((a, b) => a.start.CompareTo(b.start));
        return cues;
    }

    private static float Seconds(Match m, int g)
    {
        int h = int.Parse(m.Groups[g].Value, CultureInfo.InvariantCulture);
        int min = int.Parse(m.Groups[g + 1].Value, CultureInfo.InvariantCulture);
        int s = int.Parse(m.Groups[g + 2].Value, CultureInfo.InvariantCulture);
        string msText = m.Groups[g + 3].Value;
        float ms = int.Parse(msText, CultureInfo.InvariantCulture) / UnityEngine.Mathf.Pow(10f, msText.Length);
        return h * 3600f + min * 60f + s + ms;
    }

    /// <summary>
    /// Index of the cue showing at <paramref name="time"/>, or -1. A line stays up a moment past its end
    /// (<paramref name="hold"/>) unless the next one starts first, so short gaps do not blink.
    /// </summary>
    public static int IndexAt(List<Cue> cues, float time, float hold = 0.4f)
    {
        for (int i = cues.Count - 1; i >= 0; i--)
        {
            if (time < cues[i].start) continue;
            float until = cues[i].end + hold;
            if (i + 1 < cues.Count) until = System.Math.Min(until, cues[i + 1].start);
            return time < until ? i : -1;
        }
        return -1;
    }
}
