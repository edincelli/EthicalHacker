using System;
using System.Collections.Generic;
using System.Globalization;

public static class StatisticsPresentation
{
    private static readonly CultureInfo DisplayCulture = CultureInfo.GetCultureInfo("en-US");

    public static string Alignment(int honor)
    {
        if (honor == 0)
            return "Neutral";

        string label = honor < 0 ? "Black Hat" : "White Hat";
        long percent = Math.Min(100L, Math.Abs((long)honor));
        return $"{label} {percent}%";
    }

    public static string Number(int value) => value.ToString("N0", DisplayCulture);

    public static string Money(int value) =>
        $"{(value < 0 ? "-$" : "$")}{Math.Abs((long)value).ToString("N0", DisplayCulture)}";

    public static int QuestionReward(int originalReward, int wrongAnswers)
    {
        // Each mistake removes 20% of the original positive reward, never earned stats.
        int remainingPercent = 100 - Math.Min(5, Math.Max(0, wrongAnswers)) * 20;
        return originalReward > 0 ? (int)((long)originalReward * remainingPercent / 100) : originalReward;
    }

    public static string WithImpact(string text, int money, int honor, int experience)
    {
        var parts = new List<string>();
        if (money != 0)
            parts.Add($"Money: {(money > 0 ? "+" : "")}{Money(money)}");
        if (honor != 0)
            parts.Add($"Alignment: {Math.Abs((long)honor)} toward {(honor > 0 ? "White Hat" : "Black Hat")}");
        if (experience != 0)
            parts.Add($"Experience: {(experience > 0 ? "+" : "")}{Number(experience)}");

        string impact = parts.Count > 0 ? string.Join("  |  ", parts) : "No stat changes";
        return $"{text}\n<size=80%><color=#B8C7D9>{impact}</color></size>";
    }

    public static string QuestionImpact(string text, int money, int experience, int wrongAnswers)
    {
        string preview = WithImpact(text, QuestionReward(money, wrongAnswers), 0,
            QuestionReward(experience, wrongAnswers));
        return $"{preview}\n<size=75%>Each wrong: -20%</size>";
    }
}
