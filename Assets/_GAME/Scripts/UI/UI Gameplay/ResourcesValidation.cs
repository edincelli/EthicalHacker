#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Newtonsoft.Json;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

public sealed class ResourcesValidation : MonoBehaviour
{
    private const string Key = "EthicalHacker.ResourcesValidation";
    private static readonly BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private static string Output => Path.GetFullPath("Library/ResourcesValidation");
    private static int assertions;

    public static void ConfigureAndRun()
    {
        try
        {
            ConfigureAssets();
            Run();
        }
        catch (Exception ex) { Fail(ex); }
    }

    public static void Run()
    {
        try
        {
            Directory.CreateDirectory(Output);
            File.Delete(Path.Combine(Output, "failure.txt"));
            File.Delete(Path.Combine(Output, "result.txt"));
            assertions = 0;
            DataTests();
            SessionState.SetInt(Key + ".Assertions", assertions);
            SessionState.SetBool(Key, true);
            EditorSceneManager.OpenScene("Assets/_GAME/Scenes/GameGlobe.unity");
            EditorApplication.isPlaying = true;
        }
        catch (Exception ex) { Fail(ex); }
    }

    private static void ConfigureAssets()
    {
        const string prefabPath = "Assets/_GAME/Prefabs/UI_Game/ScenarioStageUIElement.prefab";
        var prefab = PrefabUtility.LoadPrefabContents(prefabPath);
        try
        {
            var stage = prefab.GetComponent<UIStageElement>();
            var serialized = new SerializedObject(stage);
            var parent = serialized.FindProperty("resourcesButtonParent");
            var buttonParent = parent.objectReferenceValue as GameObject;
            if (buttonParent == null)
                buttonParent = prefab.GetComponentsInChildren<Transform>(true)
                    .Single(transform => transform.name == "ResourcesButtonParent").gameObject;
            var button = buttonParent.GetComponentInChildren<Button>(true);
            if (button == null) throw new InvalidOperationException("The authored resources button is missing.");
            while (button.onClick.GetPersistentEventCount() > 0)
                UnityEventTools.RemovePersistentListener(button.onClick, 0);
            UnityEventTools.AddPersistentListener(button.onClick, stage.ResourcesClick);
            parent.objectReferenceValue = buttonParent;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(prefab, prefabPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(prefab); }

        var scene = EditorSceneManager.OpenScene("Assets/_GAME/Scenes/GameGlobe.unity");
        var screen = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<ResourcesUI>(true)).Single();
        var screenData = new SerializedObject(screen);
        var buttonsParent = (Transform)screenData.FindProperty("buttonsParent").objectReferenceValue;
        var listLayout = buttonsParent.GetComponent<VerticalLayoutGroup>();
        listLayout.childControlHeight = true;
        listLayout.childForceExpandHeight = false;
        var text = (TextMeshProUGUI)screenData.FindProperty("textMeshProUGUI").objectReferenceValue;
        if (text.GetComponentInParent<ScrollRect>(true) == null)
        {
            var old = text.rectTransform;
            var go = new GameObject("ResourceContentScroll", typeof(RectTransform), typeof(Image), typeof(RectMask2D), typeof(ScrollRect));
            go.layer = text.gameObject.layer;
            var viewport = go.GetComponent<RectTransform>();
            viewport.SetParent(old.parent, false);
            viewport.anchorMin = old.anchorMin;
            viewport.anchorMax = old.anchorMax;
            viewport.pivot = old.pivot;
            viewport.sizeDelta = old.sizeDelta;
            viewport.anchoredPosition = old.anchoredPosition;
            go.GetComponent<Image>().color = new Color(0, 0, 0, 0.01f);
            old.SetParent(viewport, false);
            old.anchorMin = new Vector2(0, 1);
            old.anchorMax = Vector2.one;
            old.pivot = new Vector2(0.5f, 1);
            old.anchoredPosition = Vector2.zero;
            old.sizeDelta = Vector2.zero;
            var fitter = text.gameObject.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var scroll = go.GetComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = old;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 35;
            text.textWrappingMode = TextWrappingModes.Normal;
            text.overflowMode = TextOverflowModes.Overflow;
            text.alignment = TextAlignmentOptions.TopLeft;
            text.text = "No resources available.";
        }
        var listScroll = buttonsParent.GetComponentInParent<ScrollRect>(true).GetComponent<RectTransform>();
        listScroll.anchorMin = Vector2.zero;
        listScroll.anchorMax = new Vector2(0.32f, 1f);
        listScroll.offsetMin = new Vector2(10, 10);
        listScroll.offsetMax = new Vector2(-10, -65);
        var articleScroll = text.GetComponentInParent<ScrollRect>(true).GetComponent<RectTransform>();
        articleScroll.anchorMin = new Vector2(0.32f, 0f);
        articleScroll.anchorMax = Vector2.one;
        articleScroll.offsetMin = new Vector2(10, 10);
        articleScroll.offsetMax = new Vector2(-10, -65);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
    }

