using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

public class UIStageElement : MonoBehaviour
{
    [SerializeField] private TextPrinter textPrinter;
    [SerializeField] private GameObject npcImageParent;
    [SerializeField] private Image npcImage;
    [SerializeField] private GameObject resourcesButtonParent;
    [SerializeField] private ButtonImproved buttonContinue;

    [Space]
    [SerializeField] private Transform elementsParent;
    [SerializeField] private ButtonImproved buttonPrefab;

    private ScenarioStageData currentStageData;
    private ScenarioStageData.STAGE_TYPE stageType;

    private UnityAction onStageFinished;
    private readonly List<ButtonImproved> stageButtons = new List<ButtonImproved>();
    private string baseStageText;
    private SaveInfo.QuestionProgress questionProgress;
    private bool waitingForSkillUnlock;
    private string unlockSkillId;
    private MapInteractionMarker mapInteractionMarker;

    private SaveInfo CurrentSaveInfo => SaveLoad.CurrentSaveInfo;

    public ButtonImproved CreateHistoryButton(Transform parent, string label, UnityAction action)
    {
        var button = Instantiate(buttonPrefab, parent);
        button.ButtonText = label;
        button.OnClick.RemoveAllListeners();
        button.OnClick.AddListener(action);
        return button;
    }

    public void SetupHistory(string text, string characterSpriteId = null, ScenarioStageData stage = null)
    {
        currentStageData = stage;
        SetupResourcesButton();
        waitingForSkillUnlock = false;
        buttonContinue.gameObject.SetActive(false);
        ClearStageButtons();
        ClearMapInteraction();
        textPrinter.SetText(text);
        SetupNpcImage(characterSpriteId);
    }

    public void SetupStage(ScenarioStageData scenarioStageData)
    {
        buttonContinue.gameObject.SetActive(false);
        ClearStageButtons();
        ClearMapInteraction();
        waitingForSkillUnlock = false;
        unlockSkillId = null;

        questionProgress = null;
        currentStageData = scenarioStageData;
        SetupResourcesButton();
        stageType = currentStageData.stageType;

        if (stageType == ScenarioStageData.STAGE_TYPE.HEADER)
        {
            SetupNpcImage(null);
            textPrinter.SetText($"<size=150%><b><uppercase>{scenarioStageData.stageText}</uppercase></b></size>");
            ShowContinueButton();
            return;
        }

        baseStageText = $"<b>{scenarioStageData.characterName}</b>:\n{scenarioStageData.stageText}";

        switch (scenarioStageData.stageType)
        {
            case ScenarioStageData.STAGE_TYPE.DECISION:
                baseStageText += "\n\n<size=85%><color=#FFD479><b><uppercase>Ethical Dilemma</uppercase></b></color></size>";
                break;
            case ScenarioStageData.STAGE_TYPE.QUESTION:
                baseStageText += "\n\n<size=85%><color=#85D6CF><b><uppercase>Knowledge Check</uppercase></b></color></size>";
                break;
        }

        textPrinter.PrintText(baseStageText, TextPrintFinished);

        SetupNpcImage(scenarioStageData.characterSpriteId);
    }

    public void ContinueClick()
    {
        if (ScenarioManager.CurrentStage != currentStageData) return;
        if (stageType == ScenarioStageData.STAGE_TYPE.MAP_INTERACTION)
        {
            CurrentSaveInfo.currentStageResolved = true;
            GameHistory.Record(CurrentSaveInfo, GameHistoryKind.MapCompleted, currentStageData.id);
        }
        ScenarioManager.Instance.SetupNextStage();
        buttonContinue.gameObject.SetActive(false);
    }

    public void ResourcesClick()
    {
        var resource = ScenarioResources.Find(CurrentSaveInfo?.scenarioSnapshot, currentStageData?.resourceId);
        if (resource != null) ResourcesUI.Open(resource.id);
    }

    private void SetupResourcesButton()
    {
        if (resourcesButtonParent != null)
            resourcesButtonParent.SetActive(ScenarioResources.Find(CurrentSaveInfo?.scenarioSnapshot, currentStageData?.resourceId) != null);
    }

