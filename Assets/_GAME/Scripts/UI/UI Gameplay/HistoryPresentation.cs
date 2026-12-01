using System.Collections.Generic;
using System.Text;

public static class HistoryPresentation
{
    public static string StageText(ScenarioData scenario, ScenarioStageData stage, IEnumerable<GameHistoryEvent> events)
    {
        var text = new StringBuilder(stage.stageType == ScenarioStageData.STAGE_TYPE.HEADER
            ? $"<size=150%><b><uppercase>{stage.stageText}</uppercase></b></size>"
            : $"<b>{stage.characterName}</b>:\n{stage.stageText}");
        foreach (var entry in events)
        {
            string result = null;
            switch (entry.kind)
            {
                case GameHistoryKind.IncorrectAnswer:
                case GameHistoryKind.CorrectAnswer:
                    var question = (ScenarioStageQuestionData)stage;
                    bool correct = entry.kind == GameHistoryKind.CorrectAnswer;
                    string color = correct ? "#58CC71" : "#D96868";
                    result = $"<color={color}>{(correct ? "Correct" : "Incorrect")}: {question.answers[entry.optionIndex]}</color>";
                    if (!correct) result += "\n" + question.incorrectAnswerText;
                    break;
                case GameHistoryKind.DecisionSelected:
                    result = "Selected: " + ((ScenarioStageDecisionData)stage).options[entry.optionIndex].optionText;
                    break;
                case GameHistoryKind.SkillUnlocked:
                    var skill = scenario.skills.Find(s =>
                        s.id == ((ScenarioStageUnlockSkillData)stage).skillId);
                    result = "Unlocked skill: " + skill.name;
                    break;
                case GameHistoryKind.MapCompleted:
                    result = "Location reached";
                    break;
            }
            if (result == null) continue;
            if (entry.kind != GameHistoryKind.IncorrectAnswer && entry.kind != GameHistoryKind.MapCompleted)
                result = StatisticsPresentation.WithImpact(result, entry.money, entry.honor, entry.legend);
            text.Append("\n\n").Append(result);
        }
        return text.ToString();
    }

    public static string PointOfInterestText(ScenarioPointOfInterestData poi, GameHistoryEvent entry)
    {
        string result = entry.optionIndex < 0 ? "Activity completed" : "Selected: " + poi.decisions[entry.optionIndex].optionText;
        return $"<b>{poi.title}</b>\n{poi.description}\n\n" +
            StatisticsPresentation.WithImpact(result, entry.money, entry.honor, entry.legend);
    }
}
