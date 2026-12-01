#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Newtonsoft.Json;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Run with -executeMethod GameplayHistoryValidation.Run. Uses isolated slot files.</summary>
public sealed class GameplayHistoryValidation : MonoBehaviour
{
    private const string SessionKey = "EthicalHacker.HistoryValidation";
    private static readonly BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private static string Output => Path.GetFullPath(Path.Combine(Application.dataPath, "../Library/HistoryValidation"));
    private static int assertions;
    private static string runtimeError;

    public static void Run()
    {
        try
        {
            Directory.CreateDirectory(Output);
            File.Delete(Path.Combine(Output, "failure.txt"));
            File.Delete(Path.Combine(Output, "runtime-result.txt"));
            DataTests();
            SessionState.SetBool(SessionKey, true);
            EditorSceneManager.OpenScene("Assets/_GAME/Scenes/GameGlobe.unity");
            EditorApplication.isPlaying = true;
        }
        catch (Exception ex) { Fail(ex); }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void StartValidation()
    {
        if (!SessionState.GetBool(SessionKey, false)) return;
        try
        {
            SaveLoad.ValidationSaveDirectory = Path.Combine(Output, "RuntimeSlots");
            var pack = new ContentPack { Manifest = new ContentPackManifest { contentId = "validation" } };
            Check(SaveLoad.CreateNewSave("HistoryValidation", pack, Fixture()), "Create isolated game");
            var save = SaveLoad.CurrentSaveInfo;
            for (int i = 0; i < 494; i++)
            {
                GameHistory.Record(save, GameHistoryKind.StageEntered, save.scenarioSnapshot.stages[i].id);
                GameHistory.Record(save, GameHistoryKind.StageCompleted, save.scenarioSnapshot.stages[i].id);
            }
            save.stageIndex = 494;
            save.stageId = save.scenarioSnapshot.stages[494].id;
            GameHistory.Record(save, GameHistoryKind.StageEntered, save.stageId);
            SaveLoad.SaveCurrentGame();
            var runner = new GameObject("GameplayHistoryValidation").AddComponent<GameplayHistoryValidation>();
            DontDestroyOnLoad(runner.gameObject);
            Application.logMessageReceived += TrackError;
            runner.StartCoroutine(runner.RuntimeTests());
        }
        catch (Exception ex) { Fail(ex); }
    }

    private static void TrackError(string message, string trace, LogType type)
    {
        // Unity 6.3's fresh-project search index can fail during editor startup.
        // Keep that editor-only diagnostic in the log; do not treat it as a game failure.
        if (trace.Contains("UnityEditor.Search.SearchDatabase") && !trace.Contains("Assets/_GAME/")) return;
        if (type == LogType.Exception || type == LogType.Error) runtimeError = message + "\n" + trace;
    }

    private IEnumerator RuntimeTests()
    {
        var tests = RuntimeSteps();
        while (true)
        {
            object next;
            try
            {
                if (!tests.MoveNext()) break;
                next = tests.Current;
                if (runtimeError != null) throw new Exception(runtimeError);
            }
            catch (Exception ex) { Fail(ex); yield break; }
            yield return next;
        }
        SessionState.SetBool(SessionKey, false);
        File.WriteAllText(Path.Combine(Output, "runtime-result.txt"), $"PASS: {assertions} runtime assertions");
        Debug.Log($"HISTORY VALIDATION PASSED: {assertions} runtime assertions");
        EditorApplication.Exit(0);
    }

    private IEnumerator RuntimeSteps()
    {
        yield return null;
        yield return null;
        UIManager.Instance.ShowScreen("GameUI");
        Check(ScenarioManager.CurrentStage.id == "header", "Resume exact stage");
        Check(Rows().Count == 31, "Only 30 earlier entries plus current stage");
        var save = SaveLoad.CurrentSaveInfo;
        int count = save.history.Count;
        Resume();
        yield return null;
        Check(save.history.Count == count && SaveLoad.CurrentSaveInfo.history.Count == count, "Resume records no events");
        var scroll = Field<ScrollRect>(GameUI.Instance, "scrollRect");
        scroll.verticalNormalizedPosition = 0.5f;
        Canvas.ForceUpdateCanvases();
        float before = scroll.content.rect.height - scroll.content.anchoredPosition.y;
        Invoke(GameUI.Instance, "LoadEarlierHistory");
        yield return null;
        yield return null;
        Canvas.ForceUpdateCanvases();
        Check(Rows().Count == 61, "Load 30 older entries");
        Check(Mathf.Abs(before - (scroll.content.rect.height - scroll.content.anchoredPosition.y)) < 4f, "Preserve reading position");
        Capture("history-500-stages");
        scroll.verticalNormalizedPosition = 1f;
        Canvas.ForceUpdateCanvases();
        var earlier = Field<ButtonImproved>(GameUI.Instance, "earlierButton");
        Check(earlier.gameObject.activeSelf && earlier.ButtonText == "Load earlier history", "Earlier-history control is available");
        Capture("load-earlier-control");
        scroll.verticalNormalizedPosition = 0f;
        Active().ContinueClick();
        yield return null;
        FinishPrinting();
        Active().ContinueClick();
        yield return null;
        FinishPrinting();
        Check(ScenarioManager.CurrentStage.id == "decision", "Dialogue and header advance");
        var oldDecision = Active();
        Buttons()[0].OnClick.Invoke();
        yield return null;
        Check(SaveLoad.CurrentSaveInfo.statMoney == 10, "Decision reward once");
        Resume();
        yield return null;
        FinishPrinting();
        Check(ScenarioManager.CurrentStage.id == "question", "Resume after decision");
        Buttons()[0].OnClick.Invoke();
        UIManager.Instance.ShowScreen("GameUI");
        Resume();
        yield return null;
        FinishPrinting();
        Check(!Buttons()[0].ButtonComponent.interactable && Buttons()[0].ButtonComponent.colors.disabledColor.r > 0.6f,
            "Wrong answer restored and disabled");
        Buttons()[1].OnClick.Invoke();
        Check(SaveLoad.CurrentSaveInfo.statMoney == 90 && SaveLoad.CurrentSaveInfo.statLegend == 40,
            "Actual question reward after mistake");
        string solvedText = Field<string>(Field<TextPrinter>(Active(), "textPrinter"), "fullText");
        Resume();
        yield return null;
        FinishPrinting();
        Check(Buttons()[1].ButtonComponent.colors.disabledColor == Color.green, "Correct answer color restored");
        Check(Buttons().All(b => !b.ButtonComponent.interactable), "Solved question remains solved");
        Check(Field<string>(Field<TextPrinter>(Active(), "textPrinter"), "fullText") == solvedText,
            "Solved question presentation is unchanged by resume");
        Capture("solved-question-resumed");
        Active().ContinueClick();
        yield return null;
        FinishPrinting();
        Check(ScenarioManager.CurrentStage.id == "unlock", "Advance to skill");
        var skillObject = new GameObject("ValidationSkill").AddComponent<SkillsUI_Skill>();
        typeof(SkillsUI_Skill).GetField("skillData", Private).SetValue(skillObject, SaveLoad.CurrentSaveInfo.scenarioSnapshot.skills[0]);
        // Use the actual skill button prefab from the existing SkillsUI.
        var realSkill = FindObjectsByType<SkillsUI_Skill>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .FirstOrDefault(s => s != skillObject);
        if (realSkill != null)
        {
            skillObject = realSkill;
            typeof(SkillsUI_Skill).GetField("skillData", Private).SetValue(skillObject, SaveLoad.CurrentSaveInfo.scenarioSnapshot.skills[0]);
        }
        else
        {
            typeof(SkillsUI_Skill).GetField("buttonUnlock", Private).SetValue(skillObject, Buttons()[0]);
            typeof(SkillsUI_Skill).GetField("descriptionTMP", Private).SetValue(skillObject,
                Active().GetComponentInChildren<TMPro.TextMeshProUGUI>());
        }
        skillObject.ClickUnlock();
        yield return null;
        Check(SaveLoad.CurrentSaveInfo.statMoney == 85, "Skill cost once");
        Resume();
        yield return null;
        FinishPrinting();
        Check(SaveLoad.CurrentSaveInfo.unlockedSkills.Contains("skill") && !Buttons()[0].ButtonComponent.interactable,
            "Unlocked skill restored");
        Active().ContinueClick();
        yield return null;
        FinishPrinting();
        Check(ScenarioManager.CurrentStage.id == "map", "Resume map interaction");
        Resume();
        yield return null;
        FinishPrinting();
        Invoke(ScenarioManager.Instance, "HandlePointOfInterestDecision", SaveLoad.CurrentSaveInfo.scenarioSnapshot.pointsOfInterest[0], 0, "Report finding");
        yield return null;
        int poiEvents = SaveLoad.CurrentSaveInfo.history.Count(e => e.kind == GameHistoryKind.PointOfInterestCompleted);
        Invoke(ScenarioManager.Instance, "HandlePointOfInterestDecision", SaveLoad.CurrentSaveInfo.scenarioSnapshot.pointsOfInterest[0], 0, "Report finding");
        Check(poiEvents == 1 && SaveLoad.CurrentSaveInfo.statMoney == 92, "POI outcome once");
        scroll.verticalNormalizedPosition = 0.5f;
        Canvas.ForceUpdateCanvases();
        float position = scroll.content.anchoredPosition.y;
        GameUI.Instance.RefreshHistory();
        yield return null;
        Check(Mathf.Abs(position - scroll.content.anchoredPosition.y) < 4, "Reading history does not jump down");
        Invoke(Active(), "HandleMapInteractionClicked");
        yield return null;
        Check(SaveLoad.CurrentSaveInfo.scenarioCompleted && ScenarioManager.CurrentStage == null, "Scenario completes explicitly");
        count = SaveLoad.CurrentSaveInfo.history.Count;
        Resume();
        yield return null;
        yield return null;
        Check(SaveLoad.CurrentSaveInfo.history.Count == count && SaveLoad.CurrentSaveInfo.statMoney == 92, "Completed resume has no effects");
        Check(GameHistory.Entries(SaveLoad.CurrentSaveInfo).Last().kind == GameHistoryKind.PointOfInterestCompleted, "POI order retained");
        Check(Rows().Values.All(row => !Field<ButtonImproved>(row, "buttonContinue").gameObject.activeSelf), "History has no continue actions");
        var questionEntry = GameHistory.Entries(SaveLoad.CurrentSaveInfo).Single(e => e.targetId == "question");
        string questionHistory = Field<string>(Field<TextPrinter>(Rows()[questionEntry.sequence], "textPrinter"), "fullText");
        Check(questionHistory.Contains("Incorrect: Delete the logs") && questionHistory.Contains("Correct: Preserve the original logs") &&
            questionHistory.Contains("Preserve originals") && questionHistory.Contains("+$80"), "Question history preserves attempts, feedback and actual reward");
        Invoke(ScenarioManager.Instance, "HandlePointOfInterestClosed", SaveLoad.CurrentSaveInfo.scenarioSnapshot.pointsOfInterest[1]);
        yield return null;
        Invoke(ScenarioManager.Instance, "HandlePointOfInterestClosed", SaveLoad.CurrentSaveInfo.scenarioSnapshot.pointsOfInterest[1]);
        Check(SaveLoad.CurrentSaveInfo.statMoney == 95 && SaveLoad.CurrentSaveInfo.history.Count(e =>
            e.kind == GameHistoryKind.PointOfInterestCompleted) == 2, "POI without choices completes once");
        Resume();
        yield return null;
        Check(SaveLoad.CurrentSaveInfo.statMoney == 95, "POI without choices survives resume");
        Capture("completed-history");
        Check(ImageManager.GetNpcImage("removed-portrait") == null, "Missing portrait fallback");
    }

    private static Dictionary<long, UIStageElement> Rows() => Field<Dictionary<long, UIStageElement>>(GameUI.Instance, "historyRows");
    private static UIStageElement Active() => Field<UIStageElement>(GameUI.Instance, "activeRow");
    private static List<ButtonImproved> Buttons() => Field<List<ButtonImproved>>(Active(), "stageButtons");
    private static T Field<T>(object target, string name) => (T)target.GetType().GetField(name, Private).GetValue(target);
    private static void Invoke(object target, string method, params object[] args) => target.GetType().GetMethod(method, Private).Invoke(target, args);

    private static void FinishPrinting()
    {
        var printer = Field<TextPrinter>(Active(), "textPrinter");
        printer.SetText(Field<string>(printer, "fullText"));
        Invoke(Active(), "TextPrintFinished");
    }

    private static void Resume()
    {
        var store = new SaveFileStore(SaveLoad.ValidationSaveDirectory);
        var restored = store.Read("HistoryValidation", out _);
        typeof(SaveLoad).GetProperty("CurrentSaveInfo").GetSetMethod(true).Invoke(null, new object[] { restored });
        ScenarioManager.SetCurrentScenario(restored.scenarioSnapshot);
        Invoke(ScenarioManager.Instance, "SetupScenario");
    }

    private static void Capture(string name)
    {
        Canvas.ForceUpdateCanvases();
        var canvas = GameUI.Instance.GetComponentInParent<Canvas>();
        var cameraObject = new GameObject("HistoryCaptureCamera");
        var camera = cameraObject.AddComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.025f, 0.04f, 0.07f);
        camera.cullingMask = 1 << LayerMask.NameToLayer("UI");
        camera.transform.position = new Vector3(0, 0, -10);
        var mode = canvas.renderMode;
        var previousCamera = canvas.worldCamera;
        var target = new RenderTexture(1600, 1000, 24);
        camera.targetTexture = target;
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = camera;
        canvas.planeDistance = 1;
        Canvas.ForceUpdateCanvases();
        camera.Render();
        var texture = new Texture2D(1600, 1000, TextureFormat.RGB24, false);
        var previous = RenderTexture.active;
        RenderTexture.active = target;
        texture.ReadPixels(new Rect(0, 0, 1600, 1000), 0, 0);
        texture.Apply();
        File.WriteAllBytes(Path.Combine(Output, name + ".png"), texture.EncodeToPNG());
        RenderTexture.active = previous;
        canvas.renderMode = mode;
        canvas.worldCamera = previousCamera;
        Destroy(texture);
        target.Release();
        Destroy(target);
        Destroy(cameraObject);
    }

