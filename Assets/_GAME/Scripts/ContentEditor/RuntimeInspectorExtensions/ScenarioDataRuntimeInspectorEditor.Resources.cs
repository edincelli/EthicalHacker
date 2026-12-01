using System;
using System.Collections.Generic;
using RuntimeInspectorNamespace;
using UnityEngine;
using UnityEngine.UI;

public partial class ScenarioDataRuntimeInspectorEditor
{
    private void ApplyResourceControls()
    {
        if (_parent?.Value is not ScenarioData scenario) return;
        scenario.resources ??= new List<ResourceData>();
        var root = GetDrawArea(_parent);
        if (root == null || FindRootField(root, nameof(ScenarioData.resources)) is not ExpandableInspectorField list) return;
        list.IsExpanded = true;
        var area = GetDrawArea(list);
        if (area == null) return;
        LockListSizeInput(list, area);
        int index = 0;
        for (int i = 0; i < area.childCount; i++)
        {
            var row = area.GetChild(i) as RectTransform;
            var field = row.GetComponent<InspectorField>();
            if (field == null || !IsStageElementRow(field.NameRaw) || index >= scenario.resources.Count) continue;
            int resourceIndex = index++;
            if (field is ExpandableInspectorField expandable)
            {
                expandable.IsExpanded = true;
                var fields = GetDrawArea(expandable);
                if (fields != null)
                {
                    var id = FindRootField(fields, nameof(ResourceData.id));
                    if (id != null)
                        foreach (var control in id.GetComponentsInChildren<Selectable>(true)) control.interactable = false;
                }
            }
            var controls = GetOrCreateButtonsRoot(row);
            GetOrCreateStageIdLabel(controls).text = scenario.resources[resourceIndex]?.id ?? "Missing resource";
            var up = GetOrCreateOverlayButton(controls, "move_up", "↑", 164f, 24f);
            ConfigureAddButton(up, () => MoveResource(scenario, resourceIndex, -1));
            up.interactable = resourceIndex > 0;
            var down = GetOrCreateOverlayButton(controls, "move_down", "↓", 190f, 24f);
            ConfigureAddButton(down, () => MoveResource(scenario, resourceIndex, 1));
            down.interactable = resourceIndex < scenario.resources.Count - 1;
            ConfigureAddButton(GetOrCreateOverlayButton(controls, "delete", "✕", 216f, 24f),
                () => DeleteResource(scenario, resourceIndex));
        }
        var addRow = GetOrCreateAddButtonsRow(area, "__resource_add_buttons");
        ConfigureAddButton(GetOrCreateRowButton(addRow, "add_resource", "Add Resource", 120f), () =>
        {
            scenario.resources.Add(new ResourceData { id = Guid.NewGuid().ToString("N") });
            _parent.Inspector.Refresh();
        });
        addRow.SetAsLastSibling();
    }

    private void ApplyResourcePicker(ExpandableInspectorField row, ScenarioData scenario, int stageIndex)
    {
        if (row == null || stageIndex >= scenario.stages.Count) return;
        var area = GetDrawArea(row);
        if (area == null) return;
        var stage = scenario.stages[stageIndex];
        var field = FindRootField(area, nameof(ScenarioStageData.resourceId));
        if (field == null) return;
        foreach (var input in field.GetComponentsInChildren<BoundInputField>(true))
            if (input.BackingField != null) input.BackingField.interactable = false;
        var pickerRow = GetOrCreateAddButtonsRow(area, "__resource_picker");
        var resource = ScenarioResources.Find(scenario, stage.resourceId);
        string title = string.IsNullOrWhiteSpace(stage.resourceId) ? "None" : resource?.title ?? $"Missing: {stage.resourceId}";
        var button = GetOrCreateRowButton(pickerRow, "choose_resource", $"Resource: {title}", 300f);
        ConfigureAddButton(button, () => ShowResourcePicker(scenario, stage));
    }

    private static void ShowResourcePicker(ScenarioData scenario, ScenarioStageData stage)
    {
        ContentUI.SetupContentUI("Select resource", "Choose an article for this stage.");
        ContentUI.AddButton("None").OnClick.AddListener(() => AssignResource(stage, null));
        foreach (var resource in scenario.resources)
        {
            if (resource == null) continue;
            ContentUI.AddButton($"{resource.title} [{resource.id}]").OnClick.AddListener(() => AssignResource(stage, resource.id));
        }
        ContentUI.AddButton("Cancel").OnClick.AddListener(ReturnToResourceEditor);
    }

    private static void AssignResource(ScenarioStageData stage, string resourceId)
    {
        stage.resourceId = resourceId;
        ReturnToResourceEditor();
    }

    private static void ReturnToResourceEditor()
    {
        UIManager.Instance.ShowScreen("ScenarioUI");
    }

    private void MoveResource(ScenarioData scenario, int index, int delta)
    {
        int target = index + delta;
        if (target < 0 || target >= scenario.resources.Count) return;
        var resource = scenario.resources[index];
        scenario.resources[index] = scenario.resources[target];
        scenario.resources[target] = resource;
        _parent.Inspector.Refresh();
    }

    private void DeleteResource(ScenarioData scenario, int index)
    {
        var resource = scenario.resources[index];
        bool inUse = resource != null && scenario.stages.Exists(stage => stage?.resourceId == resource.id);
        if (!inUse)
        {
            scenario.resources.RemoveAt(index);
            _parent.Inspector.Refresh();
            return;
        }
        ContentUI.SetupContentUI("Delete resource", $"Delete '{resource.title}' and remove its assignments from all stages?");
        ContentUI.AddButton("Delete").OnClick.AddListener(() =>
        {
            foreach (var stage in scenario.stages)
                if (stage != null && stage.resourceId == resource.id) stage.resourceId = null;
            scenario.resources.Remove(resource);
            ReturnToResourceEditor();
        });
        ContentUI.AddButton("Cancel").OnClick.AddListener(ReturnToResourceEditor);
    }
}
