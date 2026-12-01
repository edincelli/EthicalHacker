using TMPro;
using UnityEngine;
using UnityEngine.Events;

public class TextPrinter : MonoBehaviour
{
    private const float MaxPrintDuration = 1f;

    [SerializeField] private float printDelay = 0.1f;

    [Space]
    [SerializeField] private TextMeshProUGUI bgTextComponent;
    [SerializeField] private TextMeshProUGUI mainTextComponent;

    private bool initialized;
    private string fullText;
    private int characterCount;
    private float printDuration;
    private float timer;
    private UnityAction onPrintingFinished;

    public void SetText(string text)
    {
        PrepareText(text);
        mainTextComponent.maxVisibleCharacters = int.MaxValue;
        initialized = false;
        enabled = false;
        onPrintingFinished = null;
    }

    public void PrintText(string text, UnityAction printingFinishedAction)
    {
        if (initialized)
            return;

        PrepareText(text);
        onPrintingFinished = printingFinishedAction;
        printDuration = Mathf.Clamp(characterCount * printDelay, 0f, MaxPrintDuration);
        timer = 0f;
        mainTextComponent.maxVisibleCharacters = 0;
        initialized = true;
        enabled = true;

        if (characterCount == 0 || printDuration <= 0f)
            FinishPrinting();
    }

    private void PrepareText(string text)
    {
        // Parse complete markup once so partial tags and literal HTML never flash on screen.
        fullText = text ?? string.Empty;
        mainTextComponent.text = fullText;
        mainTextComponent.maxVisibleCharacters = int.MaxValue;
        mainTextComponent.ForceMeshUpdate(true);
        characterCount = mainTextComponent.textInfo.characterCount;
        bgTextComponent.text = text ?? string.Empty;
        // Retain the layout placeholder without inline colors making it visible.
        bgTextComponent.maxVisibleCharacters = 0;
    }

    private void Update()
    {
        if (!initialized)
            return;

        if (Input.GetKeyDown(KeyCode.Space))
        {
            FinishPrinting();
            return;
        }

        timer += Time.unscaledDeltaTime;
        if (timer >= printDuration)
        {
            FinishPrinting();
            return;
        }

        mainTextComponent.maxVisibleCharacters = Mathf.FloorToInt(characterCount * (timer / printDuration));
    }

    private void FinishPrinting()
    {
        mainTextComponent.maxVisibleCharacters = int.MaxValue;
        initialized = false;
        enabled = false;
        var callback = onPrintingFinished;
        onPrintingFinished = null;
        callback?.Invoke();
    }
}