    private static void DataTests()
    {
        assertions = 0;
        string folder = Path.Combine(Output, "DataSlots");
        var store = new SaveFileStore(folder);
        store.Delete("test");
        var source = Fixture();
        var snapshot = ScenarioSnapshot.Create(source);
        Check(snapshot.stages.Select(s => s.stageType).Distinct().Count() == 6, "All six stage types round trip");
        source.stages.Reverse();
        source.skills.Clear();
        source.pointsOfInterest.Clear();
        Check(snapshot.stages[494].id == "header" && snapshot.skills.Count == 1 && snapshot.pointsOfInterest.Count == 2,
            "Snapshot is isolated from source edits");
        var save = new SaveInfo { slotId = "test", scenarioSnapshot = snapshot, stageIndex = -1 };
        store.Write(save);
        save.statMoney = 42;
        store.Write(save);
        Check(store.Read("test", out bool recovered).statMoney == 42 && !recovered, "Read current generation");
        File.WriteAllText(Path.Combine(folder, "test.json"), "{broken");
        Check(store.Read("test", out recovered).statMoney == 0 && recovered, "Recover valid backup");
        store.Write(save);
        File.WriteAllText(Path.Combine(folder, "test.json"), "{broken");
        Check(store.Read("test", out recovered).statMoney == 0, "Do not replace backup with corrupt primary");
        File.WriteAllText(Path.Combine(folder, "test.json"), "{\"formatVersion\":999}");
        Expect<UnsupportedSaveVersionException>(() => store.Read("test", out _), "Reject future format without fallback");
        Expect<UnsupportedSaveVersionException>(() => store.Write(save), "Never overwrite future format");
        store.Delete("test");
        Check(!store.Exists("test"), "Delete all slot generations");
        File.WriteAllText(Path.Combine(folder, "test.json"), "{}");
        Expect<IOException>(() => store.Read("test", out _), "Corrupt slot without backup");
        store.Delete("test");
        snapshot.stages[1].id = snapshot.stages[0].id;
        Expect<InvalidOperationException>(() => ScenarioSnapshot.Validate(snapshot), "Duplicate stage IDs rejected");
        snapshot = ScenarioSnapshot.Create(Fixture());
        ((ScenarioStageUnlockSkillData)snapshot.stages[498]).skillId = "missing";
        Expect<InvalidOperationException>(() => ScenarioSnapshot.Validate(snapshot), "Missing skill reference rejected");
        snapshot = ScenarioSnapshot.Create(Fixture());
        save.scenarioSnapshot = snapshot;
        Check(GameHistory.Record(save, GameHistoryKind.StageEntered, "question"), "Record stage");
        Check(!GameHistory.Record(save, GameHistoryKind.StageEntered, "question"), "Do not duplicate entry");
        GameHistory.Record(save, GameHistoryKind.IncorrectAnswer, "question", 0);
        GameHistory.Record(save, GameHistoryKind.CorrectAnswer, "question", 1, 80, legend: 40);
        GameHistory.Record(save, GameHistoryKind.PointOfInterestCompleted, "poi", 0, 7);
        store.Write(save);
        var read = store.Read("test", out _);
        Check(read.history.Count == 4 && read.history[2].money == 80 && read.history[2].legend == 40, "Persist actual outcomes");
        Check(read.history.Select(e => e.sequence).SequenceEqual(new long[] { 1, 2, 3, 4 }), "Ordered history survives round trip");
        Check(read.scenarioSnapshot.stages.Count == 500, "500-stage snapshot round trip");
        string blockedDirectory = Path.Combine(folder, "blocked");
        File.WriteAllText(blockedDirectory, "This path is a file, not a save directory.");
        Expect<IOException>(() => new SaveFileStore(blockedDirectory).Write(save), "Surface file-write failure");
        File.Delete(blockedDirectory);
        File.WriteAllText(Path.Combine(Output, "data-result.txt"), $"PASS: {assertions} data assertions");
        store.Delete("test");
    }

