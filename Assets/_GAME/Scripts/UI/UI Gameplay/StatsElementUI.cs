using TMPro;
using UnityEngine;

public class StatsElementUI : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI moneyLabel;
    [SerializeField] private TextMeshProUGUI honorLabel;
    [SerializeField] private TextMeshProUGUI legendLabel;
    [SerializeField] private TextMeshProUGUI progressLabel;
    [Tooltip("Display each label above its value instead of on the same line.")]
    [SerializeField] private bool stackLabelsAndValues = false;

    private void OnEnable()
    {
        if (Application.isPlaying)
        {
            SaveLoad.StatsChanged += Refresh;
            Refresh();
        }
    }

    private void OnDisable()
    {
        if (Application.isPlaying)
        {
            SaveLoad.StatsChanged -= Refresh;
        }
    }

    private void Refresh()
    {
        SaveInfo saveInfo = SaveLoad.CurrentSaveInfo;

        int money = saveInfo != null ? saveInfo.statMoney : 0;
        int honor = saveInfo != null ? saveInfo.statHonor : 0;
        int legend = saveInfo != null ? saveInfo.statLegend : 0;

        if (moneyLabel != null)
            moneyLabel.text = FormatStat("Money", StatisticsPresentation.Money(money));

        if (honorLabel != null)
            honorLabel.text = FormatStat("Alignment", StatisticsPresentation.Alignment(honor));

        if (legendLabel != null)
            legendLabel.text = FormatStat("Score", StatisticsPresentation.Number(legend));

        if (progressLabel != null)
            progressLabel.text = FormatStat("Progress", $"{saveInfo?.ProgressPercent ?? 0}%");
    }

    private string FormatStat(string label, string value)
    {
        return stackLabelsAndValues
            ? $"<size=85%><uppercase>{label}:</uppercase></size>\n<b>{value}</b>"
            : $"{label}: <b>{value}</b>";
    }
}
