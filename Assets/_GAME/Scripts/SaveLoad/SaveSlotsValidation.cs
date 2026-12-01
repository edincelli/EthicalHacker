#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Run in a separate Unity batch process with -executeMethod SaveSlotsValidation.Run.</summary>
public static class SaveSlotsValidation
{
    private static int assertions;
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

    public static void Run()
    {
        string directory = Path.GetFullPath("Library/SaveSlotsValidation/" + Guid.NewGuid().ToString("N"));
        string originalDirectory = SaveLoad.ValidationSaveDirectory;
        int changes = 0;
        Action changed = () => changes++;
        try
        {
            SaveLoad.ValidationSaveDirectory = directory;
            SaveLoad.SavesChanged += changed;
            var scenario = new ScenarioData { id = "slots", name = "Slot validation" };
            scenario.stages.Add(new ScenarioStageHeaderData { id = "header", stageText = "Test" });
            var pack = new ContentPack { Manifest = new ContentPackManifest { contentId = "validation" } };
            Check(SaveLoad.SlotCount == 5, "Five slots are supported");
            for (int i = 0; i < SaveLoad.SlotCount; i++)
                Check(SaveLoad.CreateNewSave($"SaveSlot{i}", pack, scenario), $"Create slot {i + 1}");
            SaveLoad.LoadSaveInfos();
            Check(SaveLoad.SaveInfos.Count == 5 && changes == 5, "All slots load and notify changes");

            var scene = EditorSceneManager.OpenScene("Assets/_GAME/Scenes/MainMenu.unity");
            var screen = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<SavesUI>(true)).Single();
            screen.gameObject.SetActive(true);
            typeof(SavesUI).GetMethod("EnsureSlotButtons", Private).Invoke(screen, null);
            var slots = (ButtonImproved[])typeof(SavesUI).GetField("slotButtons", Private).GetValue(screen);
            var deletes = (ButtonImproved[])typeof(SavesUI).GetField("deleteButtons", Private).GetValue(screen);
            Action refresh = () => typeof(SavesUI).GetMethod("RefreshSlots", Private).Invoke(screen, null);
            refresh();
            Check(slots.Length == 5 && slots.Distinct().Count() == 5, "Five distinct slot rows");
            Check(deletes.Distinct().Count() == 5 && deletes.All(button => button != null), "Five distinct delete buttons");
            Check(slots[4].ButtonText.Contains("Slot 5: Slot validation"), "Fifth slot displays saved data");
            Check(slots[4].OnClick.GetPersistentEventCount() == 0, "Cloned row does not retain slot-three callback");

            SaveLoad.SetCurrentSaveSlot(4);
            Check(SaveLoad.CurrentSaveInfo != null, "Select fifth slot");
            Check(SaveLoad.DeleteSave(4), "Delete selected fifth slot");
            Check(SaveLoad.CurrentSaveInfo == null && SaveLoad.CurrentSaveSlotKey == null, "Clear deleted current save");
            Check(!SaveLoad.SaveCurrentGame(), "Deleted save cannot be recreated by autosave");
            refresh();
            Check(slots[4].ButtonText == "Slot 5: New Game" && !deletes[4].gameObject.activeSelf,
                "Deleted save disappears and delete button hides");
            Check(SaveLoad.GetSaveInfo(0) != null && SaveLoad.SaveInfos.Count == 4, "Other saves remain intact");
            File.Delete(Path.Combine(directory, "SaveSlot0.json"));
            refresh();
            Check(slots[0].ButtonText == "Slot 1: New Game", "Refresh detects external deletion");
            File.WriteAllText(Path.Combine(directory, "SaveSlot3.json"), "{broken");
            refresh();
            Check(slots[3].ButtonText == "Slot 4: Unavailable save" && deletes[3].gameObject.activeSelf,
                "Corrupt slots remain deletable");
            Check(SaveLoad.DeleteSave(3), "Delete corrupt slot");
            refresh();
            Check(SaveLoad.GetSlotError(3) == null && slots[3].ButtonText == "Slot 4: New Game", "Clear stale slot errors");
            typeof(SavesUI).GetMethod("EnsureSlotButtons", Private).Invoke(screen, null);
            Check(slots[0].transform.parent.GetComponentsInChildren<ButtonImproved>(true).Count() == 11,
                "Repeated initialization does not duplicate rows");
            Debug.Log($"SAVE SLOT VALIDATION PASSED: {assertions} assertions");
            EditorApplication.Exit(0);
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            EditorApplication.Exit(1);
        }
        finally
        {
            SaveLoad.SavesChanged -= changed;
            SaveLoad.ValidationSaveDirectory = originalDirectory;
            SaveLoad.LoadSaveInfos();
        }
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
        assertions++;
    }
}
#endif
