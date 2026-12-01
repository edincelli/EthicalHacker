using System;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;

public class MoneyUI : UIScreen
{
    private static readonly CultureInfo DisplayCulture = CultureInfo.GetCultureInfo("en-US");
    private static readonly Regex RichTextTags = new Regex("<[^>]*>");
    private static readonly Regex Whitespace = new Regex(@"\s+");
    private const int ActivityCharacterLimit = 50;

    [SerializeField] private TextMeshProUGUI moneyHistoryTMP;

    public override void Back() => ShowGameUI();

    public void ShowGameUI()
    {
        UIManager.Instance.ShowScreen("GameUI");
    }

    private void OnEnable()
    {
        if (Application.isPlaying == false)
            return;

        SaveLoad.StatsChanged += PrepareMoneyHistory;
        PrepareMoneyHistory();
    }

    private void OnDisable()
    {
        SaveLoad.StatsChanged -= PrepareMoneyHistory;
    }

    private void PrepareMoneyHistory()
    {
        if (moneyHistoryTMP == null)
            return;

        SaveInfo save = SaveLoad.CurrentSaveInfo;
        StringBuilder text = new StringBuilder();
        text.Append("<size=200%>Balance: <b>")
            .Append(FormatMoney(save != null ? save.statMoney : 0))
            .Append("</b></size>\n\n");

        if (save?.moneyHistory == null || save.moneyHistory.Count == 0)
        {
            text.Append("No transactions yet.");
        }
        else
        {
            for (int i = save.moneyHistory.Count - 1; i >= 0; i--)
            {
                SaveInfo.MoneyTransaction transaction = save.moneyHistory[i];
                if (transaction == null)
                    continue;

                string date = DateTime.TryParse(transaction.timestampUtc, CultureInfo.InvariantCulture,
                    DateTimeStyles.RoundtripKind, out DateTime timestamp)
                    ? timestamp.ToLocalTime().ToString("MM/dd/yyyy h:mm tt", DisplayCulture)
                    : "Unknown date";

                text.Append(date).Append("<pos=15em><b>");
                if (transaction.amount > 0)
                    text.Append('+');
                text.Append(FormatMoney(transaction.amount))
                    .Append("</b><pos=24em><noparse>")
                    .Append(FormatActivity(transaction))
                    .Append("</noparse>\n");
            }
        }

        moneyHistoryTMP.richText = true;
        moneyHistoryTMP.enableWordWrapping = false;
        moneyHistoryTMP.text = text.ToString();
    }

    private static string FormatMoney(int amount)
    {
        // Use an explicit minus sign rather than accounting-style parentheses.
        return (amount < 0 ? "-$" : "$") + Math.Abs((long)amount).ToString("N0", DisplayCulture);
    }

    private static string FormatActivity(SaveInfo.MoneyTransaction transaction)
    {
        string activity = string.IsNullOrWhiteSpace(transaction.description)
            ? transaction.activity ?? string.Empty
            : $"{transaction.activity}: {transaction.description}";
        activity = Whitespace.Replace(RichTextTags.Replace(activity, string.Empty), " ").Trim();
        StringInfo characters = new StringInfo(activity);
        return characters.LengthInTextElements > ActivityCharacterLimit
            ? characters.SubstringByTextElements(0, ActivityCharacterLimit - 1) + "…"
            : activity;
    }
}
