using System;
using System.Collections.Generic;

public static class ScenarioResources
{
    public static ResourceData Find(ScenarioData scenario, string id)
    {
        if (string.IsNullOrWhiteSpace(id)) return null;
        return scenario?.resources?.Find(resource => resource != null && resource.id == id);
    }

    public static void Validate(ScenarioData scenario)
    {
        if (scenario == null) throw new InvalidOperationException("The scenario is missing.");
        var ids = new HashSet<string>(StringComparer.Ordinal);
        if (scenario.resources != null)
        {
            for (int i = 0; i < scenario.resources.Count; i++)
            {
                var resource = scenario.resources[i];
                if (resource == null || string.IsNullOrWhiteSpace(resource.id) || !ids.Add(resource.id))
                    throw new InvalidOperationException($"Scenario '{scenario.id}', resource {i + 1}: missing or duplicate ID '{resource?.id}'.");
                if (string.IsNullOrWhiteSpace(resource.title) || string.IsNullOrWhiteSpace(resource.text))
                    throw new InvalidOperationException($"Scenario '{scenario.id}', resource '{resource.id}': title and text are required.");
            }
        }
        if (scenario.stages == null) return;
        foreach (var stage in scenario.stages)
            if (stage != null && !string.IsNullOrWhiteSpace(stage.resourceId) && !ids.Contains(stage.resourceId))
                throw new InvalidOperationException($"Scenario '{scenario.id}', stage '{stage.id}': unknown resource '{stage.resourceId}'.");
    }
}
