namespace Monitorizare.Server.Alerts;

public enum AlertType
{
    /// <summary>Timp neproductiv azi peste prag (minute).</summary>
    UnproductiveOver,
    /// <summary>Agentul nu a mai trimis date de X zile.</summary>
    AgentOfflineDays,
    /// <summary>Inactivitate azi peste prag (minute).</summary>
    IdleOver,
}

/// <summary>Regulă de alertă configurabilă. Pragul e în minute (Unproductive/Idle) sau zile (Offline).</summary>
public class AlertRule
{
    public int Id { get; set; }
    public AlertType Type { get; set; }
    public int Threshold { get; set; }
    public bool Enabled { get; set; } = true;
}

/// <summary>O alertă declanșată pentru un angajat.</summary>
public record FiredAlert(int EmployeeId, string Name, string Message);
