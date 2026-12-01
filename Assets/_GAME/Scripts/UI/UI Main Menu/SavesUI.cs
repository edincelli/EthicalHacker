using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class SavesUI : UIScreen
{
    [Space]
    [SerializeField] private ButtonImproved saveSlotButton0;
    [SerializeField] private ButtonImproved saveSlotButton1;
    [SerializeField] private ButtonImproved saveSlotButton2;

    [Space]
    [SerializeField] private ButtonImproved DeleteSaveButton0;
    [SerializeField] private ButtonImproved DeleteSaveButton1;
    [SerializeField] private ButtonImproved DeleteSaveButton2;

    private ButtonImproved[] slotButtons;
    private ButtonImproved[] deleteButtons;

    private SaveInfo SaveInfo => SaveLoad.CurrentSaveInfo;

    public void LoadSaveSlot(int slotIndex)
    {
        SaveLoad.SetCurrentSaveSlot(slotIndex);

        if (SaveLoad.CurrentSaveInfo != null)
        {
            ScenarioManager.SetCurrentScenario(SaveInfo.scenarioSnapshot);
            SceneManager.LoadScene("GameGlobe");
        }
        else
        {
            string error = SaveLoad.GetSlotError(slotIndex);
            if (error != null) SaveLoad.ShowError("Cannot load save", error);
            else UIManager.Instance.ShowScreen("NewGameUI");
        }

    }

    public void DeleteSaveSlot(int slotIndex)
    {
        string slotName = GetSaveSlotButtonText(slotIndex);
        ContentUI.SetupContentUI("Delete Save", $"Are you sure you want to delete this save?\n\n{slotName}");

        ContentUI.AddButton("Yes").OnClick.AddListener(() =>
        {
            if (!SaveLoad.DeleteSave(slotIndex)) return;
            UIManager.Instance.ShowScreen("SavesUI");
            RefreshSlots();
        });

        ContentUI.AddButton("No").OnClick.AddListener(() =>
        {
            UIManager.Instance.ShowScreen("SavesUI");
        });
    }

    public override void Back()
    {
        UIManager.Instance.ShowScreen("MainMenuUI");
    }

    private void OnEnable()
    {
        if (Application.isPlaying == false)
            return;

        EnsureSlotButtons();
        SaveLoad.SavesChanged += RefreshSlots;
        RefreshSlots();
    }

    private void OnDisable()
    {
        SaveLoad.SavesChanged -= RefreshSlots;
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        if (hasFocus && Application.isPlaying && isActiveAndEnabled)
            RefreshSlots();
    }

    private void EnsureSlotButtons()
    {
        if (slotButtons != null) return;

        slotButtons = new ButtonImproved[SaveLoad.SlotCount];
        deleteButtons = new ButtonImproved[SaveLoad.SlotCount];
        slotButtons[0] = saveSlotButton0;
        slotButtons[1] = saveSlotButton1;
        slotButtons[2] = saveSlotButton2;
        deleteButtons[0] = DeleteSaveButton0;
        deleteButtons[1] = DeleteSaveButton1;
        deleteButtons[2] = DeleteSaveButton2;

        for (int i = 3; i < SaveLoad.SlotCount; i++)
        {
            var slot = Instantiate(saveSlotButton2, saveSlotButton2.transform.parent);
            slot.name = $"Save{i + 1}";
            slot.transform.SetSiblingIndex(saveSlotButton2.transform.GetSiblingIndex() + i - 2);
            slotButtons[i] = slot;
            deleteButtons[i] = slot.transform.Find(DeleteSaveButton2.name).GetComponent<ButtonImproved>();
        }

        for (int i = 0; i < SaveLoad.SlotCount; i++)
        {
            int slotIndex = i;
            // Replace serialized callbacks so cloned rows target their own slot.
            slotButtons[i].ButtonComponent.onClick = new Button.ButtonClickedEvent();
            slotButtons[i].OnClick.AddListener(() => LoadSaveSlot(slotIndex));
            deleteButtons[i].ButtonComponent.onClick = new Button.ButtonClickedEvent();
            deleteButtons[i].OnClick.AddListener(() => DeleteSaveSlot(slotIndex));
        }
    }

    private void RefreshSlots()
    {
        SaveLoad.LoadSaveInfos();
        for (int i = 0; i < SaveLoad.SlotCount; i++)
        {
            slotButtons[i].ButtonText = $"Slot {i + 1}: {GetSaveSlotButtonText(i)}";
            deleteButtons[i].gameObject.SetActive(SaveLoad.GetSaveInfo(i) != null || SaveLoad.GetSlotError(i) != null);
        }
        LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)saveSlotButton0.transform.parent);
    }

    private string GetSaveSlotButtonText(int saveInfoIndex)
    {
        SaveInfo saveInfo = SaveLoad.GetSaveInfo(saveInfoIndex);

        if (saveInfo == null)
            return SaveLoad.GetSlotError(saveInfoIndex) == null ? "New Game" : "Unavailable save";

        return $"{saveInfo.scenarioName} <size=80%>{saveInfo.saveDateTime}</size>";
    }
}
