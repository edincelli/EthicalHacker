using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class SaveInfo
{
    public const int CurrentFormatVersion = 1;
    public int formatVersion = CurrentFormatVersion;
    public ScenarioData scenarioSnapshot;
    public bool scenarioCompleted;
    public bool currentStageResolved;
    public List<GameHistoryEvent> history = new List<GameHistoryEvent>();
    public string slotId;
    public string scenarioName;
    public string saveDateTime;

    public string sourceTypeName;
    public string sourceBaseUrl;
    public string sourceContentPackId;
    public string sourceScenarioId;

    public int statMoney;
    public int statHonor;
    public int statLegend;
    public List<MoneyTransaction> moneyHistory = new List<MoneyTransaction>();

    [Serializable]
    public class MoneyTransaction
    {
        public string timestampUtc;
        public int amount;
        public string activity;
        public string description;
    }

    public List<QuestionProgress> questionProgress = new List<QuestionProgress>();

    [Serializable]
    public class QuestionProgress
    {
        public string stageId;
        public List<int> incorrectAnswers = new List<int>();
        public bool rewardClaimed;
    }

    public int stageIndex;
    public string stageId;

    public List<string> unlockedSkills = new List<string>();
    public List<DecisionInfo> decisions = new List<DecisionInfo>();
    public List<PointOfInterestDecisionInfo> pointOfInterestDecisions = new List<PointOfInterestDecisionInfo>();

    [Newtonsoft.Json.JsonIgnore]
    public int ProgressPercent
    {
        get
        {
            int totalStages = scenarioSnapshot != null ? scenarioSnapshot.stages.Count : 0;

            int currentStage = stageIndex + 1;
            currentStage = Mathf.Clamp(currentStage, 0, totalStages);

            int progressPercent = totalStages > 0
                ? Mathf.FloorToInt((currentStage / (float)totalStages) * 100f)
                : 0;

            return progressPercent;
        }
    }


    [Serializable]
    public class DecisionInfo
    {
        public string stageId;
        public string stageText;
        public int optionIndex;
        public int optionsCount;
        public string optionText;

        public string FullText => $"{stageText}\n\n{optionText}";
    }

    [Serializable]
    public class PointOfInterestDecisionInfo
    {
        public string poiId;
        public string title;
        public string description;
        public int optionIndex;
        public int optionsCount;
        public string optionText;
    }
}
