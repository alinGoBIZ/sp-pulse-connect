using Monitorizare.Server.Reports;
using Server.Pages;

namespace Monitorizare.Server.Alerts;

public static class AlertEvaluator
{
    /// <summary>Evaluează regulile pe rezumatele de azi și pe starea live. Funcție pură.</summary>
    public static IReadOnlyList<FiredAlert> Evaluate(
        IEnumerable<AlertRule> rules,
        IReadOnlyList<DaySummary> today,
        IReadOnlyList<LiveStatus> live,
        DateTime nowUtc)
    {
        var fired = new List<FiredAlert>();
        foreach (var r in rules.Where(r => r.Enabled))
        {
            switch (r.Type)
            {
                case AlertType.UnproductiveOver:
                    foreach (var d in today)
                    {
                        var unprod = d.Active - d.Productive;
                        if (unprod.TotalMinutes > r.Threshold)
                            fired.Add(new FiredAlert(d.EmployeeId, d.EmployeeName,
                                $"Timp neproductiv azi: {Fmt.Duration(unprod)} (prag {r.Threshold} min)"));
                    }
                    break;

                case AlertType.IdleOver:
                    foreach (var d in today)
                        if (d.Idle.TotalMinutes > r.Threshold)
                            fired.Add(new FiredAlert(d.EmployeeId, d.EmployeeName,
                                $"Inactivitate azi: {Fmt.Duration(d.Idle)} (prag {r.Threshold} min)"));
                    break;

                case AlertType.AgentOfflineDays:
                    // Doar agenți care au trimis cândva date și apoi au tăcut (nu angajații fără agent).
                    foreach (var l in live)
                        if (l.LastSeenUtc is DateTime seen && (nowUtc - seen).TotalDays >= r.Threshold)
                            fired.Add(new FiredAlert(l.EmployeeId, l.Name,
                                $"Agent offline de {(int)(nowUtc - seen).TotalDays} zile (prag {r.Threshold})"));
                    break;
            }
        }
        return fired;
    }
}
