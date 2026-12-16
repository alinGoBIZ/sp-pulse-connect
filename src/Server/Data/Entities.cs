namespace Monitorizare.Server.Data;

public class Employee
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string AgentToken { get; set; } = "";
    /// <summary>Angajatul a fost informat (GDPR). Fără asta, serverul refuză datele lui.</summary>
    public bool IsInformed { get; set; }
    public DateTime? InformedAtUtc { get; set; }
    /// <summary>Ultima dată când serverul a primit date de la agentul acestui angajat (pentru starea live).</summary>
    public DateTime? LastSeenUtc { get; set; }
    public int? DepartmentId { get; set; }
}

public class ActivitySession
{
    public const int MaxTitleLength = 512;

    public long Id { get; set; }
    public int EmployeeId { get; set; }
    public Guid ClientSessionId { get; set; }
    public string ProcessName { get; set; } = "";
    public string WindowTitle { get; set; } = "";
    public DateTime StartUtc { get; set; }
    public DateTime EndUtc { get; set; }
    public bool IsIdle { get; set; }
}

public class Department
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
}

public enum Category { Neutral, Productive, Unproductive }

public class AppCategory
{
    public int Id { get; set; }
    public string Pattern { get; set; } = "";
    public Category Category { get; set; }
}

public class Screenshot
{
    public long Id { get; set; }
    public int EmployeeId { get; set; }
    public DateTime TakenUtc { get; set; }
    public string FilePath { get; set; } = "";
}

public class Settings
{
    public int Id { get; set; } = 1;
    public bool ScreenshotsEnabled { get; set; } = false;
    public int ScreenshotIntervalMinutes { get; set; } = 10;
    public int IdleThresholdSeconds { get; set; } = 300;
}
