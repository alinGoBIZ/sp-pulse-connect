using Monitorizare.Server.Data;

namespace Monitorizare.Server.Reports;

/// <summary>Clasifică o aplicație după primul tipar care apare (fără diferență de majuscule) în proces sau titlu.</summary>
public class AppClassifier(IEnumerable<AppCategory> categories)
{
    private readonly List<AppCategory> _categories = categories.Where(c => !string.IsNullOrWhiteSpace(c.Pattern)).ToList();

    public Category Classify(string processName, string windowTitle)
    {
        foreach (var c in _categories)
            if (processName.Contains(c.Pattern, StringComparison.OrdinalIgnoreCase) ||
                windowTitle.Contains(c.Pattern, StringComparison.OrdinalIgnoreCase))
                return c.Category;
        return Category.Neutral;
    }
}
