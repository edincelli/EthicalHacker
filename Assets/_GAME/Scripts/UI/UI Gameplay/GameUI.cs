using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class GameUI : UIScreen
{
    [SerializeField] private ScrollRect scrollRect;
    [SerializeField] private RectTransform stagesParent;
    [SerializeField] private UIStageElement stagePrefab; 


    public static GameUI Instance { get; private set; }

    private const int HistoryPageSize = 30;
    private bool scrollToBottomRequested;
    private readonly Dictionary<long, UIStageElement> historyRows = new Dictionary<long, UIStageElement>();
    private readonly HashSet<long> finalizedRows = new HashSet<long>();
    private int firstVisibleEntry;
    private ButtonImproved earlierButton;
    private UIStageElement completionRow;
    private UIStageElement activeRow;
    private string activeStageId;
    private bool preserveScroll;
    private float previousHeight;
    private Vector2 previousPosition;

    private bool IsNearBottom => scrollRect == null || scrollRect.content.rect.height <= scrollRect.viewport.rect.height
        || scrollRect.verticalNormalizedPosition <= 0.05f;

    public void RestoreHistory()
    {
        foreach (var row in historyRows.Values)
        {
            row.gameObject.SetActive(false);
            Destroy(row.gameObject);
        }
        historyRows.Clear();
        finalizedRows.Clear();
        activeRow = null;
        activeStageId = null;
        if (completionRow != null)
        {
            completionRow.gameObject.SetActive(false);
            Destroy(completionRow.gameObject);
            completionRow = null;
        }
        var entries = GameHistory.Entries(SaveLoad.CurrentSaveInfo);
        int completed = entries.Count(e => e.kind != GameHistoryKind.StageEntered || e.targetId != ScenarioManager.CurrentStage?.id);
        firstVisibleEntry = Mathf.Max(0, completed - HistoryPageSize);
        RefreshHistory();
        scrollToBottomRequested = true;
    }

    public void RefreshHistory()
    {
        bool follow = IsNearBottom;
        var save = SaveLoad.CurrentSaveInfo;
        var allEntries = GameHistory.Entries(save);
        var historical = allEntries.Where(e => e.kind != GameHistoryKind.StageEntered || e.targetId != ScenarioManager.CurrentStage?.id).ToList();
        var entries = historical.OrderBy(e => e.sequence).Skip(firstVisibleEntry).Concat(allEntries.Where(e =>
            e.kind == GameHistoryKind.StageEntered && e.targetId == ScenarioManager.CurrentStage?.id)).ToList();
        var visibleSequences = new HashSet<long>(entries.Select(e => e.sequence));
        foreach (long key in historyRows.Keys.Where(key => !visibleSequences.Contains(key)).ToArray())
        {
            historyRows[key].gameObject.SetActive(false);
            Destroy(historyRows[key].gameObject);
            historyRows.Remove(key);
            finalizedRows.Remove(key);
        }
        if (earlierButton == null)
            earlierButton = stagePrefab.CreateHistoryButton(stagesParent, "Load earlier history", LoadEarlierHistory);
        earlierButton.gameObject.SetActive(firstVisibleEntry > 0);
        earlierButton.transform.SetAsFirstSibling();
        int sibling = 1;
        for (int i = 0; i < entries.Count; i++)
        {
            var entry = entries[i];
            if (!historyRows.TryGetValue(entry.sequence, out var row))
            {
                row = Instantiate(stagePrefab, stagesParent);
                historyRows.Add(entry.sequence, row);
            }
            row.transform.SetSiblingIndex(sibling++);
            if (entry.kind == GameHistoryKind.PointOfInterestCompleted)
            {
                if (finalizedRows.Add(entry.sequence))
                    row.SetupHistory(HistoryPresentation.PointOfInterestText(
                        save.scenarioSnapshot.pointsOfInterest.Find(p => p.id == entry.targetId), entry));
                continue;
            }
            var stage = save.scenarioSnapshot.stages.Find(s => s.id == entry.targetId);
            bool active = !save.scenarioCompleted && entry.targetId == save.stageId;
            if (active)
            {
                if (activeRow != row || activeStageId != stage.id)
                {
                    activeRow = row;
                    activeStageId = stage.id;
                    row.SetupStage(stage);
                }
            }
            else if (finalizedRows.Add(entry.sequence))
                row.SetupHistory(HistoryPresentation.StageText(save.scenarioSnapshot, stage, GameHistory.StageEvents(save, stage.id)), stage.characterSpriteId, stage);
        }
        if (save.scenarioCompleted && completionRow == null)
        {
            completionRow = Instantiate(stagePrefab, stagesParent);
            completionRow.SetupHistory("<b>Scenario completed</b>\nYou can review your actions in the history above.");
        }
        if (completionRow != null) completionRow.transform.SetAsLastSibling();
        if (follow) scrollToBottomRequested = true;
    }

    private void LoadEarlierHistory()
    {
        Canvas.ForceUpdateCanvases();
        previousHeight = scrollRect.content.rect.height;
        previousPosition = scrollRect.content.anchoredPosition;
        firstVisibleEntry = Mathf.Max(0, firstVisibleEntry - HistoryPageSize);
        RefreshHistory();
        scrollToBottomRequested = false;
        preserveScroll = true;
    }

    public void RequestScrollToBottom()
    {
        if (IsNearBottom) scrollToBottomRequested = true;
    }

    public override void Back() => MainMenu();

    public void MainMenu()
    {
        ContentUI.SetupContentUI("Exit to menu", "Do you want to exit to the menu? Your progress will be saved.",
            () => UIManager.Instance.ShowScreen("GameUI"));

        ButtonImproved yesButton = ContentUI.AddButton("Yes");
        yesButton.OnClick.AddListener(() => SceneManager.LoadScene("MainMenu"));

        ButtonImproved noButton = ContentUI.AddButton("No");
        noButton.OnClick.AddListener(() => UIManager.Instance.ShowScreen("GameUI"));
    }

    public void ShowSkillsUI()
    {
        UIManager.Instance.ShowScreen("SkillsUI");
    }

    public void ShowStoryUI()
    {
        UIManager.Instance.ShowScreen("StoryUI");
    }

    public void ShowMoneyUI()
    {
        UIManager.Instance.ShowScreen("MoneyUI");
    }

    public void ShowProgressUI()
    {
        UIManager.Instance.ShowScreen("ProgressUI");
    }

    public void ShowResourcesUI()
    {
        ResourcesUI.Open();
    }

    private void Awake()
    {
        Instance = this;

        for (int i = stagesParent.childCount - 1; i >= 0; i--)
        {
            Destroy(stagesParent.GetChild(i).gameObject);
        }
    }

    private void LateUpdate()
    {
        if (scrollRect == null) return;
        if (preserveScroll)
        {
            Canvas.ForceUpdateCanvases();
            scrollRect.StopMovement();
            scrollRect.content.anchoredPosition = previousPosition + Vector2.up * (scrollRect.content.rect.height - previousHeight);
            preserveScroll = false;
        }
        if (!scrollToBottomRequested) return;

        scrollToBottomRequested = false;
        Canvas.ForceUpdateCanvases();
        scrollRect.StopMovement();
        scrollRect.verticalNormalizedPosition = 0f;
    }
}
