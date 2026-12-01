using UnityEngine;

public sealed class SaveFileSync : MonoBehaviour
{
    public static void EnsureReceiver()
    {
        if (GameObject.Find("SaveFileSync") != null) return;
        var receiver = new GameObject("SaveFileSync");
        receiver.AddComponent<SaveFileSync>();
        DontDestroyOnLoad(receiver);
    }

    public void OnSyncFailed(string message)
    {
        SaveLoad.ShowError("Save synchronization failed", "Your progress could not be stored in the browser. " + message);
    }
}
