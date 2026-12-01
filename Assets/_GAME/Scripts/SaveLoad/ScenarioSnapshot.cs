using System;
using System.Collections.Generic;
using Newtonsoft.Json;

public static class ScenarioSnapshot
{
    public static readonly JsonSerializerSettings JsonSettings = new JsonSerializerSettings
    {
        Converters = new List<JsonConverter> { new ScenarioStageDataJsonConverter() },
        TypeNameHandling = TypeNameHandling.None
    };

    public static ScenarioData Create(ScenarioData scenario)
    {
        Validate(scenario);
        return JsonConvert.DeserializeObject<ScenarioData>(JsonConvert.SerializeObject(scenario, JsonSettings), JsonSettings);
    }

    public static void Validate(ScenarioData scenario)
    {
        if (scenario == null || string.IsNullOrWhiteSpace(scenario.id) || scenario.stages == null || scenario.stages.Count == 0)
            throw new InvalidOperationException("The scenario must have an ID and at least one stage.");

        ScenarioResources.Validate(scenario);

        var skills = new HashSet<string>(StringComparer.Ordinal);
        foreach (var skill in scenario.skills ?? throw new InvalidOperationException("The skill list is missing."))
            AddId(skills, skill?.id, "skill");
        var stages = new HashSet<string>(StringComparer.Ordinal);
        foreach (var stage in scenario.stages)
        {
            AddId(stages, stage?.id, "stage");
            if (stage is ScenarioStageUnlockSkillData unlock && !skills.Contains(unlock.skillId ?? ""))
                throw new InvalidOperationException($"Stage '{stage.id}' refers to an unknown skill.");
            if (stage is ScenarioStageQuestionData question &&
                (question.answers == null || question.correctAnswerIndex < 0 || question.correctAnswerIndex >= question.answers.Count))
                throw new InvalidOperationException($"Stage '{stage.id}' has an invalid correct answer.");
            if (stage is ScenarioStageDecisionData decision && (decision.options == null || decision.options.Exists(o => o == null)))
                throw new InvalidOperationException($"Stage '{stage.id}' has invalid decision options.");
        }
        var pois = new HashSet<string>(StringComparer.Ordinal);
        foreach (var poi in scenario.pointsOfInterest ?? throw new InvalidOperationException("The point of interest list is missing."))
        {
            AddId(pois, poi?.id, "point of interest");
            if (poi.decisions == null || poi.decisions.Exists(o => o == null))
                throw new InvalidOperationException($"Point of interest '{poi.id}' has invalid decisions.");
        }
    }

    private static void AddId(HashSet<string> ids, string id, string label)
    {
        if (string.IsNullOrWhiteSpace(id) || !ids.Add(id))
            throw new InvalidOperationException($"A {label} has a missing or duplicate ID: '{id}'.");
    }
}
