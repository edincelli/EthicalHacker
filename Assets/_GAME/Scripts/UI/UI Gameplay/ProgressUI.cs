using System.Text;
using TMPro;
using UnityEngine;

public class ProgressUI : UIScreen
{
    [SerializeField] private TextMeshProUGUI headerTMP;
    [SerializeField] private TextMeshProUGUI progressTMP;

    public override void Back() => ShowGameUI();

    public void ShowGameUI()
    {
        UIManager.Instance.ShowScreen("GameUI");
    }

    private void OnEnable()
    {
        if (Application.isPlaying == false)
            return;

        PrepareProgress();
    }

    private void PrepareProgress()
    {
        ScenarioData scenario = ScenarioManager.CurrentScenario;
        if (headerTMP != null)
            headerTMP.text = scenario != null ? scenario.name : "Unit progress";

        if (progressTMP == null)
            return;

        if (scenario?.stages == null || ScenarioManager.Instance == null)
        {
            progressTMP.text = "No unit is currently active.";
            return;
        }

        int currentIndex = ScenarioManager.Instance.CurrentStageIndex;
        int activeHeaderIndex = -1;
        for (int i = 0; i < scenario.stages.Count && i <= currentIndex; i++)
        {
            if (scenario.stages[i] is ScenarioStageHeaderData)
                activeHeaderIndex = i;
        }

        bool completed = currentIndex >= scenario.stages.Count;
        var text = new StringBuilder();
        int topicCount = 0;
        for (int i = 0; i < scenario.stages.Count; i++)
        {
            if (scenario.stages[i] is not ScenarioStageHeaderData header)
                continue;

            topicCount++;
            bool isCurrent = !completed && i == activeHeaderIndex;
            bool isCompleted = completed || i < activeHeaderIndex;
            string status = isCompleted ? "Completed" : isCurrent ? "Current" : "Complete the previous section to unlock";
            string color = isCompleted ? "#79C99E" : isCurrent ? "#FFD479" : "#AAB3C2";
            string title = string.IsNullOrWhiteSpace(header.stageText) ? "Untitled topic" : header.stageText;

            if (text.Length > 0)
                text.Append("\n\n");

            text.Append("<color=").Append(color).Append('>');
            if (isCurrent)
                text.Append("<b>");
            text.Append("<uppercase>").Append(title)
                .Append("</uppercase>\n<size=80%>").Append(status).Append("</size>");
            if (isCurrent)
                text.Append("</b>");
            text.Append("</color>");
        }

        progressTMP.text = topicCount > 0 ? text.ToString() : "This unit has no topic headers yet.";
    }
}
