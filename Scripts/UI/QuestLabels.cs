using System.Text.RegularExpressions;

/// <summary>
/// One place that formats quest names for display, so every screen uses the same structure:
///   Main quest: "II: Power and Education"
///   Sub quest:  "II.3: The Class of Physics"
/// </summary>
public static class QuestLabels
{
    private static readonly int[] RomanValues = { 1000, 900, 500, 400, 100, 90, 50, 40, 10, 9, 5, 4, 1 };
    private static readonly string[] RomanSymbols = { "M", "CM", "D", "CD", "C", "XC", "L", "XL", "X", "IX", "V", "IV", "I" };

    /// <summary>1 → "I", 4 → "IV", 7 → "VII". Non-positive numbers fall back to plain digits.</summary>
    public static string ToRoman(int number)
    {
        if (number <= 0) return number.ToString();
        var sb = new System.Text.StringBuilder();
        for (int i = 0; i < RomanValues.Length; i++)
            while (number >= RomanValues[i]) { number -= RomanValues[i]; sb.Append(RomanSymbols[i]); }
        return sb.ToString();
    }

    /// <summary>"II.3" — the sub-quest indicator without a name.</summary>
    public static string SubQuestIndicator(int mainQuest, int subQuest) => $"{ToRoman(mainQuest)}.{subQuest}";

    /// <summary>"II: Power and Education". Strips an existing "MQ2:", "Main Quest 2:" or "Chapter II:" prefix.</summary>
    public static string MainQuest(int mainQuest, string name)
    {
        name = StripPrefix(name);
        return string.IsNullOrEmpty(name) ? ToRoman(mainQuest) : $"{ToRoman(mainQuest)}: {name}";
    }

    /// <summary>"II.3: The Class of Physics". Strips an existing "Sub Quest 3:" prefix.</summary>
    public static string SubQuest(int mainQuest, int subQuest, string name)
    {
        name = StripPrefix(name);
        string indicator = SubQuestIndicator(mainQuest, subQuest);
        return string.IsNullOrEmpty(name) ? indicator : $"{indicator}: {name}";
    }

    /// <summary>
    /// Rewrites authored completion messages into the same structure:
    ///   "Sub Quest 1: The Divided Steamer — Complete!"   → "I.1: The Divided Steamer — Complete!"
    ///   "Main Quest 1: The Mask of Simoun — Complete!"   → "I: The Mask of Simoun — Complete!"
    /// Messages without a recognised prefix are left as written.
    /// </summary>
    public static string CompletionMessage(string message, int mainQuest, int subQuest)
    {
        if (string.IsNullOrEmpty(message)) return message;

        var sub = Regex.Match(message, @"^\s*Sub\s*Quest\s*(\d+)\s*[:\-—]\s*", RegexOptions.IgnoreCase);
        if (sub.Success)
            return SubQuestIndicator(mainQuest, int.Parse(sub.Groups[1].Value)) + ": " + message.Substring(sub.Length);

        var main = Regex.Match(message, @"^\s*Main\s*Quest\s*(\d+)\s*[:\-—]\s*", RegexOptions.IgnoreCase);
        if (main.Success)
            return ToRoman(int.Parse(main.Groups[1].Value)) + ": " + message.Substring(main.Length);

        return message;
    }

    private static string StripPrefix(string name)
    {
        if (string.IsNullOrEmpty(name)) return name;
        return Regex.Replace(name.Trim(),
            @"^(MQ\s*\d+|Main\s*Quest\s*\d+|Sub\s*Quest\s*\d+|Chapter\s+[IVXLC\d]+|[IVXLC]+(\.\d+)?)\s*:\s*",
            "", RegexOptions.IgnoreCase);
    }
}