    private void Update()
    {
        if (waitingForSkillUnlock == false || string.IsNullOrEmpty(unlockSkillId))
            return;

        if (SkillManager.GetSkillStatus(unlockSkillId) == SkillManager.SkillStatus.Active)
        {
            waitingForSkillUnlock = false;
            ButtonImproved unlockButton = stageButtons.Count > 0 ? stageButtons[0] : null;
            if (unlockButton != null)
            {
                string unlockedSkillName = GetSkillName(unlockSkillId);
                if (string.IsNullOrEmpty(unlockedSkillName))
                    unlockedSkillName = unlockSkillId;

                unlockButton.ButtonText = $"Unlocked skill: {unlockedSkillName}";
                SetButtonDisabledColor(unlockButton, new Color(0f, 0f, 0f, 0.5f));
                unlockButton.ButtonComponent.interactable = false;
            }

            ShowContinueButton();
        }
    }

    private void TextPrintFinished()
    {
        switch (stageType)
        {
            case ScenarioStageData.STAGE_TYPE.DIALOGUE:
                ShowContinueButton();
                break;
            case ScenarioStageData.STAGE_TYPE.DECISION:
                SpawnDecisionButtons();
                GameUI.Instance.RequestScrollToBottom();
                break;
            case ScenarioStageData.STAGE_TYPE.QUESTION:
                SpawnAnswerButtons();
                GameUI.Instance.RequestScrollToBottom();
                break;
            case ScenarioStageData.STAGE_TYPE.UNLOCK_SKILL:
                SetupUnlockSkillStage();
                break;
            case ScenarioStageData.STAGE_TYPE.MAP_INTERACTION:
                SetupMapInteractionStage();
                break;
            default:
                ShowContinueButton();
                break;
        }
    }

    private void ShowContinueButton()
    {
        if (buttonContinue.gameObject.activeSelf)
            return;

        buttonContinue.gameObject.SetActive(true);
        GameUI.Instance.RequestScrollToBottom();
    }

    private void SetupNpcImage(string characterSpriteId)
    {
        if (string.IsNullOrEmpty(characterSpriteId))
        {
            npcImageParent.SetActive(false);
            npcImage.sprite = null;
            return;
        }

        Sprite npcSprite = ImageManager.GetNpcImage(characterSpriteId);
        npcImageParent.SetActive(npcSprite != null);
        npcImage.sprite = npcSprite;
    }

    private void SpawnDecisionButtons()
    {
        ClearStageButtons();

        ScenarioStageDecisionData decisionData = currentStageData as ScenarioStageDecisionData;
        if (decisionData == null || decisionData.options.Count == 0)
        {
            ShowContinueButton();
            return;
        }

        for (int i = 0; i < decisionData.options.Count; i++)
        {
            ScenarioStageDecisionData.DecisionOption option = decisionData.options[i];
            int optionIndex = i;
            string optionText = option.optionText;
            ButtonImproved optionButton = Instantiate(buttonPrefab, elementsParent);
            optionButton.ButtonText = StatisticsPresentation.WithImpact(optionText, option.moneyReward, option.honorReward, 0);
            if (optionButton.ContentSizeFitter != null)
                optionButton.ContentSizeFitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            stageButtons.Add(optionButton);
            optionButton.OnClick.AddListener(() => HandleDecisionSelected(optionButton, decisionData, optionIndex, optionText));
        }
    }