    private static ScenarioData Fixture()
    {
        var scenario = new ScenarioData { id = "resources-validation", name = "Resources validation" };
        scenario.resources.Add(new ResourceData { id = "first", title = new string('W', 120), text = string.Join("\n\n", Enumerable.Repeat("Educational article content: preserve original evidence and document your findings.", 70)) });
        scenario.resources.Add(new ResourceData { id = "second", title = "Second article", text = "<b>Second article body</b>" });
        scenario.stages.Add(new ScenarioStageDialogueData { id = "dialogue", resourceId = "first", stageText = "Review the evidence." });
        scenario.stages.Add(new ScenarioStageHeaderData { id = "header", resourceId = "first", stageText = "Evidence" });
        scenario.stages.Add(new ScenarioStageDecisionData { id = "decision", resourceId = "second" });
        scenario.stages.Add(new ScenarioStageQuestionData { id = "question", resourceId = "second", answers = new List<string> { "Preserve" }, correctAnswerIndex = 0 });
        scenario.skills.Add(new SkillData { id = "skill" });
        scenario.stages.Add(new ScenarioStageUnlockSkillData { id = "unlock", skillId = "skill", resourceId = "first" });
        scenario.stages.Add(new ScenarioStageMapInteractionData { id = "map", resourceId = "second" });
        return scenario;
    }

    private static void DataTests()
    {
        var original = Fixture();
        var snapshot = ScenarioSnapshot.Create(original);
        Check(snapshot.resources.Count == 2 && snapshot.stages.All(s => ScenarioResources.Find(snapshot, s.resourceId) != null), "All stage types and shared references round trip");
        original.resources[0].text = "Changed externally";
        Check(snapshot.resources[0].text != original.resources[0].text, "Snapshot isolates content");
        var old = JsonConvert.DeserializeObject<ScenarioData>("{\"id\":\"old\",\"stages\":[{\"id\":\"s\",\"stageType\":0}]}", ScenarioSnapshot.JsonSettings);
        ScenarioSnapshot.Validate(old);
        Check(old.resources.Count == 0, "Legacy JSON without resources");
        old.resources = null;
        ScenarioSnapshot.Validate(old);
        Check(ScenarioResources.Find(old, "missing") == null, "Null resources and missing lookup");
        ExpectInvalid(s => s.resources.Add(s.resources[0]));
        ExpectInvalid(s => s.resources[0].id = "");
        ExpectInvalid(s => s.resources[0].title = " ");
        ExpectInvalid(s => s.resources[0].text = null);
        ExpectInvalid(s => s.stages[0].resourceId = "missing");
    }

