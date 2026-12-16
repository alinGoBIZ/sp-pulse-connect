using System.Globalization;

namespace Server.Pages;

public static class Fmt
{
    public static readonly CultureInfo Ro = CultureInfo.GetCultureInfo("ro-RO");

    /// <summary>„3h 05m”</summary>
    public static string Duration(TimeSpan t) => $"{(int)t.TotalHours}h {t.Minutes:00}m";

    public static string Percent(double score) => (score * 100).ToString("0", Ro) + "%";

    public static string Hours(TimeSpan t) => t.TotalHours.ToString("0.00", Ro);

    public static string CategoryName(Monitorizare.Server.Data.Category c) => c switch
    {
        Monitorizare.Server.Data.Category.Productive => "Productiv",
        Monitorizare.Server.Data.Category.Unproductive => "Neproductiv",
        _ => "Neutru",
    };

    public static DateOnly TodayRo() =>
        DateOnly.FromDateTime(Monitorizare.Server.Reports.ReportService.ToRomania(DateTime.UtcNow));
}