    private void SpawnAnswerButtons()
    {
        ClearStageButtons();

        ScenarioStageQuestionData questionData = currentStageData as ScenarioStageQuestionData;
        if (questionData == null || questionData.answers.Count == 0)
        {
            ShowContinueButton();
            return;
        }

        questionProgress = GetQuestionProgress(questionData.id);
        RefreshQuestionSummary(questionData);
        for (int i = 0; i < questionData.answers.Count; i++)
        {
            int answerIndex = i;
            string answerText = questionData.answers[i];
            ButtonImproved answerButton = Instantiate(buttonPrefab, elementsParent);
            answerButton.ButtonText = answerText;
            answerButton.ButtonComponent.interactable = !questionProgress.rewardClaimed &&
                !questionProgress.incorrectAnswers.Contains(answerIndex);
            if (answerButton.ContentSizeFitter != null)
                answerButton.ContentSizeFitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            stageButtons.Add(answerButton);
            answerButton.OnClick.AddListener(() => HandleAnswerSelected(questionData, answerIndex, answerText, answerButton));
            if (questionProgress.incorrectAnswers.Contains(answerIndex))
                SetButtonDisabledColor(answerButton, new Color(0.65f, 0.2f, 0.2f));
            if (questionProgress.rewardClaimed && answerIndex == questionData.correctAnswerIndex)
                SetButtonDisabledColor(answerButton, Color.green);
        }

        if (questionProgress.rewardClaimed)
            ShowContinueButton();
    }

    private void RefreshQuestionSummary(ScenarioStageQuestionData questionData)
    {
        string heading = questionProgress.rewardClaimed ? "<b>Reward earned</b>" : "<b>Available reward</b>";
        var earned = CurrentSaveInfo.history.Find(e => e.targetId == questionData.id && e.kind == GameHistoryKind.CorrectAnswer);
        string summary = earned != null
            ? StatisticsPresentation.WithImpact(heading, earned.money, earned.honor, earned.legend)
            : StatisticsPresentation.QuestionImpact(heading, questionData.moneyReward,
                questionData.legendReward, questionProgress.incorrectAnswers.Count);
        textPrinter.SetText($"{baseStageText}\n{summary}");
    }

    private SaveInfo.QuestionProgress GetQuestionProgress(string stageId)
    {
        if (CurrentSaveInfo == null)
            return new SaveInfo.QuestionProgress { stageId = stageId };

        if (CurrentSaveInfo.questionProgress == null)
            CurrentSaveInfo.questionProgress = new List<SaveInfo.QuestionProgress>();

        var progress = CurrentSaveInfo.questionProgress.Find(item => item != null && item.stageId == stageId);
        if (progress == null)
        {
            progress = new SaveInfo.QuestionProgress { stageId = stageId };
            CurrentSaveInfo.questionProgress.Add(progress);
        }

        if (progress.incorrectAnswers == null)
            progress.incorrectAnswers = new List<int>();
        return progress;
    }

    private void HandleDecisionSelected(ButtonImproved selectedButton, ScenarioStageDecisionData decisionData, int optionIndex, string optionText)
    {
        if (ScenarioManager.CurrentStage != currentStageData || CurrentSaveInfo.currentStageResolved) return;
        SaveDecision(decisionData, optionIndex, optionText);
        ApplyDecisionRewards(decisionData, optionIndex);
        var option = decisionData.options[optionIndex];
        GameHistory.Record(CurrentSaveInfo, GameHistoryKind.DecisionSelected, decisionData.id,
            optionIndex, option.moneyReward, option.honorReward);
        CurrentSaveInfo.currentStageResolved = true;
        for (int i = stageButtons.Count - 1; i >= 0; i--)
        {
            ButtonImproved button = stageButtons[i];
            if (button != selectedButton)
                Destroy(button.gameObject);
        }

        selectedButton.ButtonComponent.interactable = false;
        SetButtonDisabledColor(selectedButton, new Color(0f, 0f, 0f, 0.5f));
        ContinueClick();
    }

    private void SaveDecision(ScenarioStageDecisionData decisionData, int optionIndex, string optionText)
    {
        if (decisionData == null || SaveLoad.CurrentSaveInfo == null)
            return;

        if (SaveLoad.CurrentSaveInfo.decisions == null)
            SaveLoad.CurrentSaveInfo.decisions = new List<SaveInfo.DecisionInfo>();

        SaveInfo.DecisionInfo decisionInfo = new SaveInfo.DecisionInfo
        {
            stageId = decisionData.id,
            stageText = decisionData.stageText,
            optionIndex = optionIndex,
            optionsCount = decisionData.options != null ? decisionData.options.Count : 0,
            optionText = optionText
        };

        SaveLoad.CurrentSaveInfo.decisions.Add(decisionInfo);
    }

