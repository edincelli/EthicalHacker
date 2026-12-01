using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class ResourcesUI : UIScreen
{
    [SerializeField] private Transform buttonsParent;
    [SerializeField] private GameObject buttonPrefab;
    [SerializeField] private TextMeshProUGUI textMeshProUGUI;

    private readonly Dictionary<string, ButtonImproved> buttons = new Dictionary<string, ButtonImproved>();
    private string requestedResourceId;
    private ScenarioData Scenario => SaveLoad.CurrentSaveInfo?.scenarioSnapshot;

    public static void Open(string resourceId = null)
    {
        var screen = UIManager.Instance.GetScreen("ResourcesUI") as ResourcesUI;
        if (screen == null) return;
        screen.requestedResourceId = resourceId;
        bool alreadyOpen = screen.gameObject.activeSelf;
        UIManager.Instance.ShowScreen("ResourcesUI");
        if (alreadyOpen) screen.PrepareResourcesButtons();
    }

    public override void Back() => ShowGameUI();

    public void ShowGameUI()
    {
        UIManager.Instance.ShowScreen("GameUI");
    }

    private void OnEnable()
    {
        if (Application.isPlaying) PrepareResourcesButtons();
    }

    private void PrepareResourcesButtons()
    {
        ClearButtons();
        ResourceData first = null;
        if (Scenario?.resources != null)
        {
            foreach (var resource in Scenario.resources)
            {
                if (resource == null || string.IsNullOrWhiteSpace(resource.id) || buttons.ContainsKey(resource.id)) continue;
                if (first == null) first = resource;
                var button = Instantiate(buttonPrefab, buttonsParent).GetComponent<ButtonImproved>();
                button.ButtonText = resource.title;
                button.OnClick.RemoveAllListeners();
                button.OnClick.AddListener(() => SelectResource(resource));
                if (button.ContentSizeFitter != null)
                    button.ContentSizeFitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
                var label = button.GetComponentInChildren<TextMeshProUGUI>(true);
                label.textWrappingMode = TextWrappingModes.NoWrap;
                label.overflowMode = TextOverflowModes.Ellipsis;
                label.maxVisibleLines = 1;
                var layout = button.GetComponent<LayoutElement>() ?? button.gameObject.AddComponent<LayoutElement>();
                layout.minHeight = Mathf.Max(40f, label.fontSize * 1.6f);
                layout.preferredHeight = layout.minHeight;
                buttons.Add(resource.id, button);
            }
        }
        LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)buttonsParent);
        SelectResource(ScenarioResources.Find(Scenario, requestedResourceId) ?? first);
        requestedResourceId = null;
        var listScroll = buttonsParent.GetComponentInParent<ScrollRect>();
        Canvas.ForceUpdateCanvases();
        if (listScroll != null)
        {
            listScroll.StopMovement();
            listScroll.verticalNormalizedPosition = 1f;
        }
    }

    private void SelectResource(ResourceData resource)
    {
        textMeshProUGUI.text = resource == null ? "No resources available." : $"<b>{resource.title}</b>\n\n{resource.text}";
        foreach (var entry in buttons)
            entry.Value.ButtonComponent.interactable = resource == null || entry.Key != resource.id;
        var scroll = textMeshProUGUI.GetComponentInParent<ScrollRect>();
        Canvas.ForceUpdateCanvases();
        if (scroll == null) return;
        scroll.StopMovement();
        scroll.verticalNormalizedPosition = 1f;
    }

    private void ClearButtons()
    {
        foreach (var button in buttons.Values)
            if (button != null) button.OnClick.RemoveAllListeners();
        buttons.Clear();
        for (int i = buttonsParent.childCount - 1; i >= 0; i--)
        {
            var child = buttonsParent.GetChild(i).gameObject;
            child.SetActive(false);
            Destroy(child);
        }
    }
}