    private static void ExpectInvalid(Action<ScenarioData> change)
    {
        var scenario = Fixture();
        change(scenario);
        try { ScenarioSnapshot.Validate(scenario); }
        catch (InvalidOperationException) { Check(true, "Invalid resource data rejected"); return; }
        throw new Exception("Invalid resource data accepted.");
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Initialize()
    {
        if (!SessionState.GetBool(Key, false)) return;
        assertions = SessionState.GetInt(Key + ".Assertions", 0);
        SaveLoad.ValidationSaveDirectory = Path.Combine(Output, "Slots");
        if (!SaveLoad.CreateNewSave("ResourcesValidation", new ContentPack { Manifest = new ContentPackManifest { contentId = "validation" } }, Fixture()))
        { Fail(new Exception("Could not create validation save.")); return; }
        var runner = new GameObject("ResourcesValidation").AddComponent<ResourcesValidation>();
        DontDestroyOnLoad(runner);
        runner.StartCoroutine(runner.RuntimeTests());
    }

    private IEnumerator RuntimeTests()
    {
        yield return null;
        yield return null;
        Exception error = null;
        try
        {
            var save = SaveLoad.CurrentSaveInfo;
            var screen = (ResourcesUI)UIManager.Instance.GetScreen("ResourcesUI");
            ResourcesUI.Open("second");
            var text = (TextMeshProUGUI)typeof(ResourcesUI).GetField("textMeshProUGUI", Private).GetValue(screen);
            Check(text.text.Contains("Second article body"), "Stage entry selects requested resource");
            ResourcesUI.Open();
            Check(text.text.Contains("preserve original evidence"), "Global entry selects first article");
            var buttons = (Transform)typeof(ResourcesUI).GetField("buttonsParent", Private).GetValue(screen);
            Check(buttons.GetComponentsInChildren<ButtonImproved>().Length == 2, "Repeated opening has no active duplicate buttons");
            foreach (var button in buttons.GetComponentsInChildren<ButtonImproved>())
            {
                var label = button.GetComponentInChildren<TextMeshProUGUI>();
                Check(button.ContentSizeFitter.horizontalFit == ContentSizeFitter.FitMode.Unconstrained && label.overflowMode == TextOverflowModes.Ellipsis && label.textWrappingMode == TextWrappingModes.NoWrap, "Fixed width and ellipsis");
            }
            Check(text.GetComponentInParent<ScrollRect>(true).content == text.rectTransform, "Article scrolling wired");
            var stage = Instantiate((UIStageElement)typeof(GameUI).GetField("stagePrefab", Private).GetValue(GameUI.Instance));
            var resourceParent = (GameObject)typeof(UIStageElement).GetField("resourcesButtonParent", Private).GetValue(stage);
            stage.SetupStage(save.scenarioSnapshot.stages[1]);
            Check(resourceParent.activeSelf, "Active stage shows assigned article");
            stage.SetupStage(new ScenarioStageHeaderData { id = "unassigned", stageText = "No resource" });
            Check(!resourceParent.activeSelf, "Unassigned active stage hides resource button");
            stage.SetupHistory("Historical stage", null, save.scenarioSnapshot.stages[1]);
            Check(resourceParent.activeSelf, "Historical stage keeps resource access");
            stage.ResourcesClick();
            Check(text.text.Contains("preserve original evidence"), "Historical stage opens its article");
            stage.SetupHistory("POI or completion");
            Check(!resourceParent.activeSelf, "POI and completion hide resources");
            Destroy(stage.gameObject);
            Check(SaveLoad.SaveCurrentGame(), "Save with resources");
            var store = new SaveFileStore(SaveLoad.ValidationSaveDirectory);
            var restored = store.Read("ResourcesValidation", out _);
            Check(restored.scenarioSnapshot.resources.Count == 2 && restored.scenarioSnapshot.stages[0].resourceId == "first", "Resources persist in saved snapshot");

        }
        catch (Exception ex) { error = ex; }
        if (error != null) { Fail(error); yield break; }
        Capture(1280, 720);
        Capture(800, 900);
        SaveLoad.CurrentSaveInfo.scenarioSnapshot.resources = null;
        foreach (var stage in SaveLoad.CurrentSaveInfo.scenarioSnapshot.stages) stage.resourceId = null;
        ResourcesUI.Open();
        var empty = (TextMeshProUGUI)typeof(ResourcesUI).GetField("textMeshProUGUI", Private).GetValue(UIManager.Instance.GetScreen("ResourcesUI"));
        if (empty.text != "No resources available.") { Fail(new Exception("Empty state failed")); yield break; }
        yield return UnityEngine.SceneManagement.SceneManager.LoadSceneAsync("EditorScene");
        yield return null;
        yield return null;
        try
        {
            AuthoringTests();
            File.WriteAllText(Path.Combine(Output, "result.txt"), "PASS: " + assertions + " assertions; empty state verified");
        }
        catch (Exception ex) { Fail(ex); yield break; }
        SessionState.SetBool(Key, false);
        EditorApplication.Exit(0);
    }

    private static void AuthoringTests()
    {
        var scenario = Fixture();
        var folder = Path.Combine(Output, "ContentPack");
        Directory.CreateDirectory(folder);
        var pack = new ContentPack { Manifest = new ContentPackManifest { contentId = "validation" }, BaseUrl = folder };
        pack.ScenarioDatas.Add(scenario);
        ContentEditorManager.OpenContentPack(pack);
        ContentEditorManager.OpenScenario(scenario);
        var screen = UIManager.Instance.GetScreen("ScenarioUI");
        var add = screen.GetComponentsInChildren<Button>(true).Single(b => b.name == "add_resource");
        add.onClick.Invoke();
        Check(scenario.resources.Count == 3 && !string.IsNullOrWhiteSpace(scenario.resources[2].id), "Editor generates resource IDs");
        scenario.resources[2].title = "New article";
        scenario.resources[2].text = "New body";
        var inspector = screen.GetComponentInChildren<RuntimeInspectorNamespace.RuntimeInspector>(true);
        inspector.Refresh();
        var controls = screen.GetComponentsInChildren<Button>(true).Where(b => b.name == "add_resource").ToArray();
        Check(controls.Length == 1, "Editor refresh preserves a single Add Resource control");
        var added = scenario.resources[2];
        var up = screen.GetComponentsInChildren<Button>(true).Single(b => b.name == "move_up" && b.transform.parent.Find("__stage_id_label")?.GetComponent<Text>()?.text == added.id);
        up.onClick.Invoke();
        Check(scenario.resources[1] == added, "Editor reorders resources");
        screen.GetComponentsInChildren<Button>(true).Single(b => b.name == "move_down" && b.transform.parent.Find("__stage_id_label")?.GetComponent<Text>()?.text == added.id).onClick.Invoke();
        var pick = screen.GetComponentsInChildren<Button>(true).First(b => b.name == "choose_resource");
        pick.onClick.Invoke();
        var modal = UIManager.Instance.GetScreen("ContentUI");
        modal.GetComponentsInChildren<ButtonImproved>().Last(b => b.ButtonText == "None").OnClick.Invoke();
        Check(string.IsNullOrEmpty(scenario.stages[0].resourceId), "Editor selects None");
        screen.GetComponentsInChildren<Button>(true).First(b => b.name == "choose_resource").onClick.Invoke();
        modal.GetComponentsInChildren<ButtonImproved>().Last(b => b.ButtonText.Contains("[second]")).OnClick.Invoke();
        Check(scenario.stages[0].resourceId == "second", "Editor assigns by title");
        var resourceRows = screen.GetComponentsInChildren<Button>(true).Where(b => b.name == "delete" && b.transform.parent.Find("__stage_id_label")?.GetComponent<Text>()?.text == "second").ToArray();
        Check(resourceRows.Length == 1, "Editor resource deletion control available");
        resourceRows[0].onClick.Invoke();
        Check(scenario.resources.Count == 3, "Linked deletion waits for confirmation");
        modal.GetComponentsInChildren<ButtonImproved>().Last(b => b.ButtonText == "Delete").OnClick.Invoke();
        Check(scenario.resources.Count == 2 && scenario.stages.All(stage => stage.resourceId != "second"), "Confirmed deletion clears all assignments");
        Check(ContentManager.SaveContent(pack), "Editor content saves successfully");
        var read = JsonConvert.DeserializeObject<ScenarioData>(File.ReadAllText(Path.Combine(folder, scenario.id + ".json")), ScenarioSnapshot.JsonSettings);
        Check(read.resources.Count == 2 && read.resources[1].text == "New body", "Edited resources reload from JSON");
        string before = File.ReadAllText(Path.Combine(folder, scenario.id + ".json"));
        scenario.resources[0].text = " ";
        Check(!ContentManager.SaveContent(pack), "Invalid content is blocked at editor save boundary");
        Check(File.ReadAllText(Path.Combine(folder, scenario.id + ".json")) == before, "Rejected save leaves existing file unchanged");
    }

    private static void Capture(int width, int height)
    {
        Canvas.ForceUpdateCanvases();
        var canvas = GameUI.Instance.GetComponentInParent<Canvas>();
        var go = new GameObject("ResourceCaptureCamera");
        var camera = go.AddComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.025f, 0.04f, 0.07f);
        camera.cullingMask = 1 << LayerMask.NameToLayer("UI");
        camera.transform.position = new Vector3(0, 0, -10);
        var mode = canvas.renderMode;
        var oldCamera = canvas.worldCamera;
        var distance = canvas.planeDistance;
        var target = new RenderTexture(width, height, 24);
        camera.targetTexture = target;
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = camera;
        canvas.planeDistance = 1;
        Canvas.ForceUpdateCanvases();
        camera.Render();
        var texture = new Texture2D(width, height, TextureFormat.RGB24, false);
        var previous = RenderTexture.active;
        RenderTexture.active = target;
        texture.ReadPixels(new Rect(0, 0, width, height), 0, 0);
        texture.Apply();
        File.WriteAllBytes(Path.Combine(Output, $"resources-{width}x{height}.png"), texture.EncodeToPNG());
        RenderTexture.active = previous;
        canvas.renderMode = mode;
        canvas.worldCamera = oldCamera;
        canvas.planeDistance = distance;
        Destroy(texture);
        target.Release();
        Destroy(target);
        Destroy(go);
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
        assertions++;
        Debug.Log("RESOURCES PASS: " + message);
    }

    private static void Fail(Exception ex)
    {
        SessionState.SetBool(Key, false);
        Directory.CreateDirectory(Output);
        File.WriteAllText(Path.Combine(Output, "failure.txt"), ex.ToString());
        Debug.LogException(ex);
        EditorApplication.Exit(1);
    }
}
#endif
