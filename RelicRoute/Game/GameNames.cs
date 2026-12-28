using System.Globalization;
using Dalamud.Utility;
using Lumina.Excel.Sheets;

namespace RelicRoute.Game;

internal static class GameNames
{
    public static string JobName(uint job) =>
        CultureInfo.InvariantCulture.TextInfo.ToTitleCase(Services.DataManager.GetExcelSheet<ClassJob>().GetRow(job).Name.ExtractText());

    public static string DutyName(uint duty) =>
        Services.DataManager.GetExcelSheet<ContentFinderCondition>().GetRowOrDefault(duty)?.Name.ExtractText().FirstCharToUpper() ?? "?";

    public static string QuestName(uint quest) =>
        new string([.. (Services.DataManager.GetExcelSheet<Quest>().GetRowOrDefault(quest)?.Name.ExtractText() ?? string.Empty).Where(c => !char.IsBetween(c, '\ue000', '\uf8ff'))]).Trim();
}