    private void HandleAnswerSelected(ScenarioStageQuestionData questionData, int answerIndex, string answerText, ButtonImproved answerButton)
    {
        if (ScenarioManager.CurrentStage != currentStageData || questionProgress == null || questionProgress.rewardClaimed ||
            questionProgress.incorrectAnswers.Contains(answerIndex))
            return;

        if (answerIndex == questionData.correctAnswerIndex)
        {
            ApplyQuestionRewards(questionData);
            questionProgress.rewardClaimed = true;
            CurrentSaveInfo.currentStageResolved = true;
            GameHistory.Record(CurrentSaveInfo, GameHistoryKind.CorrectAnswer, questionData.id, answerIndex,
                StatisticsPresentation.QuestionReward(questionData.moneyReward, questionProgress.incorrectAnswers.Count),
                legend: StatisticsPresentation.QuestionReward(questionData.legendReward, questionProgress.incorrectAnswers.Count));
            RefreshQuestionSummary(questionData);
            SaveLoad.SaveCurrentGame();
            SetButtonDisabledColor(answerButton, Color.green);
            DisableStageButtons();
            ShowContinueButton();
            return;
        }

        questionProgress.incorrectAnswers.Add(answerIndex);
        GameHistory.Record(CurrentSaveInfo, GameHistoryKind.IncorrectAnswer, questionData.id, answerIndex);
        SaveLoad.SaveCurrentGame();
        answerButton.ButtonComponent.interactable = false;
        SetButtonDisabledColor(answerButton, new Color(0.65f, 0.2f, 0.2f));
        RefreshQuestionSummary(questionData);
        GameUI.Instance.RequestScrollToBottom();
        ContentUI.SetupContentUI("Incorrect answer", questionData.incorrectAnswerText);
        ButtonImproved continueButton = ContentUI.AddButton("Continue");
        continueButton.OnClick.AddListener(() => UIManager.Instance.ShowScreen("GameUI"));
    }

    private void SetupUnlockSkillStage()
    {
        ClearStageButtons();

        ScenarioStageUnlockSkillData unlockSkillData = currentStageData as ScenarioStageUnlockSkillData;
        if (unlockSkillData == null)
        {
            ShowContinueButton();
            return;
        }

        unlockSkillId = unlockSkillData.skillId;
        if (SkillManager.GetSkillStatus(unlockSkillData.skillId) == SkillManager.SkillStatus.Active)
        {
            var unlockedButton = CreateHistoryButton(elementsParent, $"Unlocked skill: {GetSkillName(unlockSkillId)}", () => { });
            unlockedButton.ButtonComponent.interactable = false;
            SetButtonDisabledColor(unlockedButton, new Color(0f, 0f, 0f, 0.5f));
            stageButtons.Add(unlockedButton);
            ShowContinueButton();
            return;
        }

        waitingForSkillUnlock = true;
        ButtonImproved unlockButton = Instantiate(buttonPrefab, elementsParent);
        unlockButton.ButtonText = GetUnlockButtonText(unlockSkillData.skillId);
        unlockButton.OnClick.AddListener(() => UIManager.Instance.ShowScreen("SkillsUI"));
        stageButtons.Add(unlockButton);
        GameUI.Instance.RequestScrollToBottom();
    }

    private void SetupMapInteractionStage()
    {
        ClearMapInteraction();

        ScenarioStageMapInteractionData mapData = currentStageData as ScenarioStageMapInteractionData;
        if (mapData == null)
        {
            ShowContinueButton();
            return;
        }

        FlyToLocation.Instance.FlyTo(mapData.latitude, mapData.longitude);

        mapInteractionMarker = ScenarioManager.Instance.GetStoryMarker(mapData);

        if (mapInteractionMarker == null)
        {
            ShowContinueButton();
            return;
        }

        mapInteractionMarker.OnClicked.AddListener(HandleMapInteractionClicked);
    }

