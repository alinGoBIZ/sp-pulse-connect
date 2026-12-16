namespace Monitorizare.Agent.Tracking;

/// <summary>
/// Scoate numele documentului din titlul ferestrei, doar pentru editoare cunoscute și
/// doar când primul segment arată ca un fișier (are extensie de document). Altfel null.
/// Nu citește conținutul fișierelor — doar numele vizibil în bara de titlu.
/// </summary>
public static class FileExtractor
{
    private static readonly HashSet<string> Editors = new(StringComparer.OrdinalIgnoreCase)
    {
        "WINWORD", "EXCEL", "POWERPNT", "notepad", "notepad++", "wordpad",
        "Acrobat", "AcroRd32", "soffice", "Code", "sublime_text",
    };

    private static readonly string[] DocExtensions =
    {
        ".doc", ".docx", ".xls", ".xlsx", ".ppt", ".pptx", ".pdf",
        ".txt", ".csv", ".rtf", ".odt", ".ods", ".odp",
    };

    public static string? PathFromTitle(string processName, string windowTitle)
    {
        if (string.IsNullOrWhiteSpace(processName) || !Editors.Contains(processName)) return null;
        var first = windowTitle.Split(" - ", 2)[0].Trim().TrimStart('*').Trim();
        if (first.Length == 0) return null;
        return DocExtensions.Any(e => first.EndsWith(e, StringComparison.OrdinalIgnoreCase)) ? first : null;
    }
}