    private static ScenarioData Fixture()
    {
        var scenario = new ScenarioData { id = "history-fixture", name = "History validation" };
        for (int i = 0; i < 494; i++) scenario.stages.Add(new ScenarioStageDialogueData
        {
            id = "stage-" + i, characterName = "Analyst", characterSpriteId = "removed-portrait",
            stageText = $"Investigation step {i + 1}: review the collected evidence and document the result."
        });
        scenario.stages.Add(new ScenarioStageHeaderData { id = "header", stageText = "Final investigation" });
        scenario.stages.Add(new ScenarioStageDialogueData { id = "dialogue", characterName = "Analyst", stageText = "Review the evidence." });
        scenario.stages.Add(new ScenarioStageDecisionData { id = "decision", characterName = "Analyst", stageText = "Choose your response.",
            options = new List<ScenarioStageDecisionData.DecisionOption> { new ScenarioStageDecisionData.DecisionOption { optionText = "Report responsibly", moneyReward = 10, honorReward = 2 } } });
        scenario.stages.Add(new ScenarioStageQuestionData { id = "question", characterName = "Analyst", stageText = "Which action protects the evidence?",
            answers = new List<string> { "Delete the logs", "Preserve the original logs" }, correctAnswerIndex = 1,
            incorrectAnswerText = "Preserve originals so investigators can verify the evidence.", moneyReward = 100, legendReward = 50 });
        scenario.stages.Add(new ScenarioStageUnlockSkillData { id = "unlock", characterName = "Analyst", stageText = "Prepare for fieldwork.", skillId = "skill" });
        scenario.stages.Add(new ScenarioStageMapInteractionData { id = "map", characterName = "Analyst", stageText = "Visit the investigation site.", latitude = 40, longitude = -105 });
        scenario.skills.Add(new SkillData { id = "skill", name = "Evidence handling", description = "Preserve investigation materials.", cost = 5 });
        scenario.pointsOfInterest.Add(new ScenarioPointOfInterestData { id = "poi", title = "Field report", description = "Document your finding.",
            decisions = new List<ScenarioPointOfInterestData.DecisionOption> { new ScenarioPointOfInterestData.DecisionOption { optionText = "Report finding", moneyReward = 7 } } });
        scenario.pointsOfInterest.Add(new ScenarioPointOfInterestData { id = "poi-no-choice", title = "Archive checked",
            description = "Confirm that the evidence archive is intact.", moneyReward = 3 });
        return scenario;
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception("Assertion failed: " + message);
        assertions++;
        Debug.Log("HISTORY PASS: " + message);
    }

    private static void Expect<T>(Action action, string message) where T : Exception
    {
        try { action(); }
        catch (T) { Check(true, message); return; }
        throw new Exception("Expected " + typeof(T).Name + ": " + message);
    }

    private static void Fail(Exception ex)
    {
        SessionState.SetBool(SessionKey, false);
        Directory.CreateDirectory(Output);
        File.WriteAllText(Path.Combine(Output, "failure.txt"), ex.ToString());
        Debug.LogException(ex);
        EditorApplication.Exit(1);
    }
}
#endif
