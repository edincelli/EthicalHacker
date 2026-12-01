using System;
using System.Collections.Generic;
using UnityEngine;
using System.IO;

public static class SaveLoad
{
    public const int SlotCount = 5;
    private const string SaveSlotKeyPrefix = "SaveSlot";

    public static string CurrentSaveSlotKey { get; private set; }
    public static SaveInfo CurrentSaveInfo { get; private set; }

    public static event Action StatsChanged;
    public static event Action SavesChanged;

    public static List<SaveInfo> SaveInfos
    {
        get
        {
            if (!isInitialized)
                LoadSaveInfos();

            return saveInfos;
        }
    }

    private static List<SaveInfo> saveInfos = new List<SaveInfo>();
    private static bool isInitialized = false;
#if UNITY_EDITOR
    public static string ValidationSaveDirectory { get; set; }
#endif
    private static SaveFileStore Store => new SaveFileStore(
#if UNITY_EDITOR
        ValidationSaveDirectory ??
#endif
        Path.Combine(Application.persistentDataPath, "Saves"));
    private static readonly Dictionary<int, string> slotErrors = new Dictionary<int, string>();
    public static string GetSlotError(int slotIndex) => slotErrors.TryGetValue(slotIndex, out var error) ? error : null;
    public static bool CurrentSaveRecovered { get; private set; }
    public static event Action<string> SaveFailed;

    public static void SetCurrentSaveSlot(int slotIndex)
    {
        LoadSaveInfos();
        CurrentSaveSlotKey = GetSaveKey(slotIndex);
        CurrentSaveInfo = GetSaveInfo(slotIndex);
        CurrentSaveRecovered = false;
        if (CurrentSaveInfo != null)
        {
            try
            {
                CurrentSaveInfo = Store.Read(CurrentSaveSlotKey, out bool recovered);
                CurrentSaveRecovered = recovered;
            }
            catch (Exception ex)
            {
                CurrentSaveInfo = null;
                slotErrors[slotIndex] = ex.Message;
            }
        }
    }

    public static bool CreateNewSave(string slotKey, ContentPack contentPack, ScenarioData scenarioData)
    {
        ScenarioData snapshot;
        try { snapshot = ScenarioSnapshot.Create(scenarioData); }
        catch (Exception ex)
        {
            ShowError("Cannot start scenario", ex.Message);
            return false;
        }
        CurrentSaveSlotKey = string.IsNullOrEmpty(slotKey) ? SaveSlotKeyPrefix + "_Dev" : slotKey;
        CurrentSaveRecovered = false;
        CurrentSaveInfo = new SaveInfo
        {
            slotId = CurrentSaveSlotKey,
            scenarioName = scenarioData.name,
            saveDateTime = System.DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss"),

            sourceTypeName = contentPack.SourceType.ToString(),
            sourceBaseUrl = contentPack.BaseUrl,
            sourceContentPackId = contentPack.ContentPackId,
            sourceScenarioId = scenarioData.id,

            stageIndex = -1,
            scenarioSnapshot = snapshot
        };
        ScenarioManager.SetCurrentScenario(snapshot);
        return SaveCurrentGame();
    }

    public static bool SaveCurrentGame()
    {
        if (CurrentSaveInfo == null) return false;
        CurrentSaveInfo.saveDateTime = DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss");
        try
        {
            Store.Write(CurrentSaveInfo);
            SynchronizeFiles();
            isInitialized = false;
            SavesChanged?.Invoke();
            return true;
        }
        catch (Exception ex)
        {
            Debug.LogError($"Could not save game: {ex}");
            SaveFailed?.Invoke(ex.Message);
            ShowError("Save failed", "Progress could not be saved. " + ex.Message);
            return false;
        }
    }

    public static void ShowError(string title, string message)
    {
        ContentUI.SetupContentUI(title, message);
        ContentUI.AddButton("OK").OnClick.AddListener(() => UIManager.Instance.ShowScreen(
            UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "GameGlobe" ? "GameUI" : "SavesUI"));
    }

#if UNITY_WEBGL && !UNITY_EDITOR
    [System.Runtime.InteropServices.DllImport("__Internal")]
    private static extern void SynchronizeSaveFiles();
#endif
    private static void SynchronizeFiles()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        SaveFileSync.EnsureReceiver();
        SynchronizeSaveFiles();
#endif
    }

    public static SaveInfo GetSaveInfo(int slotIndex)
    {
        if (!isInitialized)
            LoadSaveInfos();

        if (saveInfos.Count == 0)
            return null;

        string slotKey = GetSaveKey(slotIndex);

        for (int i = 0; i < saveInfos.Count; i++)
        {
            if (saveInfos[i].slotId == slotKey)
                return saveInfos[i];
        }

        return null;
    }

    public static bool DeleteSave(int slotIndex)
    {
        try
        {
            string slotKey = GetSaveKey(slotIndex);
            Store.Delete(slotKey);
            if (CurrentSaveSlotKey == slotKey)
            {
                CurrentSaveSlotKey = null;
                CurrentSaveInfo = null;
                CurrentSaveRecovered = false;
            }
            SynchronizeFiles();
            LoadSaveInfos();
            SavesChanged?.Invoke();
            return true;
        }
        catch (Exception ex)
        {
            ShowError("Could not delete save", ex.Message);
            return false;
        }
    }

    public static void LoadSaveInfos()
    {
        saveInfos.Clear();
        slotErrors.Clear();
        for (int i = 0; i < SlotCount; i++)
        {
            string slot = GetSaveKey(i);
            try
            {
                if (Store.Exists(slot)) saveInfos.Add(Store.Read(slot, out _));
            }
            catch (Exception ex) { slotErrors[i] = ex.Message; }
        }
        isInitialized = true;
    }

    internal static void NotifyStatsChanged()
    {
        StatsChanged?.Invoke();
    }

    public static void ChangeMoney(int amount, string activity, string description)
    {
        if (CurrentSaveInfo == null || amount == 0)
            return;

        if (CurrentSaveInfo.moneyHistory == null)
            CurrentSaveInfo.moneyHistory = new List<SaveInfo.MoneyTransaction>();

        CurrentSaveInfo.statMoney += amount;
        CurrentSaveInfo.moneyHistory.Add(new SaveInfo.MoneyTransaction
        {
            timestampUtc = DateTime.UtcNow.ToString("O", System.Globalization.CultureInfo.InvariantCulture),
            amount = amount,
            activity = activity,
            description = description
        });
    }

    private static string GetSaveKey(int slotIndex)
    {
        if(slotIndex <0)
            return $"{SaveSlotKeyPrefix}_Dev";

        return $"{SaveSlotKeyPrefix}{slotIndex}";
    }
}
