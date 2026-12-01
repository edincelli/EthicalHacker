using System;
using System.Collections.Generic;
using System.Linq;

public enum GameHistoryKind
{
    StageEntered, StageCompleted, IncorrectAnswer, CorrectAnswer, DecisionSelected,
    SkillUnlocked, MapCompleted, PointOfInterestCompleted
}

[Serializable]
public sealed class GameHistoryEvent
{
    public long sequence;
    public string timestampUtc;
    public GameHistoryKind kind;
    public string targetId;
    public int optionIndex = -1;
    public int money;
    public int honor;
    public int legend;
}

/// <summary>Records outcomes only. Reading history never changes gameplay state.</summary>
public static class GameHistory
{
    public static bool Record(SaveInfo save, GameHistoryKind kind, string targetId,
        int optionIndex = -1, int money = 0, int honor = 0, int legend = 0)
    {
        if (save.history.Exists(e => e.kind == kind && e.targetId == targetId && e.optionIndex == optionIndex))
            return false;

        save.history.Add(new GameHistoryEvent
        {
            sequence = save.history.Count == 0 ? 1 : save.history[save.history.Count - 1].sequence + 1,
            timestampUtc = DateTime.UtcNow.ToString("O", System.Globalization.CultureInfo.InvariantCulture),
            kind = kind, targetId = targetId, optionIndex = optionIndex,
            money = money, honor = honor, legend = legend
        });
        return true;
    }

    public static List<GameHistoryEvent> Entries(SaveInfo save) => save.history
        .Where(e => e.kind == GameHistoryKind.StageEntered || e.kind == GameHistoryKind.PointOfInterestCompleted)
        .OrderBy(e => e.sequence).ToList();

    public static List<GameHistoryEvent> StageEvents(SaveInfo save, string stageId) => save.history
        .Where(e => e.targetId == stageId && e.kind != GameHistoryKind.PointOfInterestCompleted)
        .OrderBy(e => e.sequence).ToList();
}
