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
    /// <summary>Versiunea agentului raportată la ultima cerere (antetul X-Agent-Version).</summary>
    public string? AgentVersion { get; set; }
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

/// <summary>Program de lucru global (un singur rând). Doar timpul din program se numără în agregate.</summary>
public class WorkSchedule
{
    public int Id { get; set; }
    public TimeOnly StartLocal { get; set; } = new(0, 0);
    public TimeOnly EndLocal { get; set; } = new(0, 0);
    /// <summary>Zilele lucrătoare ca cifre DayOfWeek (Duminică=0 … Sâmbătă=6), ex. „12345” = Lu–Vi.</summary>
    public string WorkDays { get; set; } = "0123456";

    /// <summary>Program „non-stop” (Start==End, ex. 00:00–00:00): numără toată ziua. Start&gt;End = tură de noapte.</summary>
    public bool CountsWholeDay => EndLocal == StartLocal;
    /// <summary>Tură care trece de miezul nopții (ex. 22:00–06:00).</summary>
    public bool IsOvernight => EndLocal < StartLocal;
    public bool IsWorkDay(DayOfWeek d) => WorkDays.Contains((char)('0' + (int)d));
}

/// <summary>Montare/demontare a unui dispozitiv USB de stocare pe PC-ul angajatului.</summary>
public class UsbEvent
{
    public long Id { get; set; }
    public int EmployeeId { get; set; }
    public Guid ClientId { get; set; }
    public string Action { get; set; } = "";     // „conectat” / „deconectat”
    public string DeviceName { get; set; } = "";
    public DateTime WhenUtc { get; set; }
}

/// <summary>Document deschis (nume din titlul ferestrei).</summary>
public class OpenFile
{
    public long Id { get; set; }
    public int EmployeeId { get; set; }
    public Guid ClientId { get; set; }
    public string Path { get; set; } = "";
    public DateTime WhenUtc { get; set; }
}

/// <summary>Segment de text tastat (înregistrarea tastelor). Colectat doar cu informarea angajatului.</summary>
public class Keystroke
{
    public const int MaxTextLength = 4000;

    public long Id { get; set; }
    public int EmployeeId { get; set; }
    public Guid ClientId { get; set; }
    public string ProcessName { get; set; } = "";
    public string WindowTitle { get; set; } = "";
    public string Text { get; set; } = "";
    public DateTime StartUtc { get; set; }
    public DateTime EndUtc { get; set; }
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
    /// <summary>Înregistrarea tastelor. Oprită implicit; necesită aprobare juridică (vezi INSTALARE.md).</summary>
    public bool KeystrokesEnabled { get; set; } = false;
    /// <summary>Cod secret pentru înscrierea PC-urilor noi; gol = înscriere dezactivată. Rotabil.</summary>
    public string EnrollmentSecret { get; set; } = "";
}

/// <summary>O versiune publicată a agentului (pachet semnat), folosită pentru auto-actualizare.</summary>
public class AgentPackage
{
    public int Id { get; set; }
    public string Version { get; set; } = "";
    public string Sha256 { get; set; } = "";
    public string SignatureB64 { get; set; } = "";
    public string FilePath { get; set; } = "";
    public DateTime UploadedUtc { get; set; }
}
