using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class ScenarioManager : MonoBehaviour
{
    private int currentStageIndex;
    private readonly Dictionary<ScenarioStageMapInteractionData, MapInteractionMarker> storyMarkers = new Dictionary<ScenarioStageMapInteractionData, MapInteractionMarker>();
    private readonly Dictionary<MapInteractionMarker, ScenarioPointOfInterestData> pointOfInterestMarkers = new Dictionary<MapInteractionMarker, ScenarioPointOfInterestData>();
    private readonly List<ScenarioPointOfInterestData> pendingPointsOfInterest = new List<ScenarioPointOfInterestData>();
    private MapInteractionMarker activePointOfInterestMarker;

    public static ScenarioManager Instance { get; private set; }
    public static ScenarioData CurrentScenario { get; private set; }
    public static ScenarioStageData CurrentStage { get; private set; }
    public static SaveInfo SaveInfo => SaveLoad.CurrentSaveInfo;
    public int CurrentStageIndex => currentStageIndex;

    public static void SetCurrentScenario(ScenarioData scenario)
    {
        CurrentScenario = scenario;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(Instance);
            return;
        }

        Instance = this;
    }

    private void OnDestroy()
    {
        ClearStoryMarkers();
        if(Instance == this)
        {
            Instance = null;
            CurrentStage = null;
            CurrentScenario = null;
        }
    }

    private void Start()
    {
        if (CurrentScenario != null)
            SetupScenario();
        else
            StartCoroutine(AutoLoadBaseScenario());
    }

    private void SetupScenario()
    {
        if(CurrentScenario.stages.Count == 0)
        {
            Debug.LogError("Scenario has no stages defined");
            return;
        }

        CurrentScenario = SaveInfo.scenarioSnapshot;
        currentStageIndex = SaveInfo.stageIndex;
        if (currentStageIndex < 0)
        {
            currentStageIndex = 0;
            EnterStage();
            SaveLoad.SaveCurrentGame();
        }
        else CurrentStage = SaveInfo.scenarioCompleted ? null : CurrentScenario.stages[currentStageIndex];
        SetupStoryMarkers();
        GameUI.Instance.RestoreHistory();
        SetupPointsOfInterest();
        if (SaveLoad.CurrentSaveRecovered)
            SaveLoad.ShowError("Save recovered", "The last valid backup was restored. Your latest actions may be missing.");
    }

    private void EnterStage()
    {
        CurrentStage = CurrentScenario.stages[currentStageIndex];
        SaveInfo.stageIndex = currentStageIndex;
        SaveInfo.stageId = CurrentStage.id;
        SaveInfo.currentStageResolved = false;
        if (CurrentStage is ScenarioStageUnlockSkillData unlock && SaveInfo.unlockedSkills.Contains(unlock.skillId))
            SaveInfo.currentStageResolved = true;
        GameHistory.Record(SaveInfo, GameHistoryKind.StageEntered, CurrentStage.id);
    }

    public void SetupNextStage()
    {
        AdvanceStage(false);
    }

    private void AdvanceStage(bool skipRequirements)
    {
        if (SaveInfo.scenarioCompleted || CurrentStage == null) return;
        bool requiresOutcome = CurrentStage.stageType == ScenarioStageData.STAGE_TYPE.QUESTION ||
            CurrentStage.stageType == ScenarioStageData.STAGE_TYPE.DECISION ||
            CurrentStage.stageType == ScenarioStageData.STAGE_TYPE.UNLOCK_SKILL ||
            CurrentStage.stageType == ScenarioStageData.STAGE_TYPE.MAP_INTERACTION;
        if (!skipRequirements && requiresOutcome && !SaveInfo.currentStageResolved) return;
        GameHistory.Record(SaveInfo, GameHistoryKind.StageCompleted, CurrentStage.id);
        SaveInfo.currentStageResolved = true;
        if (currentStageIndex + 1 >= CurrentScenario.stages.Count)
        {
            SaveInfo.scenarioCompleted = true;
            CurrentStage = null;
        }
        else
        {
            currentStageIndex++;
            EnterStage();
        }
        SaveLoad.SaveCurrentGame();
        RefreshStoryMarkers();
        GameUI.Instance.RefreshHistory();
        TryShowPointsOfInterest();
    }

    public MapInteractionMarker GetStoryMarker(ScenarioStageMapInteractionData stage)
    {
        return storyMarkers.TryGetValue(stage, out MapInteractionMarker marker) ? marker : null;
    }

    private void SetupStoryMarkers()
    {
        ClearStoryMarkers();
        if (PlaceOnGlobe.Instance == null)
        {
            Debug.LogWarning("Story markers cannot be placed without PlaceOnGlobe.");
            return;
        }

        foreach (ScenarioStageData stage in CurrentScenario.stages)
        {
            if (stage is not ScenarioStageMapInteractionData mapStage)
                continue;

            GameObject markerObject = PlaceOnGlobe.Instance.PlaceAndReturn(null, mapStage.latitude, mapStage.longitude);
            if (markerObject == null)
                continue;

            MapInteractionMarker marker = markerObject.GetComponent<MapInteractionMarker>();
            if (marker == null)
                marker = markerObject.AddComponent<MapInteractionMarker>();
            marker.ApplyMarkerType(true);
            storyMarkers.Add(mapStage, marker);
        }
        RefreshStoryMarkers();
    }

    private void RefreshStoryMarkers()
    {
        for (int i = 0; i < CurrentScenario.stages.Count; i++)
        {
            if (CurrentScenario.stages[i] is not ScenarioStageMapInteractionData stage)
                continue;
            MapInteractionMarker marker = GetStoryMarker(stage);
            if (marker == null)
                continue;

            bool completed = SaveInfo.scenarioCompleted || i < currentStageIndex
                || (i == currentStageIndex && SaveInfo.currentStageResolved);
            marker.SetStoryState(i == currentStageIndex && !completed, completed);
        }
    }

    private void ClearStoryMarkers()
    {
        foreach (MapInteractionMarker marker in storyMarkers.Values)
        {
            if (marker != null)
                Destroy(marker.gameObject);
        }
        storyMarkers.Clear();
    }

    private IEnumerator AutoLoadBaseScenario()
    {
//#if UNITY_EDITOR
//        string contentPackId = "TestContent";
//#else
        string contentPackId = "BaseContent";
//#endif

        yield return ContentManager.LoadContentPack(ContentPack.ContentSourceType.LocalContent, contentPackId, (contentPack) =>
        {
            if (contentPack.ScenarioDatas.Count > 0)
            {
                CurrentScenario = contentPack.ScenarioDatas[0];
                if (SaveLoad.CreateNewSave("AutoSave", contentPack, CurrentScenario)) SetupScenario();
            }
            else
            {
                Debug.LogError("No scenarios found in content pack");
            }
        });
    }

    private void SetupPointsOfInterest()
    {
        ClearPointsOfInterest();
        pendingPointsOfInterest.Clear();

        if (CurrentScenario == null || CurrentScenario.pointsOfInterest == null || CurrentScenario.pointsOfInterest.Count == 0)
            return;

        for (int i = 0; i < CurrentScenario.pointsOfInterest.Count; i++)
        {
            ScenarioPointOfInterestData poiData = CurrentScenario.pointsOfInterest[i];
            if (poiData == null)
                continue;

            pendingPointsOfInterest.Add(poiData);
        }

        TryShowPointsOfInterest();
    }

    private void HandlePointOfInterestClicked(MapInteractionMarker marker)
    {
        if (marker == null || activePointOfInterestMarker != null)
            return;

        if (!pointOfInterestMarkers.TryGetValue(marker, out ScenarioPointOfInterestData poiData))
            return;

        activePointOfInterestMarker = marker;
        SaveInfo.PointOfInterestDecisionInfo completedInfo = GetPointOfInterestDecision(poiData.id);
        if (completedInfo != null)
        {
            ShowCompletedPointOfInterest(poiData, completedInfo);
            return;
        }

        ShowPointOfInterest(poiData);
    }

    private void ShowPointOfInterest(ScenarioPointOfInterestData poiData)
    {
        if (poiData == null)
            return;

        ContentUI.SetupContentUI(poiData.title, poiData.description);

        if (poiData.decisions != null && poiData.decisions.Count > 0)
        {
            for (int i = 0; i < poiData.decisions.Count; i++)
            {
                int optionIndex = i;
                ScenarioPointOfInterestData.DecisionOption option = poiData.decisions[i];
                string optionText = option.optionText;
                ButtonImproved optionButton = ContentUI.AddButton(StatisticsPresentation.WithImpact(
                    optionText, option.moneyReward, option.honorReward, option.legendReward));
                optionButton.OnClick.AddListener(() => HandlePointOfInterestDecision(poiData, optionIndex, optionText));
            }
        }
        else
        {
            ButtonImproved continueButton = ContentUI.AddButton(StatisticsPresentation.WithImpact(
                "Continue", poiData.moneyReward, poiData.honorReward, poiData.legendReward));
            continueButton.OnClick.AddListener(() => HandlePointOfInterestClosed(poiData));
        }
    }

    private void HandlePointOfInterestDecision(ScenarioPointOfInterestData poiData, int optionIndex, string optionText)
    {
        if (poiData == null || poiData.decisions == null)
            return;

        if (optionIndex < 0 || optionIndex >= poiData.decisions.Count)
            return;

        if (GetPointOfInterestDecision(poiData.id) != null)
            return;

        SavePointOfInterestDecision(poiData, optionIndex, optionText);

        ScenarioPointOfInterestData.DecisionOption option = poiData.decisions[optionIndex];
        AddStats(option.moneyReward, option.honorReward, option.legendReward, "Point of interest decision", $"{poiData.title}: {option.optionText}");
        GameHistory.Record(SaveInfo, GameHistoryKind.PointOfInterestCompleted, poiData.id, optionIndex,
            option.moneyReward, option.honorReward, option.legendReward);

        SaveLoad.SaveCurrentGame();
        ClosePointOfInterest(poiData);
    }

    private void HandlePointOfInterestClosed(ScenarioPointOfInterestData poiData)
    {
        if (poiData == null)
            return;

        if (GetPointOfInterestDecision(poiData.id) != null)
            return;

        SavePointOfInterestCompletion(poiData);
        AddStats(poiData.moneyReward, poiData.honorReward, poiData.legendReward, "Point of interest", poiData.title);
        GameHistory.Record(SaveInfo, GameHistoryKind.PointOfInterestCompleted, poiData.id, -1,
            poiData.moneyReward, poiData.honorReward, poiData.legendReward);
        SaveLoad.SaveCurrentGame();
        ClosePointOfInterest(poiData);
    }

    private void ClosePointOfInterest(ScenarioPointOfInterestData poiData)
    {
        GameUI.Instance.RefreshHistory();
        if (activePointOfInterestMarker != null)
        {
            activePointOfInterestMarker.SetPulseEnabled(false);
            activePointOfInterestMarker.transform.localScale = Vector3.one * 0.5f;
            activePointOfInterestMarker.SetColor(new Color(0.5f, 0.8f, 1f, 0.5f)); // Light blue, semi-transparent

            activePointOfInterestMarker = null;
        }

        UIManager.Instance.ShowScreen("GameUI");
    }

    private void ClosePointOfInterestInfo()
    {
        activePointOfInterestMarker = null;
        UIManager.Instance.ShowScreen("GameUI");
    }

    private void RemovePointOfInterest(MapInteractionMarker marker)
    {
        if (marker == null)
            return;

        pointOfInterestMarkers.Remove(marker);
        marker.Remove();
    }

    private void ClearPointsOfInterest()
    {
        if (pointOfInterestMarkers.Count == 0)
            return;

        foreach (var marker in pointOfInterestMarkers.Keys)
        {
            if (marker != null)
                Destroy(marker.gameObject);
        }

        pointOfInterestMarkers.Clear();
        activePointOfInterestMarker = null;
    }

    private void TryShowPointsOfInterest()
    {
        if (pendingPointsOfInterest.Count == 0)
            return;

        if (PlaceOnGlobe.Instance == null)
        {
            Debug.LogWarning("Point of interest markers cannot be placed without PlaceOnGlobe.");
            return;
        }

        int progressPercent = GetScenarioProgressPercent();
        for (int i = pendingPointsOfInterest.Count - 1; i >= 0; i--)
        {
            ScenarioPointOfInterestData poiData = pendingPointsOfInterest[i];
            if (poiData == null)
            {
                pendingPointsOfInterest.RemoveAt(i);
                continue;
            }

            if (!CanShowPointOfInterest(poiData, progressPercent))
                continue;

            if (CreatePointOfInterestMarker(poiData))
            {
                NotificationElementUI.Instance.ShowNotification("A new interaction is available on the globe.");
                pendingPointsOfInterest.RemoveAt(i);
            }
        }
    }

    private bool CreatePointOfInterestMarker(ScenarioPointOfInterestData poiData)
    {
        GameObject markerObject = PlaceOnGlobe.Instance.PlaceAndReturn(null, poiData.latitude, poiData.longitude);
        if (markerObject == null)
            return false;

        MapInteractionMarker marker = markerObject.GetComponent<MapInteractionMarker>();
        if (marker == null)
            marker = markerObject.AddComponent<MapInteractionMarker>();

        SaveInfo.PointOfInterestDecisionInfo completedInfo = GetPointOfInterestDecision(poiData.id);

        marker.SetRemoveOnClick(false);
        marker.ApplyMarkerType(false);
        if (completedInfo != null)
        {
            marker.SetPulseEnabled(false);
            marker.transform.localScale = Vector3.one * 0.5f;
            marker.SetColor(new Color(0.5f, 0.8f, 1f, 0.5f)); // Light blue, semi-transparent
        }
        marker.OnClicked.RemoveAllListeners();
        marker.OnClicked.AddListener(() => HandlePointOfInterestClicked(marker));

        pointOfInterestMarkers[marker] = poiData;
        return true;
    }

    private bool CanShowPointOfInterest(ScenarioPointOfInterestData poiData, int progressPercent)
    {
        if (poiData == null)
            return false;

        int requiredPercent = Mathf.Clamp(poiData.showAtProgressPercent, 0, 100);
        return progressPercent >= requiredPercent;
    }

    private int GetScenarioProgressPercent()
    {
        int totalStages = CurrentScenario != null ? CurrentScenario.stages.Count : 0;
        if (totalStages <= 0)
            return 0;

        int currentStage = Mathf.Clamp(currentStageIndex + 1, 0, totalStages);
        return Mathf.FloorToInt((currentStage / (float)totalStages) * 100f);
    }

    private void SavePointOfInterestDecision(ScenarioPointOfInterestData poiData, int optionIndex, string optionText)
    {
        if (poiData == null || SaveLoad.CurrentSaveInfo == null)
            return;

        if (SaveLoad.CurrentSaveInfo.pointOfInterestDecisions == null)
            SaveLoad.CurrentSaveInfo.pointOfInterestDecisions = new List<SaveInfo.PointOfInterestDecisionInfo>();

        if (GetPointOfInterestDecision(poiData.id) != null)
            return;

        SaveInfo.PointOfInterestDecisionInfo decisionInfo = new SaveInfo.PointOfInterestDecisionInfo
        {
            poiId = poiData.id,
            title = poiData.title,
            description = poiData.description,
            optionIndex = optionIndex,
            optionsCount = poiData.decisions != null ? poiData.decisions.Count : 0,
            optionText = optionText
        };

        SaveLoad.CurrentSaveInfo.pointOfInterestDecisions.Add(decisionInfo);
    }

    private void SavePointOfInterestCompletion(ScenarioPointOfInterestData poiData)
    {
        if (poiData == null || SaveLoad.CurrentSaveInfo == null)
            return;

        if (SaveLoad.CurrentSaveInfo.pointOfInterestDecisions == null)
            SaveLoad.CurrentSaveInfo.pointOfInterestDecisions = new List<SaveInfo.PointOfInterestDecisionInfo>();

        if (GetPointOfInterestDecision(poiData.id) != null)
            return;

        SaveInfo.PointOfInterestDecisionInfo decisionInfo = new SaveInfo.PointOfInterestDecisionInfo
        {
            poiId = poiData.id,
            title = poiData.title,
            description = poiData.description,
            optionIndex = -1,
            optionsCount = poiData.decisions != null ? poiData.decisions.Count : 0,
            optionText = string.Empty
        };

        SaveLoad.CurrentSaveInfo.pointOfInterestDecisions.Add(decisionInfo);
    }

    private SaveInfo.PointOfInterestDecisionInfo GetPointOfInterestDecision(string poiId)
    {
        if (string.IsNullOrEmpty(poiId) || SaveLoad.CurrentSaveInfo == null)
            return null;

        List<SaveInfo.PointOfInterestDecisionInfo> decisions = SaveLoad.CurrentSaveInfo.pointOfInterestDecisions;
        if (decisions == null)
            return null;

        for (int i = 0; i < decisions.Count; i++)
        {
            if (decisions[i] != null && decisions[i].poiId == poiId)
                return decisions[i];
        }

        return null;
    }

    private void ShowCompletedPointOfInterest(ScenarioPointOfInterestData poiData, SaveInfo.PointOfInterestDecisionInfo info)
    {
        if (poiData == null)
            return;

        string title = string.IsNullOrWhiteSpace(poiData.title) ? "Point of Interest" : poiData.title;

        string description = string.Empty;
        if (!string.IsNullOrWhiteSpace(poiData.description))
        {
            description += poiData.description + "\n\n";
        }

        if (info != null && !string.IsNullOrWhiteSpace(info.optionText))
        {
            description += $"You have completed this activity and selected: {info.optionText}";
        }
        else
        {
            description += "You have completed this activity.";
        }

        ContentUI.SetupContentUI(title, description);
        ButtonImproved okButton = ContentUI.AddButton("OK");
        okButton.OnClick.AddListener(ClosePointOfInterestInfo);
    }

    private void AddStats(int moneyDelta, int honorDelta, int legendDelta, string activity, string description)
    {
        if (SaveInfo == null)
            return;

        SaveLoad.ChangeMoney(moneyDelta, activity, description);
        SaveInfo.statHonor += honorDelta;
        SaveInfo.statLegend += legendDelta;
        SaveLoad.NotifyStatsChanged();
    }

#if UNITY_EDITOR
    [ContextMenu("Unlock All Points Of Interest")]
    private void ForceShowAllPOIs()
    {
        if (PlaceOnGlobe.Instance == null)
        {
            Debug.LogWarning("Point of interest markers cannot be placed without PlaceOnGlobe.");
            return;
        }

        for (int i = pendingPointsOfInterest.Count - 1; i >= 0; i--)
        {
            ScenarioPointOfInterestData poiData = pendingPointsOfInterest[i];
            if (poiData == null)
            {
                pendingPointsOfInterest.RemoveAt(i);
                continue;
            }

            if (CreatePointOfInterestMarker(poiData))
            {
                NotificationElementUI.Instance.ShowNotification("A new interaction is available on the globe.");
                pendingPointsOfInterest.RemoveAt(i);
            }
        }
    }
#endif
}