    private void HandleMapInteractionClicked()
    {
        if (ScenarioManager.CurrentStage != currentStageData || CurrentSaveInfo.currentStageResolved) return;
        CurrentSaveInfo.currentStageResolved = true;
        GameHistory.Record(CurrentSaveInfo, GameHistoryKind.MapCompleted, currentStageData.id);
        ClearMapInteraction();
        ScenarioManager.Instance.SetupNextStage();
    }

    private string GetUnlockButtonText(string skillId)
    {
        if (string.IsNullOrEmpty(skillId))
        {
            Debug.LogError("Invalid skill ID for unlock stage.");
            return "Continue";
        }

        if (SkillManager.Instance == null || SkillManager.Instance.Skills == null)
        {
            Debug.LogError("Skill manager is not available for unlock stage.");
            return "Continue";
        }

        for (int i = 0; i < SkillManager.Instance.Skills.Count; i++)
        {
            SkillData skill = SkillManager.Instance.Skills[i];
            if (skill.id == skillId)
                return $"Unlock {skill.name}";
        }

        Debug.LogError($"Skill '{skillId}' not found for unlock stage.");
        return "Continue";
    }

    private string GetSkillName(string skillId)
    {
        if (string.IsNullOrEmpty(skillId) || SkillManager.Instance == null || SkillManager.Instance.Skills == null)
            return null;

        for (int i = 0; i < SkillManager.Instance.Skills.Count; i++)
        {
            SkillData skill = SkillManager.Instance.Skills[i];
            if (skill.id == skillId)
                return skill.name;
        }

        return null;
    }

    private void ClearStageButtons()
    {
        for (int i = elementsParent.childCount - 1; i >= 0; i--)
        {
            Destroy(elementsParent.GetChild(i).gameObject);
        }

        stageButtons.Clear();
    }

    private void ClearMapInteraction()
    {
        if (mapInteractionMarker == null)
            return;

        mapInteractionMarker.OnClicked.RemoveListener(HandleMapInteractionClicked);
        mapInteractionMarker = null;
    }

    private void OnDestroy()
    {
        ClearMapInteraction();
    }

    private void DisableStageButtons()
    {
        for (int i = 0; i < stageButtons.Count; i++)
        {
            stageButtons[i].ButtonComponent.interactable = false;
        }
    }

    private void SetButtonDisabledColor(ButtonImproved button, Color color)
    {
        if (button == null)
            return;

        ColorBlock colors = button.ButtonComponent.colors;
        colors.disabledColor = color;
        button.ButtonComponent.colors = colors;
    }

    private void ApplyDecisionRewards(ScenarioStageDecisionData decisionData, int optionIndex)
    {
        if (decisionData == null || CurrentSaveInfo == null || decisionData.options == null)
            return;

        if (optionIndex < 0 || optionIndex >= decisionData.options.Count)
            return;

        ScenarioStageDecisionData.DecisionOption option = decisionData.options[optionIndex];
        AddStats(option.moneyReward, option.honorReward, 0, "Decision", $"{decisionData.stageText}: {option.optionText}");
    }

    private void ApplyQuestionRewards(ScenarioStageQuestionData questionData)
    {
        if (questionData == null || CurrentSaveInfo == null)
            return;

        int mistakes = questionProgress.incorrectAnswers.Count;
        AddStats(StatisticsPresentation.QuestionReward(questionData.moneyReward, mistakes), 0,
            StatisticsPresentation.QuestionReward(questionData.legendReward, mistakes), "Question reward", questionData.stageText);
    }

    private void AddStats(int moneyDelta, int honorDelta, int legendDelta, string activity, string description)
    {
        if (CurrentSaveInfo == null)
            return;

        SaveLoad.ChangeMoney(moneyDelta, activity, description);
        CurrentSaveInfo.statHonor += honorDelta;
        CurrentSaveInfo.statLegend += legendDelta;

        SaveLoad.NotifyStatsChanged();
    }
}
